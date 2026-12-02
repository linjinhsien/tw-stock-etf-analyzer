---
inclusion: fileMatch
fileMatchPattern: "src/TwStock.UI/**/*.{razor,cs,resx}"
---

# Localization (REQ-L10N-1 to REQ-L10N-3)

- No user-facing text in `.razor` or `.cs`. Use `IStringLocalizer<SharedResource>` and a key.
- Every new key goes in both `SharedResource.resx` (en-US) and `SharedResource.zh-TW.resx`. The resource-key consistency test fails when one is missing.
- zh-TW is the default culture. Use Taiwan market terms: 漲 red, 跌 green (REQ-TA-4), 張 for 1,000 shares.
- `MainLayout` rebuilds the tree on a culture change with `@key`, so page state resets on a language switch. Do not rely on component state surviving it.
