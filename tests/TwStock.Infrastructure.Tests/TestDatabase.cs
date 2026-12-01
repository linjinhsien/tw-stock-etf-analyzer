using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TwStock.Infrastructure.Persistence;

namespace TwStock.Infrastructure.Tests;

/// <summary>
/// A migrated database for one test. In-memory by default (REQ-STO-9); file-based when the test needs a real file
/// (backup, corruption, locking). The file lives in a unique temp folder that is deleted on dispose.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly SqliteConnection? _memory;
    private readonly string? _folder;

    private TestDatabase(ServiceProvider services, SqliteConnection? memory, string? folder, string path)
    {
        Services = services;
        _memory = memory;
        _folder = folder;
        Path = path;
    }

    public ServiceProvider Services { get; }

    public string Path { get; }

    public DatabaseManager Manager => Services.GetRequiredService<DatabaseManager>();

    public T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    public static async Task<TestDatabase> InMemoryAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var provider = new ServiceCollection()
            .AddLogging()
            .AddTwStockStorage(new DatabaseOptions(":memory:"), o => o.UseSqlite(connection))
            .BuildServiceProvider();

        await using (var db = await provider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync())
        {
            await db.Database.MigrateAsync();
        }

        return new TestDatabase(provider, connection, null, ":memory:");
    }

    /// <summary>A file database; <see cref="DatabaseManager.InitializeAsync"/> is not called, so tests can prepare the file first.</summary>
    public static TestDatabase File(int busyTimeoutSeconds = 5)
    {
        var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "twstock-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = System.IO.Path.Combine(folder, "app.db");
        var provider = new ServiceCollection()
            .AddLogging()
            .AddTwStockStorage(new DatabaseOptions(path) { BusyTimeoutSeconds = busyTimeoutSeconds })
            .BuildServiceProvider();
        return new TestDatabase(provider, null, folder, path);
    }

    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        if (_memory is not null)
        {
            await _memory.DisposeAsync();
        }

        SqliteConnection.ClearAllPools();
        if (_folder is not null && Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
