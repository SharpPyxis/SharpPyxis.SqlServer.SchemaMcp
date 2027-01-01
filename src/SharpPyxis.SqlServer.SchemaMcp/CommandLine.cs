namespace SharpPyxis.SqlServer.SchemaMcp;

/// <summary>
/// What the executable was started with. An argument it does not know stops it: started anyway, the
/// server would work against something else than what its declaration says, without a sign.
/// </summary>
internal sealed record CommandLine
{
    /// <summary><c>serve</c>, <c>configure</c>, <c>help</c>, or null when none was given.</summary>
    public string? Verb { get; private init; }

    /// <summary>The sub-command of <c>configure</c>, then the identifier it takes, if any.</summary>
    public IReadOnlyList<string> Arguments { get; private init; } = [];

    /// <summary>The file of connections given by <c>--config</c>; null when the option is absent.</summary>
    public string? ConfigPath { get; private init; }

    /// <summary>
    /// The one connection the server is limited to, by its label or its identifier; null when it offers
    /// every connection of the file.
    /// </summary>
    public string? Connection { get; private init; }

    /// <summary>Reads the arguments, or throws <see cref="InvalidOperationException"/> naming the one refused.</summary>
    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        var words = new List<string>();
        string? configPath = null;
        string? connection = null;

        for (var index = 0; index < args.Count; index++)
        {
            if (TakeOption("--config", args, ref index) is { } path)
            {
                if (configPath is not null)
                    throw new InvalidOperationException("--config is given twice.");

                // The full path is what configure and server_info show: a relative one would name
                // another file from another folder.
                configPath = Path.GetFullPath(path);
            }
            else if (TakeOption("--connection", args, ref index) is { } target)
            {
                if (connection is not null)
                    throw new InvalidOperationException("--connection is given twice.");

                connection = target.Trim();
            }
            else
                words.Add(args[index]);
        }

        var verb = words is [var first, ..] ? first.ToLowerInvariant() : null;
        if (verb is "--help" or "-h" or "-?" or "/?")
            verb = "help";

        if (verb is not (null or "serve" or "configure" or "help"))
            throw Unknown(words[0]);

        // 'configure add' takes nothing more, and an argument left over is most often a misspelled
        // option: the connection would be written to another file than the one meant.
        var expected = verb switch
        {
            null => 0,
            "configure" when words.Count > 1 => words[1].TrimStart('-').ToLowerInvariant() is "add" or "list" ? 2 : 3,
            _ => 1,
        };

        if (words.Count > expected)
            throw Unknown(words[expected]);

        if (verb == "configure" && connection is not null)
            throw new InvalidOperationException(
                "--connection limits the server to one connection; configure takes an identifier, as in 'configure test 2'.");

        return new CommandLine
        {
            Verb = verb, Arguments = [.. words.Skip(1)], ConfigPath = configPath, Connection = connection,
        };
    }

    // Both '--option value' and '--option=value'. Returns null when the argument is not this option.
    private static string? TakeOption(string name, IReadOnlyList<string> args, ref int index)
    {
        var argument = args[index];
        string? value;

        if (argument.StartsWith($"{name}=", StringComparison.OrdinalIgnoreCase))
            value = argument[(name.Length + 1)..];
        else if (!argument.Equals(name, StringComparison.OrdinalIgnoreCase))
            return null;
        else
            value = index + 1 < args.Count && !args[index + 1].StartsWith("--", StringComparison.Ordinal)
                ? args[++index]
                : null;

        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"{name} needs a value.")
            : value;
    }

    private static InvalidOperationException Unknown(string argument) =>
        new($"Unexpected argument '{argument}'. Run 'schema-mcp help' to see what is accepted; "
            + "a path holding spaces goes between quotes.");
}
