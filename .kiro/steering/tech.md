# Tech

## Stack
- .NET SDK pinned in `global.json` (8.0.428, roll forward to latest feature band). Target `net8.0`; App is `net8.0-windows`.
- WinForms + `Microsoft.AspNetCore.Components.WebView.WindowsForms` (Blazor).
- EF Core + SQLite (DB at `%LOCALAPPDATA%\TwStockEtfAnalyzer\app.db`), ClosedXML for Excel, `Microsoft.Extensions.Http.Resilience` for HTTP, Roslyn C# Scripting for the query console.
- NuGet versions are centrally managed in `Directory.Packages.props`. Add versions there, not in csproj files.

## Build rules (Directory.Build.props)
- Nullable enabled, ImplicitUsings enabled, `TreatWarningsAsErrors` true, code style enforced in build. Fix warnings; do not suppress them.

## Commands (PowerShell)
```powershell
dotnet build TwStock.sln
dotnet test TwStock.sln
dotnet run --project src/TwStock.App
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> --project src/TwStock.Infrastructure --output-dir Persistence/Migrations
```

## Testing
- Tests must not call live endpoints by default. Live tests use `Category=Live` and need `TWSTOCK_LIVE=1`.
- Local-only tests use `Category=Local` and `TWSTOCK_REAL_XLSX`.
- HTTP fixtures are recorded with `tools/record-samples.ps1` and stored under test `resources`.
- Schema changes go through EF Core migrations only.

## Conventions
- Respond to the user in Traditional Chinese (zh-TW); keep code identifiers and the authoritative requirements in English.
- UI strings go through localization (zh-TW and en-US), not hard-coded text.

---

# 繁體中文翻譯與技術規範解說（zh-TW）

## 1. 技術堆疊與套件集中管理（現況版本對照）

- **SDK 與目標框架**：`global.json` 將 SDK 鎖定於 `8.0.428`（允許 `latestFeature` 向上相容）；共 4 個一般類別庫為 `net8.0`，`TwStock.App` 因使用 WinForms 與 `BlazorWebView` 而設為 `net8.0-windows`，執行期須具備 Windows 內建或安裝的 **Microsoft Edge WebView2 Evergreen Runtime**（設定檔快取在 `%LOCALAPPDATA%\TwStockEtfAnalyzer\WebView2\`，避免安裝目錄唯讀無法啟動）。
- **核心套件（統一由 `Directory.Packages.props` 管理版本）**：
  - 桌面宿主：`Microsoft.AspNetCore.Components.WebView.WindowsForms`（`8.0.100`）、`Microsoft.Extensions.Hosting`（`8.0.1`）
  - 資料庫與 Excel：`Microsoft.EntityFrameworkCore.Sqlite` / `Design`（`8.0.34`，啟用 WAL 模式與啟動 `PRAGMA quick_check`）、`ClosedXML`（`0.105.1`）
  - HTTP 與查詢：`Microsoft.Extensions.Http.Resilience`（`8.10.0`）、`Microsoft.CodeAnalysis.CSharp.Scripting`（`4.14.0`）
  - UI 與測試：`AspNetCore.Components.Web` / `Extensions.Localization`（`8.0.34`）、`xUnit`（`2.9.3`）、`bUnit`（`2.15.2`）、`Microsoft.Extensions.TimeProvider.Testing`（`8.10.0`）
  - 前端圖表：Chart.js 與 `chartjs-plugin-annotation` 直接打包於 `TwStock.UI/wwwroot/lib/`（不連外部 CDN，符合 `REQ-PLT-6`）。
- **為什麼規定版本只能寫在 `Directory.Packages.props`？**  
  因方案啟用 `<ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>`，各 `.csproj` 不可各自指定 `Version`，避免同一套件在 `Core`、`Infrastructure`、`UI` 之間出現版本分歧；同時依 `T-01` 規定不得引入 `Newtonsoft.Json`，全案統一用 `System.Text.Json`。

## 2. 建置嚴格度（`Directory.Build.props`）解說

- 所有專案繼承共用屬性：`Nullable=enable`、`ImplicitUsings=enable`、`TreatWarningsAsErrors=true`、`EnforceCodeStyleInBuild=true`、`Deterministic=true`、`NeutralLanguage=en-US`。
- **零警告紀律**：編譯期間任何 Null 風險或程式碼風格警告都會直接導致建置失敗，務必修正根因而非壓制警告。

## 3. DI、執行緒與在地化實作慣例（避坑指南）

- **為什麼 Repository 用 `Singleton` + `IDbContextFactory<AppDbContext>`，而不是常見的 `Scoped DbContext`？**  
  在 Blazor Hybrid 桌面環境中，UI 元件（Razor 事件）與背景服務（`MarketRefreshService`、`IntradayQuoteUpdater`）會從不同執行緒同時存取 SQLite。EF Core `DbContext` 非執行緒安全，且 `Singleton` 背景服務注入 `Scoped` 會造成 Captive Dependency 錯誤；因此全數 Repository 設計為無狀態 `Singleton`，每次讀寫皆以 `IDbContextFactory` 隨建隨用、立即釋放 `AppDbContext`。
- **Singleton 實例轉發（Forwarding）**：  
  `MarketRefreshService`（同時實作 `IMarketDataRefresher` 與 `IHostedService`）、`DatabaseManager`（`IDatabaseBackup`）、`AnalysisService`（`IAnalysisService`）與 `ReferenceDataUpdater`（`IHolidayCalendar`）均透過 `sp => sp.GetRequiredService<Concrete>()` 轉發，確保背景迴圈與 UI 觀察到同一個執行個體。
- **Transient 與測試替換點**：  
  `AllowedHostsHandler`、`ThrottlingHandler`（狀態抽離在 `Singleton HostThrottle`）與 `ReportFormatter` 註冊為 `Transient`；時間使用 `TryAddSingleton(TimeProvider.System)`，讓測試能先注入 `FakeTimeProvider`。
- **語系即時切換不跳回的關鍵**：  
  WinForms 的 `ExecutionContext.Run` 會在非同步結束後還原執行緒 `CurrentCulture`。`CultureState.Set()` 必須同步寫入 `CultureInfo.DefaultThreadCurrentCulture` / `DefaultThreadCurrentUICulture`，且 `MainLayout` 必須維持 `@key="Culture.Current.Name"` 重建元件樹（`REQ-L10N-3`）。

## 4. 常用指令與測試／資料庫規則解說

- **一般離線測試 vs Live / Local 測試**：
  - `dotnet test TwStock.sln` 預設**完全離線**，使用 `tests/TwStock.Infrastructure.Tests/TestData/` 錄製樣本與記憶體 SQLite，不連外網（實測 920 項通過、4 項 Live/Local 略過：Core 315、Infrastructure 121、Query 71、UI 413）。
  - **屬性測試與變異檢查（FsCheck）**：可用 `dotnet test --filter Properties` 專跑性質測試，並以 `pwsh tools/mutation-check.ps1` 驗證技術指標變異殺傷率（4/4）。
  - **需求追溯與任務閘門**：執行 `pwsh -NoProfile -File tools/check-traceability.ps1`（確認 125 條需求覆蓋率、結束碼 0）或 `pwsh -NoProfile -File tools/task-gate.ps1`（Windows PowerShell 5.1 相容，避免使用 `&&`）。
  - 若要驗證真實 TWSE / TPEx 回應格式，才設定 `$env:TWSTOCK_LIVE = '1'` 並執行 `--filter Category=Live`，必要時執行 `pwsh ./tools/record-samples.ps1` 更新樣本（ISIN MS950/Big5 樣本已在 `.gitattributes` 標記 `-text`，避免 UTF-8 或換行轉碼破壞）。
  - 若要用個人真實 Excel 檔驗證匯入器，設定 `$env:TWSTOCK_REAL_XLSX = 'C:\path\to\holdings.xlsx'` 並執行 `--filter Category=Local`。
- **資安與無監聽埠煙霧測試**：建置後可執行 `.\tools\smoke-no-listen.ps1 -Exe .\src\TwStock.App\bin\Debug\net8.0-windows\TwStock.App.exe` 驗證 `REQ-SEC-1`。
- **資料庫異動**：禁止手動改表結構，一律先 `dotnet tool restore`（使用 `.config/dotnet-tools.json` 鎖定版工具），再以 `dotnet-ef migrations add` 產生移轉檔；執行期會在 `DatabaseStartup.Run()` 自動套用。
- **回應與在地化慣例**：與開發者／使用者對話一律使用**繁體中文（`zh-TW`）**，程式碼識別字與權威需求維持英文；所有 UI 字串必須透過 `SharedResource.resx` / `SharedResource.zh-TW.resx` 取得（可搭配 `tools/add-resources.ps1` 與 `ResourceKeyAudit` 檢查缺鍵），不可硬編碼在 `.razor` 畫面中。
