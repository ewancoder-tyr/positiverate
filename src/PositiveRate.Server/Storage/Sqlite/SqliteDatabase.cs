using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>One statement of a transaction. Parameters are named $a, $b, and so on, in the order given.</summary>
public delegate void SqlStatement(string sql, params object?[] args);

/// <summary>
/// The school's database file, brought up to date when it is opened. The stores share it and say only what to run:
/// connections, parameters, and how values are written as text are here.
/// </summary>
public sealed class SqliteDatabase
{
    private readonly string _connectionString;

    public SqliteDatabase(string dataDir) : this(dataDir, "school.db")
    {
    }

    /// <summary>A database of the school's schema in another file, such as the progress inside a backup.</summary>
    public SqliteDatabase(string dir, string fileName)
    {
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, fileName);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = file, ForeignKeys = true }.ToString();
        using var connection = Open();
        Migrations.Apply(connection, file);
    }

    /// <summary>Parameters are named $a, $b, and so on, in the order given.</summary>
    public void Execute(string sql, params object?[] args)
    {
        using var connection = Open();
        Execute(connection, sql, args);
    }

    public List<T> Query<T>(string sql, object?[] args, Func<SqliteDataReader, T> read)
    {
        using var connection = Open();
        using var command = Command(connection, sql, args);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read()) rows.Add(read(reader));
        return rows;
    }

    /// <summary>All of the statements happen, or none.</summary>
    public void InTransaction(Action<SqlStatement> statements)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        statements((sql, args) => Execute(connection, sql, args));
        transaction.Commit();
    }

    /// <summary>
    /// All of the statements happen, or none, with another database file of the same schema attached as <c>other</c>.
    /// SQLite can't attach a file inside a transaction, so it is attached first and detached after.
    /// </summary>
    public void WithOther(string otherFile, Action<SqlStatement> statements)
    {
        using var connection = Open();
        Execute(connection, "ATTACH DATABASE $a AS other", [otherFile]);
        try
        {
            using (var transaction = connection.BeginTransaction())
            {
                statements((sql, args) => Execute(connection, sql, args));
                transaction.Commit();
            }
        }
        finally
        {
            Execute(connection, "DETACH DATABASE other", []);
        }
    }

    /// <summary>In schema order.</summary>
    public IReadOnlyList<string> Columns(string table) =>
        Query("SELECT name FROM pragma_table_info($a)", [table], r => r.GetString(0));

    public IReadOnlyList<string> Tables() =>
        Query("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name", [], r => r.GetString(0));

    public static string? TextOrNull(SqliteDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);

    public static string Json<T>(T value) => JsonSerializer.Serialize(value, ProtocolInfo.Json);

    public static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, ProtocolInfo.Json)!;

    public static string Text(DateTimeOffset time) => time.ToString("O", CultureInfo.InvariantCulture);

    public static DateTimeOffset Time(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    /// <summary>Enums are stored as they are written in JSON, so the database reads the same as the API.</summary>
    public static string Text<T>(T value) where T : struct, Enum => JsonSerializer.Serialize(value, ProtocolInfo.Json).Trim('"');

    public static T Enum<T>(string text) where T : struct, Enum => JsonSerializer.Deserialize<T>($"\"{text}\"", ProtocolInfo.Json);

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, object?[] args)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        for (var i = 0; i < args.Length; i++) command.Parameters.AddWithValue("$" + (char)('a' + i), args[i] ?? DBNull.Value);
        return command;
    }

    private static void Execute(SqliteConnection connection, string sql, object?[] args)
    {
        using var command = Command(connection, sql, args);
        command.ExecuteNonQuery();
    }
}
