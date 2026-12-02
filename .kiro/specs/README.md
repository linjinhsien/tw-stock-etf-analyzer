# Kiro specs

`docs/requirements-ears.md`, `docs/design.md` and `docs/tasks.md` stay the source of truth for the product (T-01 to T-24 were built from them). The specs here cover work that was planned and built with Kiro's spec workflow, each in its own folder with `requirements.md`, `design.md` and `tasks.md`.

| Spec | Status | Covers |
|---|---|---|
| [requirement-traceability](requirement-traceability/requirements.md) | Done | T-25: script that lists requirements with no test |
| [property-based-testing](property-based-testing/requirements.md) | Done for Core; open for Query and Infrastructure | FsCheck properties for indicators, parsers, ROC dates and portfolio |
| [etf-dividends](etf-dividends/requirements.md) | Planned | T-27 / REQ-INS-7: last 12 months of ETF distributions and trailing yield |

Acceptance criteria in these specs cite the product requirement they verify, for example `(REQ-TA-1)`. The spec's own numbering ("Requirement 1.2") is local to the spec. `tools/check-traceability.ps1` reads only `docs/requirements-ears.md`, so a spec does not add requirement IDs.
