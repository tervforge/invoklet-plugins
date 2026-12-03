using Invoklet.Contracts.Connections;
using Microsoft.Data.Sqlite;

namespace Invoklet.Connectors;

internal static class SqliteDatabaseFile
{
    public static ConnectionTestResult Create(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Path.IsPathFullyQualified(path))
            return new(false, "Choose an absolute path for the database file.");
        if (File.Exists(path))
            return new(false, "A file already exists at that path.");
        if (Path.GetDirectoryName(path) is not { Length: > 0 } directory)
            return new(false, "Choose a file name for the database, not a drive or folder.");
        if (!Directory.Exists(directory))
            return new(false, "The folder for the database file does not exist.");

        try
        {
            var temporary = Path.Combine(directory, Path.GetRandomFileName());
            using (File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            try
            {
                using (var database = new SqliteConnection(new SqliteConnectionStringBuilder
                {
                    DataSource = temporary,
                    Mode = SqliteOpenMode.ReadWrite,
                    Pooling = false,
                }.ToString()))
                {
                    database.Open();
                    using var command = database.CreateCommand();
                    command.CommandText = "VACUUM";
                    command.ExecuteNonQuery();
                }

                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporary, path, overwrite: false);
                return new(true, "The SQLite database was created.");
            }
            finally { File.Delete(temporary); }
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new(false, File.Exists(path) ? "A file already exists at that path." : ex.Message);
        }
    }
}
