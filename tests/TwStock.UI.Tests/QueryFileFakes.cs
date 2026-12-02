using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.UI.Files;

namespace TwStock.UI.Tests;

/// <summary>Records saves and returns a prepared file for opens, so no dialog appears in tests.</summary>
internal sealed class FakeFileDialogService : IFileDialogService
{
    public List<(string Name, string Extension, byte[] Content)> Saved { get; } = [];
    public PickedFile? NextOpen { get; set; }
    public bool Cancel { get; set; }

    public Task<bool> SaveAsync(string suggestedName, string filterName, string extension, byte[] content, CancellationToken ct = default)
    {
        if (Cancel)
        {
            return Task.FromResult(false);
        }
        Saved.Add((suggestedName, extension, content));
        return Task.FromResult(true);
    }

    public Task<PickedFile?> OpenAsync(string filterName, IReadOnlyList<string> extensions, int maxBytes, CancellationToken ct = default) =>
        Task.FromResult(Cancel ? null : NextOpen);
}

internal sealed class FakeQueryRepository : IQueryRepository
{
    private readonly Dictionary<int, SavedQuery> _items = [];
    private int _next = 1;

    public Task<IReadOnlyList<SavedQuery>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SavedQuery>>(_items.Values.OrderBy(q => q.Name, StringComparer.Ordinal).ThenBy(q => q.Id).ToList());

    public Task<SavedQuery?> GetAsync(int id, CancellationToken ct = default) => Task.FromResult(_items.GetValueOrDefault(id));

    public Task<SavedQuery> SaveAsync(SavedQuery query, CancellationToken ct = default)
    {
        var stored = query.Id == 0 ? query with { Id = _next++ } : query;
        _items[stored.Id] = stored;
        return Task.FromResult(stored);
    }

    public Task<bool> DeleteAsync(int id, CancellationToken ct = default) => Task.FromResult(_items.Remove(id));
}
