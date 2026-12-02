# 實作任務（Tasks）v0.1

依據：`requirements-ears.md` v0.7、`design.md` v0.1。
每個任務完成條件：`dotnet build` 零警告、`dotnet test` 全數通過、對應需求編號出現在測試名稱或 XML 註解（REQ-TST-1）。
一個任務一個 commit，訊息格式：`feat(T-xx): 說明`。

## 階段 1：骨架

- [x] **T-01 方案骨架**
  建立 `TwStock.sln`、`Directory.Build.props`（net8.0、Nullable、ImplicitUsings、TreatWarningsAsErrors）、`Directory.Packages.props`、5 個 src 專案與 4 個測試專案，並設定專案參考方向。
  需求：PLT-1、PLT-2、PLT-5、NFR-3
  驗證：`dotnet build`、`dotnet test`（空測試）通過；方案不參考 Newtonsoft.Json。

- [x] **T-02 WinForms 殼層與 BlazorWebView**
  `TwStock.App` 建立 `MainForm` 內嵌 `BlazorWebView`，載入 `TwStock.UI` 的 `App.razor`；Generic Host 建立 DI；顯示空白主版面。
  需求：D-7、SEC-1、PLT-4
  驗證：程式可啟動並顯示首頁；`netstat` 確認沒有新開的監聽連接埠。

- [x] **T-03 主題、版面與在地化基礎**
  `theme.css`（沿用 HTML 色彩）、字型（微軟正黑體，Noto Sans TC 優先）、`MainLayout` 導覽列、`SharedResource.resx` 與 `.zh-TW.resx`、`CultureState` 即時切換、缺鍵回退記錄。
  需求：UI-1、UI-3、UI-4、L10N-1、L10N-2、L10N-3、L10N-7、L10N-9、L10N-10、TA-4
  驗證：bUnit 測試語言切換；資源鍵一致性測試。

## 階段 2：Core

- [x] **T-04 領域模型與工具**
  第 4 節模型、`RocDate`、`TradingClock`、`InstrumentClassifier`、數值解析（空白／`--` → null）。
  需求：INS-1、INS-3、DAT-6、DAT-11、QRY-4、PF-2
  驗證：民國日期、ETF 判定（0050、006208、00679B、00400A、2330）、數值解析單元測試。

- [x] **T-05 技術指標**
  MA、RSI、KD、MACD、Bollinger；資料不足回傳 null 與最少筆數。
  需求：TA-1、TA-2、TA-5
  驗證：固定 60 筆樣本參考值測試，誤差 ≤ 0.01。

- [x] **T-06 警示、技術分數、籌碼評等**
  需求：TA-3、TA-6、CHP-2
  驗證：每條規則至少一個觸發與一個不觸發的測試。

- [x] **T-07 波浪理論**
  ZigZag 轉折、浪數標示、信心度、免責文字。
  需求：TA-9
  驗證：以合成的五浪資料與不符合規則的資料測試。

- [x] **T-08 報告產生器**
  需求：RPT-1、RPT-2、RPT-4
  驗證：多頭、空頭、盤整三組樣本產生報告，含免責聲明；不呼叫外部服務。

- [x] **T-09 投資組合計算**
  市值、占比、無報價排除、未實現損益、推算 EPS、個股／ETF 占比、`HoldingDiff`。
  需求：PF-3、PF-5、PF-6、PF-8、PF-9、PF-10、PF-16、PF-17
  驗證：單元測試含無報價、ETF、張與股換算。

## 階段 3：Infrastructure

- [x] **T-10 SQLite 與儲存庫**
  `AppDbContext`、初始移轉、各儲存庫、批次 upsert、`quick_check` 損毀處理、備份。
  需求：STO-1～STO-4、STO-6～STO-9、WL-1
  驗證：記憶體 SQLite 測試：重複 upsert 不產生重複列；備份檔可開啟。

- [x] **T-11 HTTP 管線**
  具名 HttpClient、`ThrottlingHandler`、標準重試與逾時、User-Agent。
  需求：PLT-3、DAT-7、NFR-1、NFR-2
  驗證：假 handler 測試節流間隔與重試次數。

- [x] **T-12 清單與快照提供者**
  `IsinListProvider`（MS950）、`TwseBwibbuProvider`、`TwseStockDayAllProvider`、`TpexMainboardQuotesProvider`、`TwseHolidayProvider`。先錄製樣本回應到 `TestData/`。
  需求：INS-2、INS-3、DAT-4、DAT-5、DAT-10、L10N-5、L10N-6、TST-2
  驗證：以樣本解析；BWIBBU 不含 ETF；STOCK_DAY_ALL 含 ETF。

- [x] **T-13 歷史價格與備援鏈**
  `TwseStockDayProvider`、`TpexTradingStockProvider`（確認仟股單位）、`YahooChartProvider`、`PriceHistoryService`（先讀庫、只抓缺少月份）。
  需求：DAT-1～DAT-4、DAT-10、NFR-4
  驗證：第一來源失敗時改用第二來源並記錄 Source；全部失敗時回傳原因且不清除舊資料。

- [x] **T-14 即時報價、三大法人、ETF 淨值**
  `MisTwseProvider`、`TwseT86Provider`、`TpexInstitutionalProvider`、`MisTwseEtfNavProvider`（選用）。
  需求：DAT-9、CHP-1、INS-6、SEC-2
  驗證：樣本解析；淨值欄位異常時回傳 null 而非例外；測試確認所有 HttpClient 只連到第 5 節列出的主機。

- [x] **T-15 Excel 匯入**
  ClosedXML 匯入持股與資產歷史、標題比對、代碼補零警告、錯誤值處理、匯入報告、檔案檢查。建立不含真實持股的樣本 `holdings.xlsx`。
  需求：PF-1、PF-2、PF-7、PF-11、PF-13、PF-15、SEC-4
  驗證：樣本含 `0056`、`00984D`、`#N/A`、`#REF!`、前置 Tab 的名稱。

- [x] **T-16 背景更新服務**
  `MarketRefreshService`、`QuoteHub`。
  需求：INS-2、DAT-4、DAT-9、NFR-1
  驗證：以假時鐘測試交易時段內才更新即時報價。
  完成：啟動時與每日一次參考資料更新；交易時段內依設定間隔（預設 30 秒，限 10 秒～10 分鐘）抓持股、自選股與頁面追蹤商品的即時報價，發佈到 `QuoteHub`；投資組合頁即時更新並顯示狀態。非交易時段每 15 分鐘或在下次開盤時醒來。

## 階段 4：查詢主控台

- [x] **T-17 Roslyn 主機**
  `QueryGlobals`、ScriptOptions、編譯錯誤行列號、背景執行。
  需求：QRY-1～QRY-5、QRY-8、QRY-10
  驗證：需求文件的範例查詢以樣本資料得到正確排序結果（QRY-15）。
  完成：`QueryEngine`、`QueryGlobals`（另加 `InstitutionalFlows` 與 `Positions`）、`EfQueryDataSourceFactory`；見 design §9.1。

- [x] **T-18 安全檢查與取消**
  語意模型封鎖清單、迴圈插入取消檢查、10 秒逾時、10,000 列上限。
  需求：QRY-6、QRY-9、QRY-16
  驗證：`System.IO.File.ReadAllText`、`Process.Start`、`new HttpClient()`、`typeof(x).Assembly` 皆被拒絕；`while(true){}` 在逾時後停止。
  完成：`QuerySafety`、`LoopCancellationRewriter`、10 秒逾時、10,000 列上限；見 design §9.2、§9.3。

- [x] **T-19 EF 轉譯與結果呈現**
  無法轉譯時提示並可改在記憶體執行；`ResultTableBuilder`；CSV（UTF-8 BOM）與 JSON 匯出；查詢儲存、開啟、`.linq` 匯入匯出。
  需求：QRY-7、QRY-11、QRY-12、QRY-14、STO-5、PF-12
  驗證：匿名型別欄位正確；CSV 以 BOM 開頭；Holdings 聯結範例可執行。
  進度：完成。無法轉譯時提示並可改在記憶體執行、結果表格、內建範例、CSV（UTF-8 BOM）／JSON 匯出（超過 10,000 列時頁面註明匯出被截斷）、查詢儲存／開啟／覆寫改名／刪除、`.linq` 匯入匯出（副檔名、1 MB、UTF-8 驗證）；檔案對話框經 `IFileDialogService`，見 design §9.5、§9.7。

## 階段 5：介面

- [x] **T-20 共用元件與元件目錄**
  `PriceCard`、`ChangeBadge`、`IndicatorChart`、`DataGrid<T>`、`AlertList`、`EtfTag`、`HoldingRow`、`QueryEditor`、`StatePanel`；`chartInterop.js`；打包 Chart.js；`/catalog` 頁（僅 DEBUG）。
  需求：CMP-1～CMP-6、PLT-6、NFR-5、NFR-6
  驗證：bUnit 測試每個元件的各狀態與兩種語言；Release 建置不含 `/catalog`。

- [x] **T-21 分析頁**
  搜尋提示、市場自動判定、日期快捷鍵、8 個頁籤、圖表、報告複製、ETF 隱藏本益比／EPS。
  需求：INS-5、INS-9、INS-10、DAT-8、TA-7、TA-8、UI-2、RPT-3、L10N-4
  驗證：bUnit 測試頁籤切換與 ETF 狀態；手動以 2330、0050、00679B 測試。

- [x] **T-22 ETF 頁與排行榜**
  需求：INS-4、INS-6、INS-8、L10N-8、RNK-1、RNK-2
  驗證：快速分類列出指定代號；排行榜篩選個股／ETF／上市／上櫃。

- [x] **T-23 自選股與投資組合頁**
  需求：WL-2、WL-3、PF-4、PF-8、PF-10、PF-11、PF-14、PF-16、PF-17
  驗證：手動新增 00955 以張輸入；重新匯入顯示差異且保留手動項目。
  進度：完成。自選股頁（最新報價、移除／清空前確認，WL-2、WL-3）；投資組合頁新增手動新增持股（張／股，PF-4）、重新匯入差異預覽與確認並保留手動項目（PF-17）、總資產折線圖與日漲跌（PF-11）、未實現損益與報酬率（有平均成本時，PF-16）；持股檔數與個股／ETF 分計（PF-8、PF-10）。

- [x] **T-24 查詢主控台頁、BWIBBU 表格頁、設定頁**
  需求：QRY-3、QRY-13（選用）、DAT-5、UI-5、STO-7、STO-8
  驗證：F5／Ctrl+Enter 執行；設定變更立即生效；備份成功。
  進度：已完成。查詢主控台頁（範例選單、F5／Ctrl+Enter、取消、在記憶體中執行、錯誤行列號、結果表格）、BWIBBU 表格頁（排序、篩選、重新整理）與設定頁（語言、更新間隔、折溢價門檻、節流即存即用；資料庫備份並顯示失敗原因）。QRY-13 不實作：編輯器是純文字框，需求為「編輯器支援時」才提供。F5／Ctrl+Enter 的實際按鍵偵測在 WebView 內的 query.js，以手動驗證。

## 階段 6：收尾

- [x] **T-25 README、需求追溯檢查**
  README 補上建置、執行、測試指令與 WebView2 需求；腳本列出沒有對應測試的需求編號。
  需求：PLT-7、TST-1、SEC-3
  驗證：追溯腳本輸出為空，或列出已註明為手動驗證的項目。
  完成：`tools/check-traceability.ps1`（125 條需求：117 有測試、8 條列於 `docs/manual-verification.md`，結束碼 0）。屬性測試見 `.kiro/specs/property-based-testing`。REQ-UI-4 尚未記錄手動檢查結果。

- [ ] **T-26（選用）端對端測試**
  需求：TST-3

- [ ] **T-27（選用）ETF 配息**
  需求：INS-7

## 需求對應檢查

除 INS-7（T-27）、QRY-13（T-24 選用）、TST-3（T-26）、STO-10（未來）外，所有需求都至少對應一個任務。T-25 的追溯腳本會在實作後再檢查一次。
