using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Labelwright.Text;

internal sealed class TrueTypeFont
{
    private const int MaxTableRecords = 128;
    private const int MaxCmapRecords = 64;
    private const int MaxContoursPerGlyph = 2048;
    private const int MaxPointsPerGlyph = 8192;
    private const int MaxComponentsPerGlyph = 128;
    private const int MaxCompositeDepth = 8;
    private const int MaxCachedOutlines = 1024;

    private readonly FontReader reader;
    private readonly long hmtxOffset;
    private readonly long locaOffset;
    private readonly long glyfOffset;
    private readonly long glyfLength;
    private readonly long cmapSubtableOffset;
    private readonly long cmapSubtableEnd;
    private readonly int cmapFormat;
    private readonly int metricCount;
    private readonly bool longLoca;
    private readonly ConcurrentDictionary<int, GlyphOutline> outlineCache = new();

    public int UnitsPerEm { get; }
    public int GlyphCount { get; }
    public int Ascender { get; }
    public int Descender { get; }
    public float CapHeightUnits { get; private set; }
    public float ReferenceAdvanceUnits { get; private set; }

    private TrueTypeFont(
        FontReader reader,
        long hmtxOffset,
        long locaOffset,
        long glyfOffset,
        long glyfLength,
        long cmapSubtableOffset,
        long cmapSubtableEnd,
        int cmapFormat,
        int metricCount,
        bool longLoca,
        int unitsPerEm,
        int glyphCount,
        int ascender,
        int descender)
    {
        this.reader = reader;
        this.hmtxOffset = hmtxOffset;
        this.locaOffset = locaOffset;
        this.glyfOffset = glyfOffset;
        this.glyfLength = glyfLength;
        this.cmapSubtableOffset = cmapSubtableOffset;
        this.cmapSubtableEnd = cmapSubtableEnd;
        this.cmapFormat = cmapFormat;
        this.metricCount = metricCount;
        this.longLoca = longLoca;
        UnitsPerEm = unitsPerEm;
        GlyphCount = glyphCount;
        Ascender = ascender;
        Descender = descender;
    }

    public static bool TryParse(byte[] data, out TrueTypeFont? font)
    {
        font = null;
        if (data == null || data.Length < 12)
        {
            return false;
        }

        try
        {
            font = Parse(data);
            return true;
        }
        catch (FontFormatException)
        {
            font = null;
            return false;
        }
    }

    public int GetGlyphIndex(int codePoint)
    {
        if (codePoint < 0 || codePoint > 0x10FFFF)
        {
            return 0;
        }

        try
        {
            var glyph = cmapFormat == 12 ? LookupFormat12(codePoint) : LookupFormat4(codePoint);
            return glyph >= 0 && glyph < GlyphCount ? glyph : 0;
        }
        catch (FontFormatException)
        {
            return 0;
        }
    }

    public int GetAdvanceUnits(int glyph)
    {
        if (glyph < 0 || glyph >= GlyphCount)
        {
            return 0;
        }

        try
        {
            var index = Math.Min(glyph, metricCount - 1);
            return reader.U16(hmtxOffset + 4L * index);
        }
        catch (FontFormatException)
        {
            return 0;
        }
    }

    public GlyphOutline GetOutline(int glyph)
    {
        if (outlineCache.TryGetValue(glyph, out var cached))
        {
            return cached;
        }

        GlyphOutline outline;
        try
        {
            outline = BuildOutline(glyph, 0, new LoadBudget());
        }
        catch (FontFormatException)
        {
            outline = GlyphOutline.Empty;
        }

        if (outlineCache.Count >= MaxCachedOutlines)
        {
            outlineCache.Clear();
        }

        outlineCache[glyph] = outline;
        return outline;
    }

    private static TrueTypeFont Parse(byte[] data)
    {
        var reader = new FontReader(data);
        var signature = reader.U32(0);
        if (signature != 0x00010000 && signature != 0x74727565)
        {
            throw new FontFormatException();
        }

        var tableCount = Math.Min(reader.U16(4), MaxTableRecords);
        var offsets = new Dictionary<long, long>();
        var lengths = new Dictionary<long, long>();
        for (var i = 0; i < tableCount; i++)
        {
            var record = 12L + 16L * i;
            var tag = reader.U32(record);
            var offset = reader.U32(record + 8);
            var length = reader.U32(record + 12);
            if (!reader.InRange(offset, length) || offsets.ContainsKey(tag))
            {
                continue;
            }

            offsets[tag] = offset;
            lengths[tag] = length;
        }

        var head = RequireTable(offsets, lengths, 0x68656164, 54, out var headLength);
        var maxp = RequireTable(offsets, lengths, 0x6D617870, 6, out _);
        var hhea = RequireTable(offsets, lengths, 0x68686561, 36, out _);
        var hmtx = RequireTable(offsets, lengths, 0x686D7478, 4, out var hmtxLength);
        var cmap = RequireTable(offsets, lengths, 0x636D6170, 4, out var cmapLength);
        var loca = RequireTable(offsets, lengths, 0x6C6F6361, 2, out var locaLength);
        var glyf = RequireTable(offsets, lengths, 0x676C7966, 0, out var glyfLength);

        var unitsPerEm = reader.U16(head + 18);
        if (unitsPerEm < 16 || unitsPerEm > 16384 || headLength < 54)
        {
            throw new FontFormatException();
        }

        var longLoca = reader.S16(head + 50) != 0;
        var glyphCount = reader.U16(maxp + 4);
        if (glyphCount < 1)
        {
            throw new FontFormatException();
        }

        var locaEntrySize = longLoca ? 4L : 2L;
        if ((glyphCount + 1L) * locaEntrySize > locaLength)
        {
            throw new FontFormatException();
        }

        var metricCount = reader.U16(hhea + 34);
        if (metricCount < 1 || metricCount > glyphCount || metricCount * 4L > hmtxLength)
        {
            throw new FontFormatException();
        }

        var ascender = reader.S16(hhea + 4);
        var descender = reader.S16(hhea + 6);

        SelectCmapSubtable(reader, cmap, cmapLength, out var subtableOffset, out var subtableEnd, out var format);

        var font = new TrueTypeFont(
            reader,
            hmtx,
            loca,
            glyf,
            glyfLength,
            subtableOffset,
            subtableEnd,
            format,
            metricCount,
            longLoca,
            unitsPerEm,
            glyphCount,
            ascender,
            descender);
        font.MeasureReferenceGlyphs();
        return font;
    }

    private static long RequireTable(Dictionary<long, long> offsets, Dictionary<long, long> lengths, long tag, long minimumLength, out long length)
    {
        if (!offsets.TryGetValue(tag, out var offset) || lengths[tag] < minimumLength)
        {
            throw new FontFormatException();
        }

        length = lengths[tag];
        return offset;
    }

    private static void SelectCmapSubtable(FontReader reader, long cmap, long cmapLength, out long subtableOffset, out long subtableEnd, out int format)
    {
        var recordCount = Math.Min(reader.U16(cmap + 2), MaxCmapRecords);
        var bestScore = -1;
        subtableOffset = 0;
        subtableEnd = 0;
        format = 0;
        for (var i = 0; i < recordCount; i++)
        {
            var record = cmap + 4L + 8L * i;
            var platform = reader.U16(record);
            var encoding = reader.U16(record + 2);
            var relative = reader.U32(record + 4);
            if (relative + 4 > cmapLength)
            {
                continue;
            }

            var candidateFormat = reader.U16(cmap + relative);
            var score = ScoreCmapCandidate(platform, encoding, candidateFormat);
            if (score <= bestScore)
            {
                continue;
            }

            bestScore = score;
            subtableOffset = cmap + relative;
            subtableEnd = cmap + cmapLength;
            format = candidateFormat;
        }

        if (bestScore < 0)
        {
            throw new FontFormatException();
        }
    }

    private static int ScoreCmapCandidate(int platform, int encoding, int format)
    {
        if (format == 12 && ((platform == 3 && encoding == 10) || platform == 0))
        {
            return 4;
        }

        if (format == 4 && ((platform == 3 && encoding == 1) || platform == 0))
        {
            return 2;
        }

        return -1;
    }

    private void MeasureReferenceGlyphs()
    {
        var capGlyph = GetGlyphIndex('H');
        var capOutline = capGlyph == 0 ? GlyphOutline.Empty : GetOutline(capGlyph);
        CapHeightUnits = capOutline.MaxY > 0 ? capOutline.MaxY : UnitsPerEm * 0.7f;
        var advanceGlyph = GetGlyphIndex('M');
        var advance = advanceGlyph == 0 ? 0 : GetAdvanceUnits(advanceGlyph);
        ReferenceAdvanceUnits = advance > 0 ? advance : UnitsPerEm * 0.6f;
    }

    private int LookupFormat4(int codePoint)
    {
        if (codePoint > 0xFFFF)
        {
            return 0;
        }

        var table = cmapSubtableOffset;
        var segmentCountX2 = reader.U16(table + 6);
        var segmentCount = segmentCountX2 / 2;
        if (segmentCount == 0 || (segmentCountX2 & 1) != 0)
        {
            return 0;
        }

        var endCodes = table + 14;
        var startCodes = table + 16 + segmentCountX2;
        var deltas = table + 16 + 2L * segmentCountX2;
        var rangeOffsets = table + 16 + 3L * segmentCountX2;

        var low = 0;
        var high = segmentCount - 1;
        while (low < high)
        {
            var middle = (low + high) >> 1;
            if (reader.U16(endCodes + 2L * middle) < codePoint)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        var end = reader.U16(endCodes + 2L * low);
        var start = reader.U16(startCodes + 2L * low);
        if (end < codePoint || start > codePoint)
        {
            return 0;
        }

        var delta = reader.U16(deltas + 2L * low);
        var rangeOffset = reader.U16(rangeOffsets + 2L * low);
        if (rangeOffset == 0)
        {
            return (codePoint + delta) & 0xFFFF;
        }

        var address = rangeOffsets + 2L * low + rangeOffset + 2L * (codePoint - start);
        if (address + 2 > cmapSubtableEnd)
        {
            return 0;
        }

        var glyph = reader.U16(address);
        return glyph == 0 ? 0 : (glyph + delta) & 0xFFFF;
    }

    private int LookupFormat12(int codePoint)
    {
        var table = cmapSubtableOffset;
        var declared = reader.U32(table + 12);
        var available = (cmapSubtableEnd - (table + 16)) / 12;
        var groupCount = Math.Min(declared, Math.Max(available, 0));
        if (groupCount == 0)
        {
            return 0;
        }

        var groups = table + 16;
        long low = 0;
        var high = groupCount - 1;
        while (low < high)
        {
            var middle = (low + high) >> 1;
            if (reader.U32(groups + 12 * middle + 4) < codePoint)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        var groupStart = reader.U32(groups + 12 * low);
        var groupEnd = reader.U32(groups + 12 * low + 4);
        if (groupEnd < codePoint || groupStart > codePoint)
        {
            return 0;
        }

        var startGlyph = reader.U32(groups + 12 * low + 8);
        var glyph = startGlyph + (codePoint - groupStart);
        return glyph < GlyphCount ? (int)glyph : 0;
    }

    private GlyphOutline BuildOutline(int glyph, int depth, LoadBudget budget)
    {
        if (depth > MaxCompositeDepth || glyph < 0 || glyph >= GlyphCount)
        {
            throw new FontFormatException();
        }

        var start = ReadLoca(glyph);
        var end = ReadLoca(glyph + 1);
        if (end < start || end > glyfLength)
        {
            throw new FontFormatException();
        }

        if (end == start)
        {
            return GlyphOutline.Empty;
        }

        if (end - start < 10)
        {
            throw new FontFormatException();
        }

        var position = glyfOffset + start;
        var contourCount = reader.S16(position);
        return contourCount >= 0
            ? BuildSimple(position, contourCount, budget)
            : BuildComposite(position, depth, budget);
    }

    private long ReadLoca(int index)
    {
        return longLoca ? reader.U32(locaOffset + 4L * index) : reader.U16(locaOffset + 2L * index) * 2L;
    }

    private GlyphOutline BuildSimple(long glyphStart, int contourCount, LoadBudget budget)
    {
        if (contourCount == 0)
        {
            return GlyphOutline.Empty;
        }

        if (contourCount > MaxContoursPerGlyph)
        {
            throw new FontFormatException();
        }

        var position = glyphStart + 10;
        var ends = new int[contourCount];
        for (var i = 0; i < contourCount; i++)
        {
            ends[i] = reader.U16(position + 2L * i);
            if (i > 0 && ends[i] <= ends[i - 1])
            {
                throw new FontFormatException();
            }
        }

        var pointCount = ends[contourCount - 1] + 1;
        budget.ClaimPoints(pointCount);
        position += 2L * contourCount;
        position += 2 + reader.U16(position);

        var flags = new byte[pointCount];
        var filled = 0;
        while (filled < pointCount)
        {
            var flag = (byte)reader.U8(position++);
            flags[filled++] = flag;
            if ((flag & 0x08) == 0)
            {
                continue;
            }

            var repeats = reader.U8(position++);
            while (repeats-- > 0 && filled < pointCount)
            {
                flags[filled++] = flag;
            }
        }

        var xs = new float[pointCount];
        var ys = new float[pointCount];
        var onCurve = new bool[pointCount];
        position = ReadCoordinates(position, flags, xs, 0x02, 0x10);
        ReadCoordinates(position, flags, ys, 0x04, 0x20);
        for (var i = 0; i < pointCount; i++)
        {
            onCurve[i] = (flags[i] & 0x01) != 0;
        }

        return new GlyphOutline(xs, ys, onCurve, ends);
    }

    private long ReadCoordinates(long position, byte[] flags, float[] target, int shortBit, int sameBit)
    {
        var value = 0;
        for (var i = 0; i < flags.Length; i++)
        {
            var flag = flags[i];
            if ((flag & shortBit) != 0)
            {
                var delta = reader.U8(position++);
                value += (flag & sameBit) != 0 ? delta : -delta;
            }
            else if ((flag & sameBit) == 0)
            {
                value += reader.S16(position);
                position += 2;
            }

            target[i] = value;
        }

        return position;
    }

    private GlyphOutline BuildComposite(long glyphStart, int depth, LoadBudget budget)
    {
        var xs = new List<float>();
        var ys = new List<float>();
        var onCurve = new List<bool>();
        var ends = new List<int>();
        var position = glyphStart + 10;
        int flags;
        do
        {
            flags = reader.U16(position);
            var childGlyph = reader.U16(position + 2);
            position += 4;

            int first;
            int second;
            if ((flags & 0x0001) != 0)
            {
                first = (flags & 0x0002) != 0 ? reader.S16(position) : reader.U16(position);
                second = (flags & 0x0002) != 0 ? reader.S16(position + 2) : reader.U16(position + 2);
                position += 4;
            }
            else
            {
                first = (flags & 0x0002) != 0 ? reader.S8(position) : reader.U8(position);
                second = (flags & 0x0002) != 0 ? reader.S8(position + 1) : reader.U8(position + 1);
                position += 2;
            }

            var offsetX = (flags & 0x0002) != 0 ? first : 0;
            var offsetY = (flags & 0x0002) != 0 ? second : 0;
            float a = 1;
            float b = 0;
            float c = 0;
            float d = 1;
            if ((flags & 0x0008) != 0)
            {
                a = d = reader.S16(position) / 16384f;
                position += 2;
            }
            else if ((flags & 0x0040) != 0)
            {
                a = reader.S16(position) / 16384f;
                d = reader.S16(position + 2) / 16384f;
                position += 4;
            }
            else if ((flags & 0x0080) != 0)
            {
                a = reader.S16(position) / 16384f;
                b = reader.S16(position + 2) / 16384f;
                c = reader.S16(position + 4) / 16384f;
                d = reader.S16(position + 6) / 16384f;
                position += 8;
            }

            budget.ClaimComponent(MaxComponentsPerGlyph);
            var child = BuildOutline(childGlyph, depth + 1, budget);
            var baseIndex = xs.Count;
            for (var i = 0; i < child.X.Length; i++)
            {
                xs.Add(a * child.X[i] + c * child.Y[i] + offsetX);
                ys.Add(b * child.X[i] + d * child.Y[i] + offsetY);
                onCurve.Add(child.OnCurve[i]);
            }

            for (var i = 0; i < child.ContourEnds.Length; i++)
            {
                ends.Add(child.ContourEnds[i] + baseIndex);
            }
        }
        while ((flags & 0x0020) != 0);

        return xs.Count == 0
            ? GlyphOutline.Empty
            : new GlyphOutline(xs.ToArray(), ys.ToArray(), onCurve.ToArray(), ends.ToArray());
    }

    private sealed class LoadBudget
    {
        private const int MaxTotalPoints = 16384;
        private int points;
        private int components;

        public void ClaimPoints(int count)
        {
            points = checked(points + count);
            if (count > MaxPointsPerGlyph || points > MaxTotalPoints)
            {
                throw new FontFormatException();
            }
        }

        public void ClaimComponent(int limit)
        {
            components++;
            if (components > limit)
            {
                throw new FontFormatException();
            }
        }
    }
}
