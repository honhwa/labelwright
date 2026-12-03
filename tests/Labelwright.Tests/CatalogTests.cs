using System;
using System.IO;
using System.Linq;
using Labelwright.Zpl;
using Xunit;

namespace Labelwright.Tests;

public class CatalogTests
{
    private static string FindRepositoryFile(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Labelwright.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!.FullName, name);
    }

    [Fact]
    public void ReadmeCommandTableMatchesTheCatalogTheInterpreterUses()
    {
        string readme = File.ReadAllText(FindRepositoryFile("README.md")).Replace("\r\n", "\n");
        const string start = "<!-- commands:start -->\n";
        const string end = "<!-- commands:end -->";
        int from = readme.IndexOf(start, StringComparison.Ordinal);
        int to = readme.IndexOf(end, StringComparison.Ordinal);
        Assert.True(from >= 0 && to > from);
        string table = readme.Substring(from + start.Length, to - from - start.Length);
        Assert.Equal(CommandCatalog.ToMarkdownTable(), table);
    }

    [Fact]
    public void ReadmeContainsNoEmDashes()
    {
        Assert.DoesNotContain("—", File.ReadAllText(FindRepositoryFile("README.md")));
    }

    [Fact]
    public void EveryCommandAppearsOnceForEachPrefix()
    {
        var duplicates = CommandCatalog.All.GroupBy(entry => entry.Name).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
        Assert.Empty(duplicates);
    }

    [Fact]
    public void ImplementedCommandsHaveAnInterpreterId()
    {
        foreach (CommandEntry entry in CommandCatalog.All)
        {
            if (entry.Support == CommandSupport.Implemented)
            {
                Assert.NotEqual(CommandId.Unknown, entry.Id);
                Assert.NotEqual(CommandId.PrinterControl, entry.Id);
            }
        }
    }

    [Fact]
    public void LookupIsKeyedByPrefixAndCode()
    {
        Assert.NotNull(CommandCatalog.Lookup(false, 'F', 'O'));
        Assert.Null(CommandCatalog.Lookup(true, 'F', 'O'));
        Assert.NotNull(CommandCatalog.Lookup(true, 'D', 'G'));
        Assert.Null(CommandCatalog.Lookup(false, 'D', 'G'));
        Assert.Equal(CommandSupport.IgnoredPrinterControl, CommandCatalog.Lookup(true, 'J', 'S')!.Support);
    }

    [Fact]
    public void ScannerAcceptsAnyCaseForEveryCommand()
    {
        var scanner = new ZplScanner("^fo1,1^gb2,2,2^fs^gc10^dfa^xa");
        var ids = new System.Collections.Generic.List<CommandId>();
        while (scanner.Next(out ZplCommand command))
        {
            ids.Add(command.Id);
        }

        Assert.Equal(new[] { CommandId.FieldOrigin, CommandId.GraphicBox, CommandId.FieldSeparator, CommandId.GraphicCircle, CommandId.DownloadFormat, CommandId.StartLabel }, ids);
    }

    [Fact]
    public void ScannerStopsChangePrefixParametersAfterOneCharacter()
    {
        var text = "^CC#" + "#FO";
        var scanner = new ZplScanner(text);
        Assert.True(scanner.Next(out ZplCommand command));
        Assert.Equal(CommandId.ChangeCaret, command.Id);
        Assert.Equal(1, command.ParameterLength);
        scanner.SetFormatPrefix('#');
        Assert.True(scanner.Next(out command));
        Assert.Equal(CommandId.FieldOrigin, command.Id);
    }

    [Fact]
    public void CommandNamesIncludeThePrefixKind()
    {
        var scanner = new ZplScanner("~DGR:A.GRF,1,1,FF^FO1,1");
        Assert.True(scanner.Next(out ZplCommand tilde));
        Assert.Equal("~DG", tilde.Name);
        Assert.Equal(0, tilde.Position);
        Assert.True(scanner.Next(out ZplCommand caret));
        Assert.Equal("^FO", caret.Name);
        Assert.Equal(17, caret.Position);
    }
}
