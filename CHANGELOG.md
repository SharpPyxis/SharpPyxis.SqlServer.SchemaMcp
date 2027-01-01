# Changelog

All notable changes to this project are documented in this file. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.2.1] - 2027-01-01

### Fixed

- `list_connections`, asked about a database, always says what is known of the rights of the login. It
  spoke only when the login could read the data: its silence could mean that nothing was found, or that
  the check had failed.
- `server_info`, on a server limited to one connection, says when the rights could not be checked, and
  the next call checks again. It answered that nothing showed that the login could read the data, and
  kept that answer until the server was restarted.

## [0.2.0] - 2027-01-01

### Added

- `--config <path>` gives the file of connections, to the server and to `configure` alike. It comes
  before `DDL_CONFIG_PATH`, which still works.
- `serve --connection <label>` limits the server to one connection, given by its label or its number,
  for a gateway that runs one server per database. `list_connections` is not offered, the descriptions
  name that target only, and `server_info` says nothing of the machine. The server refuses to start
  when the connection is unknown, shares its label, or names no database. Without the option, every
  connection is offered, and the conversation goes from one to another.

### Changed

- Each call names what it reads: the six reading tools take `connection`, a label or a number, and
  `database` for a connection that names a server only. Nothing is remembered from one call to the
  next, since conversations may share the server: one used to move the target of another. Both can be
  left out when a single connection is declared and names its database.
- `use_connection` becomes `list_connections`, since it no longer selects. It lists the connections and,
  for one of them, the databases its login can open, or whether the login could read the data. Its
  parameter `id` becomes `connection`. A client that keeps permissions by tool name asks again.
- `server_info` no longer names a selected connection.
- A connection added, or a password replaced, while the server runs counts from the next call.
- An argument the executable does not know is refused, and the reason written to the error output. It
  was ignored before: a misspelled option started the server on the default file.
- `Create-DdlReaderLogin.sql` asks for two values instead of four, the database and the password. The
  login is named after the database, `ddl_reader_mcp_<database>`, so the script can run for several
  databases of an instance: it failed on the second one, the login existing already. A login created
  before keeps its name and its rights.
- `configure add` asks again for a label that another connection has, or that is made of digits only.

### Fixed

- The `configure` commands given by `server_info`, and by a call that finds no connection, name the file
  the server reads when it is not the default one. Typed as they were given, they wrote to the default
  file, and the server never saw the connection.

### Security

- The executable contains the .NET runtime 10.0.16 instead of 10.0.14, with the security updates of
  November and December 2026.

## [0.1.3] - 2026-11-06

### Added

- A column whose collation is not the database's now shows it: after its type in `describe_object`
  and `find_columns`, and as a `COLLATE` clause in the table that `script_object` returns. A
  column that shares the database's collation shows none, as before.
- CLR procedures, functions, triggers and aggregates are seen by every tool. `list_objects` shows
  them as `clr procedure`, `clr scalar function`, `clr table function`, `clr trigger` and
  `aggregate`; the filter words `procedure`, `function` and `trigger` include them, and `aggregate`
  is new. `describe_object` gives the method of the assembly that implements one, and the permission
  set of that assembly; `script_object` returns its signature.

### Changed

- The description of `read_conventions` names the mistakes to avoid among what a conventions file
  holds, so the agent looks there for them too.

### Fixed

- `Verify-DdlReaderRights.sql` failed its check 3 on a database where SSMS installed database
  diagrams: every user may run `dbo.sp_helpdiagrams` and `dbo.sp_helpdiagramdefinition` there. Both
  only read, and the check now admits them by name, and says so in its detail.
- A failed check of `Verify-DdlReaderRights.sql` gave a count and no name. Checks 2 and 3 now name
  what they found, the first five at most, and the conclusion says the detail does. The script also
  runs from `sqlcmd`, which does not set `QUOTED_IDENTIFIER` as SSMS does.
- `Create-DdlReaderLogin.sql` denies the diagram procedures only where they exist when it runs.
  Its comments and the READMEs now say to run that step again when diagrams come later.

### Security

- `System.Security.Cryptography.Pkcs`, brought by `Microsoft.Data.SqlClient`, goes from 9.0.4 to
  10.0.14, past two advisories published on 2026-10-13: CVE-2026-84008 and CVE-2026-70162, both a
  denial of service.
- The executable contains the .NET runtime 10.0.14, an out-of-band security update, instead of
  10.0.11.

## [0.1.2] - 2026-10-02

### Fixed

- A call the server could not take returned "An error occurred invoking" the tool, which names
  nothing, and the model repeated the same call. The error now says what was wrong, gives back the
  arguments received, and lists the parameters of the tool.
- An argument with a name the tool does not have was ignored: a misspelled filter returned the
  unfiltered result as if it had applied. Such a call is now refused before anything runs.

## [0.1.1] - 2026-09-13

### Fixed

- `use_connection` did not check the database it was given. It selected a database that does not
  exist, or that the login cannot open, and every tool then failed without saying why. It now selects
  only a database the login can open, and otherwise lists those it can.

### Changed

- A connection declared with a database stays on that database: `use_connection` refuses another one
  for it. Working on another database of the same server takes a connection of its own, declared
  with `schema-mcp configure add`.

## [0.1.0] - 2026-09-13

The first release: a read-only MCP server that gives an AI agent the structure of a SQL Server
database, and never its data.

### Added

- Nine tools: `list_objects`, `describe_object`, `script_object`, `find_references`,
  `search_modules`, `find_columns`, `use_connection`, `server_info`, and `read_conventions` when a
  conventions file is provided.
- Bounded answers: at most 200 rows by default, set by `DDL_MAX_RESULTS`. A request that matches
  more returns how the results are spread instead.
- Connections declared with `schema-mcp configure`, and stored in a file encrypted with DPAPI for
  the current Windows account.
- Three scripts in `db/`: create the restricted login, check what it can and cannot do, and review
  what the role `public` grants.
- A demo database, `db/Create-DemoDatabase.sql`, to try the server away from any real database.
- An example of a conventions file, in `examples/`.

[0.2.1]: https://github.com/SharpPyxis/SharpPyxis.SqlServer.SchemaMcp/releases/tag/v0.2.1
[0.2.0]: https://github.com/SharpPyxis/SharpPyxis.SqlServer.SchemaMcp/releases/tag/v0.2.0
[0.1.3]: https://github.com/SharpPyxis/SharpPyxis.SqlServer.SchemaMcp/releases/tag/v0.1.3
[0.1.2]: https://github.com/SharpPyxis/SharpPyxis.SqlServer.SchemaMcp/releases/tag/v0.1.2
[0.1.1]: https://github.com/SharpPyxis/SharpPyxis.SqlServer.SchemaMcp/releases/tag/v0.1.1
[0.1.0]: https://github.com/SharpPyxis/SharpPyxis.SqlServer.SchemaMcp/releases/tag/v0.1.0
