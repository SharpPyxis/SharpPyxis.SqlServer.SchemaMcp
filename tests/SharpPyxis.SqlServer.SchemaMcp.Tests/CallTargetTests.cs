using Xunit;

namespace SharpPyxis.SqlServer.SchemaMcp.Tests;

/// <summary>The target each call names, when the server is not limited to one.</summary>
[Collection(DemoDatabaseCollection.Name)]
public sealed class CallTargetTests(DemoDatabase database) : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("SchemaMcp.Tests").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private ConnectionEntry ServerOnly => database.Entry with { Database = null };

    // 1 = Demo, on its database; 2 = Server, on no database; 3, without a label, on master.
    private SchemaTools SeveralConnections(out ConnectionStore store)
    {
        store = new ConnectionStore(Path.Combine(_folder, "connections.dat"));
        store.Add(database.Entry with { Label = "Demo" });
        store.Add(ServerOnly with { Label = "Server" });
        store.Add(database.Entry with { Label = null, Database = "master" });

        return new SchemaTools(
            new SchemaSettings(SchemaSettings.DefaultMaxResults, store.FilePath, null, Path.Combine(_folder, "none.md")), store);
    }

    [Fact]
    public async Task ACallThatNamesNoneOfSeveralConnectionsIsRefusedWithTheList()
    {
        var result = await SeveralConnections(out _).ListObjects(schema: "stock");

        Assert.StartsWith("Several connections are declared, and the call names none: 1 = Demo (", result);
        Assert.Contains("2 = Server (", result);
        Assert.DoesNotContain("stock.item", result);
    }

    [Theory]
    [InlineData("Demo", null)]
    [InlineData("demo", "schemamcptests")]
    [InlineData("1", null)]
    [InlineData("Server", "schemamcptests")]
    public async Task AConnectionIsNamedByItsLabelOrItsNumber(string connection, string? name)
    {
        var result = await SeveralConnections(out _).ListObjects(schema: "stock", connection: connection, database: name);

        Assert.Contains("SchemaMcpTests", result.Split('\n')[0]);
        Assert.Equal(3, ToolOutput.Rows(result).Length);
    }

    // Two conversations may share the process: a call must not move the target of the next one.
    [Fact]
    public async Task ACallLeavesNothingToTheNextOne()
    {
        var tools = SeveralConnections(out _);

        await tools.ListObjects(schema: "stock", connection: "Demo");
        var unnamed = await tools.ListObjects(schema: "stock");
        var described = tools.ListConnections("3");
        var unnamedAgain = await tools.ListObjects(schema: "stock");

        Assert.StartsWith("Several connections", unnamed);
        Assert.Contains("/ master", described);
        Assert.Equal(unnamed, unnamedAgain);
    }

    [Fact]
    public async Task CallsSentTogetherEachReadTheirOwnTarget()
    {
        var tools = SeveralConnections(out _);

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(index => Task.Run(() =>
            tools.ListObjects(schema: "stock", connection: index % 2 == 0 ? "Demo" : "3"))));

        Assert.All(results.Where((_, index) => index % 2 == 0), result => Assert.Equal(3, ToolOutput.Rows(result).Length));
        Assert.All(results.Where((_, index) => index % 2 == 1), result => Assert.Contains("No object matches.", result));
    }

    [Fact]
    public async Task EveryReadingToolTakesTheTarget()
    {
        var tools = SeveralConnections(out _);

        string[] refused =
        [
            tools.DescribeObject("stock.item_a"), tools.ScriptObject("stock.item_a"),
            await tools.FindReferences("stock.item_a"), await tools.SearchModules("item"), await tools.FindColumns("id"),
        ];
        Assert.All(refused, result => Assert.StartsWith("Several connections", result));

        string[] named =
        [
            tools.DescribeObject("sales.customer", connection: "Demo"), tools.ScriptObject("sales.customer", connection: "Demo"),
            await tools.FindReferences("sales.customer", connection: "Demo"),
            await tools.SearchModules("select", connection: "Demo"), await tools.FindColumns("id", connection: "Demo"),
        ];
        Assert.All(named, result => Assert.StartsWith("[Demo (", result));
    }

    // The connection of the demo names its database: another database of the same server is refused.
    [Fact]
    public async Task AConnectionThatNamesADatabaseStaysOnIt()
    {
        var result = await database.CreateTools().ListObjects(database: "master");

        Assert.Contains("works on the database SchemaMcpTests, and only on it", result);
    }

    [Fact]
    public async Task AServerLevelConnectionNeedsADatabase()
    {
        var result = await database.CreateTools(entry: ServerOnly).ListObjects(schema: "stock");

        Assert.Contains("names a server only", result);
        Assert.Contains("SchemaMcpTests", result);
    }

    [Fact]
    public async Task AServerLevelConnectionRefusesADatabaseItCannotOpen()
    {
        var result = await database.CreateTools(entry: ServerOnly).ListObjects(database: "no_such_database");

        Assert.Contains("No database named no_such_database can be opened by this login.", result);
        Assert.Contains("SchemaMcpTests", result);
    }

    // The name is taken as the server spells it, whatever case the agent used.
    [Fact]
    public async Task AServerLevelConnectionReadsTheDatabaseTheCallNames()
    {
        var result = await database.CreateTools(entry: ServerOnly).ListObjects(schema: "stock", database: "schemamcptests");

        Assert.Contains("on SchemaMcpTests]", result);
        Assert.Equal(3, ToolOutput.Rows(result).Length);
    }

    [Fact]
    public void WithoutArgumentsTheConnectionsAreListed()
    {
        var result = SeveralConnections(out _).ListConnections();

        Assert.Equal(4, result.Split('\n').Length);
        Assert.Contains("2\tServer (", result);
    }

    // The file is read on each call: the server does not have to be restarted.
    [Fact]
    public async Task AConnectionAddedWhileTheServerRunsIsUsableAtOnce()
    {
        var tools = SeveralConnections(out var store);

        store.Add(database.Entry with { Label = "Added" });

        Assert.StartsWith("[Added (", await tools.ListObjects(schema: "stock", connection: "added"));
    }
}
