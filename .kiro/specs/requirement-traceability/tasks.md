# Tasks: requirement traceability

- [x] 1. Write `tools/check-traceability.ps1` (Requirement 1.1 to 1.6)
- [x] 2. Write `docs/manual-verification.md` with a reason for each listed ID (Requirement 2.1, 2.2)
- [x] 3. Add tests for IDs the script found uncovered: `REQ-NFR-4` (analysis time) and `REQ-STO-2` (UI uses only Core interfaces)
- [x] 4. Add hook `.kiro/hooks/trace-on-test-save.kiro.hook` so the script runs when a test or requirement file is saved
- [ ] 5. Record the manual check for `REQ-UI-4` (1280 px to 1920 px layout) with date and result in `docs/manual-verification.md`
