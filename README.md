# 台股與 ETF 分析器 / Taiwan Stock & ETF Analyzer

A modern .NET 8 rewrite of a WinForms TWSE grid viewer and a single-file HTML stock analyzer. It adds Taiwan ETF support, a LINQPad-style query console, SQLite storage and portfolio import, with a zh-TW UI by default.

## Documents
- [docs/requirements-ears.md](docs/requirements-ears.md): EARS requirements (English, authoritative)
- [docs/requirements-ears.zh-TW.md](docs/requirements-ears.zh-TW.md): EARS 需求（繁體中文）
- [docs/design.md](docs/design.md): 設計規格
- [docs/tasks.md](docs/tasks.md): 實作任務

Status: T-01 (solution skeleton) done. Next: T-02 WinForms shell with BlazorWebView.

## Build and test
Requires the .NET 8 SDK (pinned in `global.json`, 8.0.4xx or later feature band).

```powershell
dotnet build TwStock.sln
dotnet test TwStock.sln
```

## License
MIT. See [LICENSE](LICENSE).

This project is for information only and is not investment advice.
