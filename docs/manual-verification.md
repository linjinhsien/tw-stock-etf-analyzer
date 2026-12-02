# Manual verification and deferred requirements

`tools/check-traceability.ps1` (T-25, REQ-TST-1) lists every requirement ID that no test mentions.
An ID is accepted when it appears here as a list item that starts with the ID.
Add an ID only with a reason and how it was checked. Do not add an ID to silence the script.

## Verified by hand or by tooling

- REQ-PLT-7: README has build, run and test commands. Checked by reading the README sections "Build and test" and "3. 環境需求、建置與測試實戰".
- REQ-NFR-3: `TreatWarningsAsErrors` makes any warning fail the build, and all four test projects pass (Core 315, Infrastructure 121 with 4 skipped Live/Local, Query 71, UI 413). Re-check with the desktop app closed: a running `TwStock.App.exe` locks its output DLLs and `dotnet build TwStock.sln` then reports file-lock warnings (MSB3026) that are not code warnings.
- REQ-TST-1: Enforced by `tools/check-traceability.ps1` itself, which fails when a requirement has no test or manual entry.
- REQ-UI-4: Page layout for 1280 px to 1920 px has no automated test (CSS). It needs a manual check by resizing the window; **the result is not recorded yet. Record the date and result here after checking.**

## Deferred or not implemented (optional requirements)

- REQ-INS-7: ETF dividends. Optional, planned as T-27; no provider written yet.
- REQ-QRY-13: Completion in the query editor. Not implemented; the editor is a plain text box and the requirement applies only where the editor supports it.
- REQ-STO-10: DuckDB or PostgreSQL repository implementation. Future work.
- REQ-TST-3: End-to-end tests through WebView2 automation. Optional, planned as T-26.

---

## 繁體中文說明（zh-TW）

`tools/check-traceability.ps1`（`T-25`、`REQ-TST-1`）會自動掃描所有測試檔中提到的需求編號；若某需求未出現在任何測試中，必須以條列項目列於本文件上方並附理由與查核方式，才能通過追溯檢查（嚴禁為了讓腳本通過而隨便填寫 ID）。

### 1. 人工或工具驗證項目（4 項）

| 需求編號 | 中文摘要與確認方式 |
|---|---|
| `REQ-PLT-7` | `README.md` 已包含建置、執行與測試指令（對應中文第 3 節「環境需求、建置與測試實戰」與英文「Build and test」）。 |
| `REQ-NFR-3` | `Directory.Build.props` 已開啟 `TreatWarningsAsErrors`，且 4 個測試專案全數通過（Core 315、Infrastructure 121 含 4 項 Live/Local 略過、Query 71、UI 413）。註：若 `TwStock.App.exe` 正在執行會鎖住輸出 DLL，此時跑 `dotnet build` 會回報檔案鎖定警告 `MSB3026`，非程式碼警告，請先關閉桌面視窗再檢查。 |
| `REQ-TST-1` | 由 `tools/check-traceability.ps1` 本身強制驗證：只要有任何需求既無測試覆蓋、又未列入本清單，腳本即回傳失敗（exit 1）。 |
| `REQ-UI-4` | 1280 px ～ 1920 px 頁面寬度屬於純 CSS 版面配置，目前無自動化測試，須透過手動縮放桌面視窗實測；**目前尚未記錄測試日期與結果，實測後請補記於本文件。** |

### 2. 延後或選用未實作項目（4 項）

| 需求編號 | 中文摘要與目前狀態 |
|---|---|
| `REQ-INS-7` | ETF 配息與近一年殖利率（選用，規劃為 `T-27` 與 `.kiro/specs/etf-dividends/`），尚未實作提供者。 |
| `REQ-QRY-13` | 查詢編輯器自動完成（選用，僅於編輯器支援時提供；v1 採用純 `<textarea>` 編輯器，故未實作）。 |
| `REQ-STO-10` | DuckDB 或 PostgreSQL 儲存庫實作（保留 `Abstractions/` 介面擴充空間，列為未來工作）。 |
| `REQ-TST-3` | 透過 WebView2 DevTools 自動化進行端對端測試（選用，規劃為 `T-26`）。 |

