# Taiwan Stock & ETF Analyzer: EARS Requirements (v0.8)

Source inputs
- Legacy app: `WindowsFormsApp1` (.NET Framework 4.7.2, WinForms, CefSharp, Newtonsoft.Json). Downloads TWSE `BWIBBU_ALL` into a DataGridView.
- Reference UI: `Taiwan-stock-analyzer_簡易版.html` (a single-file prototype, not in this repository). Single-file JS app (Chart.js) with TWSE/TPEx/Yahoo data, indicators, alerts, institutional flows, ranking, watchlist, Elliott wave and AI report. It has no ETF handling.
- Holdings: a user-maintained Excel workbook (`holdings.xlsx`, not in this repository), plus holdings entered by hand.

EARS patterns: Ubiquitous, Event-driven (WHEN), State-driven (WHILE), Unwanted behavior (IF/THEN), Optional feature (WHERE).
"The system" = the new application.

## 0. Decisions
- D-1 UI: ASP.NET Core Blazor with Chart.js (agreed).
- D-2 The legacy `WindowsFormsApp1` stays unchanged; the new solution is added beside it (agreed).
- D-3 ETF NAV and dividend data are optional features (agreed).
- D-4 Storage: local SQLite through EF Core (agreed).
- D-5 Default UI language zh-TW, secondary en-US (agreed).
- D-6 .NET 8 LTS, supported to Nov 2026; the SDK 8.0.428 is installed in %USERPROFILE%\.dotnet (agreed). A later move to .NET 10 LTS is a target-framework change.
- D-7 Blazor Hybrid: a WinForms window hosting Blazor through BlazorWebView on WebView2. Desktop app, no listening port (agreed).
- D-8 Component catalog: a built-in `/catalog` page (agreed).
- D-9 This repository (FORKIROWEEN) holds all documents and code (agreed).

## 1. Platform
- REQ-PLT-1 (Ubiquitous) The system shall target .NET 8 (LTS) (D-6), with nullable reference types and implicit usings enabled.
- REQ-PLT-2 (Ubiquitous) The system shall use System.Text.Json instead of Newtonsoft.Json.
- REQ-PLT-3 (Ubiquitous) The system shall create HTTP clients through IHttpClientFactory with a timeout and a retry policy.
- REQ-PLT-4 (Ubiquitous) The system shall not depend on CefSharp or on public CORS proxies.
- REQ-PLT-5 (Ubiquitous) The system shall separate Core (domain and indicators), Infrastructure (data providers and storage) and UI projects, plus test projects.
- REQ-PLT-6 (Ubiquitous) The system shall bundle Chart.js locally and shall not load scripts or fonts from a CDN at run time. Fonts shall be bundled or installed with Windows.
- REQ-PLT-7 (Ubiquitous) The system shall ship a README with build, run and test commands.

## 2. Instruments (stocks and ETFs)
- REQ-INS-1 (Ubiquitous) The system shall model an instrument with code, name, market (TWSE or TPEx) and type (Stock or ETF).
- REQ-INS-2 (Event-driven) WHEN the application starts, the system shall load the TWSE and TPEx instrument lists and classify each as Stock or ETF.
- REQ-INS-3 (Ubiquitous) The system shall classify an instrument as ETF when its code starts with "00" (for example 0050, 0056, 00878, 00919, 00929, 006208, 00679B) or when the exchange security-type field marks it as ETF.
- REQ-INS-4 (Event-driven) WHEN the user opens the ETF view, the system shall list all ETFs listed on TWSE and TPEx with code, name, latest close, change %, volume and premium/discount to NAV where NAV is available.
- REQ-INS-5 (Event-driven) WHEN the user selects an ETF, the system shall show the same price, indicator and chip analysis as for a stock.
- REQ-INS-6 (Optional feature) WHERE NAV data is available, the system shall show premium/discount to NAV and flag values beyond a configurable threshold (default ±1%).
- REQ-INS-7 (Optional feature) WHERE dividend data is available for an ETF, the system shall show the last 12 months of distributions and the trailing yield.
- REQ-INS-8 (Ubiquitous) The system shall provide ETF quick-pick categories: market cap (0050, 006208), high dividend (0056, 00878, 00919, 00929), and bond (00679B, 00720B).
- REQ-INS-9 (State-driven) WHILE an ETF is selected, the system shall omit stock-only items (P/E, EPS) and label them "N/A for ETF".
- REQ-INS-10 (Event-driven) WHEN the user types a code or a partial name, the system shall suggest matching instruments and set the market automatically.

## 3. Market data
- REQ-DAT-1 (Event-driven) WHEN the user submits a code and date range, the system shall fetch daily OHLCV from TWSE or TPEx by market, with Yahoo Finance as fallback.
- REQ-DAT-2 (Unwanted behavior) IF a provider fails or times out, THEN the system shall try the next provider and report which source supplied the data.
- REQ-DAT-3 (Unwanted behavior) IF all providers fail, THEN the system shall show an error with the cause and keep previously loaded data.
- REQ-DAT-4 (Ubiquitous) The system shall read stored data from the local database first, fetch only missing dates, and refresh the instrument lists at most once per day.
- REQ-DAT-5 (Event-driven) WHEN the user opens the legacy grid view, the system shall display TWSE `BWIBBU_ALL` (P/E, yield, P/B) with sorting and filtering.
- REQ-DAT-6 (Ubiquitous) The system shall convert ROC dates to Gregorian dates.
- REQ-DAT-7 (Ubiquitous) The system shall throttle requests per provider (default: at most 1 request every 2 seconds to TWSE) to avoid being blocked.
- REQ-DAT-8 (Ubiquitous) The system shall offer date-range presets of 1, 3, 6 and 12 months plus a custom range.
- REQ-DAT-9 (State-driven) WHILE the Taiwan market is open (09:00 to 13:30 Asia/Taipei on trading days), the system shall refresh the latest quote of the selected instrument and watchlist at a configurable interval (default 30 s).
- REQ-DAT-10 (Unwanted behavior) IF a requested date has no trading (weekend or holiday), THEN the system shall skip it without reporting an error.
- REQ-DAT-11 (Ubiquitous) The system shall use the Asia/Taipei time zone for trading dates.

## 4. Technical analysis
- REQ-TA-1 (Ubiquitous) The system shall compute MA (5, 10, 20, 60), RSI(14), KD(9,3,3), MACD(12,26,9) and Bollinger(20,2) from the loaded series.
- REQ-TA-2 (Event-driven) WHEN a series has fewer points than an indicator needs, the system shall leave the affected values empty and state the minimum required.
- REQ-TA-3 (Event-driven) WHEN indicators change state (golden cross, death cross, overbought, oversold), the system shall add an alert with date and reason.
- REQ-TA-4 (Ubiquitous) The system shall show price in red for up and green for down (Taiwan convention).
- REQ-TA-5 (Ubiquitous) The system shall unit-test every indicator against fixed reference values.
- REQ-TA-6 (Ubiquitous) The system shall compute a technical score from 0 to 100 from the indicators, and show the rule that produced each part of the score.
- REQ-TA-7 (Event-driven) WHEN analysis finishes, the system shall draw a price chart with MA and Bollinger, a KD chart and a MACD chart.
- REQ-TA-8 (Event-driven) WHEN analysis finishes, the system shall show a technical indicator table by date.
- REQ-TA-9 (Event-driven) WHEN the user opens the Elliott wave tab, the system shall detect swing points, label the likely wave count, draw it on the price chart, and state that the count is a heuristic.

## 5. Chip analysis, ranking, watchlist
- REQ-CHP-1 (Event-driven) WHEN an instrument is analyzed, the system shall show foreign, investment trust and dealer net buy/sell for recent trading days, as a table and a chart.
- REQ-CHP-2 (Event-driven) WHEN chip data is loaded, the system shall show a summary rating of institutional flow with the reasons.
- REQ-RNK-1 (Event-driven) WHEN the user opens ranking, the system shall rank by volume, gain and loss, with a Stocks / ETFs / All filter and a TWSE / TPEx filter.
- REQ-RNK-2 (Event-driven) WHEN the user selects a ranking row, the system shall open that instrument's analysis.
- REQ-WL-1 (Event-driven) WHEN the user adds an instrument to the watchlist, the system shall save it in the local database (REQ-STO-1).
- REQ-WL-2 (Event-driven) WHEN the watchlist is opened, the system shall show the latest quote for every entry.
- REQ-WL-3 (Event-driven) WHEN the user removes an entry or clears the watchlist, the system shall ask for confirmation before clearing all entries.

## 6. Reporting
- REQ-RPT-1 (Event-driven) WHEN the user requests a report, the system shall produce a rule-based summary of trend, momentum, chip flow, prediction, suggestion and risks.
- REQ-RPT-2 (Ubiquitous) The system shall label reports as informational, not investment advice.
- REQ-RPT-3 (Event-driven) WHEN the user presses Copy, the system shall copy the report text to the clipboard.
- REQ-RPT-4 (Ubiquitous) The system shall generate reports locally from rules and shall not send data to an external AI service.

## 7. Non-functional
- REQ-NFR-1 (Ubiquitous) The system shall keep the UI responsive; every network call shall be async and cancellable.
- REQ-NFR-2 (Ubiquitous) The system shall log provider failures with Microsoft.Extensions.Logging.
- REQ-NFR-3 (Ubiquitous) The system shall build with zero warnings and pass all tests with `dotnet test`.
- REQ-NFR-4 (Ubiquitous) The system shall show the analysis of a stored instrument (1 year of daily data) within 2 seconds.
- REQ-NFR-5 (Ubiquitous) The system shall show loading, empty and error states on every page that loads data.
- REQ-NFR-6 (Ubiquitous) The system shall support keyboard navigation for all primary actions.

## 8. Localization (zh-TW)
- REQ-L10N-1 (Ubiquitous) The system shall use Traditional Chinese (zh-TW) as the default UI language and English (en-US) as the secondary language.
- REQ-L10N-2 (Ubiquitous) The system shall keep all UI text in resource files (.resx) and shall not hard-code display strings.
- REQ-L10N-3 (Event-driven) WHEN the user changes the language, the system shall update all visible text without restarting.
- REQ-L10N-4 (Ubiquitous) The system shall format dates, numbers and currency with the zh-TW culture, and show ROC years where the source data uses them.
- REQ-L10N-5 (Ubiquitous) The system shall display instrument names in Traditional Chinese as published by TWSE and TPEx.
- REQ-L10N-6 (Ubiquitous) The system shall read and write all files and HTTP payloads as UTF-8.
- REQ-L10N-7 (Ubiquitous) The system shall render Chinese text with Noto Sans TC or Microsoft JhengHei.
- REQ-L10N-8 (Ubiquitous) The system shall provide zh-TW labels for ETF terms: ETF, 淨值 (NAV), 溢價 (premium), 折價 (discount), 配息 (dividend), 殖利率 (yield), 高股息 (high dividend), 債券型 (bond).
- REQ-L10N-9 (Unwanted behavior) IF a resource key is missing in zh-TW, THEN the system shall fall back to en-US and log the missing key.
- REQ-L10N-10 (Ubiquitous) The system shall unit-test that zh-TW and en-US resource files contain the same keys.

## 9. LINQ query console (LINQPad-style)
Example the system shall accept as typed:
```
from s in STOCKJSONs
where s.PEratio < 30 && s.DividendYield > 5
orderby s.DividendYield descending
select s
```
- REQ-QRY-1 (Ubiquitous) The system shall provide a query editor where the user types a C# LINQ expression (query syntax or method syntax) or a statement block.
- REQ-QRY-2 (Ubiquitous) The system shall expose these typed collections to the query: `STOCKJSONs` (latest TWSE `BWIBBU_ALL` snapshot: Date, Code, Name, PEratio, DividendYield, PBratio), `Instruments` (Stock and ETF), `Prices` (daily OHLCV), `Watchlist` and `Holdings`.
- REQ-QRY-3 (Event-driven) WHEN the user presses Run (F5 or Ctrl+Enter), the system shall compile the query with Roslyn scripting, run it, and show the result in a sortable grid.
- REQ-QRY-4 (Ubiquitous) The system shall bind numeric fields (PEratio, DividendYield, PBratio) as `decimal?` and shall treat blank source values as null.
- REQ-QRY-5 (Unwanted behavior) IF the query has a compile error, THEN the system shall show the message with line and column and shall not run it.
- REQ-QRY-6 (Unwanted behavior) IF the query throws at run time or exceeds the timeout (default 10 s), THEN the system shall cancel it and show the error.
- REQ-QRY-7 (Event-driven) WHEN the result is `IEnumerable<T>`, the system shall show one column per public property of T; WHEN the result is a scalar, the system shall show its value.
- REQ-QRY-8 (Ubiquitous) `Instruments` and `Prices` shall include ETFs and expose `IsEtf` and `Type`. `STOCKJSONs` shall contain stocks only, because TWSE `BWIBBU_ALL` publishes no ETF rows (verified 2026-12-01: 1,088 rows, 0 with codes starting "00").
- REQ-QRY-9 (Ubiquitous) The system shall restrict query references to System, System.Linq, System.Collections.Generic and the app's own data models, and shall block System.IO, System.Diagnostics, System.Net, System.Reflection and unsafe code.
- REQ-QRY-10 (Ubiquitous) The system shall run queries on a background thread and keep the UI responsive.
- REQ-QRY-11 (Event-driven) WHEN the user saves a query, the system shall store it in the local database; WHEN the user opens one, the system shall load it into the editor; the system shall also import and export queries as .linq-style text files.
- REQ-QRY-12 (Event-driven) WHEN the user presses Export, the system shall write the result as CSV (UTF-8 with BOM) or JSON.
- REQ-QRY-13 (Optional feature) WHERE the editor supports it, the system shall offer completion for collection names and their properties.
- REQ-QRY-14 (Ubiquitous) The system shall provide zh-TW and en-US text for the editor, errors and result headers, and shall ship the example query above and a Holdings join example as built-in samples.
- REQ-QRY-15 (Ubiquitous) The system shall unit-test the example query against a fixed sample dataset.
- REQ-QRY-16 (Unwanted behavior) IF a result has more than 10,000 rows, THEN the system shall show the first 10,000 and state the total count.

Design note: the console executes user-written C#. REQ-QRY-9 restricts references and imports; it limits mistakes, not a determined attacker. REQ-SEC-1 keeps it unreachable from the network.

## 10. Storage
- REQ-STO-1 (Ubiquitous) The system shall store instruments, `BWIBBU_ALL` snapshots, daily prices, chip data, watchlist, holdings, settings and saved queries in a local SQLite database through EF Core.
- REQ-STO-2 (Ubiquitous) The system shall access data only through repository interfaces (for example `IStockRepository`), so another store can replace SQLite without changing Core or UI.
- REQ-STO-3 (Event-driven) WHEN the application starts and the database does not exist, the system shall create it and apply migrations.
- REQ-STO-4 (Event-driven) WHEN new `BWIBBU_ALL` or price data is downloaded, the system shall upsert by code and date, and shall not create duplicates.
- REQ-STO-5 (Ubiquitous) The system shall translate LINQ queries on `STOCKJSONs` to SQL where EF Core supports it, and shall evaluate the rest in memory only after the user is told.
- REQ-STO-6 (Ubiquitous) The system shall keep the database file under the user profile and shall not require an account, API key or network connection to read stored data.
- REQ-STO-7 (Event-driven) WHEN the user presses Backup, the system shall copy the database file to a chosen location.
- REQ-STO-8 (Unwanted behavior) IF the database is locked or corrupt, THEN the system shall show the cause and offer to rebuild it from the providers.
- REQ-STO-9 (Ubiquitous) The system shall unit-test repositories against an in-memory SQLite database.
- REQ-STO-10 (Optional feature) WHERE heavy historical analysis is needed, the system may add a DuckDB or PostgreSQL implementation of the repository interfaces.

Decision record: SQLite chosen over BigQuery and Airtable. Data volume is small (about 2,000 rows per day for `BWIBBU_ALL`, a few million daily price rows over several years). BigQuery needs GCP billing, adds network latency and has no official EF Core provider. Airtable limits API calls to about 5 per second and caps records per base.

## 11. Portfolio (holdings)
Source: a user-maintained workbook (`holdings.xlsx`), one sheet with columns A to D (name, code, price, shares), mixed stocks and ETFs. Its prices come from GOOGLEFINANCE, which cannot return some Taiwan ETFs (for example 00955), so such holdings are entered by hand.
- REQ-PF-1 (Event-driven) WHEN the user imports an .xlsx file, the system shall read the sheet the user selects (default: the sheet named in settings) and map columns to name, code and shares, and shall ignore the price column.
- REQ-PF-2 (Ubiquitous) The system shall store instrument codes as text and preserve leading zeros and letter suffixes (0056, 009819, 00984D, 00400A).
- REQ-PF-3 (Ubiquitous) The system shall store quantity in shares and accept entry in lots (1 lot = 1,000 shares).
- REQ-PF-4 (Event-driven) WHEN the user adds a holding manually, the system shall accept code, shares or lots, and optional average cost, and shall save it with the imported holdings. Example: 2 lots = 2,000 shares.
- REQ-PF-5 (Ubiquitous) The system shall price holdings from the system's own TWSE and TPEx providers and shall not depend on GOOGLEFINANCE.
- REQ-PF-6 (Unwanted behavior) IF a holding has no quote from any provider, THEN the system shall mark it "no quote", exclude it from totals and list it in a warning.
- REQ-PF-7 (Unwanted behavior) IF a cell contains `#N/A`, `#REF!` or is blank, THEN the system shall treat the value as null and shall not stop the import.
- REQ-PF-8 (Ubiquitous) The system shall show for each holding: code, name, type (Stock or ETF), shares, price, daily change, market value and weight, and shall show total market value and total daily change.
- REQ-PF-9 (Ubiquitous) The system shall show P/E (from `BWIBBU_ALL`) and trailing EPS (derived as close / P/E and labeled "derived") for stocks only, and show null for ETFs.
- REQ-PF-10 (Event-driven) WHEN the user opens the portfolio, the system shall show the stock/ETF split by market value.
- REQ-PF-11 (Event-driven) WHEN the user imports the asset-history table (date, total assets), the system shall convert Excel serial dates to calendar dates, compute daily change %, and chart it.
- REQ-PF-12 (Ubiquitous) The system shall expose `Holdings` to the LINQ console (REQ-QRY-2), joinable to `STOCKJSONs` by code.
- REQ-PF-13 (Event-driven) WHEN the import finishes, the system shall report rows read, rows imported, and rows skipped with reasons.
- REQ-PF-14 (Ubiquitous) The system shall keep portfolio data only in the local database (REQ-STO-6).
- REQ-PF-15 (Ubiquitous) The system shall unit-test the import against a fixed sample workbook that includes a leading-zero code, a letter-suffix code and a `#N/A` cell; the test data shall not contain the user's real holdings.
- REQ-PF-16 (Optional feature) WHERE an average cost is entered, the system shall show unrealized profit/loss and return %.
- REQ-PF-17 (Event-driven) WHEN the user re-imports a workbook, the system shall show the differences from stored holdings and apply them only after confirmation, keeping manual entries.

## 12. Pages (UI)
- REQ-UI-1 (Ubiquitous) The system shall provide these pages: Analysis, ETF, Ranking, Watchlist, Portfolio, Query console, BWIBBU grid, Settings and Component catalog.
- REQ-UI-2 (Ubiquitous) The Analysis page shall have the tabs of the reference HTML: Overview, Technical table, KD, MACD, Elliott wave, Alerts, Chip analysis and Report.
- REQ-UI-3 (Ubiquitous) The system shall use the dark theme and color tokens of the reference HTML (for example background #0a0e17, up #ef4444, down #10b981).
- REQ-UI-4 (Ubiquitous) The system shall lay out pages for widths from 1280 px to 1920 px.
- REQ-UI-5 (Event-driven) WHEN the user changes a setting (language, refresh interval, NAV threshold, throttle), the system shall save it and apply it without restarting.

## 13. Component catalog (Storybook equivalent)
- REQ-CMP-1 (Ubiquitous) The system shall provide a component catalog that renders every shared UI component (price card, change badge, indicator chart, data grid, alert list, ETF tag, holding row, query editor, loading/empty/error panels) in isolation.
- REQ-CMP-2 (Ubiquitous) The catalog shall show each component in its states: loading, empty, error, up, down, unchanged, Stock and ETF.
- REQ-CMP-3 (Ubiquitous) The catalog shall render each component in zh-TW and en-US.
- REQ-CMP-4 (Ubiquitous) The catalog shall use fixed sample data only and shall not call providers.
- REQ-CMP-5 (State-driven) WHILE the app runs in Release configuration, the system shall hide the catalog page.
- REQ-CMP-6 (Ubiquitous) The system shall test each shared component with bUnit for its states in REQ-CMP-2.

## 14. Security and privacy
- REQ-SEC-1 (Ubiquitous) The system shall run as a desktop app (D-7) and shall not open any listening network port.
- REQ-SEC-2 (Ubiquitous) The system shall not send holdings, watchlist or queries to any external service; outgoing requests shall go only to the market-data providers in section 3.
- REQ-SEC-3 (Ubiquitous) The system shall not commit the user's workbook, database or real holdings to source control; `.gitignore` shall exclude them.
- REQ-SEC-4 (Ubiquitous) The system shall validate uploaded files by extension and size (default limit 10 MB) before parsing.

## 15. Testing
- REQ-TST-1 (Ubiquitous) Each requirement ID shall appear in the test name or XML doc comment that verifies it.
- REQ-TST-2 (Ubiquitous) Provider tests shall use recorded sample responses and shall not call live endpoints during `dotnet test`.
- REQ-TST-3 (Optional feature) WHERE end-to-end tests are added, the system shall drive the desktop window through WebView2 automation (for example Playwright over the WebView2 DevTools port, enabled in test builds only).

## Open decisions
None. O-1 to O-3 were resolved as D-6 to D-8.

## Out of scope
- Trading or order placement.
- Multi-user access or cloud sync.
- Mobile layout.

---

## 中文導讀與需求追溯現況（zh-TW）

- **繁體中文完整對照版**：請參閱 [docs/requirements-ears.zh-TW.md](requirements-ears.zh-TW.md)（本文件英文版為規格爭議時之最終權威來源，兩份文件的 `REQ-*` 編號一一對應）。
- **階段 6 需求追溯覆蓋狀態（`T-25`）**：透過 `pwsh tools/check-traceability.ps1` 統計，本文件第 1 ～ 15 節共包含 **125 條需求編號**，目前達成 **0 缺漏**：
  - **117 條**已由 `tests/` 四個測試專案的自動化單元測試／屬性測試（FsCheck）／bUnit UI 測試涵蓋（含 `/// <req>REQ-XXX-n</req>` 標記）。
  - **8 條**記錄於 [docs/manual-verification.md](manual-verification.md)（其中 `REQ-PLT-7`、`REQ-NFR-3`、`REQ-TST-1`、`REQ-UI-4` 為人工／建置工具驗證；`REQ-INS-7`、`REQ-QRY-13`、`REQ-STO-10`、`REQ-TST-3` 為選用或未來延後項目）。

