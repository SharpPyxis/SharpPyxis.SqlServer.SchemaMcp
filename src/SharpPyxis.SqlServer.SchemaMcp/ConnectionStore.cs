using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SharpPyxis.SqlServer.SchemaMcp;

/// <summary>
/// The stored connections, encrypted on disk with DPAPI under the current user.
/// </summary>
/// <remarks>
/// What this protects is the theft of the file and its accidental exposure — opened to edit
/// something else, backed up, copied to another machine, shown on a shared screen. A process running
/// as the same user decrypts it exactly as this one does. That is proportionate to what the secret
/// opens: a login that can only read object definitions.
/// </remarks>
internal sealed class ConnectionStore(string filePath)
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = false };

    /// <summary>Where the file lives unless <c>--config</c> or <c>DDL_CONFIG_PATH</c> says otherwise.</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SharpPyxis.SqlServer.SchemaMcp",
        "connections.dat");

    public string FilePath => filePath;

    /// <summary>Reads the connections, or an empty list when nothing has been configured yet.</summary>
    public IReadOnlyList<ConnectionEntry> Load() => ReadFile().Connections;

    /// <summary>
    /// Finds the connection a server is limited to, by its label or its identifier, or throws
    /// <see cref="InvalidOperationException"/> saying why it cannot be used.
    /// </summary>
    public ConnectionEntry FindTarget(string labelOrId)
    {
        var found = Select(Load(), labelOrId, out var problem)
                    ?? throw new InvalidOperationException($"{problem} (file: {FilePath})");

        if (found.Database is not { Length: > 0 })
            throw new InvalidOperationException(
                $"Connection {found.Id} = {found.Describe()} names a server only, and --connection limits the "
                + $"server to one database. Declare a connection that names it: schema-mcp {Configurator.Command("add", FilePath)}");

        return found;
    }

    /// <summary>
    /// The connection a label or an identifier designates, or null with the <paramref name="problem"/>.
    /// </summary>
    public static ConnectionEntry? Select(IReadOnlyList<ConnectionEntry> connections, string labelOrId, out string? problem)
    {
        // Digits are an identifier, and nothing else: configure refuses a label made of digits.
        var matches = IsIdentifier(labelOrId)
            ? connections.Where(entry => entry.Id.ToString(CultureInfo.InvariantCulture) == labelOrId).ToArray()
            : connections.Where(entry => SameLabel(entry.Label, labelOrId)).ToArray();

        // A label was free of any check until 0.2.0, so a file may hold the same one twice.
        problem = matches.Length switch
        {
            0 => $"No connection '{labelOrId}'. Those declared: {(connections.Count == 0 ? "none" : DescribeAll(connections))}.",
            1 => null,
            _ => $"Several connections are labelled '{labelOrId}': {DescribeAll(matches)}. Give the number instead.",
        };

        return problem is null ? matches[0] : null;
    }

    /// <summary>Why a new connection cannot take this label, or null when it can.</summary>
    public string? LabelProblem(string label)
    {
        if (IsIdentifier(label))
            return "A label made of digits only would read as the identifier of a connection.";

        return Load().FirstOrDefault(entry => SameLabel(entry.Label, label)) is { } taken
            ? $"Connection {taken.Id} already has this label: {taken.Describe()}."
            : null;
    }

    private static bool IsIdentifier(string text) => text.Length > 0 && text.All(char.IsAsciiDigit);

    private static bool SameLabel(string? label, string other) =>
        string.Equals(label?.Trim(), other.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Connections as the model and the user read them, each with its number.</summary>
    public static string DescribeAll(IEnumerable<ConnectionEntry> connections) =>
        string.Join("; ", connections.Select(entry => $"{entry.Id} = {entry.Describe()}"));

    /// <summary>Adds a connection and returns it, with the identifier it was given.</summary>
    public ConnectionEntry Add(ConnectionEntry entry)
    {
        var file = ReadFile();
        var stored = entry with { Id = file.NextId };

        WriteFile(new StoredConnections(file.NextId + 1, [.. file.Connections, stored]));
        return stored;
    }

    /// <summary>Replaces a connection, matched on its identifier.</summary>
    public void Replace(ConnectionEntry entry)
    {
        var file = ReadFile();
        WriteFile(file with
        {
            Connections = [.. file.Connections.Select(stored => stored.Id == entry.Id ? entry : stored)],
        });
    }

    /// <summary>
    /// Removes a connection. The identifiers of the others do not move: a rank that renumbers would
    /// make "the 3" name a different connection than the one just discussed.
    /// </summary>
    public bool Remove(int id)
    {
        var file = ReadFile();
        var kept = file.Connections.Where(entry => entry.Id != id).ToArray();

        if (kept.Length == file.Connections.Count)
            return false;

        WriteFile(new StoredConnections(file.NextId, kept));
        return true;
    }

    private StoredConnections ReadFile()
    {
        if (!File.Exists(filePath))
            return new StoredConnections(1, []);

        // Inline rather than extracted: the platform analyser only recognises the guard in place.
        if (!OperatingSystem.IsWindows())
            throw NotOnWindows();

        byte[] plain;
        try
        {
            plain = ProtectedData.Unprotect(File.ReadAllBytes(filePath), null, DataProtectionScope.CurrentUser);
        }
        catch (CryptographicException exception)
        {
            // Encrypted under the current user: another account, another machine or a recreated
            // profile cannot read it back. Saying so beats an unexplained failure.
            throw new InvalidOperationException(
                $"'{filePath}' cannot be decrypted. It is encrypted for the Windows account that wrote it, "
                + "so it does not travel between accounts or machines. Run 'configure' to write it again.",
                exception);
        }

        return JsonSerializer.Deserialize<StoredConnections>(plain, SerializerOptions)
               ?? new StoredConnections(1, []);
    }

    private void WriteFile(StoredConnections connections)
    {
        if (!OperatingSystem.IsWindows())
            throw NotOnWindows();

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

        var plain = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(connections, SerializerOptions));
        File.WriteAllBytes(filePath, ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser));
    }

    // DPAPI is Windows only; elsewhere CONNECTION_STRING is the way in.
    private static PlatformNotSupportedException NotOnWindows() =>
        new("The encrypted connection file needs Windows. Set CONNECTION_STRING instead.");

    private sealed record StoredConnections(int NextId, IReadOnlyList<ConnectionEntry> Connections);
}
