using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharpPyxis.SqlServer.SchemaMcp;

CommandLine commandLine;
SchemaSettings settings;
try
{
    commandLine = CommandLine.Parse(args);
    settings = SchemaSettings.FromEnvironment(commandLine.ConfigPath);

    if (commandLine is { Verb: null or "serve", ConfigPath: not null } && settings.EnvironmentConnection is not null)
        throw new InvalidOperationException(
            "--config and the CONNECTION_STRING environment variable both say where the connections come from. Keep one.");
}
catch (InvalidOperationException exception)
{
    // stderr is what a client keeps in its log: stdout belongs to the protocol.
    Console.Error.WriteLine($"schema-mcp: {exception.Message}");
    return 1;
}

var store = new ConnectionStore(settings.ConfigPath);

// Credentials are typed here, in the foreground, started by the user. The server never asks.
if (commandLine.Verb == "configure")
    return Configurator.Run(store, commandLine.Arguments);

// An MCP client always launches this with stdin on a pipe; a person launching it from a console
// does not. That is what tells a server start from someone looking for the command line — and
// 'serve' says it outright, for a configuration that would rather be explicit.
if (commandLine.Verb == "help" || (commandLine.Verb != "serve" && !Console.IsInputRedirected))
{
    Console.WriteLine("""
        SharpPyxis.SqlServer.SchemaMcp — read-only access to the DDL of SQL Server databases.

        This is an MCP server: an MCP client starts it and speaks to it over standard input.
        Started from a console, it has nothing to say, so it shows this instead.

          schema-mcp configure   manage the connections it works against
          schema-mcp serve       run the server against this console, for debugging

        Option of both:

          --config <path>        the file of connections, instead of the default one
        """);
    return 0;
}

var builder = Host.CreateApplicationBuilder();

// stdout belongs to the MCP protocol: every log goes to stderr.
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

var tools = new SchemaTools(settings, store).CreateTools().ToList();

builder.Services
    .AddMcpServer(options => options.ServerInstructions =
        "Read-only access to the DDL of SQL Server databases. It returns object definitions only, "
        + "never data. What it can read is set by the rights granted to its login, not by this server. "
        + "Call use_connection to see the configured targets and to choose one; every result names the "
        + "target it came from.")
    .WithStdioServerTransport()
    .WithTools(tools)
    .WithRequestFilters(filters => filters.AddCallToolFilter(ArgumentCheck.Filter(tools)));

await builder.Build().RunAsync();
return 0;
