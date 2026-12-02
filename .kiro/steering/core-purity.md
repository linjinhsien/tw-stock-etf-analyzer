---
inclusion: fileMatch
fileMatchPattern: "src/TwStock.Core/**/*.cs"
---

# TwStock.Core stays pure

`TwStock.Core` is the domain. It is covered by `ArchitectureTests` (REQ-PLT-5, REQ-STO-2).

- No project or package references. No `System.IO`, `System.Net`, EF Core, WinForms or Razor types.
- Time comes from `TimeProvider` or `TradingClock`, never `DateTime.Now`, `DateTime.UtcNow` or `DateTimeOffset.Now`. Trading dates use Asia/Taipei (REQ-DAT-11).
- Indicator and analysis functions are pure: same input, same output, no static state. They return arrays of the input length and use `null` where history is too short (REQ-TA-2).
- Money and prices use `decimal`. Do not use `double` for prices, shares or weights.
- New data access goes behind an interface in `Abstractions/`. The implementation goes in `TwStock.Infrastructure`.

---

## 繁體中文解說（zh-TW）

此規則屬於 **檔案比對自動載入（`fileMatch: "src/TwStock.Core/**/*.cs"`）**：只要編輯或開啟 `TwStock.Core` 的 C# 檔案，Kiro 會自動套用下列純淨度紅線（並由 `ArchitectureTests` 與 `.kiro/hooks/core-purity-guard.kiro.hook` 雙重把關）：

- **零外部參考與零 I/O**：不可加入任何專案參考或 NuGet 套件，禁止使用 `System.IO`、`System.Net`、EF Core、WinForms 或 Razor 型別（`REQ-PLT-5`、`REQ-STO-2`）。
- **禁止系統時鐘呼叫**：時間必須從注入的 `TimeProvider` 或 `TradingClock` 取得，嚴禁直接呼叫 `DateTime.Now`、`DateTime.UtcNow` 或 `DateTimeOffset.Now`；交易日統一採用 `Asia/Taipei` 時區（`REQ-DAT-11`）。
- **純函式分析**：技術指標與分析函式必須無靜態可變狀態（相同輸入必得相同輸出），回傳長度與輸入等長，歷史資料不足的位置以 `null` 表示（`REQ-TA-2`）。
- **金額精準度**：價格、金額、股數與權重一律使用 `decimal`（或明確的整數股數），禁止使用 `double` 以免浮點誤差。
- **資料存取邊界**：新增外部資料或資料庫操作時，只能把介面定義在 `TwStock.Core/Abstractions/`，具體實作寫在 `TwStock.Infrastructure`。

