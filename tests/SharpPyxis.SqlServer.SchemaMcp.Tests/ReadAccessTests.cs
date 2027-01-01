using Xunit;

namespace SharpPyxis.SqlServer.SchemaMcp.Tests;

// LocalDB makes the Windows account that owns it sysadmin, which is the case the warning exists for.
// The opposite case, a restricted login, is not reachable from these tests.
[Collection(DemoDatabaseCollection.Name)]
public sealed class ReadAccessTests(DemoDatabase database)
{
    private const string Warning = "This login can read the data of the database (";

    [Fact]
    public async Task TheFirstResultOfATargetCarriesTheWarningAndTheNextOnesDoNot()
    {
        var tools = database.CreateTools();

        var first = await tools.ListObjects(schema: "stock");
        var second = await tools.ListObjects(schema: "stock");

        Assert.Contains(Warning, first);
        Assert.DoesNotContain(Warning, second);
    }

    [Fact]
    public void ListConnectionsGivesTheWarningEachTimeItIsAsked()
    {
        var tools = database.CreateTools();

        Assert.Contains(Warning, tools.ListConnections("1"));
        Assert.Contains(Warning, tools.ListConnections("1"));
    }

    // A silence would read as a clean answer and as a missing one alike.
    [Fact]
    public void ListConnectionsAlwaysSaysWhatIsKnownOfTheRights()
    {
        var folder = Directory.CreateTempSubdirectory("SchemaMcp.Tests").FullName;
        try
        {
            var store = new ConnectionStore(Path.Combine(folder, "connections.dat"));
            store.Add(database.Entry with { Label = "Gone", Database = "no_such_database" });
            var unreachable = new SchemaTools(
                new SchemaSettings(SchemaSettings.DefaultMaxResults, store.FilePath, null, Path.Combine(folder, "none.md")), store);

            Assert.Contains("\nRights: " + Warning, database.CreateTools().ListConnections("1"));
            Assert.Contains("\nRights: not checked, the connection or the query failed.", unreachable.ListConnections("Gone"));
            Assert.StartsWith("nothing shows that the login can read the data", DataAccess.Describe(new LoginRights(Checked: true, Reason: null)));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // The demo database documents one table and one of its columns.
    [Fact]
    public async Task TheFirstResultSaysTheServerReadsNoDataAndCountsTheDescriptions()
    {
        var tools = database.CreateTools();

        var first = await tools.ListObjects(schema: "stock");
        var second = await tools.ListObjects(schema: "stock");

        Assert.Contains("This server reads no data", first);
        Assert.Contains("Descriptions (MS_Description) on objects: 1, on columns: 1.", first);
        Assert.DoesNotContain("This server reads no data", second);
        Assert.DoesNotContain("MS_Description", second);
    }

    [Fact]
    public async Task TheWarningIsNotARowOfTheListing()
    {
        var result = await database.CreateTools().ListObjects(schema: "stock");

        Assert.Equal(3, ToolOutput.Rows(result).Length);
    }
}
