# Tech

## Stack
- .NET SDK pinned in `global.json` (8.0.428, roll forward to latest feature band). Target `net8.0`; App is `net8.0-windows`.
- WinForms + `Microsoft.AspNetCore.Components.WebView.WindowsForms` (Blazor).
- EF Core + SQLite (DB at `%LOCALAPPDATA%\TwStockEtfAnalyzer\app.db`), ClosedXML for Excel, `Microsoft.Extensions.Http.Resilience` for HTTP, Roslyn C# Scripting for the query console.
- NuGet versions are centrally managed in `Directory.Packages.props`. Add versions there, not in csproj files.

## Build rules (Directory.Build.props)
- Nullable enabled, ImplicitUsings enabled, `TreatWarningsAsErrors` true, code style enforced in build. Fix warnings; do not suppress them.

## Commands (PowerShell)
```powershell
dotnet build TwStock.sln
dotnet test TwStock.sln
dotnet run --project src/TwStock.App
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> --project src/TwStock.Infrastructure --output-dir Persistence/Migrations
```

## Testing
- Tests must not call live endpoints by default. Live tests use `Category=Live` and need `TWSTOCK_LIVE=1`.
- Local-only tests use `Category=Local` and `TWSTOCK_REAL_XLSX`.
- HTTP fixtures are recorded with `tools/record-samples.ps1` and stored under test `resources`.
- Schema changes go through EF Core migrations only.

## Conventions
- Respond to the user in Traditional Chinese (zh-TW); keep code identifiers and the authoritative requirements in English.
- UI strings go through localization (zh-TW and en-US), not hard-coded text.
