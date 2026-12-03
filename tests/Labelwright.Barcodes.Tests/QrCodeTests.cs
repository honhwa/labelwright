using System.Text;
using Labelwright.Barcodes;
using Xunit;

namespace Labelwright.Barcodes.Tests;

public class QrCodeTests
{
    private static MatrixSymbol Encode(string data, QrLevel level = QrLevel.M)
    {
        return QrCode.EncodeZpl(level + "A," + data, 2);
    }

    private static byte[] Interleaved(IReadOnlyList<QrSegment> segments, int version, QrLevel level)
    {
        byte[] data = QrEncoder.BuildDataCodewords(segments, version, level);
        return QrEncoder.AddEccAndInterleave(data, version, level);
    }

    [Theory]
    [InlineData(1, 19, 16, 13, 9)]
    [InlineData(5, 108, 86, 62, 46)]
    [InlineData(7, 156, 124, 88, 66)]
    [InlineData(10, 274, 216, 154, 122)]
    [InlineData(40, 2956, 2334, 1666, 1276)]
    public void DataCapacityMatchesStandard(int version, int l, int m, int q, int h)
    {
        Assert.Equal(l, QrTables.DataCodewords(QrLevel.L, version));
        Assert.Equal(m, QrTables.DataCodewords(QrLevel.M, version));
        Assert.Equal(q, QrTables.DataCodewords(QrLevel.Q, version));
        Assert.Equal(h, QrTables.DataCodewords(QrLevel.H, version));
    }

    [Fact]
    public void RawCodewordCountsMatchStandard()
    {
        Assert.Equal(26, QrTables.RawCodewords(1));
        Assert.Equal(44, QrTables.RawCodewords(2));
        Assert.Equal(196, QrTables.RawCodewords(7));
        Assert.Equal(3706, QrTables.RawCodewords(40));
    }

    [Fact]
    public void AlignmentPositionsMatchStandardAndIndependentFormula()
    {
        Assert.Equal(new[] { 6, 18 }, QrTables.AlignmentPositions(2));
        Assert.Equal(new[] { 6, 22, 38 }, QrTables.AlignmentPositions(7));
        Assert.Equal(new[] { 6, 26, 46, 66 }, QrTables.AlignmentPositions(14));
        Assert.Equal(new[] { 6, 34, 60, 86, 112, 138 }, QrTables.AlignmentPositions(32));
        Assert.Equal(new[] { 6, 30, 58, 86, 114, 142, 170 }, QrTables.AlignmentPositions(40));
        for (int version = 1; version <= 40; version++)
        {
            Assert.Equal(QrTestReader.AlignmentPositions(version), QrTables.AlignmentPositions(version));
        }
    }

    [Theory]
    [InlineData(0, "111011111000100")]
    [InlineData(1, "101010000010010")]
    [InlineData(2, "011010101011111")]
    [InlineData(3, "001011010001001")]
    public void FormatWordsMatchStandardTable(int levelIndex, string expected)
    {
        int word = QrTestReader.FormatWordsFromReference()[QrTables.FormatLevelBits((QrLevel)levelIndex) << 3];
        Assert.Equal(expected, Convert.ToString(word, 2).PadLeft(15, '0'));
    }

    [Fact]
    public void NumericExampleFromStandardAnnexMatchesCodewords()
    {
        var segments = new List<QrSegment> { QrSegment.Numeric("01234567") };
        Assert.Equal(1, QrEncoder.ChooseVersion(segments, QrLevel.M));
        byte[] data = QrEncoder.BuildDataCodewords(segments, 1, QrLevel.M);
        Assert.Equal(new byte[] { 16, 32, 12, 86, 97, 128, 236, 17, 236, 17, 236, 17, 236, 17, 236, 17 }, data);
        byte[] all = QrEncoder.AddEccAndInterleave(data, 1, QrLevel.M);
        Assert.Equal(new byte[] { 165, 36, 212, 193, 237, 54, 199, 135, 44, 85 }, all.Skip(16).ToArray());
    }

    [Fact]
    public void HelloWorldExampleMatchesCodewords()
    {
        var segments = new List<QrSegment> { QrSegment.Alphanumeric("HELLO WORLD") };
        Assert.Equal(1, QrEncoder.ChooseVersion(segments, QrLevel.M));
        byte[] data = QrEncoder.BuildDataCodewords(segments, 1, QrLevel.M);
        Assert.Equal(new byte[] { 32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17 }, data);
        byte[] all = QrEncoder.AddEccAndInterleave(data, 1, QrLevel.M);
        Assert.Equal(new byte[] { 196, 35, 39, 119, 235, 215, 231, 226, 93, 23 }, all.Skip(16).ToArray());
    }

    [Fact]
    public void KnownExamplesProduceReadableSymbolsOfExpectedVersion()
    {
        MatrixSymbol numeric = Encode("01234567");
        Assert.Equal(21, numeric.Size);
        QrReadResult? numericRead = QrTestReader.Read(numeric);
        Assert.NotNull(numericRead);
        Assert.True(numericRead!.SyndromesZero);
        Assert.Equal("01234567", numericRead.Payload);
        Assert.Equal(QrLevel.M, numericRead.Level);

        MatrixSymbol hello = QrCode.EncodeZpl("QA,HELLO WORLD", 2);
        Assert.Equal(21, hello.Size);
        QrReadResult? helloRead = QrTestReader.Read(hello);
        Assert.NotNull(helloRead);
        Assert.Equal("HELLO WORLD", helloRead!.Payload);
        Assert.Equal(QrLevel.Q, helloRead.Level);
    }

    [Fact]
    public void FinderAndTimingPatternsAreInPlace()
    {
        MatrixSymbol symbol = Encode("TEST");
        int size = symbol.Size;
        for (int i = 0; i < 7; i++)
        {
            Assert.True(symbol.Get(i, 0) && symbol.Get(i, 6) && symbol.Get(0, i) && symbol.Get(6, i));
            Assert.True(symbol.Get(size - 1 - i, 0) && symbol.Get(0, size - 1 - i));
        }

        Assert.True(symbol.Get(3, 3));
        Assert.False(symbol.Get(1, 1));
        Assert.False(symbol.Get(7, 0));
        for (int i = 8; i < size - 8; i++)
        {
            Assert.Equal(i % 2 == 0, symbol.Get(i, 6));
            Assert.Equal(i % 2 == 0, symbol.Get(6, i));
        }

        Assert.True(symbol.Get(8, size - 8));
    }

    [Theory]
    [InlineData(0, 41, 25, 17)]
    [InlineData(1, 34, 20, 14)]
    [InlineData(2, 27, 16, 11)]
    [InlineData(3, 17, 10, 7)]
    public void Version1CapacityBoundaries(int levelIndex, int numeric, int alphanumeric, int bytes)
    {
        var level = (QrLevel)levelIndex;
        Assert.Equal(21, Encode(new string('1', numeric), level).Size);
        Assert.Equal(25, Encode(new string('1', numeric + 1), level).Size);
        Assert.Equal(21, Encode(new string('A', alphanumeric), level).Size);
        Assert.Equal(25, Encode(new string('A', alphanumeric + 1), level).Size);
        Assert.Equal(21, Encode(new string('a', bytes), level).Size);
        Assert.Equal(25, Encode(new string('a', bytes + 1), level).Size);
    }

    [Fact]
    public void MaximumVersionAndOverflow()
    {
        MatrixSymbol largest = QrCode.EncodeZpl("LA," + new string('a', 2953), 2);
        Assert.Equal(177, largest.Size);
        QrReadResult? read = QrTestReader.Read(largest);
        Assert.NotNull(read);
        Assert.True(read!.SyndromesZero);
        Assert.Equal(new string('a', 2953), read.Payload);

        Assert.Equal(0, QrCode.EncodeZpl("LA," + new string('a', 2954), 2).Size);
        Assert.Equal(177, QrCode.EncodeZpl("HA," + new string('a', 1273), 2).Size);
        Assert.Equal(0, QrCode.EncodeZpl("HA," + new string('a', 1274), 2).Size);
    }

    [Fact]
    public void ZplPrefixParsing()
    {
        Assert.Equal(Matrix("hello"), Matrix("QA,hello"));
        Assert.Equal(Matrix("HA,hello"), Matrix("HM,B0005hello"));
        Assert.Equal(Matrix("MA,AC-42"), Matrix("MM,AAC-42"));
        Assert.Equal(Matrix("QA,12345"), Matrix("QM,N12345"));
        QrReadResult? unprefixed = QrTestReader.Read(QrCode.EncodeZpl("ZZ,hello", 2));
        Assert.NotNull(unprefixed);
        Assert.Equal("ZZ,hello", unprefixed!.Payload);
        Assert.NotEqual(Matrix("LA,hello"), Matrix("HA,hello"));
        Assert.Equal(Matrix("QA,x"), Matrix("QA,x", 1));
        Assert.Equal(0, QrCode.EncodeZpl("QA,", 2).Size);
        Assert.Equal(0, QrCode.EncodeZpl("", 2).Size);
    }

    [Fact]
    public void ManualModeSegmentsRoundTrip()
    {
        QrReadResult? read = QrTestReader.Read(QrCode.EncodeZpl("MM,N1234B0003abcN99", 2));
        Assert.NotNull(read);
        Assert.Equal("1234abc99", read!.Payload);

        QrReadResult? truncated = QrTestReader.Read(QrCode.EncodeZpl("MM,B0003abcdef", 2));
        Assert.NotNull(truncated);
        Assert.Equal("abc", truncated!.Payload);
    }

    [Fact]
    public void Utf8BytesRoundTrip()
    {
        string text = "T\u00fcrk\u00e7e \u011f\u015f\u0130 \u20ac \U0001F600";
        QrReadResult? read = QrTestReader.Read(Encode(text));
        Assert.NotNull(read);
        Assert.Equal(text, read!.Payload);
    }

    [Fact]
    public void RandomPayloadsRoundTripAcrossVersionsAndLevels()
    {
        var random = new Random(20240601);
        var versionsSeen = new HashSet<int>();
        var levels = new[] { QrLevel.L, QrLevel.M, QrLevel.Q, QrLevel.H };
        const string alphanumeric = QrSegment.AlphanumericCharset;
        for (int iteration = 0; iteration < 160; iteration++)
        {
            QrLevel level = levels[random.Next(4)];
            int kind = random.Next(3);
            int length = (int)Math.Pow(2, random.NextDouble() * 11.2);
            var builder = new StringBuilder();
            for (int i = 0; i < length; i++)
            {
                builder.Append(kind switch
                {
                    0 => (char)('0' + random.Next(10)),
                    1 => alphanumeric[random.Next(alphanumeric.Length)],
                    _ => (char)random.Next(32, 127),
                });
            }

            string data = builder.ToString();
            MatrixSymbol symbol = Encode(data, level);
            if (symbol.Size == 0)
            {
                Assert.True(kind == 2 ? length > 1273 : length > 1800);
                continue;
            }

            QrReadResult? read = QrTestReader.Read(symbol);
            Assert.NotNull(read);
            Assert.True(read!.SyndromesZero);
            Assert.Equal(level, read.Level);
            Assert.Equal(data, read.Payload);
            versionsSeen.Add(read.Version);

            if (read.Version > 1)
            {
                var smaller = new List<QrSegment> { QrSegment.Auto(data) };
                int bits = 4 + QrTables.CountBits(smaller[0].Mode, read.Version - 1) + smaller[0].Bits.Count;
                Assert.True(bits > QrTables.DataCodewords(level, read.Version - 1) * 8);
            }
        }

        Assert.True(versionsSeen.Count >= 15, versionsSeen.Count.ToString());
        Assert.Contains(versionsSeen, version => version >= 7);
        Assert.Contains(versionsSeen, version => version >= 27);
    }

    [Fact]
    public void EveryVersionAndLevelIsReadableAndAllMasksAreExercised()
    {
        var masksSeen = new HashSet<int>();
        var random = new Random(31);
        foreach (QrLevel level in new[] { QrLevel.L, QrLevel.M, QrLevel.Q, QrLevel.H })
        {
            for (int version = 1; version <= 40; version++)
            {
                int capacityBytes = QrTables.DataCodewords(level, version) - (version <= 9 ? 2 : 3);
                var data = new string(Enumerable.Range(0, capacityBytes).Select(_ => (char)random.Next(32, 127)).ToArray());
                MatrixSymbol symbol = Encode(data, level);
                QrReadResult? read = QrTestReader.Read(symbol);
                Assert.NotNull(read);
                Assert.Equal(version, read!.Version);
                Assert.True(read.SyndromesZero);
                Assert.Equal(data, read.Payload);
                masksSeen.Add(read.Mask);
            }
        }

        Assert.Equal(8, masksSeen.Count);
    }

    private static string Matrix(string fieldData, int model = 2)
    {
        MatrixSymbol symbol = QrCode.EncodeZpl(fieldData, model);
        var builder = new StringBuilder();
        for (int y = 0; y < symbol.Size; y++)
        {
            for (int x = 0; x < symbol.Size; x++)
            {
                builder.Append(symbol.Get(x, y) ? '#' : '.');
            }

            builder.Append('\n');
        }

        return builder.ToString();
    }
}
