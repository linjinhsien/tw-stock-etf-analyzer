# Structure

Solution: `TwStock.sln`.

## src
- `TwStock.Core`: domain only. Models, Parsing, Analysis (indicators, scores, Elliott), Portfolio, Reports, Instruments, Time, Services, Abstractions (interfaces). No I/O, no UI dependencies.
- `TwStock.Infrastructure`: implements Core abstractions. Providers (TWSE/TPEx/Yahoo), Http pipeline, Persistence (EF Core, Migrations), Excel import. References Core.
- `TwStock.Query`: Roslyn query engine (`QueryEngine`, `QueryGlobals`). References Core.
- `TwStock.UI`: Blazor components and pages, localization. References Core and Query.
- `TwStock.App`: WinForms host, DI composition, `DatabaseStartup`, file dialogs. References all projects.

## Dependency direction
App → UI/Infrastructure/Query → Core. Core never references the others.

## tests
One test project per source project: `TwStock.Core.Tests`, `TwStock.Infrastructure.Tests`, `TwStock.Query.Tests`, `TwStock.UI.Tests`. Internals are exposed through `InternalsVisibleTo`.

## Other
- `docs/`: requirements, design, tasks.
- `tools/`: PowerShell helpers (`record-samples.ps1`, `ta-reference.ps1`, `smoke-no-listen.ps1`, `add-resources.ps1`).
- `.agents/`: agent task artifacts. Do not edit by hand.

---

# 繁體中文翻譯與架構解說（zh-TW）

## 1. 依賴方向圖解與為什麼這樣拆層？（`REQ-PLT-5`）

```text
  TwStock.App (WinForms 宿主 + DI Composition Root)
     ├──> TwStock.UI ──────────┬──> TwStock.Core (純領域核心，零外部參考)
     ├──> TwStock.Query ───────┘
     └──> TwStock.Infrastructure ──> TwStock.Core
```

- **依賴反轉原則（Dependency Inversion）**：
  - `TwStock.Core` 是整個方案的圓心，不依賴 EF Core、HttpClient、Roslyn 或 WinForms，所有技術指標、波浪、估值與服務流程都可以在純記憶體內以毫秒級完成單元測試。
  - `TwStock.UI` **完全看不到 `TwStock.Infrastructure`**。Blazor 頁面只 `@inject` Core 的抽象介面（`IAnalysisService`、`IPriceRepository`、`IMarketDataRefresher` 等）或 UI 自訂的 `IFileDialogService`（反向由 `TwStock.App` 的 `WinFormsFileDialogService` 實作），使 `TwStock.UI.Tests` 可用 bUnit 輕鬆注入假資料渲染頁面。
  - 此專案參考邊界並不是口頭約定，而是由 `TwStock.Core.Tests` 與 `TwStock.Infrastructure.Tests` 中的 `ArchitectureTests` / `ProjectReferenceTests` 在執行 `dotnet test` 時自動強制檢查。

## 2. `src/` 五大專案現況細部解說

| 專案 | 關鍵資料夾與核心檔案 | 職責解說 |
|---|---|---|
| **`TwStock.Core`** | `Models/`、`Parsing/`（`MarketNumber`）、`Time/`（`RocDate`、`TradingClock`）、`Instruments/`（`InstrumentClassifier`、`InstrumentSearch`）、`Analysis/`、`Portfolio/`、`Reports/`、`Services/`、`Abstractions/` | 封裝台股邏輯（民國年、張與股換算、ETF 判定）、純函式技術分析、投資組合試算，以及所有 Repository / Provider / Backup / Importer / QueryDataSource 介面。 |
| **`TwStock.Infrastructure`** | `Http/`（`HttpPipelineOptions`、`AllowedHostsHandler`、`ThrottlingHandler`、`HttpServiceCollectionExtensions`）、`Providers/`（ISIN/BWIBBU/STOCK_DAY/TPEx/Yahoo/MIS/T86、`MarketRefreshService`、`ProviderServiceCollectionExtensions`）、`Persistence/`（`AppDbContext`、`Migrations/`、`SqliteUpsert`、10 支 Repository、`DatabaseManager`、`EfQueryDataSource`、`StorageServiceCollectionExtensions`）、`Excel/`（`HoldingsWorkbookImporter`） | 實作 Core 抽象介面並對外暴露 3 個 DI 擴充方法：`AddTwStockStorage()`、`AddTwStockHttp()`、`AddTwStockProviders()`；透過 `IDbContextFactory<AppDbContext>` 安全提供多執行緒 SQLite 讀寫。 |
| **`TwStock.Query`** | `QueryEngine.cs`、`QueryGlobals.cs`、`QuerySafety.cs`（含 `LoopCancellationRewriter`）、`ResultTableBuilder.cs`、`ResultExporter.cs`、`QueryLibrary.cs`、`QuerySamples.cs`、`QueryImport.cs` | 編譯並安全執行使用者 C# LINQ 查詢，阻擋危險命名空間與無限迴圈，並負責 CSV（UTF-8 BOM）／JSON／`.linq` 格式輸出。 |
| **`TwStock.UI`** | `Routes.razor`、`Layout/`（`MainLayout`、`NavMenu`、`NavItems`、`LanguageSwitcher`）、`Pages/`（8 頁 + Debug `/catalog`）、`Components/`（`DataGrid`、`DataTable`、`StatePanel`、`ConfirmDialog`、`IndicatorChart`、`AssetHistoryChart`、`PortfolioTools` 等）、`Localization/`（`CultureState`、`ResourceKeyAudit`）、`Resources/`、`Reports/`、`Files/IFileDialogService`、`wwwroot/`、`ServiceCollectionExtensions.cs` | Razor Class Library。靜態資源（含離線打包的 Chart.js 與 `chartjs-plugin-annotation`）皆透過 `_content/TwStock.UI/` 提供；暴露 `AddTwStockUi()`。 |
| **`TwStock.App`** | `Program.cs`、`DatabaseStartup.cs`、`MainForm.cs`、`WinFormsFileDialogService.cs`、`wwwroot/index.html` | 唯一耦合 Windows 桌面環境的 Composition Root：組裝 4 個 `AddTwStock*()` 擴充方法＋`QueryEngine`/`QueryLibrary`/`IFileDialogService`，在顯示視窗前套用 `CultureState`、稽核缺鍵與執行 `DatabaseStartup.Run()`。 |

## 3. `tests/` 與其他輔助目錄解說

- **測試對應與白箱存取**：每個 `src` 專案都有同名 `.Tests` 專案（`Core`、`Infrastructure`、`Query`、`UI`），透過 `.csproj` 內的 `InternalsVisibleTo` 開放給測試專案驗證內部解析器、安全改寫器與架構規則。
- **`docs/`**：存放 EARS 中英文需求（`requirements-ears*.md`）、系統設計規格（`design.md`）與任務清單（`tasks.md`）。
- **`tools/`**：
  - `record-samples.ps1`：連線真實 TWSE/TPEx 錄製最新回應至 `tests/TwStock.Infrastructure.Tests/TestData/`。
  - `ta-reference.ps1`：產生或核對技術指標參考驗證值。
  - `smoke-no-listen.ps1`：啟動已編譯的 `TwStock.App.exe` 並檢查整個程序樹（含 `msedgewebview2.exe`）確認無任何監聽埠（驗證 `REQ-SEC-1`）。
  - `add-resources.ps1`：搭配 `tools/resources/` 輔助管理 `.resx` 多語系資源鍵。
- **`.config/` 與 `.agents/`**：`.config/dotnet-tools.json` 鎖定本機 `dotnet-ef` 工具版本；`.agents/`（若於代理工作階段產生）屬代理任務產物，請勿手動修改。
