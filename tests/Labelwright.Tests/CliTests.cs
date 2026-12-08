using System;
using System.IO;
using System.Reflection;
using Xunit;

namespace Labelwright.Tests;

[Collection("Console")]
public class CliTests
{
    private static (int ExitCode, string Output, string Error) RunCli(params string[] args)
    {
        Type program = Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Labelwright.Cli.dll")).GetType("Labelwright.Cli.Program")!;
        MethodInfo main = program.GetMethod("Main", BindingFlags.NonPublic | BindingFlags.Static)!;
        TextWriter originalOut = Console.Out;
        TextWriter originalError = Console.Error;
        using StringWriter output = new();
        using StringWriter error = new();
        Console.SetOut(output);
        Console.SetError(error);
        try
        {
            int exitCode = (int)main.Invoke(null, new object[] { args })!;
            return (exitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    [Fact]
    public void NoArgumentsPrintsHelpToStandardOutputAndSucceeds()
    {
        (int exitCode, string output, string error) = RunCli();

        Assert.Equal(0, exitCode);
        Assert.Contains("usage: labelwright", output);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void UnknownOptionStillFailsWithUsageError()
    {
        (int exitCode, string output, string error) = RunCli("--bogus");

        Assert.Equal(64, exitCode);
        Assert.Equal(string.Empty, output);
        Assert.Contains("usage: labelwright", error);
    }
}
