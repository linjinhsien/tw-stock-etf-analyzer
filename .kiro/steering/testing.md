---
inclusion: fileMatch
fileMatchPattern: "tests/**/*.cs"
---

# Testing rules

## Requirement IDs (REQ-TST-1)
- Every test carries `/// <req>REQ-XXX-n</req>` for each requirement it verifies, and its name starts with `REQ_XXX_n_` when it verifies one requirement.
- Run `pwsh tools/check-traceability.ps1` after adding or changing tests. It must exit 0.
- A requirement that cannot be tested automatically goes in `docs/manual-verification.md` with the reason. Never add an ID there only to silence the script.

## Example-based and property-based tests
- Use an example test to pin a known value (reference values, a regression, one parser sample).
- Use a property test (FsCheck, `[Property]`) for a rule that must hold for every input: output length, value range, ordering, round trip, no throw.
- Property tests live in `tests/<Project>.Tests/Properties/`. Map generated arrays to valid domain input with `Generators`; do not filter inputs with `Prop.When` when a total mapping works.
- When FsCheck reports a counterexample, stop and report it. Do not weaken the property or add a filter to make it pass. Decide whether the code or the requirement is wrong, then fix that.

## Network and files
- Tests never call live endpoints. Live tests use `Category=Live` and need `TWSTOCK_LIVE=1`.
- Never read or commit a real holdings workbook. Local-only tests use `Category=Local` and `TWSTOCK_REAL_XLSX`.
