# Product

Taiwan Stock & ETF Analyzer (台股與 ETF 分析器). A .NET 8 desktop app: WinForms window hosting Blazor, replacing an older WinForms TWSE grid viewer and a single-file HTML analyzer.

## Features
- TWSE/TPEx stock and ETF data: quotes, price history, institutional flows, valuation, ETF NAV, holidays.
- Technical indicators, alerts, technical score, chip rating, Elliott wave, analysis report.
- Portfolio: Excel holdings import, SQLite storage, portfolio calculations.
- LINQPad-style Roslyn query console with API blocking, 10-second limit, CSV/JSON export, `.linq` import/export.
- zh-TW UI by default, with en-US switching.

## Source of truth
- `docs/requirements-ears.md` (English, authoritative), `docs/requirements-ears.zh-TW.md`, `docs/design.md`, `docs/tasks.md`.
- Reference requirement IDs (e.g. REQ-NFR-3) and task IDs (T-21) in code comments, commits and tests.
- Check `docs/tasks.md` for current status before starting work.

## Privacy
- Never commit a user's real holdings workbook or personal data. Local-only tests read it from `TWSTOCK_REAL_XLSX`.

---

# 繁體中文翻譯與現況解說（zh-TW）

## 1. 產品定位與為什麼要整合？

**台股與 ETF 分析器（Taiwan Stock & ETF Analyzer）** 是一個以 **.NET 8** 重構的 **WinForms + Blazor Hybrid（`BlazorWebView`）** 桌面應用程式，用來取代原本各自獨立的兩套工具：「WinForms TWSE 行情表格檢視器」與「單頁式 HTML 技術分析工具」。

- **為什麼用桌面混合架構而不開本機網頁伺服器？**  
  依 `REQ-SEC-1` 安全規範，程式在單一 Windows 處理程序內透過 WebView2 虛擬主機提供 Razor 畫面，**不開啟任何對外或本機 TCP/HTTP 監聽連接埠**；同時保留傳統 HTML 技術分析圖表的彈性排版，又能直接以 C# 強型別呼叫 SQLite、Excel 匯入與背景輪詢服務。

## 2. 功能與目前實作現況（依 `docs/tasks.md`：T-01 ～ T-25 已完成）

| 功能面向 | 英文原文摘要 | 現況與實作細節解說 |
|---|---|---|
| **市場資料與 ETF** | quotes, price history, institutional flows, valuation, ETF NAV, holidays | 涵蓋 TWSE / TPEx / ISIN / MIS / Yahoo 多來源。日 K 線先查 SQLite，僅抓缺漏月份並依市場備援（上市 TWSE→Yahoo、上櫃 TPEx→Yahoo）；`MarketRefreshService` 於台北時間交易時段預設每 30 秒經 `QuoteHub` 推送盤中報價；ETF 專區自動分類市值型／高股息／債券型並警示折溢價門檻，個股分析頁遇到 ETF 會自動隱藏本益比／EPS。 |
| **技術分析與報告** | indicators, alerts, technical score, chip rating, Elliott wave, analysis report | 指標含 MA5/10/20/60、RSI(14)、KD(9,3,3)、MACD(12,26,9)、Bollinger Bands(20,2)；提供 23 條智能警示、0～100 五面向技術評分、三大法人籌碼評等；ZigZag Elliott 波浪固定標記 `IsHeuristic=true` 並附「經驗法則、僅供參考」警語；可一鍵複製 6 段式分析報告。 |
| **投資組合與自選股** | Excel holdings import, SQLite storage, portfolio calculations | 以 ClosedXML 匯入 `.xlsx`（只讀 `CachedValue`，不重算 `GOOGLEFINANCE` 公式，且永遠保留 `Source=Manual` 手動新增項目）；支援張／股輸入、重新匯入差異預覽（`HoldingDiff`）、未實現損益與報酬率、總資產歷史折線圖，以及 SQLite WAL 模式與線上備份。 |
| **Roslyn 查詢主控台** | API blocking, 10-second limit, CSV/JSON export, `.linq` import/export | 內建 `QuerySafety` 語意封鎖（禁用 `System.IO`、`System.Net`、`System.Diagnostics`、`Reflection`、`Process` 等）與 `LoopCancellationRewriter` 迴圈取消檢查，強制 10 秒逾時；EF 無法轉譯時可一鍵改於記憶體執行；匯出支援 10,000 列上限、CSV（UTF-8 BOM + 防公式注入）、JSON 與 `.linq` 讀寫。 |
| **語系與頁面導覽** | zh-TW UI by default, with en-US switching | 預設繁體中文（`zh-TW`），免重啟即時切換英文（`en-US`）與深色主題。已完成 8 個正式頁面（`/analysis`、`/etf`、`/ranking`、`/watchlist`、`/portfolio`、`/query`、`/valuations`、`/settings`）與 Debug 專用 `/catalog`。 |
| **階段 6 收尾與品質保證** | T-25 traceability + FsCheck property tests | **`T-25` 已完成**：`tools/check-traceability.ps1` 檢查全數 **125 條需求**（117 條具測試覆蓋 + 8 條列於 `docs/manual-verification.md`，結束碼 0）；Core 已導入 14 條 **FsCheck 屬性測試**並透過 `tools/mutation-check.ps1` 驗證殺死 4/4 變異（同時修復 `RsiMethod.Simple` 除法殘留誤差 bug）。`REQ-UI-4` 視窗寬度（1280–1920 px）尚待人工實測紀錄；`T-26`（E2E）與 `T-27`（ETF 配息，已建 Spec）為選用任務。 |

## 3. 權威文件、追溯與隱私解說

- **權威順序（Source of Truth）**：所有規格爭議以英文版 `docs/requirements-ears.md`（v0.8，共 125 條需求）為最終權威，對照中文版 `docs/requirements-ears.zh-TW.md`、系統設計 `docs/design.md` 與任務清單 `docs/tasks.md`；Kiro 工作流細節與實測狀態則記錄在 `docs/kiro-usage.md`、`docs/manual-verification.md` 與 `docs/submission.md`。
- **為什麼要求標註 `REQ-*` 與 `T-xx`？**  
  `T-25` 的自動化追溯腳本 `tools/check-traceability.ps1` 會掃描所有測試檔中的 `REQ-XXX-n` 標籤並比對 `docs/requirements-ears.md`。在程式碼註解、測試名稱／XML 註解及 commit 訊息（`feat(T-xx): 說明`）保留編號，能確保每次異動皆可追溯且 `task-gate` 檢查通過。
- **隱私保護邊界**：個人真實持股 `.xlsx` 屬於高度敏感資產資訊，嚴禁寫入 repo、TestData 或 log（`%LOCALAPPDATA%\TwStockEtfAnalyzer\logs\`），並透過 `.kiro/hooks/private-data-guard.kiro.hook` 即時警戒；本機驗證真實 Excel 格式只能透過 `$env:TWSTOCK_REAL_XLSX` 暫時指定外部路徑。
