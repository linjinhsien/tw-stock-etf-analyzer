# 台股與 ETF 分析器 / Taiwan Stock & ETF Analyzer

> **繁體中文（zh-TW）與 English 雙語技術文件**  
> 快速導覽：[繁體中文完整指南（架構圖解 × 核心原理解析）](#-繁體中文技術指南zh-tw) ｜ [English Documentation (Original + Architecture Guide)](#-english-documentation)

A modern **.NET 8** WinForms + Blazor Hybrid desktop rewrite of a WinForms TWSE grid viewer and a single-file HTML stock analyzer. It adds Taiwan ETF support, technical & Elliott Wave analysis, institutional chip tracking, a LINQPad-style Roslyn query console, SQLite storage, and Excel portfolio import—with a **zh-TW** UI by default and instant **en-US** switching.

本專案是一個以 **.NET 8** 重構的 **WinForms + Blazor Hybrid** 桌面應用程式，將原本分離的「WinForms 台股行情表格檢視器」與「單頁式 HTML 技術分析工具」整併為單一桌面程式，並加入台灣 ETF 專區、技術評分與波浪理論、三大法人籌碼、LINQPad 風格 Roslyn 查詢主控台、SQLite 持久化儲存與 Excel 持股匯入。介面預設為繁體中文（`zh-TW`），支援免重啟即時切換英文（`en-US`）。

> **免責聲明 / Disclaimer**：本專案僅供資訊參考，不構成任何投資建議。 / *This project is for information only and is not investment advice.*

---

## 文件索引 / Documents

| 文件 / Document | 說明 / Description |
|---|---|
| [docs/requirements-ears.zh-TW.md](docs/requirements-ears.zh-TW.md) | EARS 需求規格書（繁體中文） |
| [docs/requirements-ears.md](docs/requirements-ears.md) | EARS requirements (English, authoritative) |
| [docs/design.md](docs/design.md) | 系統設計規格（架構、資料來源、SQLite、指標公式、安全機制） |
| [docs/tasks.md](docs/tasks.md) | 實作任務清單與驗收紀錄（T-01 ～ T-27） |

---

# 🇹🇼 繁體中文技術指南（zh-TW）

> 本節採用技術筆記導讀風格，透過 **ASCII 圖解** 拆解「為什麼這樣設計」與「資料如何在各層之間流動」，幫助你快速掌握整個方案的脈絡、上手建置與除錯。

## 1. 為什麼是 Blazor Hybrid？從執行程序模型看懂整體架構

很多人第一眼看到 `TwStock.App`（WinForms）搭配 `TwStock.UI`（Razor / Blazor）會好奇：「這到底有沒有開一個本機 Web Server？」

答案是：**沒有。整個程式只是一個 Windows 桌面程序，沒有任何監聽的 TCP/HTTP 連接埠（`REQ-SEC-1`）。**

`BlazorWebView` 透過 Windows 的 Edge **WebView2** 控制項，在程序內部以虛擬主機提供 HTML/CSS/JS 與 Razor 元件輸出；UI 點擊事件直接透過同一個 DI 容器呼叫 C# 領域服務，完全省去序列化與本機 HTTP API 往返：

```text
+=============================================================================+
|  Windows 桌面處理程序：TwStock.App.exe (net8.0-windows, WinForms)             |
|                                                                             |
|  +-----------------------------------------------------------------------+  |
|  | MainForm (WinForms Form, 深色背景防白閃)                               |  |
|  |  +-----------------------------------------------------------------+  |  |
|  |  | BlazorWebView (WebView2 控制項, Dock = Fill, 無對外監聽埠)        |  |  |
|  |  |   HostPage: wwwroot/index.html  -->  RootComponent: Routes      |  |  |
|  |  |   靜態資源: _content/TwStock.UI/{theme.css, chart.umd.js, ...}  |  |  |
|  |  +-----------------------------------------------------------------+  |  |
|  +----------------------------------+------------------------------------+  |
|                                     | 同程序 DI 直接呼叫 (零 HTTP API 往返)  |
|                                     v                                       |
|  +-----------------------------------------------------------------------+  |
|  | TwStock.UI (Razor Class Library)                                      |  |
|  |   Routes -> MainLayout (@key=Culture) -> 8 個頁面 + Debug /catalog     |  |
|  +-----------------+-----------------------------------+-----------------+  |
|                    | @inject                           | @inject            |
|                    v                                   v                    |
|  +-----------------------------------+  +--------------------------------+  |
|  | TwStock.Core (純領域邏輯, 零外部套件) |  | TwStock.Query (Roslyn 腳本引擎) |  |
|  |   Models / Analysis / Portfolio   |  |   QuerySafety / LoopRewriter   |  |
|  |   Reports / Services / Interfaces |  |   ResultExporter (CSV/JSON)    |  |
|  +-----------------+-----------------+  +----------------+---------------+  |
|                    ^                                     |                  |
|                    | 實作 Core 抽象介面                   | IQueryDataSource |
|  +-----------------+-------------------------------------+---------------+  |
|  | TwStock.Infrastructure                                                |  |
|  |   Providers (TWSE/TPEx/MIS/Yahoo) | EF Core + SQLite | ClosedXML      |  |
|  +---------+----------------------------------+-------------------+------+  |
+============|==================================|===================|=========+
             | HTTPS 白名單 + 節流/重試          | WAL 模式          | 只讀快取值
             v                                  v                   v
     [TWSE / TPEx / Yahoo]              [SQLite app.db]      [holdings.xlsx]
```

### 為什麼這樣分層？（依賴反轉的好處）

```text
  TwStock.App ──┬──> TwStock.UI ──────────┬──> TwStock.Core (不參考任何外部套件)
                ├──> TwStock.Query ───────┘
                └──> TwStock.Infrastructure ──> TwStock.Core
```

- **`TwStock.Core` 是乾淨的領域核心**：不依賴 EF Core、不依賴 HTTP、也不依賴 Windows Forms。所有技術指標、波浪判讀、技術分數、投資組合估值、歷史價格備援演算法都能在毫秒內跑完純記憶體單元測試。
- **`TwStock.UI` 看不到 `Infrastructure`**：Razor 頁面只透過 `IAnalysisService`、`IPriceRepository`、`IMarketDataRefresher` 等 Core 介面運作，所以 bUnit UI 測試可以輕鬆注入假資料，不用起資料庫或連外網。
- **`TwStock.App` 是唯一知道「桌面環境」的地方**：負責組合 DI、在視窗出現前跑 `DatabaseStartup` 檢查 SQLite 完整性，並透過 `WinFormsFileDialogService` 實作 `IFileDialogService`（因為程序內沒有 HTTP 下載端點，匯出 `.csv`/`.json`/`.linq` 必須叫出原生的 `SaveFileDialog`）。

---

## 2. 專案現況與實作進度

目前依照 [docs/tasks.md](docs/tasks.md) 的規劃進度如下：

| 階段 | 任務範圍 | 狀態 | 重點成果 |
|---|---|---|---|
| **階段 1：骨架** | T-01 ～ T-03 | ✅ 完成 | `.NET 8` 方案結構、`Directory.Build.props` 嚴格檢查、WinForms + `BlazorWebView`、深色主題、`zh-TW` / `en-US` 即時切換 |
| **階段 2：Core** | T-04 ～ T-09 | ✅ 完成 | 民國日期、ETF 分類、MA/RSI/KD/MACD/BB、23 條警示、5 大技術評分、籌碼評等、Elliott 波浪、6 段式報告、投資組合估值與差異 |
| **階段 3：Infrastructure** | T-10 ～ T-16 | ✅ 完成 | EF Core SQLite（含批次 Upsert、損毀備份重建、線上備份）、HTTP 白名單/重試/節流、TWSE/TPEx/Yahoo/MIS 提供者、Excel 匯入、盤中背景更新 |
| **階段 4：查詢主控台** | T-17 ～ T-19 | ✅ 完成 | Roslyn C# LINQ 執行器、AST 語意安全檢查、迴圈取消改寫、10 秒逾時、EF 轉譯失敗回退記憶體執行、`.linq`/CSV/JSON 匯出 |
| **階段 5：介面** | T-20 ～ T-24 | ✅ 完成 | 共用元件與 `/catalog`（僅 Debug）、分析頁 8 頁籤、ETF 專區、排行榜、自選股、投資組合、查詢主控台、本益比表、設定頁 |
| **階段 6：收尾** | T-25 ～ T-27 | ⏳ 進行中 | T-25 文件與需求追溯進行中；T-26（E2E 測試）與 T-27（ETF 配息 `IEtfDividendProvider`）為選用任務 |

---

## 3. 環境需求、建置與測試實戰

### 必備環境
1. **Windows 10 / Windows 11**：專案目標為 `net8.0-windows`（`UseWindowsForms = true`）。
2. **.NET 8 SDK**：版本由 `global.json` 鎖定於 `8.0.428`（`rollForward: latestFeature`）。
3. **Microsoft Edge WebView2 Runtime**：Windows 10/11 通常已預載 Evergreen Runtime；若啟動後視窗呈現全黑/空白，請先確認系統已安裝 WebView2 Runtime。

### 常用指令一覽

```powershell
# 1. 建置整個方案（已開啟 Nullable=enable 與 TreatWarningsAsErrors=true）
dotnet build TwStock.sln

# 2. 執行所有離線測試（核心演算法、錄製樣本解析、記憶體 SQLite、Roslyn 安全檢查、bUnit UI）
dotnet test TwStock.sln

# 3. 啟動桌面應用程式
dotnet run --project src/TwStock.App
```

### 進階驗證與維護腳本（`tools/`）

```powershell
# A. 用自己的真實 Excel 活頁簿測試匯入器（只在本機讀取，絕對不會複製到 repo 內）
$env:TWSTOCK_REAL_XLSX = 'C:\path\to\holdings.xlsx'
dotnet test tests/TwStock.Infrastructure.Tests --filter Category=Local --logger "console;verbosity=detailed"
$env:TWSTOCK_REAL_XLSX = $null

# B. 連線真實 TWSE / TPEx 伺服器進行 Live 測試，並重新錄製 TestData 樣本
$env:TWSTOCK_LIVE = '1'
dotnet test tests/TwStock.Infrastructure.Tests --filter Category=Live
$env:TWSTOCK_LIVE = $null
pwsh ./tools/record-samples.ps1

# C. 驗證 REQ-SEC-1：啟動桌面程式並檢查整個程序樹（含 msedgewebview2.exe）沒有開啟任何 TCP/UDP 監聽埠
.\tools\smoke-no-listen.ps1 -Exe .\src\TwStock.App\bin\Debug\net8.0-windows\TwStock.App.exe -Shot $env:TEMP\shot.png

# D. 更新 SQLite EF Core 資料庫結構（使用 .config/dotnet-tools.json 鎖定的 dotnet-ef）
dotnet tool restore
dotnet tool run dotnet-ef migrations add <MigrationName> --project src/TwStock.Infrastructure --output-dir Persistence/Migrations
```

---

## 4. 核心機制圖解（ASCII Plots & Pipelines）

### 4.1 HTTP 安全與節流管線（為什麼不會被交易所封鎖？）

台股爬蟲最怕兩件事：**打太快被交易所鎖 IP**、以及**程式不小心連到不信任的網址**。因此 `AddTwStockHttp` 在每個具名 `HttpClient` 上依序串接三道防線：

```text
  Provider 請求
       |
       v
  [1. AllowedHostsHandler]  --> 只放行 HTTPS 且主機屬於白名單的請求：
       |                        openapi.twse.com.tw / www.twse.com.tw / isin.twse.com.tw
       |                        mis.twse.com.tw / www.tpex.org.tw / query1.finance.yahoo.com
       v                        (其他網址在送出封包前直接拒絕並寫入 Log)
  [2. ResilienceHandler]    --> 針對 5xx / 408 / 429 / Timeout 自動重試 3 次（指數退避 + 抖動）
       |                        單次逾時 15 秒、總逾時 60 秒；4xx 錯誤不重試
       v
  [3. ThrottlingHandler]    --> 故意放在重試層「裡面」，確保連重試都會被節流！
       |                        twse.com.tw >= 2 秒 | tpex.org.tw >= 1 秒 | 其他 >= 0.5 秒
       v
   外部 HTTPS 伺服器
```

### 4.2 歷史日 K 線備援鏈與缺漏月補齊（`PriceHistoryService`）

使用者切換 1 個月、3 個月、6 個月或 12 個月時，程式不會每次都把全部月份重抓一遍，而是依照「**先查庫 → 算缺日 → 多路備援**」的流程運作：

```text
  查詢區間 [From .. To]
       |
       v
  計算預期交易日 (扣除週末 + TwseHolidayProvider 休市日；今日需台北時間 >= 14:30)
       |
       v
  比對 SQLite DailyPrices 已存日期 ──> 找出「仍有缺日」的月份
       |
       +--> (若缺少 > 1 個月) 先嘗試 YahooChartProvider 一次抓完整區間（省去逐月請求）
       |
       +--> 仍缺少的月份，逐月依市場優先順序嘗試：
              上市 (TWSE): [1] TWSE STOCK_DAY  --失敗--> [2] Yahoo Finance (.TW)
              上櫃 (TPEx): [1] TPEx tradingStock --失敗--> [2] Yahoo Finance (.TWO)
                                                               |
       +<-- (任一成功即寫入 SQLite Upsert + 更新 FetchLog) <----+
       |    (全部失敗也不清空既有資料，回傳已存歷史 + 警告訊息)
       v
  回傳合併後的完整 DailyPrice[] 與資料來源標記 (Sources)
```

> **細節差異提醒**：TWSE `STOCK_DAY` 的成交量包含零股、盤後定價與鉅額交易；TPEx `tradingStock` 原始欄位為「張」，解析時已自動乘以 `1,000` 換算為「股」；Yahoo Finance 為純普通交易量且浮點價四捨五入至小數 2 位。

### 4.3 技術分析、五面向評分與波浪理論（`TwStock.Core.Analysis`）

所有分析函式皆為**純函式（Pure Functions）**，輸入 `PriceSeries`，輸出等長陣列，歷史筆數不足的位置以 `null` 表示，不會拿零值硬湊：

```text
  PriceSeries (Dates, Highs, Lows, Closes, Volumes)
       |
       +---> 技術指標計算 (IndicatorCalculator)
       |       MA5/10/20/60 | RSI(14, Wilder) | KD(9,3,3) | MACD(12,26,9, OSC=DIF-MACD) | BB(20,2)
       |
       +---> 技術評分 (TechnicalScore: 0 ~ 100 分，5 大面向各 0~20 分；資料不足給中性 10 分)
       |       [趨勢 20] + [RSI 20] + [KD 20] + [MACD 20] + [布林 %B 20]
       |         └─> 90+: 極度偏多 | 70~89: 偏多 | 31~69: 中性 | 11~30: 偏空 | <=10: 極度偏空
       |
       +---> 智能警示 (AlertEngine: 23 條規則，含均線交叉、突破壓力、量增價漲、KD/RSI/MACD/BB)
       |
       +---> 波浪理論 (ElliottWave: 取近 120 筆、最少 30 筆)
               收盤價 ZigZag (預設 5% 反轉確認) -> 取近 9 個高低轉折點 (8 段波浪)
               -> 對齊 1-2-3-4-5-A-B-C 循環並檢驗三大鐵律：
                  (1) 浪2不破浪1起點 (2) 浪3非1/3/5中最短 (3) 浪4低點不重疊浪1高點
               -> 固定標記 IsHeuristic=true，UI 強制顯示「經驗法則、僅供參考」
```

#### 波浪判讀 ASCII 示意（上升推動浪 1-2-3-4-5 與修正浪 A-B-C）

```text
  價格
   ^             (5) 高點
   |              /\
   |       (3)   /  \    (B)
   |        /\  /    \   /\
   |   (1) /  \/(4)   \ /  \
   |    /\/            V    \
   |   /  (2)         (A)    \ (C)
   +--------------------------------> 時間
      起點   (浪2 > 起點, 浪4 > 浪1頂)
```

### 4.4 盤中即時行情與投資組合計價流程

```text
  MarketRefreshService (BackgroundService)
    ├─ 啟動時 & 每日換日後：更新 ISIN 商品清單 + BWIBBU_ALL + STOCK_DAY_ALL + tpex_mainboard_quotes
    └─ 交易日 09:00 ~ 13:30 (台北時間)：依設定間隔 (預設 30s) 輪詢
          │
          ▼
     IntradayQuoteUpdater.PollAsync()
       收集目標 = [持股] ∪ [自選股] ∪ [頁面追蹤代碼]
       ──> 呼叫 TWSE MIS (每批 50 檔) ──> 推送變動到 QuoteHub
                                               │
                                               ▼
     PortfolioService 合併計價 (當 MIS 報價日 >= 收盤價日時覆蓋為即時價)
       ├─ 無報價者列入 Unpriced，不計入總市值與權重
       ├─ 未實現損益 = (現價 - 平均成本) × 股數
       └─ Excel (.xlsx) 重新匯入只讀取 CachedValue（不觸發 GOOGLEFINANCE），且永遠保留 Source=Manual 手動持股
```

### 4.5 Roslyn LINQ 查詢主控台安全與執行管線（`TwStock.Query`）

在桌面程式內直接編譯並執行使用者輸入的 C# LINQ 程式碼，必須防呆與防惡意呼叫：

```text
  使用者輸入 C# 運算式或陳述式 (可用 Globals: Positions, Holdings, STOCKJSONs, Instruments, Prices, InstitutionalFlows, Watchlist)
       |
       v
  [1] 初次 Roslyn 編譯 (AllowUnsafe = false；有語法錯誤直接回報 1 起算之行/欄號)
       |
       v
  [2] QuerySafety 語意模型掃描 (SemanticModel)
       |   封鎖 System.IO / System.Net / System.Diagnostics / System.Reflection / System.Threading /
       |   Environment / Activator / Type / GetType() / #r / #load / dynamic
       v
  [3] LoopCancellationRewriter 改寫 AST
       |   自動在所有 for / foreach / while / do 迴圈開頭插入：__ct.ThrowIfCancellationRequested();
       v
  [4] 背景執行 (逾時上限 10 秒)
       |   一般模式：IQueryable 直接轉譯為 SQLite SQL 執行
       |   若出現 EF "could not be translated" --> 提示「改在記憶體中執行」一鍵重跑
       v
  [5] ResultTableBuilder 物化結果
       └─ 最多顯示 10,000 列 (計數上限 1,000,000)，支援排序與匯出 CSV (含 UTF-8 BOM + 防公式注入) / JSON / .linq
```

### 4.6 為什麼切換語言能免重啟即時更新？（`CultureState` 的陷阱與解法）

在 WinForms + `BlazorWebView` 中，按鈕點擊是由 WinForms `ExecutionContext.Run` 觸發的，非同步結束後 Thread 的 `CurrentCulture` 會被還原。若只設定 `CultureInfo.CurrentCulture`，會出現「切換英文後，點一下別的按鈕又跳回中文」的 Bug。

```text
  點擊切換語言 (zh-TW <-> en-US)
       |
       v
  CultureState.Set(culture)
    ├─ 修改行程層級：CultureInfo.DefaultThreadCurrentCulture & DefaultThreadCurrentUICulture
    ├─ 寫入 SQLite Settings（下次開啟自動套用）
    └─ 觸發 Changed 事件 ──> MainLayout 以 @key="Culture.Current.Name" 整棵重建元件樹
                               └─ 所有頁面文字立即由 .resx 重新載入（缺鍵自動回退 en-US 並記錄）
```

---

## 5. 頁面與功能導覽

| 路由 | 頁面名稱 | 核心功能 |
|---|---|---|
| `/`、`/analysis/{Code?}` | **個股分析** | 代碼／名稱搜尋自動判別上市櫃、日期區間（1M/3M/6M/12M/自訂）、8 大頁籤（總覽與技術分數、指標明細表、KD、MACD、波浪理論、智能警示、籌碼面、報告複製）、ETF 自動隱藏本益比／EPS |
| `/etf` | **ETF 專區** | 市值型（`0050`、`006208`）、高股息（`0056`、`00878`、`00919`、`00929`）、債券型（`00679B`、`00720B`）快速導覽；全市場 ETF 清單與預估淨值折溢價門檻警示（`⚠`） |
| `/ranking` | **排行榜** | 成交量／漲幅／跌幅 Top 50，支援「全部／個股／ETF」與「全部／上市／上櫃」篩選，點擊代碼直達分析頁 |
| `/watchlist` | **自選股** | 追蹤標的最新報價與漲跌，移除單筆或全部清空前跳出內嵌確認對話框 |
| `/portfolio` | **投資組合** | 總市值、個股／ETF 占比、當日損益、盤中即時狀態、可排序持股表、未實現損益表、手動新增（張／股與平均成本）、Excel 匯入差異預覽、總資產歷史折線圖 |
| `/query` | **查詢主控台** | 6 組內建範例、`F5`/`Ctrl+Enter` 執行、`Tab` 縮排、儲存／另存／刪除查詢、`.linq` 匯入匯出、CSV（UTF-8 BOM）／JSON 匯出 |
| `/valuations` | **本益比與殖利率** | TWSE `BWIBBU_ALL` 個股本益比、殖利率（%）、股價淨值比篩選與排序 |
| `/settings` | **設定** | 語言切換、即時更新秒數（5–3600）、ETF 折溢價警示門檻、主機節流秒數（皆即時生效），以及 SQLite 執行中線上備份 |
| `/catalog` | **元件目錄** | **僅於 Debug 建置註冊**，以固定 `SampleData` 展示各共用元件與狀態，與 bUnit 測試共用同一份樣本 |

---

## 6. 本機資料儲存與記錄檔路徑

所有執行期檔案統一存放於使用者目錄下的 `%LOCALAPPDATA%\TwStockEtfAnalyzer\`：

- **SQLite 資料庫**：`app.db`（WAL 模式；啟動時執行 `PRAGMA quick_check` 並自動套用 EF Core 移轉；若損毀會將舊檔保留為 `app.corrupt-{時間}.db` 後重建）
- **WebView2 快取設定檔**：`WebView2\`（避免安裝目錄唯讀導致無法啟動）
- **應用程式記錄檔**：`logs\app-{date}.log`（保留 7 天；嚴格不記錄個人持股明細）

---

# 🇺🇸 English Documentation

> This section preserves the complete original English README and supplements it with the same architectural context.

A modern .NET 8 rewrite of a WinForms TWSE grid viewer and a single-file HTML stock analyzer. It adds Taiwan ETF support, a LINQPad-style query console, SQLite storage and portfolio import, with a zh-TW UI by default.

## Documents
- [docs/requirements-ears.md](docs/requirements-ears.md): EARS requirements (English, authoritative)
- [docs/requirements-ears.zh-TW.md](docs/requirements-ears.zh-TW.md): EARS 需求（繁體中文）
- [docs/design.md](docs/design.md): 設計規格
- [docs/tasks.md](docs/tasks.md): 實作任務

Status: T-01 to T-24 done (solution skeleton, WinForms window hosting Blazor, dark theme, navigation, zh-TW/en-US switching, domain models and parsing, technical indicators, alerts, technical score, chip rating, Elliott wave, analysis report, portfolio calculations, SQLite storage, HTTP pipeline, instrument/valuation/quote/holiday providers, price history with TWSE/TPEx → Yahoo fallback, realtime quotes, institutional flows, ETF NAV, Excel holdings import, background refresh with intraday quotes every 30 s during the session, Roslyn LINQ query console with API blocking, loop cancellation and a 10-second limit, shared components, query export to CSV with BOM and JSON, saved queries, .linq import/export, Analysis page with 8 tabs, ETF & Ranking pages, Watchlist & Portfolio pages with manual entry/import diff/asset chart/P&L, Query console page, Valuations BWIBBU table, and Settings/Backup page). Next: T-25 (README and requirement traceability check), plus optional T-26 (E2E tests) and T-27 (ETF dividends).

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

```text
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

### Data & Query Pipelines (ASCII Overview)

```text
[Price History Fallback Chain]
  SQLite DailyPrices (fetch only missing months on trading days after 14:30 Taipei time)
    ├─ Missing > 1 month ──> YahooChartProvider (range fetch)
    └─ Remaining months  ──> TWSE STOCK_DAY / TPEx tradingStock ──(fail)──> YahooChartProvider

[HTTP Resilience & Safety Pipeline]
  AllowedHostsHandler (HTTPS + 6-host allowlist)
    ──> AddStandardResilienceHandler (3x exp backoff, 15s attempt / 60s total)
    ──> ThrottlingHandler (inside retry: twse.com.tw 2s, tpex.org.tw 1s, others 0.5s)

[Roslyn Query Pipeline]
  User C# / LINQ ──> Compile ──> QuerySafety (block IO/Net/Reflection/Diagnostics)
    ──> LoopCancellationRewriter (inject __ct check) ──> 10s Timeout Run (EF SQL or In-Memory fallback)
    ──> Materialize (10,000 rows max) ──> CSV (UTF-8 BOM) / JSON / .linq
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

---

## License
MIT. See [LICENSE](LICENSE).

This project is for information only and is not investment advice.
