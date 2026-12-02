# 台股與 ETF 分析器（Taiwan Stock & ETF Analyzer）

以 **.NET 8** 打造的 Windows 桌面應用程式（WinForms + Blazor Hybrid），重構並擴充自傳統 WinForms 台股行情檢視器與單頁式 HTML 技術分析工具。整合台灣上市（TWSE）與上櫃（TPEx）個股及 ETF 行情、技術指標與波浪分析、三大法人籌碼、投資組合管理、Excel 持股匯入與 LINQ 查詢主控台，介面預設為繁體中文（`zh-TW`），並支援即時切換英文（`en-US`）。

> **免責聲明**：本專案所提供之行情、技術指標、波浪判讀、分析報告與試算結果僅供資訊參考，不構成任何投資建議。

---

## 目錄

- [相關設計與需求文件](#相關設計與需求文件)
- [目前實作狀態](#目前實作狀態)
- [環境需求、建置與測試](#環境需求建置與測試)
- [主要功能說明](#主要功能說明)
- [資料來源與備援機制](#資料來源與備援機制)
- [本機資料庫與檔案位置](#本機資料庫與檔案位置)
- [系統架構與 Blazor Hybrid 運作方式](#系統架構與-blazor-hybrid-運作方式)
- [授權條款](#授權條款)

---

## 相關設計與需求文件

- [docs/requirements-ears.zh-TW.md](docs/requirements-ears.zh-TW.md)：EARS 需求規格書（繁體中文）
- [docs/requirements-ears.md](docs/requirements-ears.md)：EARS 需求規格書（英文基準版）
- [docs/design.md](docs/design.md)：系統設計規格
- [docs/tasks.md](docs/tasks.md)：實作任務清單與驗收紀錄

---

## 目前實作狀態

依據 [docs/tasks.md](docs/tasks.md)，目前已完成 **T-01 ～ T-24**：

- **基礎建設與核心邏輯（T-01 ～ T-09）**：方案骨架、WinForms 內嵌 `BlazorWebView`、深色金融主題（紅漲綠跌）與中英文即時切換、領域模型與民國日期／商品分類解析、技術指標（MA 5/10/20/60、RSI、KD、MACD、布林通道）、23 條技術警示、五面向技術評分（0–100）、三大法人籌碼評等、Elliott 波浪判讀、六段式文字報告產生器、投資組合與損益計算。
- **資料層與背景更新（T-10 ～ T-16）**：EF Core + SQLite 儲存與損毀修復／線上備份、HTTPS 主機白名單與節流重試管線、ISIN／BWIBBU／日行情／休市日提供者、月歷史價格與 `TWSE/TPEx → Yahoo Finance` 備援鏈、MIS 即時報價、T86／TPEx 三大法人、ETF 預估淨值與折溢價、ClosedXML Excel（`.xlsx`）持股與資產歷史匯入、盤中背景即時更新（`MarketRefreshService` 與 `QuoteHub`）。
- **LINQ 查詢主控台（T-17 ～ T-19）**：Roslyn `CSharpScript` 執行引擎、語意安全封鎖清單、迴圈自動插入取消檢查與 10 秒逾時保護、10,000 列顯示上限、EF 無法轉譯時可一鍵改在記憶體執行、內建範例、查詢儲存／刪除、`.linq` 匯入匯出、CSV（UTF-8 BOM）與 JSON 匯出。
- **UI 頁面與元件（T-20 ～ T-24）**：共用元件庫與 Debug 專用元件目錄（`/catalog`）、個股／ETF 分析頁（8 個頁籤）、ETF 專區與排行榜、自選股與投資組合頁（手動新增、重新匯入差異預覽、總資產折線圖、未實現損益）、查詢主控台頁、本益比與殖利率頁、設定頁。
- **收尾與選用項目**：T-25（README 與需求追溯檢查）進行中；T-26（端對端測試）與 T-27（ETF 配息）列為選用項目。

---

## 環境需求、建置與測試

### 執行與開發環境

- **作業系統**：Windows 10 / Windows 11（專案目標框架為 `net8.0-windows`）
- **SDK**：.NET 8 SDK（版本鎖定於 `global.json`，基準 `8.0.428` 並設為 `latestFeature`）
- **執行期元件**：Microsoft Edge **WebView2 Runtime**（Windows 10 / 11 多已內建 Evergreen Runtime；若視窗啟動空白或無法開啟，請先確認已安裝 WebView2 Runtime）

### 建置、測試與啟動

```powershell
# 建置整個方案（Directory.Build.props 已開啟 Nullable 與 TreatWarningsAsErrors）
dotnet build TwStock.sln

# 執行全部離線單元與元件測試（預設不連線外部網站）
dotnet test TwStock.sln

# 啟動桌面應用程式
dotnet run --project src/TwStock.App
```

### 進階開發與驗證指令

- **使用個人 Excel 活頁簿驗證匯入器**（僅本機讀取，不會複製檔案進版本庫）：

  ```powershell
  $env:TWSTOCK_REAL_XLSX = 'C:\path\to\holdings.xlsx'
  dotnet test tests/TwStock.Infrastructure.Tests --filter Category=Local --logger "console;verbosity=detailed"
  $env:TWSTOCK_REAL_XLSX = $null
  ```

- **測試真實 TWSE / TPEx 端點並重新錄製測試樣本**：

  ```powershell
  $env:TWSTOCK_LIVE = '1'
  dotnet test tests/TwStock.Infrastructure.Tests --filter Category=Live
  $env:TWSTOCK_LIVE = $null

  pwsh ./tools/record-samples.ps1
  ```

- **驗證程式未開啟任何本機網路監聽埠（REQ-SEC-1）**：

  ```powershell
  .\tools\smoke-no-listen.ps1 -Exe .\src\TwStock.App\bin\Debug\net8.0-windows\TwStock.App.exe -Shot $env:TEMP\shot.png
  ```

- **新增 EF Core 資料庫移轉**（專案使用 `.config/dotnet-tools.json` 鎖定 `dotnet-ef` 版本）：

  ```powershell
  dotnet tool restore
  dotnet tool run dotnet-ef migrations add <MigrationName> --project src/TwStock.Infrastructure --output-dir Persistence/Migrations
  ```

---

## 主要功能說明

### 1. 個股與 ETF 分析（`/`、`/analysis/{Code?}`）
- 輸入股票代碼（如 `2330`、`0050`、`00679B`）或名稱即時搜尋建議，系統依商品清單自動判定上市（TWSE）或上櫃（TPEx），無須手動選擇市場。
- 支援日期範圍快捷鍵：**1 個月、3 個月、6 個月、12 個月**與**自訂起迄日**。
- **8 個分析頁籤**：
  1. **總覽**：價格走勢圖（收盤價、MA5/10/20/60、布林通道、前 20 日壓力／支撐線）與五面向技術分數（趨勢、RSI、KD、MACD、布林 %B，總分 0–100）。
  2. **技術指標表**：可排序與篩選的每日 OHLCV 及各項指標明細（由新到舊排列）。
  3. **KD**：KD(9,3,3) 雙線圖與 80／20 超買超賣基準線。
  4. **MACD**：MACD(12,26,9) 的 DIF、訊號線與柱狀體（OSC）。
  5. **波浪理論**：以收盤價 ZigZag 轉折點自動推演 1–5 浪與 A–B–C 修正浪、檢核經典波浪規則與可信度（固定標註為經驗法則、僅供參考）。
  6. **智能警示**：依 23 條技術規則評估多頭、空頭、注意與中性訊號，並標註高／中／低優先度。
  7. **籌碼面**：顯示外資、投信、自營商與三大法人合計買賣超（張／股）、連續買賣超天數與近 5／20 日籌碼評等。
  8. **報告**：純規則產生六節結構化分析報告（趨勢、動能、籌碼面、短線研判、操作建議、風險提醒），支援一鍵複製至剪貼簿。
- **ETF 專屬處理**：ETF（代碼 `00` 開頭或 ISIN 標示為 ETF）自動於基本面卡片隱藏本益比與 EPS 並顯示「不適用」。

### 2. ETF 專區（`/etf`）與排行榜（`/ranking`）
- **ETF 專區**：提供**市值型**（`0050`、`006208`）、**高股息**（`0056`、`00878`、`00919`、`00929`）與**債券型**（`00679B`、`00720B`）快速導覽；下表列出全部已上市櫃 ETF 的成交價、漲跌幅、成交量及預估淨值折溢價（超過設定門檻即標記 `⚠` 提醒）。
- **排行榜**：可依**成交量、漲幅、跌幅**排行前 50 名，並搭配**全部／個股／ETF** 與 **全部／上市（TWSE）／上櫃（TPEx）** 交叉篩選；點擊代碼可直接跳轉至分析頁。

### 3. 自選股（`/watchlist`）與投資組合（`/portfolio`）
- **自選股**：檢視追蹤標的之最新收盤價與漲跌，提供單筆移除與全部清空前之二次確認對話框。
- **投資組合**：
  - 總覽卡片顯示持股檔數（個股／ETF 分計）、有報價／無報價檔數、總市值與占比、當日損益及資料日期。
  - **手動新增持股**：支援以「張」或「股」為單位輸入，並可填寫平均成本以自動計算**未實現損益**與**報酬率**。
  - **Excel（`.xlsx`）匯入與重匯**：透過 ClosedXML 僅讀取儲存格 `CachedValue`（不重算 `GOOGLEFINANCE` 等公式），自動處理前導零警告與 `#N/A`／`#REF!` 等錯誤值；重新匯入時先顯示新增／移除／股數變動預覽，且**保留所有手動新增持股不被覆蓋**。若活頁簿同時包含「日期」與「資產」欄，會一併繪製**總資產走勢折線圖**。
  - **盤中即時報價**：於台股交易時段（台北時間交易日 `09:00–13:30`）依設定間隔（預設 30 秒，可調範圍 10 秒～10 分鐘）自動更新持股與自選股即時價。

### 4. LINQ 查詢主控台（`/query`）
- 內嵌 Roslyn C# 腳本引擎，可直接撰寫 LINQ 查詢或敘述區塊操作資料集：`Positions`、`Holdings`、`STOCKJSONs`、`Instruments`、`Prices`、`InstitutionalFlows`、`Watchlist`。
- **操作與安全保護**：
  - 支援 `F5`／`Ctrl+Enter` 執行、`Tab` 插入 4 個空白、即時中斷取消。
  - 靜態語意檢查封鎖 `System.IO`、`System.Net`、`System.Diagnostics`、`System.Reflection` 等敏感 API，並在所有迴圈自動注入 `CancellationToken` 檢查，搭配預設 **10 秒逾時**與 **10,000 列**顯示上限。
  - 支援「在記憶體中執行」切換；若 EF Core 無法將特定 LINQ 轉譯為 SQLite 查詢，會提示並提供一鍵改於記憶體執行。
  - 支援內建範例、查詢儲存／更新／刪除、`.linq` 檔案匯入／匯出（含 UTF-8 與 1 MB 上限檢查），以及查詢結果匯出為 **CSV（UTF-8 BOM，防試算表公式注入）** 與 **JSON**。

### 5. 本益比與殖利率（`/valuations`）與設定（`/settings`）
- **本益比與殖利率**：瀏覽並篩選 TWSE `BWIBBU_ALL` 全市場個股本益比、殖利率（%）與股價淨值比，支援手動觸發更新行情。
- **設定**：切換介面語言（繁體中文／English）、調整即時報價更新間隔、ETF 折溢價警示門檻、同一網站請求最短節流間隔（變更後立即生效無須重啟），以及執行執行中安全的 SQLite 線上備份。
- **元件目錄（`/catalog`，僅 Debug 建置）**：展示共用元件於各種資料狀態（正常、載入中、空白、錯誤、漲跌與標籤）下的外觀，供開發與 bUnit 測試對照使用。

---

## 資料來源與備援機制

所有 HTTP 請求均經由 `AllowedHostsHandler`（強制 HTTPS 且限定下列官方／指定主機白名單）、`Microsoft.Extensions.Http.Resilience`（暫時性錯誤指數退避重試與逾時控制）及 `ThrottlingHandler`（依主機自動節流，避免觸發交易所限流）：

| 資料類型 | 主要來源 | 備援 / 補充說明 |
|---|---|---|
| 上市／上櫃商品清單 | TWSE ISIN 清單（`strMode=2` / `strMode=4`） | MS950（Big5）編碼串流解析；每日最多更新一次 |
| 本益比／殖利率／淨值比 | TWSE OpenAPI `BWIBBU_ALL` | 僅含個股，不含 ETF |
| 每日收盤快照 | TWSE `STOCK_DAY_ALL`、TPEx `tpex_mainboard_quotes` | 含 ETF；用於排行榜與投資組合盤後計價 |
| 歷史日 K 線 | 上市：`TWSE STOCK_DAY`；上櫃：`TPEx tradingStock` | 缺漏月份依序自動退回 **Yahoo Finance Chart API**（`.TW` / `.TWO`）；僅抓取缺少月份，保留既有一切歷史資料 |
| 盤中即時報價 | TWSE MIS `getStockInfo.jsp` | 交易時段內每批 50 檔輪詢 |
| 三大法人買賣超 | TWSE `T86`、TPEx `dailyTrade` | 自動換算並彙整外資、投信、自營商淨買賣超（股） |
| ETF 預估淨值 | TWSE MIS `all_etf.txt` | 選用資料；若格式異常則安全回傳空值而不中斷流程 |
| 休市行事曆 | TWSE `holidaySchedule` | 判斷交易日與盤中輪詢時段 |

---

## 本機資料庫與檔案位置

應用程式不在本機開啟任何 HTTP/TCP 監聽埠，所有資料皆儲存於目前使用者的本機資料夾（`%LOCALAPPDATA%\TwStockEtfAnalyzer`）：

- **SQLite 資料庫**：`%LOCALAPPDATA%\TwStockEtfAnalyzer\app.db`
  - 啟動時自動套用 EF Core 移轉並啟用 WAL 模式。
  - 啟動前執行 `PRAGMA quick_check`；若檔案損毀，將自動提示並將舊檔保留為 `.corrupt-{時間}.db` 後重建新庫。
  - 設定頁提供線上備份功能（`SqliteConnection.BackupDatabase`），可直接於執行期間安全匯出備份檔。
- **WebView2 使用者資料**：`%LOCALAPPDATA%\TwStockEtfAnalyzer\WebView2`
- **執行紀錄檔**：`%LOCALAPPDATA%\TwStockEtfAnalyzer\logs\app-{date}.log`（自動保留 7 天；不記錄個人持股明細）

---

## 系統架構與 Blazor Hybrid 運作方式

### 專案相依拓撲

相依方向為 `App → UI / Infrastructure / Query → Core`；`TwStock.Core` 不相依任何外部套件或其他專案，`TwStock.UI` 僅透過 `Core` 介面存取資料，最終由 `TwStock.App` 於啟動時透過相依性注入（DI）組合。

```mermaid
flowchart TB
    subgraph Desktop["Windows 桌面處理程序（net8.0-windows）"]
        direction TB
        App["TwStock.App<br/>WinForms 外殼、DI 組合、<br/>啟動檢查（DatabaseStartup）、檔案對話框"]
        WV["BlazorWebView<br/>（WebView2 程序內虛擬主機，<br/>不開啟網路連接埠）"]
        UI["TwStock.UI<br/>Razor 類別庫：Routes、MainLayout、<br/>頁面、共用元件與多語系資源"]
        Query["TwStock.Query<br/>Roslyn C# LINQ 腳本引擎"]
        Infra["TwStock.Infrastructure<br/>TWSE/TPEx/Yahoo 資料提供者、HTTP 管線、<br/>EF Core + SQLite、Excel 匯入"]
        Core["TwStock.Core<br/>領域模型、技術指標、波浪、報告、<br/>投資組合計算、服務與介面"]
    end
    DB[("SQLite app.db<br/>(%LOCALAPPDATA%/TwStockEtfAnalyzer)")]
    Web["TWSE / TPEx / Yahoo<br/>HTTPS 端點"]
    XLSX[/"持股活頁簿 (.xlsx)"/]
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

### 各專案職責與套件管理

套件版本集中管理於 `Directory.Packages.props`，所有專案統一於 `Directory.Build.props` 啟用 `Nullable`、`ImplicitUsings`、`Deterministic` 與 `TreatWarningsAsErrors`：

| 專案 | SDK / 類型 | 主要相依套件 | 職責說明 |
|---|---|---|---|
| `TwStock.Core` | `Microsoft.NET.Sdk` | 無外部套件 | 純領域模型、指標計算、警示／評分、波浪理論、報告產生、投資組合試算、抽象介面 |
| `TwStock.Infrastructure` | `Microsoft.NET.Sdk` | EF Core Sqlite、Http.Resilience、ClosedXML、Encoding.CodePages | 資料提供者解析、HTTP 節流重試管線、SQLite 儲存庫與移轉、Excel 匯入、背景更新 |
| `TwStock.Query` | `Microsoft.NET.Sdk` | Roslyn `Microsoft.CodeAnalysis.CSharp.Scripting` | LINQ 腳本編譯、語意安全檢查、迴圈取消改寫、結果表格化與匯出 |
| `TwStock.UI` | `Microsoft.NET.Sdk.Razor` | AspNetCore.Components.Web、Extensions.Localization | Blazor 頁面與元件、`theme.css`、打包式 Chart.js、中英文 `.resx` 資源 |
| `TwStock.App` | `Microsoft.NET.Sdk.Razor` | Components.WebView.WindowsForms、Extensions.Hosting | WinForms `MainForm`、Generic Host 組態、資料庫啟動作業、原生檔案對話框 |
| `tests/*.Tests` | 對應 4 個測試專案 | xUnit、bUnit | 離線單元測試、錄製樣本解析測試、SQLite 記憶體測試、UI 元件與語系測試 |

### Blazor Hybrid 運作重點

- **同程序執行與無連接埠設計**：`MainForm` 僅包含一個填滿視窗的 `BlazorWebView`（`HostPage = wwwroot/index.html`，掛載 `Routes` 至 `#app`）。Razor 元件與背景服務執行於同一個 .NET 程序中，透過 DI 直接呼叫核心服務，不需額外架設本機 Web Server。
- **離線靜態資源**：圖表使用內建打包於 `TwStock.UI/wwwroot/lib/` 的 **Chart.js** 與 **chartjs-plugin-annotation**（不從外部 CDN 載入），透過 `ChartInterop` 呼叫 `chartInterop.js`。
- **JS Interop 範圍**：全程式僅三處使用 JS Interop——Chart.js 圖表渲染更新、查詢主控台快捷鍵偵測（`query.js` 呼叫 `[JSInvokable] RunFromShortcut`），以及報告頁面複製文字到剪貼簿。
- **即時多語系切換**：`CultureState` 更新應用程式預設語系並通知 `MainLayout` 透過 `@key` 重建元件樹，讓所有頁面文字即時由 `SharedResource.zh-TW.resx` 與 `SharedResource.resx` 切換，無須重新啟動程式。

---

## 授權條款

本專案採用 **MIT License** 授權，詳情請見 [LICENSE](LICENSE)。
