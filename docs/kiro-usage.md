# How Kiro is used in this project / 本專案如何使用 Kiro

Kiroween 2026, category **Resurrection**. This page lists each Kiro feature the repository uses, where it lives, and what it does. It also lists what is not used yet, so the list can be checked against the files.

本頁列出倉庫實際使用的 Kiro 功能、所在位置與用途,也列出尚未使用的項目,方便對照檔案查證。

## Summary / 總覽

| Kiro feature | Where | Purpose | Status |
|---|---|---|---|
| Steering (always on) | `.kiro/steering/product.md`, `structure.md`, `tech.md` | Product scope, project layers, stack, build rules, privacy | In use |
| Steering (file match) | `.kiro/steering/testing.md`, `core-purity.md`, `localization.md` | Rules load only when a matching file is open: tests, Core, UI | Added |
| Specs | `.kiro/specs/requirement-traceability`, `property-based-testing`, `etf-dividends` | Requirements, design and tasks per feature; product-level docs stay in `docs/` | Two done, one planned |
| Hooks | `.kiro/hooks/*.kiro.hook` (5 hooks) | Run checks on save, on file create and after a task | 1 fired in Kiro (`core-purity-guard`); 2 command hooks run from a shell; 2 not yet tested |
| Custom agents | `.kiro/agents/twstock-reviewer.json`, `property-test-writer.json` | Read-only reviewer; property-test author that stops on a counterexample | Loaded by Kiro (it upgraded both files); not yet run on a task |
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

Checked inside Kiro IDE:

- `core-purity-guard` fired. A probe file in `src/TwStock.Core` used `DateTime.Now`; after the file was saved in the editor, the hook rewrote it to use `TimeProvider.GetLocalNow()`. Writing the file through the agent's file tool did not fire it, so `fileEdited` hooks need a save in the editor.
- The file-match steering (`core-purity.md`, `testing.md`) loaded automatically when a matching file was written.
- Kiro upgraded both agent files (added `permissions` and `kiroUpgrade`) and kept `.bak` copies, so it parsed them. `.bak` files are git-ignored.

Not tested: `localization-keys`, `private-data-guard`, and running either agent on a task. To test them: save a Core file that uses `DateTime.Now`, save a Razor file with hard-coded text, create an empty `.xlsx` (then delete it), and start `twstock-reviewer` on a diff. Record what happened here.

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

The first 14 properties all passed, which proves little by itself. `tools/mutation-check.ps1` breaks `Indicators.cs` on purpose (SMA divisor, RSI formula, Bollinger band) and reports which properties fail. The first run killed 2 of 3 mutations. The survivor, an RSI formula that could exceed 100, showed that random prices almost never produce an extreme RSI, so a range check cannot see it.

A new property compares the simple-average RSI with its definition. On unchanged code it failed with a counterexample: prices `1.02, 1.01, 1.00, 1.00, …` with period 6 gave RSI 0 where a flat window must give 50. This was a real bug in `RsiMethod.Simple`: it updated a running average by `(new − old) / period`, and decimal division by 6 is inexact, so a residue stayed after the losses left the window. It now keeps window sums and divides at the end. The Wilder method, which the app uses by default, was not affected. A regression example test pins the case.

After the fix all 4 mutations are killed. See `.kiro/specs/property-based-testing/design.md` for the list of properties and what is still open.

## Fixing a broken test fixture

While running the whole suite, 9 Infrastructure tests failed on the unchanged `HEAD`. Both ISIN sample pages had been re-saved as UTF-8 in an earlier commit, which replaced the Big5 text with U+FFFD. They were restored byte for byte from the commit that recorded them, and `.gitattributes` now marks them `-text` so line-ending conversion cannot change them again.

## Not used yet

- **MCP**: no MCP server is configured. A read-only SQLite server pointed at `%LOCALAPPDATA%\TwStockEtfAnalyzer\app.db` would fit the query console work. It would need the user to approve the config.
- **Powers**: none installed for this project.
- **Workflows**: all work in this pass was done in one session.
