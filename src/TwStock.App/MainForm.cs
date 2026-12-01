using Microsoft.AspNetCore.Components.WebView.WindowsForms;
using Microsoft.Extensions.Localization;
using TwStock.UI;
using TwStock.UI.Localization;

namespace TwStock.App;

/// <summary>
/// Desktop window. All visible UI is Blazor from TwStock.UI; this form only hosts it (D-7).
/// BlazorWebView serves content from an in-process virtual host, so no network port is opened (REQ-SEC-1).
/// </summary>
internal sealed class MainForm : Form
{
    private readonly CultureState _culture;
    private readonly IStringLocalizer<SharedResource> _text;

    public MainForm(IServiceProvider services, CultureState culture, IStringLocalizer<SharedResource> text)
    {
        _culture = culture;
        _text = text;

        BackColor = Color.FromArgb(0x0a, 0x0e, 0x17); // --bg-primary, avoids a white flash while WebView2 starts.
        MinimumSize = new Size(1280, 720);              // REQ-UI-4
        Size = new Size(1600, 900);
        StartPosition = FormStartPosition.CenterScreen;
        UpdateTitle();
        _culture.Changed += OnCultureChanged;

        var webView = new BlazorWebView
        {
            Dock = DockStyle.Fill,
            HostPage = "wwwroot/index.html",
            Services = services,
        };

        // Keep the WebView2 profile under the user profile, not next to the .exe (Program Files is read-only).
        webView.BlazorWebViewInitializing += (_, e) => e.UserDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TwStockEtfAnalyzer",
            "WebView2");
        webView.RootComponents.Add<Routes>("#app");
        Controls.Add(webView);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _culture.Changed -= OnCultureChanged;
        }

        base.Dispose(disposing);
    }

    private void OnCultureChanged()
    {
        if (InvokeRequired)
        {
            BeginInvoke(UpdateTitle);
        }
        else
        {
            UpdateTitle();
        }
    }

    private void UpdateTitle() => Text = _text["AppTitle"];
}
