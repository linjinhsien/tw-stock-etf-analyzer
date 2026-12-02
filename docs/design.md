# 設計規格（Design）v0.1

對應需求：`requirements-ears.md` v0.8。本文件中的 `REQ-*` 與 `D-*` 皆指該文件的編號。

## 1. 架構總覽

```
┌──────────────────────────── TwStock.App (net8.0-windows, WinForms) ───────────────────────────┐
│  MainForm ── BlazorWebView (WebView2)                                                         │
│                 └── TwStock.UI (Razor Class Library): Pages / Components / Resources / wwwroot │
└───────────────────────────────────────────────────────────────────────────────────────────────┘
          │ DI (Microsoft.Extensions.Hosting)
          ▼
 TwStock.Core            純領域邏輯，無 I/O：模型、指標、警示、技術分數、波浪、報告、持股計算、介面
 TwStock.Infrastructure  資料來源（HTTP）、EF Core SQLite、Excel 匯入、節流與重試
 TwStock.Query           Roslyn 腳本主控台：編譯、安全檢查、執行、結果轉表格
```

相依方向：App → UI → Core；App → Infrastructure → Core；App → Query → Core。Core 不參考任何其他專案（REQ-PLT-5、REQ-STO-2）。

不開放網路連接埠：BlazorWebView 以虛擬主機 `https://0.0.0.0/` 在程序內提供內容，不建立 HTTP 監聽（REQ-SEC-1）。執行時需要 WebView2 Runtime，Windows 10/11 已內建 Evergreen 版本。

## 2. 方案結構

```
tw-stock-etf-analyzer/
├─ TwStock.sln
├─ Directory.Build.props        net8.0、Nullable=enable、ImplicitUsings=enable、TreatWarningsAsErrors=true（REQ-PLT-1、REQ-NFR-3）
├─ Directory.Packages.props     集中管理套件版本
├─ src/
│  ├─ TwStock.Core/
│  ├─ TwStock.Infrastructure/
│  ├─ TwStock.Query/
│  ├─ TwStock.UI/
│  └─ TwStock.App/
├─ tests/
│  ├─ TwStock.Core.Tests/            xUnit
│  ├─ TwStock.Infrastructure.Tests/  xUnit + 錄製的樣本回應（REQ-TST-2）
│  ├─ TwStock.Query.Tests/           xUnit
│  └─ TwStock.UI.Tests/              bUnit（REQ-CMP-6）
│     └─ TestData/                   樣本 JSON、樣本 holdings.xlsx（不含真實持股，REQ-PF-15）
└─ docs/
```

## 3. 套件

| 用途 | 套件 | 授權 |
|---|---|---|
| WinForms 內嵌 Blazor | Microsoft.AspNetCore.Components.WebView.WindowsForms 8.x | MIT |
| 資料庫 | Microsoft.EntityFrameworkCore.Sqlite 8.x、.Design 8.x | MIT |
| HTTP 重試／逾時 | Microsoft.Extensions.Http.Resilience 8.x | MIT |
| 主機、DI、記錄 | Microsoft.Extensions.Hosting 8.x | MIT |
| 在地化 | Microsoft.Extensions.Localization 8.x | MIT |
| Excel 匯入 | ClosedXML | MIT |
| Big5（MS950）解碼 | System.Text.Encoding.CodePages | MIT |
| 查詢主控台 | Microsoft.CodeAnalysis.CSharp.Scripting | MIT |
| 圖表（打包於 wwwroot，REQ-PLT-6） | Chart.js 4.x、chartjs-plugin-annotation 3.x | MIT |
| 中文字型 | Windows 內建微軟正黑體；若使用者已安裝 Noto Sans TC 則優先使用。不打包字型檔，因為 Noto Sans TC 每種字重約數 MB。 | 系統字型 |
| 測試 | xUnit（內建 Assert）、bUnit | Apache-2.0、MIT |

不使用：Newtonsoft.Json（REQ-PLT-2）、CefSharp（REQ-PLT-4）、任何 CORS 代理。

## 4. 領域模型（TwStock.Core.Models）

```csharp
public enum Market { Twse, Tpex }
public enum InstrumentType { Stock, Etf }

public sealed record Instrument(string Code, string Name, Market Market, InstrumentType Type)
{ public bool IsEtf => Type == InstrumentType.Etf; }

public sealed record DailyPrice(string Code, DateOnly Date, decimal? Open, decimal? High,
    decimal? Low, decimal? Close, long Volume, decimal? Change, string Source);

public sealed record StockValuation(DateOnly Date, string Code, string Name,
    decimal? PEratio, decimal? DividendYield, decimal? PBratio);        // = STOCKJSONs 的元素

public sealed record InstitutionalFlow(string Code, DateOnly Date,
    long ForeignNet, long InvestmentTrustNet, long DealerNet) { public long TotalNet => ForeignNet + InvestmentTrustNet + DealerNet; }

public sealed record EtfNav(string Code, DateTime Time, decimal? MarketPrice,
    decimal? EstimatedNav, decimal? PremiumPercent, decimal? PreviousNav);

public sealed record Holding(string Code, string? Name, long Shares, decimal? AverageCost, HoldingSource Source);
public enum HoldingSource { Imported, Manual }

public sealed record AssetHistoryPoint(DateOnly Date, decimal TotalAssets);
public sealed record WatchlistEntry(string Code, Market Market, DateTime AddedAt);
public sealed record SavedQuery(int Id, string Name, string Text, DateTime UpdatedAt);
```

代碼一律為 `string`（REQ-PF-2）。數值欄位為 `decimal?`，空白、`--`、`N/A` 轉為 null（REQ-QRY-4）。

ETF 判定（REQ-INS-3）：`InstrumentClassifier.Classify(code, isinSecurityType)`。先看 ISIN 清單的「有價證券別」欄是否含「ETF」或「受益證券」中的 ETF 類別；沒有 ISIN 資料時，以代號 `^00` 判定。

## 5. 資料來源（TwStock.Infrastructure.Providers）

以下端點於 2026-12-01 實測可用；欄位對應以錄製的樣本回應作為測試依據。

| 介面 | 實作 | 端點 | 備註 |
|---|---|---|---|
| `IInstrumentListProvider` | `IsinListProvider` | `https://isin.twse.com.tw/isin/C_public.jsp?strMode=2`（上市）、`strMode=4`（上櫃） | HTML，MS950 編碼，約 10 MB；需 `CodePagesEncodingProvider`。每日最多一次（REQ-DAT-4）。只取「股票」「創新板」「臺灣存託憑證(TDR)」（個股）與「ETF」區段；權證（約 5.5 萬列）、特別股、ETN、REITs、資產基礎證券略過。代號與名稱以全形空白（U+3000）分隔。 |
| `IValuationProvider` | `TwseBwibbuProvider` | `https://openapi.twse.com.tw/v1/exchangeReport/BWIBBU_ALL` | 欄位 Date（民國 `1151130`）、Code、Name、PEratio、DividendYield、PBratio；不含 ETF。 |
| `IDailyQuoteSnapshotProvider` | `TwseStockDayAllProvider` | `https://openapi.twse.com.tw/v1/exchangeReport/STOCK_DAY_ALL` | 上市全部商品當日行情，含約 250 檔 ETF；用於 ETF 清單、排行榜、投資組合計價。 |
| 同上 | `TpexMainboardQuotesProvider` | `https://www.tpex.org.tw/openapi/v1/tpex_mainboard_quotes` | 欄位 SecuritiesCompanyCode、CompanyName、Close、Change（含正負號字串）、Open、High、Low、TradingShares…；原始欄名 `LatesAskPrice` 拼字有誤，照原樣對應。 |
| `IPriceHistoryProvider` | `TwseStockDayProvider` | `https://www.twse.com.tw/rwd/zh/afterTrading/STOCK_DAY?date=yyyyMMdd&stockNo={code}&response=json` | 一次一個月；欄位：日期（民國）、成交股數、成交金額、開、高、低、收、漲跌價差、成交筆數、註記。 |
| 同上 | `TpexTradingStockProvider` | `https://www.tpex.org.tw/www/zh-tw/afterTrading/tradingStock?code={code}&date=yyyy/MM/dd&response=json` | 一次一個月；`tables[0].data`。成交量單位為「仟股」，需乘以 1,000（以樣本測試確認）。 |
| 同上（備援） | `YahooChartProvider` | `https://query1.finance.yahoo.com/v8/finance/chart/{code}.TW` 或 `.TWO` | REQ-DAT-1 的第三順位。非官方 API，可能變動。 |
| `IRealtimeQuoteProvider` | `MisRealtimeProvider` | `https://mis.twse.com.tw/stock/api/getStockInfo.jsp?ex_ch=tse_{code}.tw%7Cotc_{code}.tw&json=1&delay=0` | 交易時段即時報價（REQ-DAT-9），每批 50 檔。z=成交價（無成交為 `-`，改用最佳買價）、y=昨收、v=累計張數（換算為股）、a/b=五檔賣／買價（以 `_` 分隔）。時間用 d+t（一般交易最後成交時間）；tlong 可能是盤後定價（14:30），只當備用。未知代號回傳空項目，略過。 |
| `IInstitutionalProvider` | `TwseT86Provider` | `https://www.twse.com.tw/rwd/zh/fund/T86?date=yyyyMMdd&selectType=ALLBUT0999&response=json` | 上市三大法人（股），一次請求取得全市場。外資 = 外陸資(不含外資自營商)[4] + 外資自營商[7]、投信[10]、自營商[11]；三者相加等於「三大法人買賣超」[18]（已用樣本驗證）。休市日回「沒有符合條件的資料」。 |
| 同上 | `TpexInstitutionalProvider` | `https://www.tpex.org.tw/www/zh-tw/insti/dailyTrade?type=Daily&sect=EW&date=yyyy/MM/dd&response=json` | 上櫃三大法人（股）。外資合計[10]、投信[13]、自營商合計[22]；相加等於合計[23]。休市日回空表。原型用的舊端點 `3itrade_hedge_result.php` 內容相同。 |
| `IEtfNavProvider`（選用，D-3） | `MisEtfNavProvider` | `https://mis.twse.com.tw/stock/data/all_etf.txt` | 欄位已確認：a=代號、b=名稱、c=發行單位數、d=單位數增減、e=市價、f=預估淨值、g=折溢價%、h=前日淨值（可能為「未結出」）、i=日期、j=時間。同一欄位在不同投信群組中可能是數字或字串，以轉換器同時接受。 |
| `IHolidayProvider` | `TwseHolidayProvider` | `https://www.twse.com.tw/rwd/zh/holidaySchedule/holidaySchedule?date={yyyy}0101&response=json` | 休市日（REQ-DAT-10），西元日期。OpenAPI 版只列下一年度，因此改用此端點逐年取得。名稱含「開始交易」「最後交易」者是交易日公告，不算休市；「市場無交易，僅辦理結算交割作業」算休市。 |

ETF 配息（REQ-INS-7）：v1 不實作，保留 `IEtfDividendProvider` 介面；資料來源待評估。

### 5.1 備援鏈（REQ-DAT-1、REQ-DAT-2、REQ-DAT-3）

`PriceHistoryService.GetAsync(instrument, from, to, ct)`（Core，只依賴介面）：
1. 預期交易日 = `from`～`to` 扣除週末與已存休市日（REQ-DAT-10）；今天只在台北時間 14:30 之後才算預期。
2. 從資料庫讀取已有日期，只抓「有缺日的月份」（REQ-DAT-4）。已結束、且在月底之後抓過的月份不再重抓，剩下的缺日視為停牌。
3. 每個缺少的月份依 `Priority` 嘗試支援該市場的來源：上市 `TWSE STOCK_DAY → Yahoo`；上櫃 `TPEx tradingStock → Yahoo`。
4. 某來源失敗（`MarketDataException`，已記錄，REQ-NFR-2）就換下一個；成功即 upsert（REQ-STO-4）並寫入抓取紀錄。
5. 回傳資料庫中該區間的所有資料（含先前資料）、每次嘗試的結果、失敗月份與資料來源（每列的 `Source`）。全部失敗時舊資料照常回傳（REQ-DAT-3）。

已確認的來源差異：TWSE `STOCK_DAY` 成交量含零股、盤後與鉅額；Yahoo 不含（2330 於 2026-11-02：4,117 萬股對 3,438 萬股）。收盤價一致。TPEx `tradingStock` 成交量單位為張，已換算為股。Yahoo 價格為浮點數，四捨五入至 2 位小數。

### 5.2 HTTP 管線（REQ-PLT-3、REQ-DAT-7）

每個提供者一個具名 `HttpClient`（`HttpClientNames`），處理順序由外而內：
1. `AllowedHostsHandler`：只允許 HTTPS 且主機在白名單內（第 5 節的 6 個主機），其他請求在送出前就拒絕並記錄（REQ-SEC-2）。
2. `AddStandardResilienceHandler()`（Microsoft.Extensions.Http.Resilience 8.10）：暫時性錯誤（5xx、408、429、逾時）重試 3 次、指數退避加抖動、單次逾時 15 秒、總逾時 60 秒；4xx 不重試。
3. `ThrottlingHandler`：同一主機的請求開始時間至少間隔指定時間（主機字尾比對，預設 twse.com.tw 2 秒、tpex.org.tw 1 秒、其他 0.5 秒）。放在重試之內，所以重試也受節流（REQ-DAT-7）。節流狀態為單例，所有用戶端共用。
User-Agent 設為 `tw-stock-etf-analyzer/{version}`。`HttpClient.Timeout` 設為無限，逾時一律由第 2 層控制。

### 5.3 日期與時區（REQ-DAT-6、REQ-DAT-11）

`RocDate.Parse("1151130") → 2026-11-30`；`RocDate.Parse("115/11/02")` 亦支援。
台北時間以 `TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time")` 取得。
交易時段判定：`TradingClock.IsMarketOpen(now)` = 交易日且 09:00 ≤ 時間 ≤ 13:30。

## 6. 儲存（TwStock.Infrastructure.Persistence）

資料庫：`%LOCALAPPDATA%\TwStockEtfAnalyzer\app.db`（REQ-STO-6）。啟動時 `Database.MigrateAsync()`（REQ-STO-3）。

| 資料表 | 主鍵 | 說明 |
|---|---|---|
| Instruments | Code | 商品清單、市場、類型、UpdatedAt |
| Valuations | (Date, Code) | `BWIBBU_ALL` 每日快照 |
| DailyPrices | (Code, Date) | 日 K，含 Source |
| InstitutionalFlows | (Code, Date) | 三大法人 |
| EtfNavs | (Code, Time) | 選用 |
| Holdings | Code | Source = Imported / Manual |
| AssetHistory | Date | 資產歷史 |
| Watchlist | Code | |
| SavedQueries | Id | |
| Settings | Key | 語言、更新間隔、折溢價門檻、節流、匯入工作表名稱 |
| FetchLog | (Provider, Key) | 清單類資料最後更新時間，用於「每日一次」 |

Upsert：SQLite `INSERT … ON CONFLICT DO UPDATE`；資料表、欄位、主鍵與值轉換都從 EF 模型取得，所有列用同一個預先準備的指令在單一交易中執行，沒有參數數量上限（REQ-STO-4）。
Core 的 record 直接以 Fluent API 對應資料表（Core 不需要 EF 屬性），查詢主控台的 LINQ 因此可以轉成 SQL。SQLite 沒有 decimal 型別，存成 TEXT 時無法在 SQL 中比較或排序，所以 decimal 一律存成 REAL（double，15 位以上有效數字，對價格與比率足夠）；列舉存成文字。
儲存庫介面在 Core：`IInstrumentRepository`、`IPriceRepository`、`IValuationRepository`、`IPortfolioRepository`、`IWatchlistRepository`、`IQueryRepository`、`ISettingsRepository`（REQ-STO-2）。
備份：`SqliteConnection.BackupDatabase()` 寫到使用者選的路徑，執行中也能安全複製（REQ-STO-7）。
損毀：開啟時執行 `PRAGMA quick_check`；失敗則把舊檔改名為 `app.corrupt-{時間}.db`，建立新庫並提示重新抓取（REQ-STO-8）。
測試：`SqliteConnection("DataSource=:memory:")` 保持開啟，套用移轉後測試（REQ-STO-9）。

## 7. 技術分析（TwStock.Core.Analysis）

全部為純函式，輸入 `IReadOnlyList<DailyPrice>`，輸出與輸入等長的 `decimal?[]`，資料不足處為 null（REQ-TA-2）。

| 指標 | 定義 | 最少筆數 |
|---|---|---|
| MA(n) | 簡單移動平均 | n |
| RSI(14) | 預設 Wilder 平滑；另提供 `RsiMethod.Simple`（近 n 日簡單平均，即 HTML 原型的算法）。只漲為 100、只跌為 0、完全沒有變動為 50（原型為 100） | 15 |
| KD(9,3,3) | RSV = (C − L9)/(H9 − L9)×100；K = K₋₁×2/3 + RSV/3；D = D₋₁×2/3 + K/3；初值 K=D=50（台灣慣用） | 9 |
| MACD(12,26,9) | EMA 以前 n 筆的簡單平均為起始值、乘數 2/(n+1)；DIF = EMA12 − EMA26；MACD(訊號) = EMA9(DIF)；柱狀 OSC = DIF − 訊號（台灣慣例；HTML 原型乘以 2） | 34 |
| Bollinger(20,2) | MA20 ± 2 × 母體標準差 | 20 |

參考值測試（REQ-TA-5）：固定 60 筆樣本的期望值由 `tools/ta-reference.ps1`（獨立的 PowerShell 實作，double 精度）產生，C# 結果誤差 ≤ 0.0001；另有手算小案例。最大、最小值與 KD 的 RSV、布林通道的母體標準差皆與原型相同。

規則只讀取 `IndicatorSnapshot`（第 t 日與第 t−1 日的指標值，加上前 20 日的壓力、支撐與均量），因此每條規則都能單獨測試。「交叉」指前一日在下方（或相等）、當日在上方。

警示（REQ-TA-3）：`AlertEngine` 共 23 條規則，沿用 HTML 原型的規則、類型與優先度（1 高、2 中、3 低），差異如下：
- 壓力、支撐與均量改用「前 20 日、不含當日」，突破即「收盤價高於前 20 日高點」；原型含當日並用 0.995 係數修正。
- RSI 超買／超賣預設 70／30（Wilder 原始標準，配合預設的 Wilder RSI）；原型為 80／20。KD 維持 80／20。
- 門檻可由 `AlertOptions` 調整。
- 警示只含規則代碼與數值，文字由 UI 資源檔 `Alert_{規則}`、`Alert_{規則}_Desc` 提供（REQ-L10N-2）。

技術分數（REQ-TA-6）：五項各 0～20 分，總分 0～100。原型是「50 分加減警示權重」，無法說明每一分的來源，因此改為下表；每項回傳所有檢查項目與是否符合。資料不足的項目給中性 10 分並標示。

| 項目 | 規則與分數 |
|---|---|
| 趨勢 | 收盤 > MA20：10；MA5 > MA10 > MA20：5；MA5 較前日上升：5 |
| RSI（擇一） | 50 ≤ RSI ≤ 超買線：20；> 超買線：12；超賣線 ≤ RSI < 50：8；< 超賣線：4 |
| KD | K > D：10；K 介於超賣與超買線之間：5；當日黃金交叉：5 |
| MACD | 柱狀體 > 0：10；柱狀體較前日增加：5；DIF > 0：5 |
| 布林 %B（擇一） | 0.5～0.9：20；≥ 0.9：12；0.2～0.5：10；< 0.2：5 |

波浪理論（REQ-TA-9）：`ElliottWave.Analyze`
1. 至少 30 筆資料（同原型），只看最近 120 筆。
2. 以收盤價做 ZigZag：價格自目前極值反轉達門檻（預設 5%，可調）才確認轉折點；高低點必然交替；最後一點是尚未確認的目前極值。原型用視窗找局部高低點再過濾 1.5% 小波動，結果較雜且需要多步合併。
3. 取最近 9 個轉折點（8 段波浪）。
4. 標示：依 1-2-3-4-5-A-B-C 循環，嘗試所有方向相符的起點（上漲段只能是 1、3、5、B），選違反規則最少、通過最多者；平手取較早的起點。原型固定從第 1 或第 2 浪開始。
5. 規則檢查（無容差；原型有 1% 容差）：浪 2 終點高於浪 1 起點；浪 3 不是 1、3、5 中最短（三浪都存在才檢查）；浪 4 終點高於浪 1 頂點。
6. 目前浪 = 最後一段（進行中）的標籤。原型以「最後一浪結束後漲跌 2%～8%」推測，規則較難說明。
7. 可信度：有規則失敗或無規則可檢查為低；一條通過為中；兩條以上全部通過為高。
8. 趨勢：近 20 日漲跌超過 ±5% 為上升／下降，否則盤整（同原型）。
9. 結果固定 `IsHeuristic = true`，UI 必須顯示「經驗法則、僅供參考」說明（資源鍵 `Wave_Disclaimer`）。

籌碼評等（REQ-CHP-2）：每條規則 +1 或 −1，合計 ≥ 2 為偏多、≤ −2 為偏空，其餘為中性，無資料為「暫無籌碼資料」。規則：近 5 日三大法人合計買超／賣超；近 20 日合計買超／賣超（至少 10 日資料才計算）；外資連續買超／賣超 ≥ 3 日；投信連續買超／賣超 ≥ 3 日。數值單位為股，UI 顯示時換算為張。

報告（REQ-RPT-1、REQ-RPT-4）：
- Core 的 `ReportGenerator` 產生結構化的 `AnalysisReport`：六節（趨勢、動能、籌碼、短線研判、操作建議、風險），每行是「資源鍵 + 參數」，參數可以是另一個資源鍵（`ResourceRef`，例如警示名稱）。Core 不含任何顯示文字，也不參考任何網路組件。
- UI 的 `ReportFormatter` 依目前語言把報告轉成純文字，供畫面顯示與「複製」（REQ-RPT-3）；最後一行固定是免責聲明（REQ-RPT-2）。
- 多空立場：技術分數 ≥ 90 極度偏多、≥ 70 偏多、≤ 10 極度偏空、≤ 30 偏空，其餘中性。原型的判斷順序有誤，「極度」兩級永遠不會出現。
- 籌碼節依 `ChipAnalysis` 的實際結果；原型的籌碼分數固定寫成 65。
- 短線研判、操作建議（停損 = 支撐 × 0.97、停利 = 壓力 × 1.03）、風險提醒沿用原型規則，另加 RSI 超買風險。偏多時的進場價改為 MA20 附近（使用者決定；原型用前 20 日低點，上漲趨勢中可能遠低於現價）；MA20 尚無資料時才用支撐。

## 8. 投資組合（TwStock.Core.Portfolio、Infrastructure.Excel）

匯入（REQ-PF-1、REQ-PF-7、REQ-PF-13）：
- 使用 ClosedXML 0.105（MIT；相依的 SixLabors.Fonts 解析為 1.0.0，Apache-2.0），工作表名稱取自設定（預設為第一個含「股票代碼」標題的工作表）。
- 一律讀取儲存格的快取值（`CachedValue`），不重算公式，因此 GOOGLEFINANCE 等公式不會被執行。
- 持股表讀到第一個完全空白列為止；資產歷史在「日期」「資產」標題下方，可跨越空白列。只有金額沒有日期的列無法放上圖表，合併成一則警告，不逐列列為略過。
- 已用使用者的實際活頁簿在本機驗證（`Category=Local` 測試，僅本機執行，檔案與內容都不進版本控制）：持股全部匯入、無略過列；資產歷史中後段多數列只有金額沒有日期。
- 以第一列標題比對欄位：名稱（股票名稱）、代碼（股票代碼）、股數（持有股數）；股價欄忽略（REQ-PF-1、REQ-PF-5）。
- 代碼：儲存格為文字時直接取用並 `Trim()`；為數字時轉成整數字串，長度不足 4 碼時左補 0，並加一則警告（REQ-PF-2）。
- `#N/A`、`#REF!` 等錯誤值與空白視為 null；代碼或股數為 null 的列略過並記錄原因。
- 名稱前後空白與 Tab 移除（原始資料有「\t興農」這類值）。
- 資產歷史表（REQ-PF-11）：在同一工作表尋找「日期」與「資產」標題，日期為 Excel 序列值時以 `DateTime.FromOADate` 轉換。
- 上傳前檢查副檔名 `.xlsx` 與大小 ≤ 10 MB（REQ-SEC-4）。
- 重新匯入（REQ-PF-17）：產生 `HoldingDiff`（新增、刪除、股數變更），使用者確認後套用；`Source = Manual` 的項目不受影響。

重新匯入的差異（REQ-PF-17）實作為 `HoldingDiff.Compute`／`Apply`：匯入的代碼若已是手動項目，保留手動項目並列在「衝突」清單，不覆蓋；活頁簿沒有成本欄，因此已存的平均成本保留不變。

計價實作為 `PortfolioValuator.Value(持股, 報價, 商品清單?, BWIBBU?)`，純函式；持股依市值由大到小排序；名稱優先用交易所公布的名稱（REQ-L10N-5），活頁簿名稱為備用；占比以小數（0～1）表示。

計價（REQ-PF-5、REQ-PF-6、REQ-PF-8）：以 `STOCK_DAY_ALL` 與 `tpex_mainboard_quotes` 當日快照為主，交易時段內以即時報價覆蓋。無報價者標示「無報價」，不計入合計。
市值 = 股數 × 收盤價；占比 = 市值 ÷ 有報價者總市值；未實現損益 = (收盤價 − 平均成本) × 股數（REQ-PF-16）。
EPS（REQ-PF-9）：個股為 收盤價 ÷ 本益比，標示「推算」；ETF 為 null。

## 9. LINQ 查詢主控台（TwStock.Query）
狀態：已實作（T-17、T-18、T-19 部分、T-24 查詢頁）。程式：`QueryEngine`、`QuerySafety`、`LoopCancellationRewriter`、`QueryGlobals`、`QueryResult`、`QuerySamples`；資料來源 `EfQueryDataSourceFactory`（Infrastructure）；頁面 `Pages/Query.razor` 與 `Components/DataTable.razor`。
### 9.1 執行環境
```csharp
public sealed class QueryGlobals(IQueryDataSource source, CancellationToken cancellation)
{
    public IQueryable<StockValuation>    STOCKJSONs         { get; }   // 最新一日 BWIBBU_ALL，AsNoTracking
    public IQueryable<Instrument>        Instruments        { get; }
    public IQueryable<DailyPrice>        Prices             { get; }
    public IQueryable<WatchlistEntry>    Watchlist          { get; }
    public IQueryable<Holding>           Holdings           { get; }
    public IQueryable<InstitutionalFlow> InstitutionalFlows { get; }   // 三大法人買賣超（股數）
    public IReadOnlyList<PositionValuation> Positions       { get; }   // 持股以最新價估值，見下
    public CancellationToken             __ct               { get; }   // 供迴圈改寫插入的取消檢查使用
}
```
以 `CSharpScript.Create<object>(code, options, typeof(QueryGlobals))` 編譯（REQ-QRY-1、REQ-QRY-3）。查詢可為單一運算式或含 `return` 的陳述式區塊。
ScriptOptions：參考 `System.Private.CoreLib`（`typeof(object).Assembly`）、`System.Runtime`、`System.Collections`、`System.Linq`、`System.Linq.Queryable`、`TwStock.Core`、`TwStock.Query`；Imports `System`、`System.Linq`、`System.Collections.Generic`、`TwStock.Core.Models`、`TwStock.Core.Portfolio`；`AllowUnsafe = false`、Release 最佳化、不輸出除錯資訊。
`Positions` 是 `PortfolioService.GetAsync()` 的結果（與投資組合頁相同的計算）：每檔持股一列，含 Code、Name、Type、Market、IsEtf、Shares、Price、Change、MarketValue、Weight、AverageCost、UnrealizedPnl、ReturnPercent、PEratio、DerivedEps、QuoteDate 等。它在建立資料來源時算好，是記憶體中的清單，不經 EF Core 轉譯；沒有價格的持股不在其中。
`EfQueryDataSourceFactory` 每次執行建立一個 `AppDbContext`，執行完即釋放。一般模式下 `IQueryable` 直接對 SQLite；「在記憶體中執行」模式（REQ-STO-5）先把各資料表 `ToListAsync` 後以 `AsQueryable()` 提供。
### 9.2 安全檢查（REQ-QRY-9）
只限制參考組件不夠，因為 `System.IO.File` 等型別也在核心程式庫中。因此先以原文編譯（錯誤位置對應使用者輸入，REQ-QRY-5），編譯成功後再以語意模型檢查（`QuerySafety`）：
- 走訪每個 `SimpleNameSyntax`、`ObjectCreationExpressionSyntax`、`ImplicitObjectCreationExpressionSyntax`，以 `GetSymbolInfo` 取得符號（含候選符號），找出所屬型別。
- 封鎖的命名空間（含子命名空間）：`System.IO`、`System.Net`、`System.Diagnostics`、`System.Reflection`、`System.Runtime`、`System.Threading`、`System.Security`、`System.Linq.Expressions`、`System.Resources`、`System.CodeDom`、`Microsoft`。
- 封鎖的型別：`System.Environment`、`AppDomain`、`AppContext`、`Activator`、`Type`、`GC`、`Console`、`Delegate`、`MulticastDelegate`、`RuntimeTypeHandle`、`TypedReference`。因此 `typeof(x).Assembly` 會被拒絕。
- 封鎖的方法：`GetType`、`MemberwiseClone`、`Finalize`；封鎖 `dynamic`、`#r`、`#load`。`unsafe` 因 `AllowUnsafe = false` 無法編譯。
- 例外：`System.Threading.CancellationToken` 允許。
- 違規時回報 1 起算的行列號（`QueryDiagnostic`），同一位置只報一次，且查詢不執行。
這是防誤用的限制，不是沙箱（需求第 9 節設計備註）。
### 9.3 取消與逾時（REQ-QRY-6、REQ-QRY-10）
- 通過檢查後，`LoopCancellationRewriter`（`CSharpSyntaxRewriter`）在每個 `for`、`foreach`、`while`、`do` 迴圈本體開頭插入 `__ct.ThrowIfCancellationRequested();`（單一陳述式本體會包成區塊，巢狀迴圈也會處理），再以改寫後的文字重新編譯執行。
- 在背景執行緒執行（`Task.Run`），逾時預設 10 秒（`QueryOptions.Timeout`），以連結呼叫端權杖的 `CancellationTokenSource.CancelAfter` 實作。
- 若查詢不理會取消（例如一個很久的 SQL 陳述式），主機最多再等 2 秒（`WaitAsync`），之後放棄該工作並回報逾時。
- 使用者按「取消」為 `Cancelled`；時間到為 `Timeout`。兩者都不會讓應用程式停住。
### 9.4 EF Core 轉譯（REQ-STO-5）
查詢對 `IQueryable` 組合，EF Core 能轉譯的部分在 SQLite 執行。若例外（解開 `TargetInvocationException` 與單一內部例外的 `AggregateException` 後）是訊息含 "could not be translated" 的 `InvalidOperationException`，結果為 `TranslationError`，頁面顯示原因與「改在記憶體中執行」按鈕；按下後以記憶體資料來源重新執行。頁面上也有「在記憶體中執行」核取方塊可直接選用。
### 9.5 結果呈現（REQ-QRY-7、REQ-QRY-12、REQ-QRY-16）
`QueryEngine.Materialize` 把回傳值轉成 `QueryResult`：
- `null`：`Empty`。字串或非 `IEnumerable`：`Scalar`，顯示單一值（例如 `Holdings.Count()`）。
- 序列：`Table`。元素型別取自 `IEnumerable<T>`；若為 `object` 則以第一個非 null 元素的型別為準。簡單型別（基本型別、列舉、`string`、`decimal`、日期時間、`Guid` 等，含 Nullable）為單一 "Value" 欄；其他型別（含匿名型別）以反射取公開可讀、無索引參數的屬性，依宣告順序成為欄位。此反射在主機端，不受 9.2 限制。
- 逐列列舉，每列檢查取消。最多保留 10,000 列顯示（`MaxRows`），繼續計數到 1,000,000 列（`MaxCount`）以回報總數；`Truncated` 表示有截斷，頁面顯示「顯示 X／共 Y 列」。剛好 10,000 列不算截斷。
- 失敗結果：`CompileError`（含所有錯誤的行列號）、`Blocked`、`RuntimeError`（例外型別與訊息）、`Timeout`、`TranslationError`、`Cancelled`。每個結果都附執行時間。
結果表格用 `DataTable`（投資組合頁共用）：點欄名排序，再點一次反向；數值欄第一次點為由大到小；null 一律排在最後；欄名按鈕有 `aria-sort`。數字以千分位顯示，null 顯示「—」。
匯出（REQ-QRY-12）見 9.7。
### 9.6 編輯器與範例
v1 使用 `<textarea>` 加等寬字型，Tab 插入 4 個空白；F5 與 Ctrl+Enter 執行（`wwwroot/js/query.js` 呼叫頁面的 `[JSInvokable]` 方法，REQ-QRY-3）；執行中按鈕停用並顯示「取消」。自動完成（REQ-QRY-13，選用）列入後續任務，候選方案為 Monaco Editor（MIT）。
內建範例（`QuerySamples`，REQ-QRY-14；標題為 UI 資源鍵，隨語言切換），頁面開啟時載入第一個：
- 持股依市值排序：`Positions` 依 `MarketValue` 由大到小，含張數（`Shares / 1000m`）與權重百分比。
- 檔數統計：`Positions` 依 `Type` 分組，列出檔數與市值合計。
- 高殖利率：需求文件的 `STOCKJSONs` 範例（本益比 < 30 且殖利率 > 5，依殖利率排序，REQ-QRY-15）。
- 持股殖利率：`Holdings` 以代碼聯結 `STOCKJSONs`（REQ-PF-12）。
- ETF 清單：`Instruments.Where(i => i.Type == InstrumentType.Etf).OrderBy(i => i.Code)`。
- 持股檔數：`Holdings.Count()`（純量）。
```csharp
from p in Positions
orderby p.MarketValue descending
select new { p.Code, p.Name, p.Type, p.Shares, Lots = p.Shares / 1000m, p.Price, p.MarketValue, Weight = Math.Round(p.Weight * 100, 2) }
```
### 9.7 匯出、儲存查詢與檔案（REQ-QRY-11、REQ-QRY-12）
- **匯出**：`ResultExporter.ToCsv` 產生 UTF-8 含 BOM 的 CSV（逗號、引號、換行以雙引號包住；字串開頭為 `= + - @` 時加 `'` 以防試算表公式）；`ToJson` 以 `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` 輸出物件陣列，中文不跳脫。匯出內容是頁面持有的列，最多 10,000 列（REQ-QRY-16）；被截斷時結果區顯示「只匯出前 X 列（共 Y 列）」。
- **儲存查詢**：`QueryLibrary` 經 `IQueryRepository` 存入 `SavedQueries`。頁面有清單、名稱欄、「儲存」（已開啟的查詢則覆寫並可改名）、「另存新查詢」、「刪除」。開啟只把文字載入編輯器，按「執行」才會執行。
- **`.linq` 格式**：UTF-8（無 BOM）純文字。選用的檔頭 `<Query Kind="Expression|Statements"><Name>名稱</Name></Query>`，空一行後為查詢本文；無檔頭的檔案視為純查詢文字，名稱取檔名。匯入驗證：副檔名 `.linq` 或 `.txt`、大小 ≤ 1 MB（`QueryLibrary.MaxImportBytes`）、嚴格 UTF-8（可含 BOM），失敗時顯示原因且不變更編輯器。匯入後存成新查詢並載入編輯器，不自動執行。
- **檔案對話框**：WebView 沒有 HTTP 伺服器（REQ-SEC-1），不能用瀏覽器下載。`TwStock.UI.Files.IFileDialogService`（`SaveAsync`、`OpenAsync`）由 `TwStock.App.WinFormsFileDialogService` 以 SaveFileDialog／OpenFileDialog 實作；開啟時最多讀 1 MB + 1 位元組。bUnit 測試用假實作。

## 10. 介面（TwStock.UI）

### 10.1 頁面與路由（REQ-UI-1、REQ-UI-2）

| 路由 | 頁面 | 主要需求 |
|---|---|---|
| `/` `/analysis/{code?}` | 分析：總覽、技術指標表、KD、MACD、波浪理論、智能警示、籌碼面、報告 | TA、CHP、RPT、DAT-8、DAT-9、INS-10 |
| `/etf` | ETF 清單、快速分類、折溢價 | INS-4、INS-6、INS-8 |
| `/ranking` | 排行榜 | RNK-1、RNK-2 |
| `/watchlist` | 自選股 | WL-1～3 |
| `/portfolio` | 投資組合、匯入、手動新增、資產走勢 | PF-* |
| `/query` | 查詢主控台 | QRY-* |
| `/valuations` | BWIBBU 表格（舊程式功能） | DAT-5 |
| `/settings` | 設定、備份 | UI-5、STO-7 |
| `/catalog` | 元件目錄，只在 DEBUG 建置註冊 | CMP-* |

### 10.2 共用元件（REQ-CMP-1）

`PriceCard`、`ChangeBadge`、`IndicatorChart`、`DataGrid<T>`（排序、篩選、虛擬捲動）、`AlertList`、`EtfTag`、`HoldingRow`、`QueryEditor`、`StatePanel`（Loading／Empty／Error，REQ-NFR-5）。

### 10.3 圖表

`wwwroot/js/chartInterop.js` 為 ES module，提供 `render(canvasId, config)`、`update(canvasId, data)`、`destroy(canvasId)`；C# 端 `ChartInterop` 以 `IJSObjectReference` 呼叫並在 `DisposeAsync` 釋放。Chart.js 與 annotation 外掛放在 `wwwroot/lib/`（REQ-PLT-6）。

### 10.4 主題（REQ-UI-3、REQ-TA-4）

`wwwroot/css/theme.css` 沿用 HTML 原型的 CSS 變數：`--bg-primary #0a0e17`、`--bg-card #1a2332`、`--accent-up #ef4444`、`--accent-down #10b981` 等。`ChangeBadge` 依正負號套用 `.up`／`.down`／`.flat`。

### 10.5 在地化（REQ-L10N-*）

- 資源檔：`TwStock.UI/Resources/SharedResource.resx`（en-US，中性）與 `SharedResource.zh-TW.resx`。
- 元件注入 `IStringLocalizer<SharedResource>`。
- 切換語言：`CultureState` 只設定行程預設的 `CultureInfo.DefaultThreadCurrentCulture/UICulture`，觸發 `Changed` 事件，`MainLayout` 以 `@key` 重繪，不需重啟（REQ-L10N-3）。不可設定 `CurrentCulture/CurrentUICulture`：它們依非同步內容儲存，WinForms 以 `ExecutionContext.Run` 執行點擊處理後會還原，導致「切成英文後下一次點擊又變回中文」（已有回歸測試）。
- 缺少的鍵：自訂 `IStringLocalizer` 包裝器，`ResourceNotFound` 時回退 en-US 並記錄（REQ-L10N-9）。
- 測試：讀取兩個 .resx 的鍵集合並比對（REQ-L10N-10）。
- 民國年：`RocDateFormatter` 用於來源為民國年的欄位（REQ-L10N-4）。

### 10.6 元件目錄（REQ-CMP-*、D-8）

`/catalog` 頁左側列出元件，右側以 `CatalogStory` 呈現每個狀態（Loading、Empty、Error、Up、Down、Flat、Stock、Etf），上方可切換 zh-TW／en-US。資料來自 `SampleData` 靜態類別，不注入任何提供者（REQ-CMP-4）。頁面以 `#if DEBUG` 註冊，Release 不包含（REQ-CMP-5）。
bUnit 測試直接使用同一份 `SampleData`，確保目錄與測試一致（REQ-CMP-6）。

## 11. 背景作業

`MarketRefreshService`（`BackgroundService`）：
- 啟動時：若今日尚未更新，抓商品清單、`BWIBBU_ALL`、`STOCK_DAY_ALL`、`tpex_mainboard_quotes`（REQ-INS-2、REQ-DAT-4）。
- 交易時段內（`TradingClock`，台北時間交易日 09:00–13:30）：每次迴圈由 `IntradayQuoteUpdater.PollAsync` 抓「持股 + 自選股 + 頁面以 `QuoteHub.Track` 追蹤的商品」的 MIS 即時報價（市場別取自商品清單），發佈到 `QuoteHub`（只通知有變動的代碼；前一日的報價會清除）。間隔讀設定 `RefreshSeconds`（預設 30 秒，限 10 秒～10 分鐘，REQ-UI-5）。失敗時保留舊報價並記錄錯誤（REQ-DAT-3）。
- 非交易時段：每 15 分鐘醒來檢查換日（觸發每日參考資料更新），或在下次開盤時醒來，以先到者為準。
- `PortfolioService` 在報價日不早於已存收盤價日期時，以即時報價取代收盤價（來源標示 `TWSE MIS`）；投資組合頁訂閱 `QuoteHub.Updated` 自動重算並顯示「盤中即時報價：N 檔，更新於 HH:mm:ss」。
- 所有工作接受 `CancellationToken`，關閉視窗時停止（REQ-NFR-1）。

## 12. 記錄

`Microsoft.Extensions.Logging`，輸出到 Debug 與 `%LOCALAPPDATA%\TwStockEtfAnalyzer\logs\app-{date}.log`（簡單檔案記錄器，保留 7 天）。不記錄持股內容（REQ-SEC-2）。

## 13. 測試策略

| 層級 | 內容 | 工具 |
|---|---|---|
| Core | 指標參考值、警示、分數、波浪、報告、持股計算、民國日期、ETF 判定 | xUnit |
| Infrastructure | 各提供者以錄製 JSON／HTML 解析（`HttpMessageHandler` 假物件）；備援鏈；節流；SQLite 記憶體庫儲存庫；Excel 匯入 | xUnit |
| Query | 範例查詢、編譯錯誤行列號、被封鎖 API、逾時取消、10,000 列上限、EF 無法轉譯的回退 | xUnit |
| UI | 共用元件各狀態、語言切換、資源鍵一致 | bUnit |

測試名稱格式：`REQ_TA_1_MA5_matches_reference()`，或在 XML 註解寫 `/// <req>REQ-TA-1</req>`（REQ-TST-1）。
`dotnet test` 不連網（REQ-TST-2）。另設 `[Trait("Category","Live")]` 的線上冒煙測試，預設不執行。

## 14. 風險與未決

| 編號 | 風險 | 對策 |
|---|---|---|
| R-1 | 交易所網站改版或封鎖 | 備援鏈、節流、錄製樣本測試能及早發現格式變更 |
| R-2 | Yahoo API 非官方 | 只當第三順位 |
| R-3 | 查詢主控台可執行任意 C# | 本機桌面程式、無連接埠、語意檢查；文件註明不是沙箱 |
| R-4 | ISIN 清單 10 MB、Big5 | 每日一次、串流解析、存入資料庫 |
| R-5 | `all_etf.txt` 欄位無官方文件 | 已以樣本驗證對應（0056：(48.96 − 48.74) ÷ 48.74 = 0.45%）；仍無官方文件，欄位異常時為 null，UI 隱藏折溢價 |
| R-6 | TPEx 成交量單位 | 已解決：OpenAPI `tpex_mainboard_quotes` 的 `TradingShares` 為股；`tradingStock` 的「成交張數」為張，乘以 1,000 |
| R-7 | ETF 配息資料來源未定（REQ-INS-7） | v1 不做，保留介面 |
