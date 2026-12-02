using Invoklet.Connectors.Sqlite;
using Invoklet.Connectors.SqliteSql;
using Invoklet.Contracts.Connections;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Invoklet.Connectors.IntegrationTests.Connectors.Sqlite;

public sealed class SqliteDatabaseCreationTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("Invoklet-create-sqlite-");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateFileAsync_NewPath_CreatesAnEmptyDatabase(bool sql)
    {
        var driver = Driver(sql);
        var path = Path.Combine(_directory.FullName, "database.db");
        var cancel = TestContext.Current.CancellationToken;

        var result = await driver.CreateFileAsync(path, cancel);

        Assert.Equal("file", driver.CreatableFileParameterKey);
        Assert.True(result.Succeeded, result.Message);
        Assert.True(new FileInfo(path).Length > 0);
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        await connection.OpenAsync(cancel);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM sqlite_schema";
        Assert.Equal(0L, await command.ExecuteScalarAsync(cancel));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_directory.FullName)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateFileAsync_ExistingPath_PreservesTheFile(bool sql)
    {
        var driver = Driver(sql);
        var path = Path.Combine(_directory.FullName, "database.db");
        var cancel = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(path, "keep me", cancel);

        var result = await driver.CreateFileAsync(path, cancel);

        Assert.False(result.Succeeded);
        Assert.Equal("keep me", await File.ReadAllTextAsync(path, cancel));
    }

    [Theory]
    [InlineData(false, "The folder for the database file does not exist.")]
    [InlineData(true, "Choose a file name for the database, not a drive or folder.")]
    public async Task CreateFileAsync_NoUsableFolder_ExplainsWhy(bool root, string expected)
    {
        var path = root ? Path.GetPathRoot(_directory.FullName)! : Path.Combine(_directory.FullName, "missing", "database.db");

        var result = await Driver(sql: false).CreateFileAsync(path, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(expected, result.Message);
    }

    private static IConnectionDriver Driver(bool sql) => sql ? new SqliteSqlConnectionDriver() : new SqliteConnectionDriver();

    public void Dispose() => _directory.Delete(recursive: true);
}
