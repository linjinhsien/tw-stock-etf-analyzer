# 台股與 ETF 分析器 / Taiwan Stock & ETF Analyzer

A modern .NET 8 rewrite of a WinForms TWSE grid viewer and a single-file HTML stock analyzer. It adds Taiwan ETF support, a LINQPad-style query console, SQLite storage and portfolio import, with a zh-TW UI by default.

## Documents
- [docs/requirements-ears.md](docs/requirements-ears.md): EARS requirements (English, authoritative)
- [docs/requirements-ears.zh-TW.md](docs/requirements-ears.zh-TW.md): EARS 需求（繁體中文）
- [docs/design.md](docs/design.md): 設計規格
- [docs/tasks.md](docs/tasks.md): 實作任務

Status: T-01 to T-04 done (solution skeleton, WinForms window hosting Blazor, dark theme, navigation, zh-TW/en-US switching, domain models and parsing, technical indicators, alerts, technical score, chip rating, Elliott wave, analysis report, portfolio calculations, SQLite storage, HTTP pipeline). Next: T-12 instrument and snapshot providers.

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
