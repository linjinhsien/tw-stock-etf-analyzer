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
