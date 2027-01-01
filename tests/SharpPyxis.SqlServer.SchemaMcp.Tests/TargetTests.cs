using Xunit;

namespace SharpPyxis.SqlServer.SchemaMcp.Tests;

/// <summary>The server limited to one connection by <c>--connection</c>.</summary>
[Collection(DemoDatabaseCollection.Name)]
public sealed class TargetTests(DemoDatabase database) : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("SchemaMcp.Tests").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private ConnectionStore Store(params (string? Label, string? Database)[] connections)
    {
        var store = new ConnectionStore(Path.Combine(_folder, "connections.dat"));
        foreach (var (label, name) in connections)
            store.Add(new ConnectionEntry { Id = 0, Server = "db.example", Label = label, Database = name });

        return store;
    }

    private static string Refusal(ConnectionStore store, string target) =>
        Assert.Throws<InvalidOperationException>(() => store.FindTarget(target)).Message;

    [Theory]
    [InlineData("North")]
    [InlineData("north")]
    [InlineData("2")]
    public void AConnectionIsFoundByItsLabelOrItsIdentifier(string target)
    {
        var store = Store(("South", "sales_south"), ("North", "sales_north"));

        Assert.Equal("sales_north", store.FindTarget(target).Database);
    }

    [Fact]
    public void AnUnknownConnectionIsRefusedWithThoseThatExist()
    {
        var store = Store(("South", "sales_south"), (null, "sales_north"));

        Assert.Contains("1 = South (db.example / sales_south", Refusal(store, "Nort"));
        Assert.Contains("No connection '3'", Refusal(store, "3"));
        Assert.Contains("Those declared: none.", Refusal(new ConnectionStore(Path.Combine(_folder, "none.dat")), "North"));
    }

    // Labels were free before this option: an existing file may hold the same one twice.
    [Fact]
    public void ALabelSharedByTwoConnectionsIsRefusedWithTheirIdentifiers()
    {
        var refusal = Refusal(Store(("North", "sales"), ("north", "stock")), "North");

        Assert.Contains("1 = North (db.example / sales", refusal);
        Assert.Contains("2 = north (db.example / stock", refusal);
    }

    [Fact]
    public void AConnectionThatNamesNoDatabaseIsRefused()
    {
        var store = Store(("North", null));

        var refusal = Refusal(store, "North");

        Assert.Contains("names a server only", refusal);
        Assert.Contains($"configure add --config \"{store.FilePath}\"", refusal);
    }

    [Fact]
    public void ANewLabelIsNeitherTakenNorMadeOfDigits()
    {
        var store = Store(("North", "sales_north"));

        Assert.Contains("Connection 1 already has this label", store.LabelProblem("NORTH"));
        Assert.Contains("digits only", store.LabelProblem("2"));
        Assert.Null(store.LabelProblem("North 2"));
    }

    [Fact]
    public void TheLimitedServerOffersNoChoiceOfConnection()
    {
        var names = database.CreateTools(target: database.Entry).CreateTools().Select(tool => tool.ProtocolTool.Name).ToList();

        Assert.DoesNotContain("list_connections", names);
        Assert.Contains("server_info", names);
        Assert.Equal(database.CreateTools().CreateTools().Count() - 1, names.Count);
    }

    // The connection of the environment stands for the others: none of them may show.
    [Fact]
    public void TheDescriptionsNameTheTargetOnly()
    {
        var other = database.Entry with { Id = 7, Label = "another client" };
        var tools = database.CreateTools(entry: other, target: database.Entry).CreateTools();

        Assert.All(tools, tool =>
        {
            Assert.Contains($"Target: {database.Entry.Describe()}.", tool.ProtocolTool.Description);
            Assert.Contains("This server reads no data", tool.ProtocolTool.Description);
            Assert.DoesNotContain("another client", tool.ProtocolTool.Description);
            Assert.DoesNotContain("list_connections", tool.ProtocolTool.Description);

            // An argument that names a target is then unknown, and refused by ArgumentCheck.
            var schema = tool.ProtocolTool.InputSchema.GetRawText();
            Assert.DoesNotContain("\"connection\"", schema);
            Assert.DoesNotContain("\"database\"", schema);
        });
    }

    // A process shared by several conversations would give a note said once to the first one only.
    [Fact]
    public async Task EveryResultIsHeadedTheSameWay()
    {
        var tools = database.CreateTools(target: database.Entry);

        var first = await tools.ListObjects(schema: "sales");

        Assert.DoesNotContain("This server reads no data", first);
        Assert.Equal(first, await tools.ListObjects(schema: "sales"));
        Assert.StartsWith($"[{database.Entry.Describe()}]", first);
    }

    [Fact]
    public void ServerInfoSaysNothingOfTheMachine()
    {
        var result = database.CreateTools(target: database.Entry).TargetInfo();

        Assert.Contains($"Target: {database.Entry.Describe()}", result);
        Assert.Contains("Rights: This login can read the data of the database", result);
        Assert.DoesNotContain("configure", result);
        Assert.DoesNotContain(Path.GetTempPath(), result);
        Assert.DoesNotContain(".exe", result);
    }

    [Fact]
    public void ServerInfoSaysWhenTheRightsCouldNotBeChecked()
    {
        var unreachable = database.CreateTools(target: database.Entry with { Database = "no_such_database" });

        Assert.Contains("Rights: not checked, the connection or the query failed.", unreachable.TargetInfo());
    }
}
