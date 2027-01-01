using Microsoft.Data.SqlClient;

namespace SharpPyxis.SqlServer.SchemaMcp;

/// <summary>
/// Tells when a login can read the data of a database. A yes is certain; a no is never claimed, since
/// rights granted table by table escape any check made at the level of the database.
/// </summary>
internal static class DataAccess
{
    /// <summary>
    /// Tells whether the login behind <paramref name="connectionString"/> can certainly read the data, and
    /// why, or that the check could not run. Finding nothing is not a guarantee that it cannot.
    /// </summary>
    public static LoginRights Check(string connectionString, bool databaseLevel)
    {
        try
        {
            using var connection = new SqlConnection(connectionString);
            connection.Open();
            return Check(connection, databaseLevel);
        }
        catch (SqlException)
        {
            // The tool that needs this connection will report why it cannot open.
            return LoginRights.Unknown;
        }
    }

    /// <summary>Same check, on a connection already open.</summary>
    public static LoginRights Check(SqlConnection connection, bool databaseLevel)
    {
        try
        {
            // sysadmin reads everything. A SELECT held on the database — db_datareader, db_owner or a
            // grant — reads every table in it.
            using var command = new SqlCommand(
                "select is_srvrolemember('sysadmin'), has_perms_by_name(db_name(), 'DATABASE', 'SELECT');", connection);
            using var reader = command.ExecuteReader();
            reader.Read();

            if (!reader.IsDBNull(0) && reader.GetInt32(0) == 1)
                return new(Checked: true, "sysadmin");

            return new(Checked: true, databaseLevel && !reader.IsDBNull(1) && reader.GetInt32(1) == 1
                ? "SELECT on the database"
                : null);
        }
        catch (SqlException)
        {
            return LoginRights.Unknown;
        }
    }

    /// <summary>
    /// The answer to whoever asks for the rights: it always says something, since a silence reads as a
    /// clean answer and as a missing one alike.
    /// </summary>
    public static string Describe(LoginRights rights) => rights switch
    {
        { Reason: { } reason } => Warning(reason),
        { Checked: true } => "nothing shows that the login can read the data of the database. Rights granted on a "
                           + "schema or a table are not checked.",
        _ => "not checked, the connection or the query failed. This says nothing of whether the login can read the data.",
    };

    /// <summary>What the person choosing the login, and the model, are told.</summary>
    public static string Warning(string reason) =>
        $"This login can read the data of the database ({reason}): only the code of this server keeps an "
        + "agent to its structure. A login limited to VIEW DEFINITION makes that guarantee independent of the server.";
}

/// <summary>
/// What the check of a login found: <paramref name="Reason"/> when it can read the data, and whether the
/// check could run at all, so that a failure never reads as a clean answer.
/// </summary>
internal sealed record LoginRights(bool Checked, string? Reason)
{
    public static readonly LoginRights Unknown = new(Checked: false, Reason: null);
}
