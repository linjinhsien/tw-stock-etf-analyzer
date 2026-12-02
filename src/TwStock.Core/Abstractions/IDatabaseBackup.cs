namespace TwStock.Core.Abstractions;

/// <summary>Copies the database file to a user-chosen location (REQ-STO-7). Implemented by TwStock.Infrastructure.</summary>
public interface IDatabaseBackup
{
    /// <summary>Path of the live database file.</summary>
    string DatabasePath { get; }

    /// <summary>Writes a consistent copy to <paramref name="targetPath"/>; throws when it cannot (the message is the cause).</summary>
    Task BackupAsync(string targetPath, CancellationToken ct = default);
}
