# Kiroween 2026 submission notes / 投稿準備

Category: **Resurrection**

This file is the working copy of the Devpost text and a checklist of what still needs to be done by the author. Items marked **TODO** are not done.

## Checklist / 投稿檢查表

| Item | Status |
|---|---|
| Category chosen: Resurrection | Done (this file) |
| Project description and intended users | Draft below, review before pasting |
| How Kiro was used | `docs/kiro-usage.md` |
| Public YouTube demo, 3 minutes or less, English or English subtitles, shows the app working | **TODO**. Script below. |
| URL judges can open and test, free until 2027-01-29 | **TODO**. See "Judge access". |
| Submit on Devpost | **TODO**. Only the author can submit. |

## Description (draft)

**Taiwan Stock & ETF Analyzer** brings two abandoned tools back as one desktop app.

The first was a .NET Framework 4.7.2 WinForms viewer that downloaded one TWSE table (`BWIBBU_ALL`) into a grid and depended on CefSharp and Newtonsoft.Json. The second was a single-file HTML analyzer with indicators, alerts and a ranking page, with no ETF support. Neither could be kept running: the first is on a dead stack, and the second was a prototype with no storage.

The resurrected app is a .NET 8 WinForms window that hosts Blazor through WebView2. It opens no network port. It reads TWSE and TPEx data with a Yahoo fallback, stores it in local SQLite, and adds what the old tools lacked: Taiwan ETF support, technical score, Elliott wave labels, institutional flows, portfolio import from Excel, and a LINQ query console that blocks file, network and reflection APIs.

**Who it is for:** individual investors in Taiwan who hold stocks and ETFs, want their data to stay on their own computer, and want to query it themselves.

**Not investment advice.** The app says so in its reports.

## Demo video script (about 2:45)

1. 0:00 Problem: two old tools, one on a dead stack. Show the requirement list from `docs/requirements-ears.md` and the legacy description in its header.
2. 0:20 Open the app. Search `2330`, then `0050`. Show the 8 tabs, the technical score and the ETF view that hides P/E and EPS.
3. 1:00 Switch the language from zh-TW to en-US without a restart.
4. 1:15 Portfolio page: import the sample workbook, show the diff preview, the market value and the stock/ETF split.
5. 1:50 Query console: run `from s in STOCKJSONs where s.PEratio < 30 && s.DividendYield > 5 orderby s.DividendYield descending select s`, then try `System.IO.File.ReadAllText(...)` and show it is blocked.
6. 2:15 Kiro: show `.kiro/specs`, a hook running `check-traceability.ps1`, and the FsCheck run (`dotnet test --filter Properties`).
7. 2:40 Close with the repository URL.

Use the sample workbook only. Do not show a real holdings file.

## Judge access

Judges need something they can open and test until 2027-01-29. The app is a Windows desktop app, so a link to the source alone is not enough. Options, in order of effort:

1. A GitHub Release with a published, self-contained Windows build (`dotnet publish src/TwStock.App -c Release -r win-x64 --self-contained`) and a short "run this first" note. WebView2 Runtime is required and is included in Windows 10 and 11.
2. The same build plus the sample `holdings.xlsx`, so a judge can try the import without personal data.

Neither is done. Publishing a release is a public action, so the author should confirm it first.

## 中文摘要與完整對照（zh-TW）

**台股與 ETF 分析器**屬於 Kiroween 2026 **Resurrection（經典重生）**類別：將兩個已無法維護的舊工具（`.NET Framework 4.7.2` + CefSharp + Newtonsoft.Json 的 WinForms 表格檢視器，以及無本地儲存且無 ETF 功能的單頁式 HTML 分析原型）重構並整合為單一 **.NET 8 WinForms + Blazor Hybrid（WebView2）** 桌面應用程式。

### 投稿準備檢查表對照
- **類別選定**：Resurrection（已完成）
- **專案介紹與目標對象**：已完成英文草稿（上方 `Description (draft)`）— 專為希望將持股與資料留在自己電腦、可離線查詢分析的台灣個股與 ETF 投資人打造；所有報告固定標示「僅供參考、不構成投資建議」。
- **Kiro 使用方式說明**：詳見 `docs/kiro-usage.md`。
- **尚未完成（僅作者本人可執行）**：
  1. 錄製 3 分鐘內公開 YouTube 英文示範影片（含 `2330`/`0050`、即時切換 `zh-TW`/`en-US`、Excel 匯入差異預覽、Roslyn LINQ 查詢與 API 封鎖、`.kiro/specs` 與 `check-traceability.ps1` + `FsCheck` 展示）。
  2. 發佈含自包含 Windows 執行檔（`dotnet publish src/TwStock.App -c Release -r win-x64 --self-contained`）與範例 `holdings.xlsx` 的 GitHub Release，供評審免費下載測試至 `2027-01-29`。
  3. 於 Devpost 正式送出投稿。

