# Manual verification and deferred requirements

`tools/check-traceability.ps1` (T-25, REQ-TST-1) lists every requirement ID that no test mentions.
An ID is accepted when it appears here as a list item that starts with the ID.
Add an ID only with a reason and how it was checked. Do not add an ID to silence the script.

## Verified by hand or by tooling

- REQ-PLT-7: README has build, run and test commands. Checked by reading the README sections "Build and test" and "3. 環境需求、建置與測試實戰".
- REQ-NFR-3: `TreatWarningsAsErrors` makes any warning fail the build, and all four test projects pass (Core 315, Infrastructure 121 with 4 skipped Live/Local, Query 71, UI 413). Re-check with the desktop app closed: a running `TwStock.App.exe` locks its output DLLs and `dotnet build TwStock.sln` then reports file-lock warnings (MSB3026) that are not code warnings.
- REQ-TST-1: Enforced by `tools/check-traceability.ps1` itself, which fails when a requirement has no test or manual entry.
- REQ-UI-4: Page layout for 1280 px to 1920 px has no automated test (CSS). It needs a manual check by resizing the window; **the result is not recorded yet. Record the date and result here after checking.**

## Deferred or not implemented (optional requirements)

- REQ-INS-7: ETF dividends. Optional, planned as T-27; no provider written yet.
- REQ-QRY-13: Completion in the query editor. Not implemented; the editor is a plain text box and the requirement applies only where the editor supports it.
- REQ-STO-10: DuckDB or PostgreSQL repository implementation. Future work.
- REQ-TST-3: End-to-end tests through WebView2 automation. Optional, planned as T-26.
