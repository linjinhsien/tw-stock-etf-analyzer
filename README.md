# 台股與 ETF 分析器 / Taiwan Stock & ETF Analyzer

A modern .NET 8 rewrite of a WinForms TWSE grid viewer and a single-file HTML stock analyzer. It adds Taiwan ETF support, a LINQPad-style query console, SQLite storage and portfolio import, with a zh-TW UI by default.

## Documents
- [docs/requirements-ears.md](docs/requirements-ears.md): EARS requirements (English, authoritative)
- [docs/requirements-ears.zh-TW.md](docs/requirements-ears.zh-TW.md): EARS 需求（繁體中文）
- [docs/design.md](docs/design.md): 設計規格
- [docs/tasks.md](docs/tasks.md): 實作任務

Status: T-01 to T-18 and T-20 done (solution skeleton, WinForms window hosting Blazor, dark theme, navigation, zh-TW/en-US switching, domain models and parsing, technical indicators, alerts, technical score, chip rating, Elliott wave, analysis report, portfolio calculations, SQLite storage, HTTP pipeline, instrument/valuation/quote/holiday providers, price history with TWSE/TPEx → Yahoo fallback, realtime quotes, institutional flows, ETF NAV, Excel holdings import, background refresh with intraday quotes every 30 s during the session, Roslyn LINQ query console with API blocking, loop cancellation and a 10-second limit, shared components). Also done: T-19 (query console export to CSV with BOM and JSON, saved queries, .linq import/export). Partly done: T-23 (portfolio page with holding count, stock/ETF split and sortable table; watchlist page not yet), T-24 (query console page with built-in samples, F5/Ctrl+Enter and sortable results; valuation table and settings pages not yet). Next: T-21 analysis page.

To check the importer against your own workbook (read locally, never copied into the repository):

```powershell
$env:TWSTOCK_REAL_XLSX = 'C:\path\to\holdings.xlsx'; dotnet test tests/TwStock.Infrastructure.Tests --filter Category=Local --logger "console;verbosity=detailed"; $env:TWSTOCK_REAL_XLSX = $null
```

Tests never call live endpoints by default. To check the providers against the real TWSE and TPEx servers, and to re-record the samples:

```powershell
$env:TWSTOCK_LIVE = '1'; dotnet test tests/TwStock.Infrastructure.Tests --filter Category=Live; $env:TWSTOCK_LIVE = $null
pwsh ./tools/record-samples.ps1
```

The database is created at `%LOCALAPPDATA%\TwStockEtfAnalyzer\app.db` on first start. Schema changes use EF Core migrations:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> --project src/TwStock.Infrastructure --output-dir Persistence/Migrations
```

## Build and test
Requires the .NET 8 SDK (pinned in `global.json`, 8.0.4xx or later feature band).

```powershell
dotnet build TwStock.sln
dotnet test TwStock.sln
dotnet run --project src/TwStock.App
```

The app needs the Microsoft Edge WebView2 Runtime, which Windows 10 and 11 include.

## How Blazor runs inside WinForms
The window is a WinForms `Form`, but everything visible is Blazor. This is Blazor Hybrid: the Razor components run in the same .NET process as the form, not on a web server.

```
TwStock.App (WinForms)
  MainForm ── BlazorWebView (WebView2 control, Dock = Fill)
                 HostPage  = wwwroot/index.html   (page shell with <div id="app">)
                 RootComponent = Routes  → "#app"
                         │
                         ▼
TwStock.UI (Razor class library): Routes → MainLayout → Pages and Components
                         │  dependency injection (same container as the form)
                         ▼
Core / Infrastructure / Query services
```

- **Host (`TwStock.App`).** `Program.cs` builds a generic host, calls `AddWindowsFormsBlazorWebView()`, registers the app services, and runs `MainForm`. `MainForm` only creates the `BlazorWebView`, points it at `wwwroot/index.html`, and adds `Routes` as the root component for `#app`. It also sets the form's dark background to avoid a white flash while WebView2 starts.
- **UI (`TwStock.UI`).** A Razor class library that holds `Routes.razor` (the router), `Layout/`, `Pages/` and `Components/`. Its static assets (`theme.css`, `chartInterop.js`, Chart.js) load from `_content/TwStock.UI/...`.
- **No network port.** `BlazorWebView` serves the page from an in-process virtual host, so the app opens no HTTP listener (REQ-SEC-1). Components call services directly through dependency injection, with no HTTP API in between.
- **Services.** Components take `Core`, `Infrastructure` and `Query` services with `@inject`. The WinForms side supplies platform services, such as `WinFormsFileDialogService` for the `IFileDialogService` interface that the UI declares.
- **JavaScript.** Charts use Chart.js through `ChartInterop` (JS interop to `chartInterop.js`). The query console uses `query.js`.
- **Language.** `CultureState` holds the current culture (zh-TW by default). Switching the language in the header also updates the window title and saves the choice to settings. Text comes from `SharedResource.resx` and `SharedResource.zh-TW.resx`.
- **WebView2 data.** The WebView2 profile is stored in `%LOCALAPPDATA%\TwStockEtfAnalyzer\WebView2`, because the install folder may be read-only.
- **Debugging.** Debug builds call `AddBlazorWebViewDeveloperTools()`, so you can open the browser developer tools in the running window.

## Architecture
### Topology
Solid arrows are project references. The dependency direction is `App → UI / Infrastructure / Query → Core`, and Core references nothing else (REQ-PLT-5). `TwStock.UI` never references Infrastructure; it reaches data only through Core interfaces, and `TwStock.App` wires the implementations together with dependency injection.
```mermaid
flowchart TB
    subgraph Desktop["Windows desktop process (net8.0-windows)"]
        direction TB
        App["TwStock.App<br/>WinForms host, DI composition,<br/>DatabaseStartup, file dialogs"]
        WV["BlazorWebView<br/>(WebView2, in-process virtual host,<br/>no network port)"]
        UI["TwStock.UI<br/>Razor class library<br/>Routes, Layout, Pages, Components, l10n"]
        Query["TwStock.Query<br/>Roslyn scripting engine"]
        Infra["TwStock.Infrastructure<br/>Providers, Http pipeline,<br/>EF Core + SQLite, Excel import"]
        Core["TwStock.Core<br/>Models, Analysis, Portfolio, Reports,<br/>Services, Abstractions (interfaces)"]
    end
    DB[("SQLite app.db<br/>(LocalAppData / TwStockEtfAnalyzer)")]
    Web["TWSE / TPEx / Yahoo<br/>HTTPS endpoints"]
    XLSX[/"Holdings workbook (.xlsx)"/]
    App --> WV
    WV -->|"RootComponent Routes → #app"| UI
    App --> UI
    App --> Infra
    App --> Query
    UI --> Core
    UI --> Query
    Infra --> Core
    Query --> Core
    Infra --> DB
    Infra --> Web
    Infra --> XLSX
```
### Projects and packages
| Project | SDK | Key packages | References |
|---|---|---|---|
| `TwStock.Core` | `Microsoft.NET.Sdk` | none | none |
| `TwStock.Infrastructure` | `Microsoft.NET.Sdk` | EF Core Sqlite, Http.Resilience, ClosedXML, Hosting.Abstractions | Core |
| `TwStock.Query` | `Microsoft.NET.Sdk` | Roslyn `CSharp.Scripting` | Core |
| `TwStock.UI` | `Microsoft.NET.Sdk.Razor` | AspNetCore.Components.Web, Extensions.Localization | Core, Query |
| `TwStock.App` | `Microsoft.NET.Sdk.Razor` | Components.WebView.WindowsForms, Extensions.Hosting | all four |
Package versions live in `Directory.Packages.props` (central package management). `Directory.Build.props` turns on nullable, implicit usings and `TreatWarningsAsErrors` for every project. Each source project has a matching test project (xUnit; bUnit for `TwStock.UI`).
### Razor and Blazor
Blazor is the UI framework: components, routing, rendering, dependency injection and JS interop. Razor is the syntax used to write the components in `.razor` files, and the `Microsoft.NET.Sdk.Razor` SDK compiles them and serves static assets under `_content/<project>/`. The app uses no Razor Pages, MVC or `.cshtml`.
### UI structure (`TwStock.UI`)
- **Routing.** `Routes.razor` hosts a `Router` that discovers every `@page` in the assembly and wraps pages in `MainLayout`. `NotFound` is localized.

  | Route | Page |
  |---|---|
  | `/`, `/analysis/{Code?}` | Analysis |
  | `/etf` | ETF |
  | `/ranking` | Ranking |
  | `/watchlist` | Watchlist |
  | `/portfolio` | Portfolio |
  | `/query` | Query console |
  | `/valuations` | Valuations |
  | `/settings` | Settings |
  | `/catalog` | Component catalog (Debug builds only) |

- **Layout.** `MainLayout` sets `@key` to the current culture name, so a language switch rebuilds the whole tree and every string updates without a restart (REQ-L10N-3). Page state is reset by that rebuild.
- **Components.** `Components/` holds `DataGrid`, `DataTable`, `StatePanel`, `ConfirmDialog`, `ChangeBadge`, `EtfTag`, the portfolio components (`HoldingAddForm`, `HoldingRow`, `HoldingsImportPanel`, `PositionPnlSummary`, `PortfolioTools`) and the chart components (`IndicatorChart`, `AssetHistoryChart`, `AlertList`, `PriceCard`, `QueryEditor`).
- **DataGrid.** `DataGrid<T>` is a typed grid with sorting, a text filter and virtual scrolling (`<Virtualize>`). Columns are `DataGridColumn<T>(Header, Value, Format?, Css?)`. The `State` parameter (`Ready`, `Loading`, `Empty`, `Error`) swaps the grid for a `StatePanel` (REQ-CMP-2, REQ-NFR-5). Header buttons carry `aria-sort` and the filter box has an `aria-label` (REQ-NFR-6). `ItemSize` (default 36 px) must match the real row height for the virtual window to scroll correctly. `Portfolio` and `Query` use `DataTable`, not `DataGrid`.
### JavaScript interop
Three places only.
| Use | C# side | JS side |
|---|---|---|
| Charts | `ChartInterop` (`render`, `update`, `destroy`) | `wwwroot/js/chartInterop.js`, with Chart.js and its annotation plugin bundled in `wwwroot/lib` (no CDN, REQ-PLT-6) |
| Query shortcuts (F5, Ctrl+Enter, Tab) | `[JSInvokable] RunFromShortcut` on `Query.razor` | `wwwroot/js/query.js` |
| Copy report | `navigator.clipboard.writeText` from `Analysis.razor.cs` | none |
A JS callback is not a Blazor UI event, so `RunFromShortcut` calls `StateHasChanged()` when the run finishes.
### WebView2
WebView2 is Microsoft's control that embeds the Edge (Chromium) engine in a desktop app; `BlazorWebView` renders the Blazor output through it. The Evergreen Runtime is shared and updates itself. If the window starts blank or fails to start, check that the WebView2 Runtime is installed.
## 架構摘要（繁體中文）
### 拓撲
依賴方向為 `App → UI / Infrastructure / Query → Core`，Core 不參考任何其他專案（REQ-PLT-5）。`TwStock.UI` 不參考 Infrastructure，只透過 Core 的介面取得資料；實作由 `TwStock.App` 以相依性注入組合。上方 Mermaid 圖即為完整拓撲。
### 專案職責
| 專案 | 職責 |
|---|---|
| `TwStock.Core` | 純領域邏輯：模型、技術分析、投資組合、報告、服務與介面。無外部套件。 |
| `TwStock.Infrastructure` | 實作 Core 介面：TWSE/TPEx/Yahoo 資料提供者、HTTP 管線、EF Core + SQLite、Excel 匯入。 |
| `TwStock.Query` | Roslyn 查詢引擎（LINQPad 風格主控台），含 API 封鎖與 10 秒限制。 |
| `TwStock.UI` | Blazor 元件、頁面、版面與在地化（Razor 類別庫）。 |
| `TwStock.App` | WinForms 外殼、DI 組合、啟動時資料庫檢查、檔案對話框。 |
### Razor 與 Blazor
Blazor 是 UI 框架（元件、路由、渲染、DI、JS interop）；Razor 是撰寫元件的語法（`.razor` 檔）。本專案是 Blazor Hybrid：Razor 元件與 WinForms 視窗在同一個 .NET 行程內執行，不是 Blazor Server，也沒有使用 Razor Pages、MVC 或 `.cshtml`。
### 執行方式
- `MainForm` 只放一個 `BlazorWebView`（`Dock = Fill`），`HostPage` 為 `wwwroot/index.html`，並把 `Routes` 掛到 `#app`。
- 內容由行程內的虛擬主機提供，不開任何網路埠（REQ-SEC-1）。元件透過 DI 直接呼叫服務，中間沒有 HTTP API。
- WebView2 是微軟提供的控制項，把 Edge（Chromium）引擎嵌進桌面程式。Windows 11 內建；若視窗空白或無法啟動，先確認已安裝 WebView2 Runtime。
- WebView2 使用者資料放在 `%LOCALAPPDATA%\TwStockEtfAnalyzer\WebView2`，因為安裝目錄可能是唯讀。
### UI 要點
- **路由**：`Routes.razor` 的 `Router` 掃描所有 `@page`，頁面包在 `MainLayout` 內。頁面包含分析、ETF、排行、自選股、投資組合、查詢、估值、設定；元件目錄（`/catalog`）只在 Debug 組態出現。
- **切換語言**：`MainLayout` 以 `@key` 綁定目前文化名稱，切換時整棵樹重建，所有文字立即更新（REQ-L10N-3），代價是頁面狀態會重置。
- **DataGrid**：泛型表格，支援排序、文字篩選與虛擬捲動。`State` 有 `Ready`、`Loading`、`Empty`、`Error` 四種狀態（REQ-CMP-2、REQ-NFR-5）。`ItemSize`（預設 36 px）要接近實際列高，虛擬捲動位置才會正確。投資組合與查詢頁使用的是 `DataTable`。
### JS interop
只有三處：Chart.js 圖表（`ChartInterop` 與 `chartInterop.js`，函式庫內建於 `wwwroot/lib`，不使用 CDN，REQ-PLT-6）、查詢頁快捷鍵（`query.js`，F5 與 Ctrl+Enter 執行、Tab 插入空格）、以及複製報告到剪貼簿。JS 回呼不是 Blazor 的 UI 事件，所以 `RunFromShortcut` 結束時需手動呼叫 `StateHasChanged()`。
## License
MIT. See [LICENSE](LICENSE).

This project is for information only and is not investment advice.
