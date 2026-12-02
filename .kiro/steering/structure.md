# Structure

Solution: `TwStock.sln`.

## src
- `TwStock.Core`: domain only. Models, Parsing, Analysis (indicators, scores, Elliott), Portfolio, Reports, Instruments, Time, Services, Abstractions (interfaces). No I/O, no UI dependencies.
- `TwStock.Infrastructure`: implements Core abstractions. Providers (TWSE/TPEx/Yahoo), Http pipeline, Persistence (EF Core, Migrations), Excel import. References Core.
- `TwStock.Query`: Roslyn query engine (`QueryEngine`, `QueryGlobals`). References Core.
- `TwStock.UI`: Blazor components and pages, localization. References Core and Query.
- `TwStock.App`: WinForms host, DI composition, `DatabaseStartup`, file dialogs. References all projects.

## Dependency direction
App → UI/Infrastructure/Query → Core. Core never references the others.

## tests
One test project per source project: `TwStock.Core.Tests`, `TwStock.Infrastructure.Tests`, `TwStock.Query.Tests`, `TwStock.UI.Tests`. Internals are exposed through `InternalsVisibleTo`.

## Other
- `docs/`: requirements, design, tasks.
- `tools/`: PowerShell helpers (`record-samples.ps1`, `ta-reference.ps1`, `smoke-no-listen.ps1`, `add-resources.ps1`).
- `.agents/`: agent task artifacts. Do not edit by hand.
