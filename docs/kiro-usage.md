# How Kiro is used in this project / 本專案如何使用 Kiro

Kiroween 2026, category **Resurrection**. This page lists each Kiro feature the repository uses, where it lives, and what it does. It also lists what is not used yet, so the list can be checked against the files.

本頁列出倉庫實際使用的 Kiro 功能、所在位置與用途,也列出尚未使用的項目,方便對照檔案查證。

## Summary / 總覽

| Kiro feature | Where | Purpose | Status |
|---|---|---|---|
| Steering (always on) | `.kiro/steering/product.md`, `structure.md`, `tech.md` | Product scope, project layers, stack, build rules, privacy | In use |
| Steering (file match) | `.kiro/steering/testing.md`, `core-purity.md`, `localization.md` | Rules load only when a matching file is open: tests, Core, UI | Added |
| Specs | `.kiro/specs/requirement-traceability`, `property-based-testing`, `etf-dividends` | Requirements, design and tasks per feature; product-level docs stay in `docs/` | Two done, one planned |
| Hooks | `.kiro/hooks/*.kiro.hook` (5 hooks) | Run checks on save, on file create and after a task | 1 fired in Kiro (`core-purity-guard`); 2 command hooks run from a shell; 2 not yet tested |
| Custom agents | `.kiro/agents/twstock-reviewer.json`, `property-test-writer.json` | Read-only reviewer; property-test author that stops on a counterexample | Loaded by Kiro (it upgraded both files); not yet run on a task |
| Property-based tests | `tests/TwStock.Core.Tests/Properties/` (FsCheck) | Rules that must hold for every input | In use, 14 properties |
| MCP | none | | **Not used** |
| Powers | none | | **Not used** |
| Workflows (`run_workflow`) | none recorded | | **Not used** |

"Configured" means the file exists and is valid for Kiro. It does not mean Kiro has fired the hook or run the agent.

## What has been tested

Checked from a shell, not from inside Kiro:

- All 5 hook files and 2 agent files parse as JSON and have the fields they need. Every file an agent lists under `resources` exists.
- The `runCommand` hooks: `pwsh -NoProfile -File tools/check-traceability.ps1` exits 0 (125 requirements, 117 tested, 8 manual). `tools/task-gate.ps1` exits 0 when started from Windows PowerShell 5.1 (Core 315, Infrastructure 121, Query 71, UI 413 tests pass; 4 Live/Local skipped).
- This found one fault: the first `task-gate` command used `&&`, which Windows PowerShell 5.1 rejects. It now calls a script, so it does not depend on the shell.

Checked inside Kiro IDE:

- `core-purity-guard` fired. A probe file in `src/TwStock.Core` used `DateTime.Now`; after the file was saved in the editor, the hook rewrote it to use `TimeProvider.GetLocalNow()`. Writing the file through the agent's file tool did not fire it, so `fileEdited` hooks need a save in the editor.
- The file-match steering (`core-purity.md`, `testing.md`) loaded automatically when a matching file was written.
- Kiro upgraded both agent files (added `permissions` and `kiroUpgrade`) and kept `.bak` copies, so it parsed them. `.bak` files are git-ignored.

Not tested: `localization-keys`, `private-data-guard`, and running either agent on a task. To test them: save a Core file that uses `DateTime.Now`, save a Razor file with hard-coded text, create an empty `.xlsx` (then delete it), and start `twstock-reviewer` on a diff. Record what happened here.

## Steering

The three always-on files describe the product, the project layers and the stack. The three file-match files were added to keep Kiro within the rules that tests already enforce:

- `testing.md` loads for `tests/**/*.cs`: requirement tags, when to write a property, and the counterexample policy.
- `core-purity.md` loads for `src/TwStock.Core/**/*.cs`: no I/O, no wall clock, `decimal` for money. `ArchitectureTests` checks the reference rules.
- `localization.md` loads for UI files: no hard-coded text, keys in both `.resx` files.

## Specs

`docs/requirements-ears.md`, `docs/design.md` and `docs/tasks.md` are the product source of truth (T-01 to T-24). The Kiro specs cover the work after that:

1. **requirement-traceability**: T-25. `tools/check-traceability.ps1` lists requirements with no test. First run found 10 gaps. Two got tests (`REQ-NFR-4`, `REQ-STO-2`), one rule was already met by the script (`REQ-TST-1`), and the rest are listed with a reason in `docs/manual-verification.md`.
2. **property-based-testing**: the FsCheck suite, with a list of what is not covered yet.
3. **etf-dividends**: T-27, planned. The first task is a spike because no data source is verified.

## Hooks

| Hook | Event | Action |
|---|---|---|
| `trace-on-test-save` | a test, the requirements file or the manual list is saved | run `tools/check-traceability.ps1` |
| `core-purity-guard` | a Core source file is saved | agent checks it against `core-purity.md` |
| `localization-keys` | a Razor file is saved | agent checks for hard-coded text and missing resx keys |
| `private-data-guard` | an `.xlsx` or `.db` file is created | agent refuses to read it and warns before it can be committed |
| `task-gate` | a spec task finishes | `tools/task-gate.ps1`: the four test projects, then the traceability check |

`private-data-guard` exists because of the privacy rule in `product.md`: a user's real holdings workbook must never be committed.

## Property-based tests

The first 14 properties all passed, which proves little by itself. `tools/mutation-check.ps1` breaks `Indicators.cs` on purpose (SMA divisor, RSI formula, Bollinger band) and reports which properties fail. The first run killed 2 of 3 mutations. The survivor, an RSI formula that could exceed 100, showed that random prices almost never produce an extreme RSI, so a range check cannot see it.

A new property compares the simple-average RSI with its definition. On unchanged code it failed with a counterexample: prices `1.02, 1.01, 1.00, 1.00, …` with period 6 gave RSI 0 where a flat window must give 50. This was a real bug in `RsiMethod.Simple`: it updated a running average by `(new − old) / period`, and decimal division by 6 is inexact, so a residue stayed after the losses left the window. It now keeps window sums and divides at the end. The Wilder method, which the app uses by default, was not affected. A regression example test pins the case.

After the fix all 4 mutations are killed. See `.kiro/specs/property-based-testing/design.md` for the list of properties and what is still open.

## Fixing a broken test fixture

While running the whole suite, 9 Infrastructure tests failed on the unchanged `HEAD`. Both ISIN sample pages had been re-saved as UTF-8 in an earlier commit, which replaced the Big5 text with U+FFFD. They were restored byte for byte from the commit that recorded them, and `.gitattributes` now marks them `-text` so line-ending conversion cannot change them again.

## Not used yet

- **MCP**: no MCP server is configured. A read-only SQLite server pointed at `%LOCALAPPDATA%\TwStockEtfAnalyzer\app.db` would fit the query console work. It would need the user to approve the config.
- **Powers**: none installed for this project.
- **Workflows**: all work in this pass was done in one session.

---

## 繁體中文完整對照與實作解說（zh-TW）

> 類別：**Kiroween 2026 — Resurrection（經典重生）**。下方完整對照原文說明本專案在哪些目錄與工作環節實際導入 Kiro 功能、哪些項目已實測驗證，以及哪些尚未啟用。

### 1. 本專案「在哪裡」使用 Kiro？（功能位置與現況總覽）

| Kiro 功能 | 檔案位置 | 用途說明 | 目前狀態 |
|---|---|---|---|
| **Steering（常駐載入）** | `.kiro/steering/product.md`、`structure.md`、`tech.md` | 規範產品邊界、專案分層方向、`.NET 8` 堆疊、建置零警告與隱私規則 | ✅ 使用中（已補齊中英雙語） |
| **Steering（依檔案比對載入）** | `.kiro/steering/core-purity.md`、`localization.md`、`testing.md` | 依開啟／編輯的檔案路徑自動載入（分別對應 Core、UI、Tests） | ✅ 已加入並實測自動載入 |
| **Specs（規格驅動開發）** | `.kiro/specs/requirement-traceability`、`property-based-testing`、`etf-dividends` | 針對後續專題拆解 `requirements.md` / `design.md` / `tasks.md`（產品級總規格仍保留於 `docs/`） | ✅ 2 項完成、1 項規劃中（`T-27`） |
| **Hooks（事件自動掛鉤）** | `.kiro/hooks/*.kiro.hook`（共 5 個） | 存檔、建檔或任務結束時自動執行檢查腳本或代理審查 | 🟡 1 個於 Kiro 觸發成功、2 個 Shell 腳本通過、2 個待實測 |
| **Custom Agents（自訂代理）** | `.kiro/agents/twstock-reviewer.json`、`property-test-writer.json` | 唯讀程式碼審查代理；遇反例即停下的 FsCheck 屬性測試撰寫代理 | 🟡 Kiro 已解析升級（含 `permissions`），待實戰任務觸發 |
| **Property-based tests（屬性測試）** | `tests/TwStock.Core.Tests/Properties/`（FsCheck） | 驗證對「任意合法輸入」皆須成立的數學／領域不變量 | ✅ 使用中（14 條性質，4/4 變異殺死） |
| **MCP / Powers / Workflows** | 無 | 尚未掛載只讀 SQLite MCP、`Powers` 或多階段 `run_workflow` | ⬜ **尚未使用** |

### 2. 已驗證與待驗證細節解說

- **Shell 端腳本實測**：
  - 5 個 `.kiro.hook` 與 2 個代理 JSON 皆通過語法與欄位檢查，且 `resources` 列出的檔案皆存在。
  - `pwsh -NoProfile -File tools/check-traceability.ps1` 結束碼 `0`（125 條需求：117 條測試覆蓋、8 條人工／延後追蹤）。
  - `tools/task-gate.ps1` 於 Windows PowerShell 5.1 通過（Core 315、Infrastructure 121、Query 71、UI 413 測試全過；4 個 Live/Local 測試略過）。期間曾抓出舊指令使用 `&&` 導致 PowerShell 5.1 失敗的問題，現已改為直接呼叫腳本避免相依殼層。
- **Kiro IDE 內實測**：
  - `core-purity-guard`：在 `src/TwStock.Core` 寫入使用 `DateTime.Now` 的測試檔並於編輯器存檔後，成功自動改寫為 `TimeProvider.GetLocalNow()`（透過代理工具直接寫檔不會觸發 `fileEdited`，須於編輯器存檔才會觸發）。
  - 編輯 Core／測試檔時，`core-purity.md` 與 `testing.md` 會自動依 `fileMatch` 載入。
  - Kiro 自動升級了兩份自訂代理設定檔（加入 `permissions` 與 `kiroUpgrade` 並保留受 `.gitignore` 忽略的 `.bak`）。
- **尚待實測項目**：`localization-keys`、`private-data-guard` 與兩支自訂代理實際執行任務（測試方式：於 Core 存檔 `DateTime.Now`、於 `.razor` 存檔硬編碼字串、建立空白 `.xlsx` 後刪除，以及對 diff 執行 `twstock-reviewer`）。

### 3. File-Match Steering 與 5 個 Hook 觸發機制對照

- **File-Match Steering**：
  - `testing.md`（`tests/**/*.cs`）：強制 `/// <req>REQ-XXX-n</req>` 與 FsCheck 反例即停原則。
  - `core-purity.md`（`src/TwStock.Core/**/*.cs`）：禁用 I/O、禁用系統時鐘、金額固定 `decimal`。
  - `localization.md`（`src/TwStock.UI/**/*.{razor,cs,resx}`）：禁止寫死文字、雙語 `.resx` 同步。
- **5 個 Hooks**：
  1. `trace-on-test-save`（存檔測試／需求／手動清單時）→ 執行 `tools/check-traceability.ps1`。
  2. `core-purity-guard`（存檔 Core `.cs` 時）→ 代理依 `core-purity.md` 審查。
  3. `localization-keys`（存檔 `.razor` 時）→ 代理檢查硬編碼文字與缺漏資源鍵。
  4. `private-data-guard`（建立 `.xlsx` 或 `.db` 時）→ 拒絕讀取並在進版控前發出隱私警告。
  5. `task-gate`（Spec 任務完成時）→ 執行 `tools/task-gate.ps1`（4 個測試專案 ＋ 需求追溯）。

### 4. 屬性測試（FsCheck）如何實際抓出真實 Bug？

- 前 14 條性質全數通過後，團隊使用 `tools/mutation-check.ps1` 刻意對 `Indicators.cs` 注入變異（SMA 除數、RSI 公式、布林通道）驗證測試強度：首次執行殺死 2/3 變異，唯獨「RSI 可能超過 100」的變異存活，原因在於純隨機價格幾乎不會觸發極端單邊走勢。
- 隨後補上一條「將 `RsiMethod.Simple` 與數學定義直接比對」的性質，竟在未動過的原始碼上直接抓出真實反例：數列 `1.02, 1.01, 1.00, 1.00, ...`（週期 6）算出 RSI = `0`，但平盤視窗依法應為 `50`！
- 根因在於原先以滑動平均增量 `(new - old) / period` 更新，`decimal` 除以 6 無法整除，導致跌幅離開視窗後仍殘留微小負餘數。現已改為保留視窗總和並在最後才除以週期（預設的 Wilder 方法不受影響），並新增迴歸範例測試固定此案例；修正後 **4/4 變異全數被殺死**。

### 5. ISIN Big5 樣本編碼修復紀錄

- 全案重跑測試時，曾有 9 個 Infrastructure 測試在未修改的 `HEAD` 失敗：原因是先前某次 commit 不慎將兩個 ISIN 樣本網頁轉存成 UTF-8，導致原本的 Big5 中文變成 `U+FFFD` 替代字元。現已從當初錄製的 commit 逐位元組還原，並在 `.gitattributes` 將該樣本標記為 `-text` 防止換行或編碼轉換再度破壞。

