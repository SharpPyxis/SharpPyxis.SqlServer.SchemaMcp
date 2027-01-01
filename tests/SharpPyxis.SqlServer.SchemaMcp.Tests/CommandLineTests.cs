using Xunit;

namespace SharpPyxis.SqlServer.SchemaMcp.Tests;

public sealed class CommandLineTests
{
    private static readonly string File = Path.Combine(Path.GetTempPath(), "my connections.dat");

    [Fact]
    public void NoArgumentKeepsEveryDefault()
    {
        var line = CommandLine.Parse([]);

        Assert.Null(line.Verb);
        Assert.Null(line.ConfigPath);
    }

    [Fact]
    public void TheConfigurationFileIsTakenWhereverItIsGiven()
    {
        string[][] forms =
        [
            ["--config", File], [$"--config={File}"], ["serve", "--config", File], ["--config", File, "serve"],
            ["configure", "add", "--config", File], ["configure", "--config", File, "add"], ["--CONFIG", File],
        ];

        Assert.All(forms, form => Assert.Equal(File, CommandLine.Parse(form).ConfigPath));
    }

    // configure and server_info show this path: relative, it would name another file from another folder.
    [Fact]
    public void ARelativeConfigurationFileBecomesAFullPath()
    {
        Assert.Equal(Path.GetFullPath("client.dat"), CommandLine.Parse(["--config", "client.dat"]).ConfigPath);
    }

    [Fact]
    public void ConfigureKeepsItsSubCommandAndItsIdentifier()
    {
        var line = CommandLine.Parse(["configure", "set-password", "--config", File, "2"]);

        Assert.Equal("configure", line.Verb);
        Assert.Equal(["set-password", "2"], line.Arguments);
    }

    // Ignored, each of these would start the server, or write a connection, against the default file.
    [Theory]
    [InlineData("--confg", "--confg", "client.dat")]
    [InlineData("--confg", "serve", "--confg", "client.dat")]
    [InlineData("--confg", "configure", "add", "--confg", "client.dat")]
    [InlineData("Files\\client.dat", "serve", "--config", "C:\\My", "Files\\client.dat")]
    [InlineData("Files\\client.dat", "configure", "list", "--config", "C:\\My", "Files\\client.dat")]
    [InlineData("server", "server")]
    [InlineData("extra", "configure", "remove", "2", "extra")]
    public void AnUnknownArgumentIsRefusedByName(string refused, params string[] args)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => CommandLine.Parse(args));

        Assert.StartsWith($"Unexpected argument '{refused}'.", exception.Message);
    }

    [Theory]
    [InlineData("--config")]
    [InlineData("--config=")]
    [InlineData("--config", "")]
    public void AnOptionWithoutItsValueIsRefused(params string[] args)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => CommandLine.Parse(args));

        Assert.Equal("--config needs a value.", exception.Message);
    }

    [Fact]
    public void AnOptionGivenTwiceIsRefused()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => CommandLine.Parse(["--config", "a.dat", "--config", "b.dat"]));

        Assert.Equal("--config is given twice.", exception.Message);
    }

    [Fact]
    public void TheCommandLineComesBeforeTheEnvironment()
    {
        Assert.Equal(File, SchemaSettings.FromEnvironment(File).ConfigPath);
    }

    // The console where it is typed does not have the environment of the server.
    [Fact]
    public void ACommandNamesItsFileUnlessItIsTheDefaultOne()
    {
        Assert.Equal("configure add", Configurator.Command("add", ConnectionStore.DefaultPath));
        Assert.Equal($"configure add --config \"{File}\"", Configurator.Command("add", File));
    }
}
