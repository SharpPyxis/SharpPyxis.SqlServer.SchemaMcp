using Microsoft.Data.SqlClient;

namespace SharpPyxis.SqlServer.SchemaMcp;

/// <summary>
/// What the server is set up with: how much it may return, where its connections are
/// stored, the single connection an environment variable may declare instead of that file, and where
/// the conventions file of the team would be.
/// </summary>
internal sealed record SchemaSettings(
    int MaxResults, string ConfigPath, ConnectionEntry? EnvironmentConnection, string ConventionsPath)
{
    /// <summary>
    /// The one connection <c>--connection</c> limits the server to, which names its database. Null when
    /// the server offers every connection it knows, and the conversation goes from one to another.
    /// </summary>
    public ConnectionEntry? Target { get; init; }

    /// <summary>How many rows a listing tool returns at most when nothing else caps it.</summary>
    public const int DefaultMaxResults = 200;

    /// <summary>
    /// Reads <c>DDL_MAX_RESULTS</c>, <c>DDL_CONFIG_PATH</c>, <c>DDL_CONVENTIONS_PATH</c> and
    /// <c>CONNECTION_STRING</c>, all optional. <c>CONNECTION_STRING</c> declares one connection without
    /// the encrypted file, which is how the server runs where DPAPI does not.
    /// <paramref name="configPath"/>, given on the command line, comes before <c>DDL_CONFIG_PATH</c>.
    /// </summary>
    public static SchemaSettings FromEnvironment(string? configPath = null)
    {
        configPath ??= Environment.GetEnvironmentVariable("DDL_CONFIG_PATH") is { Length: > 0 } path
            ? Path.GetFullPath(path)
            : ConnectionStore.DefaultPath;

        // Next to the executable by default. The variable is for where nobody puts a file by hand: an
        // executable run from the NuGet cache, for instance.
        var conventionsPath = Environment.GetEnvironmentVariable("DDL_CONVENTIONS_PATH") is { Length: > 0 } conventions
            ? conventions
            : Path.Combine(AppContext.BaseDirectory, "conventions.md");

        return new SchemaSettings(ReadMaxResults(), configPath, ReadEnvironmentConnection(), conventionsPath);
    }

    // A cap the model could raise is no cap at all, so it lives in the environment like the
    // connections do. An unusable value stops the server at startup rather than at the first call.
    private static int ReadMaxResults()
    {
        if (Environment.GetEnvironmentVariable("DDL_MAX_RESULTS") is not { Length: > 0 } value)
            return DefaultMaxResults;

        if (!int.TryParse(value, out var maxResults) || maxResults <= 0)
            throw new InvalidOperationException($"DDL_MAX_RESULTS must be a positive integer, not '{value}'.");

        return maxResults;
    }

    private static ConnectionEntry? ReadEnvironmentConnection()
    {
        if (Environment.GetEnvironmentVariable("CONNECTION_STRING") is not { Length: > 0 } connectionString)
            return null;

        var builder = new SqlConnectionStringBuilder(connectionString);
        var label = Environment.GetEnvironmentVariable("DDL_DESCRIPTION") is { Length: > 0 } value ? value : null;

        return new ConnectionEntry
        {
            Id = 0,
            Server = builder.DataSource,
            Database = builder.InitialCatalog is { Length: > 0 } catalog ? catalog : null,
            Login = builder.IntegratedSecurity ? null : builder.UserID,
            Password = builder.IntegratedSecurity ? null : builder.Password,
            Label = label,
            TrustServerCertificate = builder.TrustServerCertificate,
        };
    }
}
