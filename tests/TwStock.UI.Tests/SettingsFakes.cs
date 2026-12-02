using TwStock.Core.Abstractions;

namespace TwStock.UI.Tests;

internal sealed class FakeSettingsRepository : ISettingsRepository
{
    public Dictionary<string, string> Values { get; } = [];

    public Task<string?> GetAsync(string key, CancellationToken ct = default) => Task.FromResult(Values.GetValueOrDefault(key));

    public Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>(Values));

    public Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        Values[key] = value;
        return Task.CompletedTask;
    }
}

internal sealed class FakeBackup : IDatabaseBackup
{
    public string DatabasePath => @"C:\data\app.db";

    public List<string> Targets { get; } = [];

    public Exception? Failure { get; set; }

    public Task BackupAsync(string targetPath, CancellationToken ct = default)
    {
        if (Failure is not null)
        {
            throw Failure;
        }
        Targets.Add(targetPath);
        return Task.CompletedTask;
    }
}