---
inclusion: fileMatch
fileMatchPattern: "tests/**/*.cs"
---

# Testing rules

## Requirement IDs (REQ-TST-1)
- Every test carries `/// <req>REQ-XXX-n</req>` for each requirement it verifies, and its name starts with `REQ_XXX_n_` when it verifies one requirement.
- Run `pwsh tools/check-traceability.ps1` after adding or changing tests. It must exit 0.
- A requirement that cannot be tested automatically goes in `docs/manual-verification.md` with the reason. Never add an ID there only to silence the script.

## Example-based and property-based tests
- Use an example test to pin a known value (reference values, a regression, one parser sample).
- Use a property test (FsCheck, `[Property]`) for a rule that must hold for every input: output length, value range, ordering, round trip, no throw.
- Property tests live in `tests/<Project>.Tests/Properties/`. Map generated arrays to valid domain input with `Generators`; do not filter inputs with `Prop.When` when a total mapping works.
- When FsCheck reports a counterexample, stop and report it. Do not weaken the property or add a filter to make it pass. Decide whether the code or the requirement is wrong, then fix that.

## Network and files
- Tests never call live endpoints. Live tests use `Category=Live` and need `TWSTOCK_LIVE=1`.
- Never read or commit a real holdings workbook. Local-only tests use `Category=Local` and `TWSTOCK_REAL_XLSX`.

---

## 繁體中文解說（zh-TW）

此規則屬於 **檔案比對自動載入（`fileMatch: "tests/**/*.cs"`）**：編輯任何測試專案時自動套用，確保測試可追溯、可重現且不洩漏個人資料：

- **需求編號追溯（`REQ-TST-1`）**：
  - 每個測試都必須在 XML 文件註解加上 `/// <req>REQ-XXX-n</req>`；若該測試專注驗證單一需求，測試方法名稱須以 `REQ_XXX_n_` 開頭。
  - 新增或修改測試後，務必執行 `pwsh tools/check-traceability.ps1` 並確認結束碼為 `0`。
  - 無法自動化驗證的需求（例如純 CSS 響應式寬度）才可列進 `docs/manual-verification.md` 並註明原因與檢查方式，嚴禁為了讓腳本通過而隨意填寫需求編號。
- **範例測試（Example-based）與屬性測試（Property-based / FsCheck）分工**：
  - 已知參考值、特定迴歸案例、單一解析樣本 → 使用傳統 `[Fact]` / `[Theory]` 範例測試。
  - 對「所有輸入皆應成立」的通用不變量（輸出長度、值域上下界、單調/排序性、序列化來回不變、不拋例外）→ 使用 FsCheck `[Property]`，集中放在 `tests/<Project>.Tests/Properties/`。
  - 應在 `Generators` 直接將隨機資料映射為合法領域輸入，優先於 `Prop.When` 過濾。**一旦 FsCheck 回報反例（Counterexample），必須立即停下並回報**，不可放寬屬性條件或加 filter 掩蓋問題，應釐清究竟是程式實作還是需求有誤。
- **離線與隱私鐵律**：
  - 預設 `dotnet test` 絕不連線真實外網（真實端點測試須標記 `Category=Live` 並設定 `$env:TWSTOCK_LIVE = '1'`）。
  - 嚴禁讀取或提交個人真實持股 Excel 檔；本機驗證一律標記 `Category=Local` 並透過 `$env:TWSTOCK_REAL_XLSX` 讀取。

