using System.Collections.Generic;
using Labelwright.Zpl;
using Xunit;

namespace Labelwright.Tests;

public class ScannerTests
{
    private static List<(CommandId Id, string Parameters)> Scan(string text)
    {
        var scanner = new ZplScanner(text);
        var result = new List<(CommandId, string)>();
        while (scanner.Next(out ZplCommand command))
        {
            result.Add((command.Id, text.Substring(command.ParameterStart, command.ParameterLength)));
        }

        return result;
    }

    [Fact]
    public void SplitsCommandsAndParameters()
    {
        var commands = Scan("^XA^FO10,20^FDhello^FS^XZ");
        Assert.Equal(5, commands.Count);
        Assert.Equal((CommandId.StartLabel, string.Empty), commands[0]);
        Assert.Equal((CommandId.FieldOrigin, "10,20"), commands[1]);
        Assert.Equal((CommandId.FieldData, "hello"), commands[2]);
        Assert.Equal((CommandId.FieldSeparator, string.Empty), commands[3]);
        Assert.Equal((CommandId.EndLabel, string.Empty), commands[4]);
    }

    [Fact]
    public void FontCommandUsesSingleLetterName()
    {
        var commands = Scan("^A0N,50,60^AAR,10,10");
        Assert.Equal((CommandId.Font, "0N,50,60"), commands[0]);
        Assert.Equal((CommandId.Font, "AR,10,10"), commands[1]);
    }

    [Fact]
    public void TildeCommandsAreUnknownAndDoNotSwallowFollowingCommands()
    {
        var commands = Scan("~JS^FO1,2~TA000^FS");
        Assert.Equal(CommandId.PrinterControl, commands[0].Id);
        Assert.Equal(CommandId.FieldOrigin, commands[1].Id);
        Assert.Equal("1,2", commands[1].Parameters);
        Assert.Equal(CommandId.PrinterControl, commands[2].Id);
        Assert.Equal(CommandId.FieldSeparator, commands[3].Id);
    }

    [Fact]
    public void FieldDataKeepsTildeAndNewlines()
    {
        var commands = Scan("^FDa~bc\r\nd^FS");
        Assert.Equal((CommandId.FieldData, "a~bc\r\nd"), commands[0]);
    }

    [Fact]
    public void TextOutsideCommandsIsIgnored()
    {
        var commands = Scan("garbage ^XA more garbage");
        Assert.Single(commands);
        Assert.Equal(CommandId.StartLabel, commands[0].Id);
    }

    [Fact]
    public void LowercaseCommandsAreRecognised()
    {
        var commands = Scan("^xa^fo1,1^xz");
        Assert.Equal(CommandId.StartLabel, commands[0].Id);
        Assert.Equal(CommandId.FieldOrigin, commands[1].Id);
        Assert.Equal(CommandId.EndLabel, commands[2].Id);
    }

    [Theory]
    [InlineData("^")]
    [InlineData("^^^^")]
    [InlineData("~")]
    [InlineData("^F")]
    [InlineData("^X")]
    [InlineData("")]
    public void DegenerateInputTerminates(string text)
    {
        Scan(text);
    }

    [Fact]
    public void ParamsClampAndDefault()
    {
        const string text = "10,abc,,99999999999999999999,-7, 5 ,Y";
        var parameters = new ZplParams();
        parameters.Load(text, 0, text.Length, 12);
        Assert.Equal(7, parameters.Count);
        Assert.Equal(10, parameters.Int(0, 0, 0, 100));
        Assert.Equal(3, parameters.Int(1, 3, 0, 100));
        Assert.Equal(4, parameters.Int(2, 4, 0, 100));
        Assert.Equal(100, parameters.Int(3, 0, 0, 100));
        Assert.Equal(0, parameters.Int(4, 9, 0, 100));
        Assert.Equal(5, parameters.Int(5, 0, 0, 100));
        Assert.True(parameters.YesNo(6, false));
        Assert.Equal(42, parameters.Int(9, 42, 0, 100));
    }

    [Fact]
    public void LastPartKeepsRemainingCommas()
    {
        const string text = "A,1,2,3,AA,BB,CC";
        var parameters = new ZplParams();
        parameters.Load(text, 0, text.Length, 5);
        Assert.Equal(5, parameters.Count);
        Assert.Equal("AA,BB,CC", parameters.Raw(4).ToString());
    }

    [Fact]
    public void DoubleParsingIsInvariantAndClamped()
    {
        var parameters = new ZplParams();
        parameters.Load("2.5,9.9,NaN,abc", 0, 15, 8);
        Assert.Equal(2.5, parameters.Double(0, 3.0, 2.0, 3.0));
        Assert.Equal(3.0, parameters.Double(1, 2.0, 2.0, 3.0));
        Assert.Equal(3.0, parameters.Double(2, 3.0, 2.0, 3.0));
        Assert.Equal(3.0, parameters.Double(3, 3.0, 2.0, 3.0));
    }
}
