using Microsoft.Data.Sqlite;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Infrastructure.Persistence;

namespace TwStock.Infrastructure.Tests;

public class DatabaseManagerTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);

    /// <req>REQ-STO-3</req>
    [Fact]
    public async Task REQ_STO_3_first_start_creates_the_file_and_schema()
    {
        await using var db = TestDatabase.File();
        Assert.False(File.Exists(db.Path));

        var status = await db.Manager.InitializeAsync();

        Assert.Equal(DatabaseState.Ready, status.State);
        Assert.True(File.Exists(db.Path));
        await db.Get<IPriceRepository>().UpsertAsync([new DailyPrice("2330", Day, 1, 1, 1, 1, 1, null, "t")]);
        Assert.Single(await db.Get<IPriceRepository>().GetAsync("2330", Day, Day));
    }

    /// <req>REQ-STO-3</req>
    [Fact]
    public async Task REQ_STO_3_second_start_keeps_existing_data()
    {
        await using var db = TestDatabase.File();
        await db.Manager.InitializeAsync();
        await db.Get<ISettingsRepository>().SetAsync("Language", "en-US");

        var status = await db.Manager.InitializeAsync();

        Assert.Equal(DatabaseState.Ready, status.State);
        Assert.Equal("en-US", await db.Get<ISettingsRepository>().GetAsync("Language"));
    }

    /// <req>REQ-STO-6</req>
    [Fact]
    public void REQ_STO_6_default_location_is_under_the_user_profile()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        Assert.StartsWith(localAppData, DatabaseOptions.DefaultPath, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(Path.Combine("TwStockEtfAnalyzer", "app.db"), DatabaseOptions.DefaultPath, StringComparison.OrdinalIgnoreCase);
    }

    /// <req>REQ-STO-7</req>
    [Fact]
    public async Task REQ_STO_7_backup_produces_a_readable_copy()
    {
        await using var db = TestDatabase.File();
        await db.Manager.InitializeAsync();
        await db.Get<IPortfolioRepository>().UpsertHoldingAsync(new Holding("0056", null, 2_000, null, HoldingSource.Manual));
        var target = Path.Combine(Path.GetDirectoryName(db.Path)!, "backup", "copy.db");

        await db.Manager.BackupAsync(target);

        await using var copy = new SqliteConnection($"Data Source={target};Pooling=False");
        await copy.OpenAsync();
        await using var cmd = copy.CreateCommand();
        cmd.CommandText = "SELECT Code FROM Holdings";
        Assert.Equal("0056", await cmd.ExecuteScalarAsync());
    }

    /// <req>REQ-STO-7</req>
    [Fact]
    public async Task REQ_STO_7_backup_onto_the_database_itself_is_rejected()
    {
        await using var db = TestDatabase.File();
        await db.Manager.InitializeAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => db.Manager.BackupAsync(db.Path));
    }

    /// <req>REQ-STO-8</req>
    [Fact]
    public async Task REQ_STO_8_corrupt_file_is_reported_and_left_untouched()
    {
        await using var db = TestDatabase.File();
        await File.WriteAllBytesAsync(db.Path, Enumerable.Repeat((byte)0x5A, 8192).ToArray());

        var status = await db.Manager.InitializeAsync();

        Assert.Equal(DatabaseState.Corrupt, status.State);
        Assert.False(string.IsNullOrWhiteSpace(status.Cause));
        Assert.Equal(8192, new FileInfo(db.Path).Length);
    }

    /// <req>REQ-STO-8</req>
    [Fact]
    public async Task REQ_STO_8_rebuild_moves_the_corrupt_file_aside_and_creates_a_new_database()
    {
        await using var db = TestDatabase.File();
        await File.WriteAllBytesAsync(db.Path, Enumerable.Repeat((byte)0x5A, 8192).ToArray());

        var moved = await db.Manager.RebuildAsync();

        Assert.NotNull(moved);
        Assert.True(File.Exists(moved));
        Assert.Contains(".corrupt-", Path.GetFileName(moved), StringComparison.Ordinal);
        Assert.Equal(DatabaseState.Ready, (await db.Manager.InitializeAsync()).State);
        Assert.Empty(await db.Get<IPortfolioRepository>().GetHoldingsAsync());
    }

    /// <req>REQ-STO-8</req>
    [Fact]
    public async Task REQ_STO_8_locked_file_is_reported()
    {
        await using var db = TestDatabase.File(busyTimeoutSeconds: 1);
        await db.Manager.InitializeAsync();
        SqliteConnection.ClearAllPools();

        // Another process (simulated by a second connection) holds an exclusive lock.
        await using var other = new SqliteConnection($"Data Source={db.Path};Pooling=False");
        await other.OpenAsync();
        await using (var lockCmd = other.CreateCommand())
        {
            lockCmd.CommandText = "PRAGMA locking_mode=EXCLUSIVE; BEGIN EXCLUSIVE;";
            await lockCmd.ExecuteNonQueryAsync();
        }

        var status = await db.Manager.InitializeAsync();

        Assert.Equal(DatabaseState.Locked, status.State);
    }
}
