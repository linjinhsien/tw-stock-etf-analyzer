using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TwStock.Infrastructure.Persistence;

/// <summary>Location of the database file under the user profile (REQ-STO-6).</summary>
public sealed record DatabaseOptions(string Path)
{
    public static string DefaultPath { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TwStockEtfAnalyzer",
        "app.db");

    public static DatabaseOptions Default { get; } = new(DefaultPath);

    /// <summary>Seconds to wait on a locked database before failing.</summary>
    public int BusyTimeoutSeconds { get; init; } = 5;

    public string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = Path,
        Mode = SqliteOpenMode.ReadWriteCreate,
        DefaultTimeout = BusyTimeoutSeconds,
    }.ToString();
}

public enum DatabaseState
{
    Ready,

    /// <summary>The file failed the integrity check. Offer <see cref="DatabaseManager.RebuildAsync"/> (REQ-STO-8).</summary>
    Corrupt,

    /// <summary>Another process holds a lock on the file (REQ-STO-8).</summary>
    Locked,
}

public sealed record DatabaseStatus(DatabaseState State, string? Cause = null)
{
    public static DatabaseStatus Ready { get; } = new(DatabaseState.Ready);
}

/// <summary>Creates, migrates, checks, backs up and rebuilds the local database (REQ-STO-3, REQ-STO-7, REQ-STO-8).</summary>
public sealed class DatabaseManager(DatabaseOptions options, IDbContextFactory<AppDbContext> factory, ILogger<DatabaseManager> logger) : TwStock.Core.Abstractions.IDatabaseBackup
{
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteCorrupt = 11;
    private const int SqliteNotADatabase = 26;

    public string DatabasePath => options.Path;

    /// <summary>
    /// Creates the folder and database when missing, runs <c>PRAGMA quick_check</c> on an existing file,
    /// applies migrations and enables WAL. Does not modify a corrupt or locked file.
    /// </summary>
    public async Task<DatabaseStatus> InitializeAsync(CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(options.Path))!);

        try
        {
            if (File.Exists(options.Path))
            {
                var check = await QuickCheckAsync(ct);
                if (!string.Equals(check, "ok", StringComparison.OrdinalIgnoreCase))
                {
                    logger.LogError("Database integrity check failed: {Result}", check);
                    return new DatabaseStatus(DatabaseState.Corrupt, check);
                }
            }

            await using (var db = await factory.CreateDbContextAsync(ct))
            {
                await db.Database.MigrateAsync(ct);
                await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
            }

            return DatabaseStatus.Ready;
        }
        catch (SqliteException e) when (e.SqliteErrorCode is SqliteCorrupt or SqliteNotADatabase)
        {
            logger.LogError(e, "Database file is corrupt: {Path}", options.Path);
            return new DatabaseStatus(DatabaseState.Corrupt, e.Message);
        }
        catch (SqliteException e) when (e.SqliteErrorCode is SqliteBusy or SqliteLocked)
        {
            logger.LogWarning(e, "Database file is locked: {Path}", options.Path);
            return new DatabaseStatus(DatabaseState.Locked, e.Message);
        }
    }

    /// <summary>
    /// Moves the current file (and its -wal/-shm files) aside as <c>app.corrupt-{timestamp}.db</c>, then creates a fresh
    /// database. Returns the path of the moved file, or null when there was no file. Data is re-fetched from providers.
    /// </summary>
    public async Task<string?> RebuildAsync(CancellationToken ct = default)
    {
        SqliteConnection.ClearAllPools();
        string? moved = null;
        if (File.Exists(options.Path))
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(options.Path))!;
            var name = Path.GetFileNameWithoutExtension(options.Path);
            moved = Path.Combine(dir, $"{name}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.db");
            File.Move(options.Path, moved);
            foreach (var suffix in new[] { "-wal", "-shm" })
            {
                if (File.Exists(options.Path + suffix))
                {
                    File.Move(options.Path + suffix, moved + suffix);
                }
            }

            logger.LogWarning("Moved database {Path} to {Moved}", options.Path, moved);
        }

        var status = await InitializeAsync(ct);
        if (status.State != DatabaseState.Ready)
        {
            throw new InvalidOperationException($"Database could not be rebuilt: {status.State} {status.Cause}");
        }

        return moved;
    }

    /// <summary>Copies the database to <paramref name="targetPath"/> with SQLite's online backup, safe while the app runs (REQ-STO-7).</summary>
    public async Task BackupAsync(string targetPath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPath);
        var target = Path.GetFullPath(targetPath);
        if (string.Equals(target, Path.GetFullPath(options.Path), StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The backup file must be different from the database file.", nameof(targetPath));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await Task.Run(
            () =>
            {
                ct.ThrowIfCancellationRequested();
                using var source = new SqliteConnection(options.ConnectionString);
                using var destination = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Pooling = false }.ToString());
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);
            },
            ct);
        logger.LogInformation("Database backed up to {Target}", target);
    }

    private async Task<string> QuickCheckAsync(CancellationToken ct)
    {
        await using var connection = new SqliteConnection(options.ConnectionString);
        await connection.OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA quick_check;";
        return (await cmd.ExecuteScalarAsync(ct))?.ToString() ?? "no result";
    }
}
