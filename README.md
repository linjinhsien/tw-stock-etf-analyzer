# 台股與 ETF 分析器 / Taiwan Stock & ETF Analyzer

A modern .NET 8 rewrite of a WinForms TWSE grid viewer and a single-file HTML stock analyzer. It adds Taiwan ETF support, a LINQPad-style query console, SQLite storage and portfolio import, with a zh-TW UI by default.

## Documents
- [docs/requirements-ears.md](docs/requirements-ears.md): EARS requirements (English, authoritative)
- [docs/requirements-ears.zh-TW.md](docs/requirements-ears.zh-TW.md): EARS 需求（繁體中文）
- [docs/design.md](docs/design.md): 設計規格
- [docs/tasks.md](docs/tasks.md): 實作任務

Status: T-01 to T-15, T-17, T-18 and T-20 done (solution skeleton, WinForms window hosting Blazor, dark theme, navigation, zh-TW/en-US switching, domain models and parsing, technical indicators, alerts, technical score, chip rating, Elliott wave, analysis report, portfolio calculations, SQLite storage, HTTP pipeline, instrument/valuation/quote/holiday providers, price history with TWSE/TPEx → Yahoo fallback, realtime quotes, institutional flows, ETF NAV, Excel holdings import, Roslyn LINQ query console with API blocking, loop cancellation and a 10-second limit, shared components). Partly done: T-16 (reference data refresh at startup and on demand; no intraday quote loop yet), T-19 (in-memory fallback and result table; no CSV/JSON export or saved queries yet), T-23 (portfolio page with holding count, stock/ETF split and sortable table; watchlist page not yet), T-24 (query console page with built-in samples, F5/Ctrl+Enter and sortable results; valuation table and settings pages not yet). Next: T-21 analysis page.

To check the importer against your own workbook (read locally, never copied into the repository):

```powershell
$env:TWSTOCK_REAL_XLSX = 'C:\path\to\holdings.xlsx'; dotnet test tests/TwStock.Infrastructure.Tests --filter Category=Local --logger "console;verbosity=detailed"; $env:TWSTOCK_REAL_XLSX = $null
```

Tests never call live endpoints by default. To check the providers against the real TWSE and TPEx servers, and to re-record the samples:

```powershell
$env:TWSTOCK_LIVE = '1'; dotnet test tests/TwStock.Infrastructure.Tests --filter Category=Live; $env:TWSTOCK_LIVE = $null
pwsh ./tools/record-samples.ps1
```

The database is created at `%LOCALAPPDATA%\TwStockEtfAnalyzer\app.db` on first start. Schema changes use EF Core migrations:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> --project src/TwStock.Infrastructure --output-dir Persistence/Migrations
```

## Build and test
Requires the .NET 8 SDK (pinned in `global.json`, 8.0.4xx or later feature band).

```powershell
dotnet build TwStock.sln
dotnet test TwStock.sln
dotnet run --project src/TwStock.App
```

The app needs the Microsoft Edge WebView2 Runtime, which Windows 10 and 11 include.

## License
MIT. See [LICENSE](LICENSE).

This project is for information only and is not investment advice.
