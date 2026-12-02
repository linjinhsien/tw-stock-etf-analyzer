# 台股與 ETF 分析器 / Taiwan Stock & ETF Analyzer

> **繁體中文（zh-TW）與 English 雙語技術文件**  
> 快速導覽：[繁體中文完整指南（架構圖解 × 核心原理解析）](#-繁體中文技術指南zh-tw) ｜ [English Documentation (Original + Architecture Guide)](#-english-documentation)

A modern **.NET 8** WinForms + Blazor Hybrid desktop rewrite of a WinForms TWSE grid viewer and a single-file HTML stock analyzer. It adds Taiwan ETF support, technical & Elliott Wave analysis, institutional chip tracking, a LINQPad-style Roslyn query console, SQLite storage, and Excel portfolio import—with a **zh-TW** UI by default and instant **en-US** switching.

本專案是一個以 **.NET 8** 重構的 **WinForms + Blazor Hybrid** 桌面應用程式，將原本分離的「WinForms 台股行情表格檢視器」與「單頁式 HTML 技術分析工具」整併為單一桌面程式，並加入台灣 ETF 專區、技術評分與波浪理論、三大法人籌碼、LINQPad 風格 Roslyn 查詢主控台、SQLite 持久化儲存與 Excel 持股匯入。介面預設為繁體中文（`zh-TW`），支援免重啟即時切換英文（`en-US`）。

> **免責聲明 / Disclaimer**：本專案僅供資訊參考，不構成任何投資建議。 / *This project is for information only and is not investment advice.*

---

## 文件索引 / Documents

### `docs/` 規格與專案文件
| 文件 / Document | 說明 / Description |
|---|---|
| [docs/requirements-ears.zh-TW.md](docs/requirements-ears.zh-TW.md) | EARS 需求規格書（繁體中文） |
| [docs/requirements-ears.md](docs/requirements-ears.md) | EARS requirements (English, authoritative, 125 `REQ-*` IDs) |
| [docs/design.md](docs/design.md) | 系統設計規格（架構、資料來源、SQLite、指標公式、安全機制） |
| [docs/tasks.md](docs/tasks.md) | 實作任務清單與驗收紀錄（T-01 ～ T-27） |
| [docs/kiro-usage.md](docs/kiro-usage.md) | 如何使用 Kiro（steering、specs、hooks、agents、屬性測試）/ How Kiro is used |
| [docs/manual-verification.md](docs/manual-verification.md) | 需求追溯：手動驗證與延後項目 / Manual and deferred requirements (`T-25`) |
| [docs/submission.md](docs/submission.md) | Kiroween 2026 投稿準備（Resurrection）/ Submission notes |

### `.kiro/` 指引、規格、Hooks、Agents 與 `tools/` 腳本
| 類別 / Category | 檔案超連結 / File Links |
|---|---|
| **Steering（常駐載入）** | [`product.md`](.kiro/steering/product.md) ｜ [`structure.md`](.kiro/steering/structure.md) ｜ [`tech.md`](.kiro/steering/tech.md) |
| **Steering（檔案比對）** | [`core-purity.md`](.kiro/steering/core-purity.md) ｜ [`localization.md`](.kiro/steering/localization.md) ｜ [`testing.md`](.kiro/steering/testing.md) |
| **Specs（專題規格）** | [`.kiro/specs/README.md`](.kiro/specs/README.md) ｜ [`requirement-traceability`](.kiro/specs/requirement-traceability/requirements.md) ｜ [`property-based-testing`](.kiro/specs/property-based-testing/requirements.md) ｜ [`etf-dividends`](.kiro/specs/etf-dividends/requirements.md) |
| **Hooks（事件掛鉤）** | [`core-purity-guard`](.kiro/hooks/core-purity-guard.kiro.hook) ｜ [`localization-keys`](.kiro/hooks/localization-keys.kiro.hook) ｜ [`private-data-guard`](.kiro/hooks/private-data-guard.kiro.hook) ｜ [`trace-on-test-save`](.kiro/hooks/trace-on-test-save.kiro.hook) ｜ [`task-gate`](.kiro/hooks/task-gate.kiro.hook) |
| **Agents（自訂代理）** | [`twstock-reviewer.json`](.kiro/agents/twstock-reviewer.json) ｜ [`property-test-writer.json`](.kiro/agents/property-test-writer.json) |
| **Tools（驗證腳本）** | [`check-traceability.ps1`](tools/check-traceability.ps1) ｜ [`task-gate.ps1`](tools/task-gate.ps1) ｜ [`mutation-check.ps1`](tools/mutation-check.ps1) ｜ [`smoke-no-listen.ps1`](tools/smoke-no-listen.ps1) ｜ [`record-samples.ps1`](tools/record-samples.ps1) ｜ [`ta-reference.ps1`](tools/ta-reference.ps1) ｜ [`add-resources.ps1`](tools/add-resources.ps1) |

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

目前依照 [docs/tasks.md](docs/tasks.md) 與 [docs/kiro-usage.md](docs/kiro-usage.md) 的實作與驗證進度如下：

| 階段 | 任務範圍 | 狀態 | 重點成果 |
|---|---|---|---|
| **階段 1：骨架** | T-01 ～ T-03 | ✅ 完成 | `.NET 8` 方案結構、`Directory.Build.props` 嚴格檢查、WinForms + `BlazorWebView`、深色主題、`zh-TW` / `en-US` 即時切換 |
| **階段 2：Core** | T-04 ～ T-09 | ✅ 完成 | 民國日期、ETF 分類、MA/RSI/KD/MACD/BB、23 條警示、5 大技術評分、籌碼評等、Elliott 波浪、6 段式報告、投資組合估值與差異 |
| **階段 3：Infrastructure** | T-10 ～ T-16 | ✅ 完成 | EF Core SQLite（含批次 Upsert、損毀備份重建、線上備份）、HTTP 白名單/重試/節流、TWSE/TPEx/Yahoo/MIS 提供者、Excel 匯入、盤中背景更新 |
| **階段 4：查詢主控台** | T-17 ～ T-19 | ✅ 完成 | Roslyn C# LINQ 執行器、AST 語意安全檢查、迴圈取消改寫、10 秒逾時、EF 轉譯失敗回退記憶體執行、`.linq`/CSV/JSON 匯出 |
| **階段 5：介面** | T-20 ～ T-24 | ✅ 完成 | 共用元件與 `/catalog`（僅 Debug）、分析頁 8 頁籤、ETF 專區、排行榜、自選股、投資組合、查詢主控台、本益比表、設定頁 |
| **階段 6：收尾（T-25）** | T-25 需求追溯與屬性測試 | ✅ 完成 | [`tools/check-traceability.ps1`](tools/check-traceability.ps1) 驗證 **125 條 EARS 需求 0 缺漏**（117 條測試覆蓋 + 8 條人工／延後追蹤）；Core 14 條 **FsCheck 屬性測試**（[`tools/mutation-check.ps1`](tools/mutation-check.ps1) `4/4` 變異殺死，並修復 `RsiMethod.Simple` 精度 bug 與 ISIN Big5 樣本） |
| **階段 6：選用項目** | T-26、T-27、`REQ-UI-4` | 📋 選用 / 待紀錄 | `REQ-UI-4`（1280–1920 px 手動縮放檢查）待補實測紀錄；`T-26`（WebView2 E2E）與 `T-27`（ETF 配息，已於 [`.kiro/specs/etf-dividends/`](.kiro/specs/etf-dividends/requirements.md) 規劃）為選用任務 |

### 階段 6 測試與 `docs/` EARS 需求文件總覽

- **全方案測試現況（[`tools/task-gate.ps1`](tools/task-gate.ps1) 實測）**：離線測試 **920 項通過**（Core 315、Infrastructure 121、Query 71、UI 413），4 項需真實網路或真實 Excel 的測試（`Category=Live` / `Category=Local`）預設略過。
- **`docs/` EARS 與驗證文件分工**：
  - [`docs/requirements-ears.md`](docs/requirements-ears.md)（v0.8，英文權威版）與 [`docs/requirements-ears.zh-TW.md`](docs/requirements-ears.zh-TW.md)（繁體中文）：定義第 1 ～ 15 節共 **125 條** `REQ-*` 需求與 9 項設計決策（`D-1` ～ `D-9`）。
  - [`docs/manual-verification.md`](docs/manual-verification.md)：追蹤 4 項無法完全自動化的驗證（`REQ-PLT-7`、`REQ-NFR-3`、`REQ-TST-1`、`REQ-UI-4`）及 4 項延後／選用需求（`REQ-INS-7`、`REQ-QRY-13`、`REQ-STO-10`、`REQ-TST-3`）。
  - [`docs/kiro-usage.md`](docs/kiro-usage.md) 與 [`docs/submission.md`](docs/submission.md)：盤點本專案使用的所有 Kiro 功能與 Kiroween 2026（Resurrection 類別）投稿檢查表。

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

## 5. 相依性注入（DI）與依賴架構全解析

本專案的 DI 設計嚴格遵守「**組合根（Composition Root）集中在 `TwStock.App`、介面集中在 `TwStock.Core`、實作分散在各自專案**」的原則。每個類別庫只對外暴露一個 `AddTwStock*()` 擴充方法，讓主程式、背景服務與測試專案都能用一致的方式組裝依賴。

### 5.1 Composition Root 啟動與註冊流程（`Program.cs`）

```text
  TwStock.App/Program.cs (Host.CreateApplicationBuilder)
       │
       ├──[1] AddWindowsFormsBlazorWebView()  (+ Debug 模式掛載 DevTools)
       ├──[2] AddTwStockUi()                  (Localization, TimeProvider, CultureState, ReportFormatter)
       ├──[3] AddTwStockStorage()             (DatabaseOptions, IDbContextFactory<AppDbContext>, 10 Repositories, DatabaseManager, AppSettings)
       ├──[4] AddTwStockHttp()                (HttpPipelineOptions, HostThrottle, 2 Handlers, 6 具名 HttpClient)
       ├──[5] AddTwStockProviders()           (行情/歷史/法人/ETF/Excel 匯入, QuoteHub, PortfolioService/Manager, MarketRefreshService)
       └──[6] App 專屬註冊                    (QueryEngine, QueryLibrary, IFileDialogService->WinFormsFileDialogService, MainForm)
       │
       ▼  builder.Build() 建立完成後、UI 視窗顯示前的啟動檢查鏈：
  (A) 解析 CultureState        ──> 在任何元件建立前先套用 zh-TW 預設語系 (REQ-L10N-1)
  (B) LogMissingResourceKeys   ──> ResourceKeyAudit 比對缺漏翻譯鍵並寫入 Warn Log
  (C) DatabaseStartup.Run()    ──> PRAGMA quick_check -> 損毀備份重建 / EF Migration -> WAL
  (D) ApplySavedSettings()     ──> 載入 SQLite Settings，訂閱 CultureState.Changed 自動回存
  (E) host.Start()             ──> 啟動 BackgroundService (MarketRefreshService) 與 WinForms MainForm
```

### 5.2 跨層依賴反轉與介面實作對應

`TwStock.UI` 完全不參考 `TwStock.Infrastructure`，所有資料與功能需求皆透過 `TwStock.Core.Abstractions` 介面，或是反向由 `TwStock.App` 實作的 UI 介面：

```text
  [TwStock.UI] ──── @inject 介面 ────> [TwStock.Core.Abstractions] <──── 實作並註冊 ──── [TwStock.Infrastructure]
       │                                                                                       ▲
       └── 宣告 IFileDialogService <────── 由 WinFormsFileDialogService 實作 ── [TwStock.App] ─┘
```

| 擴充模組 / 來源 | 註冊服務 / 介面 | 實作類別 | 生命週期 | 設計用途說明 |
|---|---|---|---|---|
| `AddTwStockUi` | `CultureState` | `CultureState` | `Singleton` | 全程式共用目前語系與切換通知事件 |
| `AddTwStockUi` | `TimeProvider` | `TimeProvider.System` (`TryAdd`) | `Singleton` | 統一時間來源（若外部未覆寫才註冊系統時間） |
| `AddTwStockUi` | `ReportFormatter` | `ReportFormatter` | `Transient` | 依當前語系 `IStringLocalizer` 格式化 6 段式分析報告 |
| `AddTwStockStorage` | `IDbContextFactory<AppDbContext>` | EF Core Factory | `Singleton` | 供各 Repository 按次建立短生命週期 SQLite Context |
| `AddTwStockStorage` | 10 個 Core Repository 介面 | `InstrumentRepository` 等 10 支 | `Singleton` | `Instrument`/`Price`/`Valuation`/`Institutional`/`EtfNav`/`Portfolio`/`Watchlist`/`Query`/`Settings`/`FetchLog` |
| `AddTwStockStorage` | `DatabaseManager` / `IDatabaseBackup` | `DatabaseManager` | `Singleton`（轉發） | 啟動健康檢查、損毀重建與執行中線上備份 |
| `AddTwStockStorage` | `AppSettings` | `AppSettings` | `Singleton` | 記憶體快取設定值（輪詢秒數、節流、門檻、語系）並同步 SQLite |
| `AddTwStockHttp` | `HttpPipelineOptions` / `HostThrottle` | 對應型別 | `Singleton` | 全域共用的主機節流計時器與韌性參數 |
| `AddTwStockHttp` | `AllowedHostsHandler` / `ThrottlingHandler` | 對應 Handler | `Transient` | 由 `IHttpClientFactory` 管理每個管道生命週期 |
| `AddTwStockHttp` | 6 個具名 `HttpClient` | `twse-openapi`, `twse`, `tpex`, `isin`, `mis`, `yahoo` | Factory 管理 | 統一串接白名單 → 重試/逾時 → 主機節流管線 |
| `AddTwStockProviders` | 單一來源 Provider | `IsinListProvider`, `TwseBwibbuProvider`, `TwseHolidayProvider`, `MisRealtimeProvider`, `MisEtfNavProvider`, `HoldingsWorkbookImporter`, `EfQueryDataSourceFactory` | `Singleton` | 一對一對應 `IInstrumentListProvider`、`IValuationProvider` 等介面 |
| `AddTwStockProviders` | 多重來源 Provider (`IEnumerable<T>`) | 見下方 5.4 多重註冊說明 | `Singleton` | 同介面註冊多個實作，由 Service 依市場/優先序分派 |
| `AddTwStockProviders` | 核心領域服務 | `PriceHistoryService`, `InstitutionalService`, `QuoteHub`, `IntradayQuoteUpdater`, `PortfolioService`, `PortfolioManager` | `Singleton` | 協調多路資料源、即時報價推送與持股異動 |
| `AddTwStockProviders` | 轉發型複合服務 | `ReferenceDataUpdater` / `IHolidayCalendar`、`AnalysisService` / `IAnalysisService`、`MarketRefreshService` / `IMarketDataRefresher` / `IHostedService` | `Singleton`（轉發） | 多個介面共享**同一個**執行個體 |
| `TwStock.App` | `QueryEngine`、`QueryLibrary` | 同型別 | `Singleton` | 注入 `IQueryDataSourceFactory` 與 `IQueryRepository` |
| `TwStock.App` | `IFileDialogService` | `WinFormsFileDialogService` | `Singleton` | 將 UI 匯入/匯出檔案需求轉為 WinForms 原生對話框 |

### 5.3 為什麼幾乎全用 `Singleton`，卻搭配 `IDbContextFactory` 與 `Transient`？

1. **為什麼不用常見的 `Scoped DbContext`？**  
   在一般 ASP.NET Core Web App 中，一個 HTTP Request 對應一個 `Scoped DbContext`；但在 **Blazor Hybrid + `BackgroundService`** 架構下，Razor 頁面（UI 執行緒）與 `MarketRefreshService` / `IntradayQuoteUpdater`（背景執行緒）會**同時**存取 SQLite。EF Core 的 `DbContext` 並非執行緒安全，且將 `Scoped` 服務注入 `Singleton` 背景服務會造成 **Captive Dependency（生命週期捕獲錯誤）**。  
   因此本專案選擇：**所有 Repository 皆為無狀態 `Singleton`**，內部注入 `IDbContextFactory<AppDbContext>`，每次查詢或寫入時用 `await using var db = await factory.CreateDbContextAsync(...)` 建立短暫、獨立的 `DbContext`，用完即釋放，徹底避開多執行緒衝突與長生命週期追蹤膨脹（Tracking Bloat）。
2. **為什麼 `AllowedHostsHandler` 與 `ThrottlingHandler` 要是 `Transient`？**  
   `DelegatingHandler` 必須由 `IHttpClientFactory` 依底層 `HttpMessageHandler` 輪替週期建立與回收，若註冊為 `Singleton` 會導致不同 `HttpClient` 共用同一個 `InnerHandler` 鏈而拋錯。真正的共用計時狀態則抽離到 `Singleton` 的 `HostThrottle` 中，兼顧正確性與跨請求節流。

### 5.4 進階 DI 模式：實例轉發（Forwarding）、多重註冊與選用依賴

- **Singleton 實例轉發（`sp => sp.GetRequiredService<Concrete>()`）**  
  若直接寫兩行 `AddSingleton<Concrete>()` 與 `AddSingleton<IInterface, Concrete>()`，DI 容器會建立**兩個獨立實例**，導致 UI 訂閱的事件與背景執行的服務脫鉤。本專案在關鍵節點明確使用實例轉發：
  - `MarketRefreshService` 同時轉發給 `IMarketDataRefresher`（供 UI 讀取同步進度與手動觸發）以及 `AddHostedService`（由 Host 啟動背景迴圈），確保背景與前景看到同一份狀態。
  - `DatabaseManager` 轉發給 `IDatabaseBackup`（啟動檢查與設定頁線上備份共用同一份實例）。
  - `AnalysisService` 轉發給 `IAnalysisService`、`ReferenceDataUpdater` 轉發給 `IHolidayCalendar`。
- **同介面多重註冊（`IEnumerable<T>` Strategy Dispatch）**  
  針對「上市 TWSE / 上櫃 TPEx / Yahoo」多市場或備援來源，容器依序註冊多個同介面實作，消費端注入 `IEnumerable<T>`：
  - `IDailyQuoteSnapshotProvider`：`TwseStockDayAllProvider` + `TpexMainboardQuotesProvider`
  - `IPriceHistoryProvider`：`TwseStockDayProvider` → `TpexTradingStockProvider` → `YahooChartProvider`（依市場與優先序備援）
  - `IInstitutionalProvider`：`TwseT86Provider` + `TpexInstitutionalProvider`
- **選用服務偵測（Optional Service Lookup）**  
  例如 `PortfolioTools.razor` 注入 `IServiceProvider` 並檢查 `Services.GetService(typeof(PortfolioManager)) is not null`，當在 bUnit 測試環境只驗證唯讀表格、未註冊完整組合管理服務時，可自動隱藏手動新增與匯入區塊而不拋出 `InvalidOperationException`。

### 5.5 為什麼這套 DI 讓離線測試這麼快？

`AddTwStockStorage` 與 `AddTwStockHttp` 都預留了測試替換勾點，搭配 `TryAddSingleton(TimeProvider.System)`，讓 4 個測試專案完全不必連外網或建立實體磁碟檔案：
- **時間可控**：測試可先註冊 `FakeTimeProvider`（`Microsoft.Extensions.TimeProvider.Testing`），因為 UI 與 Provider 皆使用 `TryAddSingleton`，不會覆蓋測試端註冊的時間。
- **資料庫可控**：`AddTwStockStorage(options, configureDb)` 允許傳入共用記憶體 SQLite 連線。
- **網路可控**：`AddTwStockHttp(options, primaryHandler)` 允許注入回傳 `TestData` 錄製檔的假 `HttpMessageHandler`。
- **UI 可控**：bUnit 只需對 `Services` 註冊假的 Core 介面與假 `IFileDialogService`，就能直接渲染任何 Razor 頁面。

---

## 6. 頁面與功能導覽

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

## 7. 本機資料儲存與記錄檔路徑

所有執行期檔案統一存放於使用者目錄下的 `%LOCALAPPDATA%\TwStockEtfAnalyzer\`：

- **SQLite 資料庫**：`app.db`（WAL 模式；啟動時執行 `PRAGMA quick_check` 並自動套用 EF Core 移轉；若損毀會將舊檔保留為 `app.corrupt-{時間}.db` 後重建）
- **WebView2 快取設定檔**：`WebView2\`（避免安裝目錄唯讀導致無法啟動）
- **應用程式記錄檔**：`logs\app-{date}.log`（保留 7 天；嚴格不記錄個人持股明細）

---

## 8. 如何使用 LINQ 查詢

本專案提供兩種 LINQ 查詢方式：**應用程式內建查詢主控台**適合日常查詢與匯出；**LINQPad 8** 適合直接檢查 SQLite 資料。

### 8.1 應用程式內建查詢主控台

1. 啟動應用程式，從導覽列開啟 **查詢主控台**（路由 `/query`）。
2. 從「範例」下拉選單載入內建查詢，或直接輸入 C# LINQ。
3. 按 **執行**、<kbd>F5</kbd> 或 <kbd>Ctrl</kbd>+<kbd>Enter</kbd>。
4. 查詢成功後可將結果匯出為 CSV 或 JSON；查詢本文可另存、匯入或匯出為 `.linq`。

查詢可使用下列全域資料來源：

| 名稱 | 內容 |
|---|---|
| `Positions` | 依最新價格計算的持股市值、權重、損益等資料 |
| `Holdings` | 目前持股 |
| `STOCKJSONs` | 最新上市股票估值快照（本益比、殖利率、股價淨值比） |
| `Instruments` | 上市、上櫃股票與 ETF 商品清單 |
| `Prices` | 已儲存的每日 OHLC、成交量與漲跌資料 |
| `InstitutionalFlows` | 三大法人每日買賣超 |
| `Watchlist` | 自選股 |

範例一：依市值列出目前持倉。

```csharp
from p in Positions
orderby p.MarketValue descending
select new
{
    p.Code,
    p.Name,
    p.Shares,
    p.Price,
    p.MarketValue,
    Weight = Math.Round(p.Weight * 100, 2)
}
```

範例二：尋找本益比低於 30、殖利率高於 5% 的股票。

```csharp
from s in STOCKJSONs
where s.PEratio < 30 && s.DividendYield > 5
orderby s.DividendYield descending
select s
```

範例三：列出所有 ETF。

```csharp
Instruments
    .Where(i => i.Type == InstrumentType.Etf)
    .OrderBy(i => i.Code)
```

查詢有 10 秒執行上限，畫面最多顯示 10,000 列。系統會封鎖檔案、網路、反射等危險 API；若 EF Core 無法將查詢轉譯為 SQL，可勾選「在記憶體中執行」後重試。

### 8.2 使用 LINQPad 8 查詢 `app.db`

1. 建議先關閉本應用程式；若同時開啟，請使用唯讀連線，避免 SQLite 寫入鎖定。
2. 在 LINQPad 8 按 **Add connection**，選擇 **SQLite**；若沒有此選項，從 **View more drivers** 安裝 SQLite driver。
3. 資料庫路徑填入：

   ```text
   C:\Users\<你的帳號>\AppData\Local\TwStockEtfAnalyzer\app.db
   ```

   若使用 `Microsoft.Data.Sqlite` 並需填寫連線字串，可使用：

   ```text
   Data Source=C:\Users\<你的帳號>\AppData\Local\TwStockEtfAnalyzer\app.db;Mode=ReadOnly
   ```

4. 連線成功後，將語言設為 **C# Statements**，使用 `.Dump()` 輸出結果：

   ```csharp
   DailyPrices
       .Where(x => x.Code == "2330")
       .OrderByDescending(x => x.Date)
       .Take(30)
       .Dump();
   ```

   也可以改用 **SQL** 語言直接查詢：

   ```sql
   SELECT Code, Date, Close, Volume
   FROM DailyPrices
   WHERE Code = '2330'
   ORDER BY Date DESC
   LIMIT 30;
   ```

注意：LINQPad 直接連線 SQLite 時使用的是資料表名稱（例如 `DailyPrices`），不是內建查詢主控台的全域名稱（例如 `Prices`）。

---

## 9. 未來展望

目前桌面版以 Windows WinForms + WebView2 為主。未來若需要跨平台版本，預計評估新增 **.NET MAUI Blazor Hybrid** 外殼（`TwStock.Maui`），重用現有的 `TwStock.UI`、`TwStock.Core`、`TwStock.Query` 與 `TwStock.Infrastructure`，並保留 WinForms 版本直到功能對等。

- **初期平台**：以 Windows 與 macOS 為優先；Linux 不在 MAUI 支援範圍，必要時評估 Photino.Blazor。
- **主要調整**：改寫 DI 組合根與啟動流程、以原生檔案選擇器／儲存器取代 WinForms 對話框、手動管理背景更新服務，並將資料路徑改為 MAUI 的應用程式資料目錄。
- **行動平台限制**：iOS 與 Android 的動態程式碼編譯限制會影響 Roslyn 查詢主控台，因此不列為初期目標。
- **驗證與文件**：沿用現有單元測試與 UI 測試，補上 MAUI 啟動、檔案匯入匯出及背景更新驗證，並同步更新需求、設計與操作文件。

以上為規劃方向，尚未實作；實際平台、範圍與時程將再評估。

---

## 10. 在哪裡與如何使用 Kiro？（`.kiro/` 完整機制與實測紀錄）

本專案（Kiroween 2026 **Resurrection** 類別）除了以 `docs/` 作為階段 1 ～ 5（`T-01` ～ `T-24`）的規格基礎外，在階段 6 收尾與品質強化全面導入 `.kiro/` 自動化開發配置（詳見 [docs/kiro-usage.md](docs/kiro-usage.md)）：

```text
  .kiro/
   ├── steering/ (6 份指引：均保留英文原文 + 繁體中文解說)
   │     ├── [Always-on] product.md / structure.md / tech.md   ──> 全專案邊界、分層、DI、建置規範
   │     └── [fileMatch] core-purity.md   (src/TwStock.Core/**/*.cs)        ──> 禁 I/O、禁 DateTime.Now、用 decimal
   │                     localization.md  (src/TwStock.UI/**/*.{razor,cs,resx}) ──> 禁寫死字、雙語 .resx 同步
   │                     testing.md       (tests/**/*.cs)                   ──> <req> 標籤、FsCheck 反例即停
   ├── specs/    (3 個規格專題)
   │     ├── requirement-traceability (T-25 ✅ 完成：125 條需求 0 缺漏)
   │     ├── property-based-testing   (Core ✅ 完成 14 條 FsCheck 性質；Query/Infra 待擴充)
   │     └── etf-dividends            (T-27 / REQ-INS-7 📋 已規劃：首步為資料源 Spike)
   ├── hooks/    (5 個事件自動掛鉤 .kiro.hook)
   │     ├── core-purity-guard   (Core 存檔 -> 檢查純淨度；已在 Kiro IDE 實測把 DateTime.Now 改寫為 TimeProvider)
   │     ├── localization-keys   (Razor 存檔 -> 檢查寫死字串與缺鍵)
   │     ├── private-data-guard  (建 .xlsx/.db -> 拒讀與隱私警告)
   │     ├── trace-on-test-save  (存測試/需求 -> 執行 tools/check-traceability.ps1)
   │     └── task-gate           (Spec 完成 -> 執行 tools/task-gate.ps1 全測試 + 追溯)
   └── agents/   (2 支自訂代理：twstock-reviewer.json、property-test-writer.json)
```

### Kiro 功能使用狀態與檔案快速連結

| 類別 | 使用情形 | 對應檔案超連結與補充說明 |
|---|---|---|
| **Steering（常駐 + 檔案比對）** | ✅ 已啟用並中文化 | 常駐：[`product.md`](.kiro/steering/product.md)、[`structure.md`](.kiro/steering/structure.md)、[`tech.md`](.kiro/steering/tech.md)；依檔案路徑載入：[`core-purity.md`](.kiro/steering/core-purity.md)、[`localization.md`](.kiro/steering/localization.md)、[`testing.md`](.kiro/steering/testing.md)。於 Kiro IDE 編輯 Core 與測試檔時已驗證自動套用。 |
| **Specs（專題規格工作流）** | ✅ 2 完成 / 1 規劃 | 索引：[`.kiro/specs/README.md`](.kiro/specs/README.md) → [`requirement-traceability`](.kiro/specs/requirement-traceability/requirements.md)（`T-25`）、[`property-based-testing`](.kiro/specs/property-based-testing/requirements.md)、[`etf-dividends`](.kiro/specs/etf-dividends/requirements.md)（`T-27`）。產品總規格仍在 [`docs/requirements-ears.md`](docs/requirements-ears.md)。 |
| **Hooks（自動化掛鉤）** | 🟡 部分實測通過 | [`core-purity-guard`](.kiro/hooks/core-purity-guard.kiro.hook)（已在 Kiro IDE 觸發）、[`trace-on-test-save`](.kiro/hooks/trace-on-test-save.kiro.hook)（呼叫 [`check-traceability.ps1`](tools/check-traceability.ps1)）、[`task-gate`](.kiro/hooks/task-gate.kiro.hook)（呼叫 [`task-gate.ps1`](tools/task-gate.ps1)，已於 PS 5.1 修正 `&&` 相容性通過）；[`localization-keys`](.kiro/hooks/localization-keys.kiro.hook) 與 [`private-data-guard`](.kiro/hooks/private-data-guard.kiro.hook) 待實測。 |
| **Property-based Testing（FsCheck）** | ✅ 已立大功 | `tests/TwStock.Core.Tests/Properties/` 14 條性質搭配 [`tools/mutation-check.ps1`](tools/mutation-check.ps1) 殺死 4/4 變異，並抓出 **`RsiMethod.Simple` 除以週期 6 無法整除造成平盤 RSI=0（應為 50）** 的真實誤差 bug。 |
| **Custom Agents（自訂代理）** | 🟡 已解析升級 | [`twstock-reviewer.json`](.kiro/agents/twstock-reviewer.json)、[`property-test-writer.json`](.kiro/agents/property-test-writer.json)（Kiro IDE 已解析並升級 `permissions` 與 `kiroUpgrade`），待實際交付審查任務。 |
| **MCP / Powers / Workflows** | ⬜ **尚未使用** | 尚未掛載唯讀 SQLite MCP（`app.db`）或 `Powers`，詳見 [`docs/kiro-usage.md`](docs/kiro-usage.md)。 |

---

# 🇺🇸 English Documentation

> This section preserves the complete original English README and supplements it with the same architectural context.

A modern .NET 8 rewrite of a WinForms TWSE grid viewer and a single-file HTML stock analyzer. It adds Taiwan ETF support, a LINQPad-style query console, SQLite storage and portfolio import, with a zh-TW UI by default.

## Documents
- [docs/requirements-ears.md](docs/requirements-ears.md): EARS requirements (English, authoritative)
- [docs/requirements-ears.zh-TW.md](docs/requirements-ears.zh-TW.md): EARS 需求（繁體中文）
- [docs/design.md](docs/design.md): 設計規格
- [docs/tasks.md](docs/tasks.md): 實作任務
- [docs/kiro-usage.md](docs/kiro-usage.md): How Kiro is used (steering, specs, hooks, agents, FsCheck properties)
- [docs/manual-verification.md](docs/manual-verification.md): Manual and deferred requirement verification (`T-25`)
- [docs/submission.md](docs/submission.md): Kiroween 2026 submission notes (Resurrection)
- `.kiro/` quick links: [Steering (`product`)](.kiro/steering/product.md) · [(`structure`)](.kiro/steering/structure.md) · [(`tech`)](.kiro/steering/tech.md) · [(`core-purity`)](.kiro/steering/core-purity.md) · [(`localization`)](.kiro/steering/localization.md) · [(`testing`)](.kiro/steering/testing.md) ｜ [Specs index](.kiro/specs/README.md) ｜ Hooks: [`core-purity-guard`](.kiro/hooks/core-purity-guard.kiro.hook), [`localization-keys`](.kiro/hooks/localization-keys.kiro.hook), [`private-data-guard`](.kiro/hooks/private-data-guard.kiro.hook), [`trace-on-test-save`](.kiro/hooks/trace-on-test-save.kiro.hook), [`task-gate`](.kiro/hooks/task-gate.kiro.hook) ｜ Agents: [`twstock-reviewer`](.kiro/agents/twstock-reviewer.json), [`property-test-writer`](.kiro/agents/property-test-writer.json)

Status: **T-01 to T-25 done**, with **T-26** (optional E2E tests) and **T-27** (optional ETF dividends, spec planned) remaining.
- **T-01 to T-24:** solution skeleton, WinForms window hosting Blazor, dark theme, navigation, zh-TW/en-US switching, domain models and parsing, technical indicators, alerts, technical score, chip rating, Elliott wave, analysis report, portfolio calculations, SQLite storage, HTTP pipeline, instrument/valuation/quote/holiday providers, price history with TWSE/TPEx → Yahoo fallback, realtime quotes, institutional flows, ETF NAV, Excel holdings import, background refresh with intraday quotes every 30 s during the session, Roslyn LINQ query console with API blocking, loop cancellation and a 10-second limit, shared components, query export to CSV with BOM and JSON, saved queries, .linq import/export, Analysis page with 8 tabs, ETF & Ranking pages, Watchlist & Portfolio pages with manual entry/import diff/asset chart/P&L, Query console page, Valuations BWIBBU table, and Settings/Backup page.
- **T-25 (Phase 6 traceability & quality):** [`tools/check-traceability.ps1`](tools/check-traceability.ps1) passes with **0 gaps** across **125 EARS requirements** (117 automated test-covered + 8 manual/deferred in [`docs/manual-verification.md`](docs/manual-verification.md)); [`tools/task-gate.ps1`](tools/task-gate.ps1) runs 920 offline tests cleanly (Core 315 including 14 FsCheck property tests with 4/4 mutation kills via [`tools/mutation-check.ps1`](tools/mutation-check.ps1), Infrastructure 121 with 4 skipped Live/Local, Query 71, UI 413). `REQ-UI-4` (1280–1920 px layout) still awaits a recorded manual check.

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

### Dependency Injection (DI) & Inversion of Control

The DI container is assembled exclusively at the `TwStock.App` composition root (`Program.cs`) using four modular `IServiceCollection` extension methods, enforcing clean Dependency Inversion (`App → UI / Query / Infrastructure → Core`) without leaking infrastructure types into `TwStock.UI`.

#### Composition Root & Startup Sequence (`Program.cs`)

```text
  Host.CreateApplicationBuilder(args)
    ├── AddWindowsFormsBlazorWebView()        (+ AddBlazorWebViewDeveloperTools in #if DEBUG)
    ├── AddTwStockUi()                        (Localization, TimeProvider.System, CultureState, ReportFormatter)
    ├── AddTwStockStorage()                   (DatabaseOptions, IDbContextFactory<AppDbContext>, 10 Repositories, DatabaseManager, AppSettings)
    ├── AddTwStockHttp()                      (HttpPipelineOptions, HostThrottle, AllowedHosts/Throttling handlers, 6 named HttpClients)
    ├── AddTwStockProviders()                 (Market/History/Institutional/NAV/Excel providers, QuoteHub, Portfolio, MarketRefreshService)
    └── App wiring                            (QueryEngine, QueryLibrary, IFileDialogService -> WinFormsFileDialogService, MainForm)
         │
         ▼  Pre-window bootstrap before host.Start() & Application.Run(MainForm):
    [1] Resolve CultureState      ──> Applies zh-TW default before any UI control is constructed (REQ-L10N-1)
    [2] LogMissingResourceKeys    ──> Audits ResourceKeyAudit gaps against en-US fallback
    [3] DatabaseStartup.Run()     ──> SQLite PRAGMA quick_check, corrupt-db quarantine/rebuild, EF Core migrations, WAL
    [4] ApplySavedSettings()      ──> Loads AppSettings from SQLite and subscribes CultureState.Changed persistence
    [5] host.Start()              ──> Starts IHostedService (MarketRefreshService) alongside MainForm
```

#### Service Registration & Lifetime Matrix

| Extension / Host | Registered Abstractions & Types | Concrete Implementations | Lifetime | Notes |
|---|---|---|---|---|
| `AddTwStockUi` | `CultureState` | `CultureState` | `Singleton` | Holds process-wide culture state and change notifications |
| `AddTwStockUi` | `TimeProvider` | `TimeProvider.System` (`TryAdd`) | `Singleton` | Allows tests to pre-register `FakeTimeProvider` without override |
| `AddTwStockUi` | `ReportFormatter` | `ReportFormatter` | `Transient` | Uses current `IStringLocalizer<SharedResource>` per resolution |
| `AddTwStockStorage` | `IDbContextFactory<AppDbContext>` | EF Core SQLite Factory | `Singleton` | Short-lived `AppDbContext` instances per repository call |
| `AddTwStockStorage` | 10 Core Repository Interfaces | `InstrumentRepository`, `PriceRepository`, `ValuationRepository`, `InstitutionalRepository`, `EtfNavRepository`, `PortfolioRepository`, `WatchlistRepository`, `QueryRepository`, `SettingsRepository`, `FetchLogRepository` | `Singleton` | Stateless repositories backed by `IDbContextFactory<AppDbContext>` |
| `AddTwStockStorage` | `DatabaseManager` / `IDatabaseBackup` | `DatabaseManager` | `Singleton` (forwarded) | Integrity check, rebuild, and online SQLite backup |
| `AddTwStockStorage` | `AppSettings` | `AppSettings` | `Singleton` | Cached settings synced with `ISettingsRepository` |
| `AddTwStockHttp` | `HttpPipelineOptions`, `HostThrottle` | Same types | `Singleton` | Shared per-host rate limiter and retry/timeout policy |
| `AddTwStockHttp` | `AllowedHostsHandler`, `ThrottlingHandler` | Same types | `Transient` | Managed per `IHttpClientFactory` handler pipeline lifetime |
| `AddTwStockHttp` | 6 Named `HttpClient` instances | `twse-openapi`, `twse`, `tpex`, `isin`, `mis`, `yahoo` | Factory-managed | Pipeline: `AllowedHostsHandler` → Resilience → `ThrottlingHandler` |
| `AddTwStockProviders` | Single-source Providers | `IsinListProvider`, `TwseBwibbuProvider`, `TwseHolidayProvider`, `MisRealtimeProvider`, `MisEtfNavProvider`, `HoldingsWorkbookImporter`, `EfQueryDataSourceFactory` | `Singleton` | Mapped 1:1 to `IInstrumentListProvider`, `IValuationProvider`, etc. |
| `AddTwStockProviders` | Multi-source Providers (`IEnumerable<T>`) | `IDailyQuoteSnapshotProvider` (TWSE + TPEx), `IPriceHistoryProvider` (TWSE, TPEx, Yahoo), `IInstitutionalProvider` (TWSE + TPEx) | `Singleton` | Resolved via `IEnumerable<T>` for exchange dispatch and fallback |
| `AddTwStockProviders` | Domain Orchestrators & Hub | `PriceHistoryService`, `InstitutionalService`, `QuoteHub`, `IntradayQuoteUpdater`, `PortfolioService`, `PortfolioManager` | `Singleton` | Coordinates fallback chains, intraday updates, and portfolio state |
| `AddTwStockProviders` | Forwarded Multi-Interface Services | `ReferenceDataUpdater` / `IHolidayCalendar`, `AnalysisService` / `IAnalysisService`, `MarketRefreshService` / `IMarketDataRefresher` / `IHostedService` | `Singleton` (forwarded) | Guarantees a single shared instance across UI and background workers |
| `TwStock.App` | `QueryEngine`, `QueryLibrary` | Same types | `Singleton` | Wired to `IQueryDataSourceFactory` and `IQueryRepository` |
| `TwStock.App` | `IFileDialogService` | `WinFormsFileDialogService` | `Singleton` | Platform bridge for native Open/Save dialogs from Blazor |

#### Key DI Design Decisions & Testing Hooks

- **Why `Singleton` Repositories + `IDbContextFactory<AppDbContext>` instead of `Scoped DbContext`?**  
  In Blazor Hybrid, Razor UI components and `MarketRefreshService` / `IntradayQuoteUpdater` (`BackgroundService`) access SQLite concurrently across threads. Injecting a `Scoped DbContext` into singletons would trigger captive-dependency and EF concurrency errors. Stateless `Singleton` repositories create and dispose short-lived `AppDbContext` instances via `IDbContextFactory` on every operation.
- **Singleton Forwarding (`sp => sp.GetRequiredService<Concrete>()`)**:  
  Calling `AddSingleton<IMarketDataRefresher, MarketRefreshService>()` alongside `AddHostedService<MarketRefreshService>()` would instantiate two separate objects. Forwarding ensures `MarketRefreshService`, `IMarketDataRefresher`, and `IHostedService` resolve to the **exact same instance** so the UI observes live sync progress from the background loop. The same pattern is used for `DatabaseManager`/`IDatabaseBackup`, `AnalysisService`/`IAnalysisService`, and `ReferenceDataUpdater`/`IHolidayCalendar`.
- **Optional Service Detection**:  
  `PortfolioTools.razor` injects `IServiceProvider` and checks `Services.GetService(typeof(PortfolioManager)) is not null`, allowing bUnit tests to render the read-only portfolio view without registering mutation/import services.
- **Offline Test Substitution**:  
  `TryAddSingleton(TimeProvider.System)` yields to `FakeTimeProvider` in tests; `AddTwStockStorage(options, configureDb)` accepts shared in-memory SQLite connections; `AddTwStockHttp(options, primaryHandler)` swaps the network transport with recorded fixture handlers; and `TwStock.UI` tests stub Core interfaces and `IFileDialogService`.

### Phase 6, EARS Docs & Where Kiro Is Used (`.kiro/` & `docs/`)

- **EARS & Planning Docs (`docs/`)**: [`docs/requirements-ears.md`](docs/requirements-ears.md) (v0.8, 125 `REQ-*` IDs) is the authoritative English spec, paired with [`docs/requirements-ears.zh-TW.md`](docs/requirements-ears.zh-TW.md), [`docs/design.md`](docs/design.md), and [`docs/tasks.md`](docs/tasks.md). [`docs/manual-verification.md`](docs/manual-verification.md) records the 4 manual/tooling requirements and 4 deferred/optional ones so [`tools/check-traceability.ps1`](tools/check-traceability.ps1) verifies full coverage (`117` tested + `8` manual/deferred = `125`). [`docs/submission.md`](docs/submission.md) tracks the Kiroween 2026 (*Resurrection*) submission checklist.
- **Kiro Workflow (`.kiro/`, detailed in [`docs/kiro-usage.md`](docs/kiro-usage.md))**:
  - **Steering (`.kiro/steering/`)**: 3 always-on guides ([`product.md`](.kiro/steering/product.md), [`structure.md`](.kiro/steering/structure.md), [`tech.md`](.kiro/steering/tech.md)) plus 3 `fileMatch` guides ([`core-purity.md`](.kiro/steering/core-purity.md), [`localization.md`](.kiro/steering/localization.md), [`testing.md`](.kiro/steering/testing.md)), all preserved in English with Traditional Chinese explanations.
  - **Specs ([`.kiro/specs/README.md`](.kiro/specs/README.md))**: [`requirement-traceability`](.kiro/specs/requirement-traceability/requirements.md) (Done, T-25), [`property-based-testing`](.kiro/specs/property-based-testing/requirements.md) (Done for Core with 14 FsCheck properties and 4/4 mutations killed via [`tools/mutation-check.ps1`](tools/mutation-check.ps1); fixed a real decimal-division residue bug in `RsiMethod.Simple`), and [`etf-dividends`](.kiro/specs/etf-dividends/requirements.md) (Planned, T-27 / `REQ-INS-7`).
  - **Hooks (`.kiro/hooks/`)**: 5 `.kiro.hook` automations ([`core-purity-guard`](.kiro/hooks/core-purity-guard.kiro.hook), [`localization-keys`](.kiro/hooks/localization-keys.kiro.hook), [`private-data-guard`](.kiro/hooks/private-data-guard.kiro.hook), [`trace-on-test-save`](.kiro/hooks/trace-on-test-save.kiro.hook), [`task-gate`](.kiro/hooks/task-gate.kiro.hook)).
  - **Custom Agents (`.kiro/agents/`)**: [`twstock-reviewer.json`](.kiro/agents/twstock-reviewer.json) and [`property-test-writer.json`](.kiro/agents/property-test-writer.json) (parsed and upgraded by Kiro IDE).
  - **Not Used**: MCP servers, Powers, and multi-session `run_workflow`.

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

## How to use LINQ

There are two ways to query with LINQ: the **built-in query console** for everyday queries and exports, and **LINQPad 8** for direct SQLite inspection.

### Built-in query console

1. Start the app and open **Query Console** from the navigation (`/query`).
2. Pick a built-in sample or write your own C# LINQ query.
3. Press **Run**, <kbd>F5</kbd>, or <kbd>Ctrl</kbd>+<kbd>Enter</kbd>.
4. Export results as CSV or JSON. Queries can be saved, imported, or exported as `.linq` files.

Available globals:

| Name | Contents |
|---|---|
| `Positions` | Holdings valued at the latest price, including market value, weight, and P&L |
| `Holdings` | Current holdings |
| `STOCKJSONs` | Latest TWSE valuation snapshot (P/E, dividend yield, P/B) |
| `Instruments` | Listed stocks and ETFs |
| `Prices` | Stored daily OHLC, volume, and change data |
| `InstitutionalFlows` | Daily institutional net buy/sell |
| `Watchlist` | Watchlist entries |

Example: holdings ordered by market value.

```csharp
from p in Positions
orderby p.MarketValue descending
select new
{
    p.Code,
    p.Name,
    p.Shares,
    p.Price,
    p.MarketValue,
    Weight = Math.Round(p.Weight * 100, 2)
}
```

Example: stocks with P/E below 30 and dividend yield above 5%.

```csharp
from s in STOCKJSONs
where s.PEratio < 30 && s.DividendYield > 5
orderby s.DividendYield descending
select s
```

Queries have a 10-second limit and display at most 10,000 rows. File, network, reflection, and other unsafe APIs are blocked. If EF Core cannot translate a query to SQL, enable **In-memory** and run it again.

### Query `app.db` with LINQPad 8

1. Close the app first when possible. If both are open, use a read-only connection to avoid SQLite write locks.
2. In LINQPad 8, select **Add connection** and choose **SQLite**. Install a SQLite driver from **View more drivers** if needed.
3. Use this database path:

   ```text
   C:\Users\<your-account>\AppData\Local\TwStockEtfAnalyzer\app.db
   ```

   For `Microsoft.Data.Sqlite`, the connection string is:

   ```text
   Data Source=C:\Users\<your-account>\AppData\Local\TwStockEtfAnalyzer\app.db;Mode=ReadOnly
   ```

4. Set the language to **C# Statements** and use `.Dump()`:

   ```csharp
   DailyPrices
       .Where(x => x.Code == "2330")
       .OrderByDescending(x => x.Date)
       .Take(30)
       .Dump();
   ```

   Or use **SQL**:

   ```sql
   SELECT Code, Date, Close, Volume
   FROM DailyPrices
   WHERE Code = '2330'
   ORDER BY Date DESC
   LIMIT 30;
   ```

Note: direct LINQPad connections use table names such as `DailyPrices`; the built-in console uses globals such as `Prices`.

---

## Future Outlook

The desktop app currently targets Windows with WinForms and WebView2. If a cross-platform version is needed, the plan is to evaluate a **.NET MAUI Blazor Hybrid** shell (`TwStock.Maui`) that reuses `TwStock.UI`, `TwStock.Core`, `TwStock.Query`, and `TwStock.Infrastructure`, while keeping the WinForms app until the two versions reach feature parity.

- **Initial platforms:** Windows and macOS first. MAUI does not support Linux, so Photino.Blazor may be evaluated if Linux support is required.
- **Main changes:** replace the DI composition root and startup flow, use native file pickers/savers instead of WinForms dialogs, manage the background refresh service explicitly, and move storage to MAUI's app-data directory.
- **Mobile constraints:** dynamic code compilation restrictions on iOS and Android affect the Roslyn query console, so mobile is not an initial target.
- **Verification and docs:** reuse the existing unit and UI tests, add MAUI startup, file import/export, and background-refresh checks, and update requirements, design, and usage documentation.

This is a planned direction, not an implemented feature. Platforms, scope, and timing remain subject to evaluation.

---

## License
MIT. See [LICENSE](LICENSE).

This project is for information only and is not investment advice.
