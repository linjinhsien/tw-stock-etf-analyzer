using Microsoft.JSInterop;

namespace TwStock.UI.Components;

/// <summary>Calls <c>wwwroot/js/chartInterop.js</c> (REQ-PLT-6). Disposing releases the JS module.</summary>
public sealed class ChartInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    public async ValueTask RenderAsync(string canvasId, ChartSpec spec) =>
        await (await ModuleAsync()).InvokeVoidAsync("render", canvasId, ChartConfigBuilder.BuildConfig(spec));

    public async ValueTask UpdateAsync(string canvasId, ChartSpec spec) =>
        await (await ModuleAsync()).InvokeVoidAsync("update", canvasId, ChartConfigBuilder.BuildData(spec));

    public async ValueTask DestroyAsync(string canvasId)
    {
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("destroy", canvasId);
        }
    }

    private async ValueTask<IJSObjectReference> ModuleAsync() =>
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./_content/TwStock.UI/js/chartInterop.js");

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
            }
            _module = null;
        }
    }
}