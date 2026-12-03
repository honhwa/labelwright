using Labelwright.Zpl;
using Xunit;

namespace Labelwright.Tests;

public class StabilityTests
{
    private static bool ContainsCommandAddedLater(string zpl)
    {
        var scanner = new ZplScanner(zpl);
        while (scanner.Next(out ZplCommand command))
        {
            if (command.Id == CommandId.Unknown || command.First == '\0')
            {
                continue;
            }

            if (!IsOriginal(command) || WrittenInLowercase(zpl, command) || UsesFontAddedLater(zpl, command) || QrWithDefaultMagnification(zpl, command))
            {
                return true;
            }
        }

        return false;
    }

    private static bool WrittenInLowercase(string zpl, ZplCommand command)
    {
        for (int i = 1; i < command.Name.Length; i++)
        {
            if (char.IsLower(zpl[command.Position + i]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool QrWithDefaultMagnification(string zpl, ZplCommand command)
    {
        if (command.Name != "^BQ")
        {
            return false;
        }

        string[] parameters = zpl.Substring(command.ParameterStart, command.ParameterLength).Split(',');
        return parameters.Length < 3 || parameters[2].Trim().Length == 0;
    }

    private static bool UsesFontAddedLater(string zpl, ZplCommand command)
    {
        if (command.Name != "^A" || command.Position + 2 >= zpl.Length)
        {
            return false;
        }

        char font = char.ToUpperInvariant(zpl[command.Position + 2]);
        return font >= 'P' && font <= 'V';
    }

    private static bool IsOriginal(ZplCommand command)
    {
        string code = command.Name.Substring(1);
        return !command.Tilde && (code == "XA" || code == "XZ" || code == "FO" || code == "FT" || code == "FD" || code == "FV" || code == "FS" || code == "FH" || code == "FW" || code == "FR" || code == "FB" || code == "FX" || code == "CF" || code == "A" || code == "CI" || code == "GB" || code == "GF" || code == "BY" || code == "BC" || code == "B3" || code == "B2" || code == "BQ" || code == "PW" || code == "LL" || code == "LH" || code == "LS" || code == "LR" || code == "PO");
    }

    [Fact]
    public void RenderedPixelsMatchTheRecordedHashesUnlessALaterCommandIsPresent()
    {
        var labels = StabilityCorpus.Labels();
        Assert.Equal(StabilityExpected.Hashes.Length, labels.Count);
        int explained = 0;
        for (int i = 0; i < labels.Count; i++)
        {
            if (StabilityExpected.Hashes[i] == StabilityCorpus.Hash(labels[i]))
            {
                continue;
            }

            Assert.True(ContainsCommandAddedLater(labels[i]), $"label {i} changed without a later command: {labels[i]}");
            explained++;
        }

        Assert.True(explained <= labels.Count / 5, $"{explained} labels changed");
    }
}
