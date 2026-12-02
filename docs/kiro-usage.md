# How Kiro is used in this project / 本專案如何使用 Kiro

Kiroween 2026, category **Resurrection**. This page lists each Kiro feature the repository uses, where it lives, and what it does. It also lists what is not used yet, so the list can be checked against the files.

本頁列出倉庫實際使用的 Kiro 功能、所在位置與用途,也列出尚未使用的項目,方便對照檔案查證。

## Summary / 總覽

| Kiro feature | Where | Purpose | Status |
|---|---|---|---|
| Steering (always on) | `.kiro/steering/product.md`, `structure.md`, `tech.md` | Product scope, project layers, stack, build rules, privacy | In use |
| Steering (file match) | `.kiro/steering/testing.md`, `core-purity.md`, `localization.md` | Rules load only when a matching file is open: tests, Core, UI | Added |
| Specs | `.kiro/specs/requirement-traceability`, `property-based-testing`, `etf-dividends` | Requirements, design and tasks per feature; product-level docs stay in `docs/` | Two done, one planned |
| Hooks | `.kiro/hooks/*.kiro.hook` (5 hooks) | Run checks on save, on file create and after a task | Configured; not yet recorded in a session |
| Custom agents | `.kiro/agents/twstock-reviewer.json`, `property-test-writer.json` | Read-only reviewer; property-test author that stops on a counterexample | Defined; not yet recorded in a session |
| Property-based tests | `tests/TwStock.Core.Tests/Properties/` (FsCheck) | Rules that must hold for every input | In use, 14 properties |
| MCP | none | | **Not used** |
| Powers | none | | **Not used** |
| Workflows (`run_workflow`) | none recorded | | **Not used** |

"Configured" means the file exists and is valid for Kiro. It does not mean Kiro has fired the hook or run the agent.

## What has been tested

Checked from a shell, not from inside Kiro:

- All 5 hook files and 2 agent files parse as JSON and have the fields they need. Every file an agent lists under `resources` exists.
- The `runCommand` hooks: `pwsh -NoProfile -File tools/check-traceability.ps1` exits 0 (125 requirements, 117 tested, 8 manual). `tools/task-gate.ps1` exits 0 when started from Windows PowerShell 5.1 (Core 315, Infrastructure 121, Query 71, UI 413 tests pass; 4 Live/Local skipped).
- This found one fault: the first `task-gate` command used `&&`, which Windows PowerShell 5.1 rejects. It now calls a script, so it does not depend on the shell.

Not tested: the 3 `askAgent` hooks (`core-purity-guard`, `localization-keys`, `private-data-guard`) and both agents. They run only inside Kiro. To test them: save a Core file that uses `DateTime.Now`, save a Razor file with hard-coded text, create an empty `.xlsx` (then delete it), and start `twstock-reviewer` on a diff. Record what happened here.

## Steering

The three always-on files describe the product, the project layers and the stack. The three file-match files were added to keep Kiro within the rules that tests already enforce:

- `testing.md` loads for `tests/**/*.cs`: requirement tags, when to write a property, and the counterexample policy.
- `core-purity.md` loads for `src/TwStock.Core/**/*.cs`: no I/O, no wall clock, `decimal` for money. `ArchitectureTests` checks the reference rules.
- `localization.md` loads for UI files: no hard-coded text, keys in both `.resx` files.

## Specs

`docs/requirements-ears.md`, `docs/design.md` and `docs/tasks.md` are the product source of truth (T-01 to T-24). The Kiro specs cover the work after that:

1. **requirement-traceability**: T-25. `tools/check-traceability.ps1` lists requirements with no test. First run found 10 gaps. Two got tests (`REQ-NFR-4`, `REQ-STO-2`), one rule was already met by the script (`REQ-TST-1`), and the rest are listed with a reason in `docs/manual-verification.md`.
2. **property-based-testing**: the FsCheck suite, with a list of what is not covered yet.
3. **etf-dividends**: T-27, planned. The first task is a spike because no data source is verified.

## Hooks

| Hook | Event | Action |
|---|---|---|
| `trace-on-test-save` | a test, the requirements file or the manual list is saved | run `tools/check-traceability.ps1` |
| `core-purity-guard` | a Core source file is saved | agent checks it against `core-purity.md` |
| `localization-keys` | a Razor file is saved | agent checks for hard-coded text and missing resx keys |
| `private-data-guard` | an `.xlsx` or `.db` file is created | agent refuses to read it and warns before it can be committed |
| `task-gate` | a spec task finishes | `tools/task-gate.ps1`: the four test projects, then the traceability check |

`private-data-guard` exists because of the privacy rule in `product.md`: a user's real holdings workbook must never be committed.

## Property-based tests

The suite found no counterexample on its first run. It checks rules such as RSI within 0 to 100, ROC date round trip, and portfolio weights adding up to 1. Example tests still pin the known values. See `.kiro/specs/property-based-testing/design.md` for the list and for what is still open.

## Fixing a broken test fixture

While running the whole suite, 9 Infrastructure tests failed on the unchanged `HEAD`. Both ISIN sample pages had been re-saved as UTF-8 in an earlier commit, which replaced the Big5 text with U+FFFD. They were restored byte for byte from the commit that recorded them, and `.gitattributes` now marks them `-text` so line-ending conversion cannot change them again.

## Not used yet

- **MCP**: no MCP server is configured. A read-only SQLite server pointed at `%LOCALAPPDATA%\TwStockEtfAnalyzer\app.db` would fit the query console work. It would need the user to approve the config.
- **Powers**: none installed for this project.
- **Workflows**: all work in this pass was done in one session.
