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
