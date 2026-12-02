---
inclusion: fileMatch
fileMatchPattern: "src/TwStock.UI/**/*.{razor,cs,resx}"
---

# Localization (REQ-L10N-1 to REQ-L10N-3)

- No user-facing text in `.razor` or `.cs`. Use `IStringLocalizer<SharedResource>` and a key.
- Every new key goes in both `SharedResource.resx` (en-US) and `SharedResource.zh-TW.resx`. The resource-key consistency test fails when one is missing.
- zh-TW is the default culture. Use Taiwan market terms: 漲 red, 跌 green (REQ-TA-4), 張 for 1,000 shares.
- `MainLayout` rebuilds the tree on a culture change with `@key`, so page state resets on a language switch. Do not rely on component state surviving it.

---

## 繁體中文解說（zh-TW）

此規則屬於 **檔案比對自動載入（`fileMatch: "src/TwStock.UI/**/*.{razor,cs,resx}"`）**：編輯 UI 元件、頁面或資源檔時自動生效，並由 `.kiro/hooks/localization-keys.kiro.hook` 與資源鍵一致性測試檢查（`REQ-L10N-1` ～ `REQ-L10N-3`）：

- **禁止寫死介面文字**：`.razor` 與 `.cs` 檔案中不可出現硬編碼的使用者可見字串，必須注入 `IStringLocalizer<SharedResource>` 並以資源鍵讀取。
- **雙語資源鍵同步**：新增任何資源鍵時，必須同時寫入 `SharedResource.resx`（`en-US`）與 `SharedResource.zh-TW.resx`；任一邊缺漏都會讓資源鍵一致性測試失敗（`REQ-L10N-10`）。
- **預設繁中與台股慣例**：預設語系為 `zh-TW`；台股漲跌色採 **紅漲（`#ef4444`）、綠跌（`#10b981`）**（`REQ-TA-4`），單位採「張」（1 張 = 1,000 股）。
- **切換語言會重建元件樹**：`MainLayout` 以 `@key="Culture.Current.Name"` 強制在切換語系時整棵重建頁面（解決 WinForms `ExecutionContext.Run` 還原 `CurrentCulture` 的問題），因此切語系後元件暫存狀態會重設，請勿假設頁面欄位狀態能跨語系保留。

