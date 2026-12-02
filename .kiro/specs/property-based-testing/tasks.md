# Tasks: property-based testing

- [x] 1. Add `FsCheck.Xunit` to `Directory.Packages.props` and `TwStock.Core.Tests` (Requirement 1 to 3)
- [x] 2. Write `Generators` (total mappings, no filters)
- [x] 3. Indicator properties (Requirement 1.1 to 1.7)
- [x] 4. Parsing and time properties (Requirement 2.1 to 2.5)
- [x] 5. Portfolio properties (Requirement 3.1 to 3.4)
- [x] 6. Add steering `.kiro/steering/testing.md` with the counterexample policy (Requirement 4)
- [x] 7. Add agent `.kiro/agents/property-test-writer.json`
- [x] 7a. `tools/mutation-check.ps1`: break Indicators.cs on purpose and confirm a property fails. Added the simple-RSI definition property after one mutation survived; fixed the rounding bug it found in `RsiMethod.Simple`
- [ ] 8. `HoldingDiff` property: applying a diff to the old holdings gives the new holdings
- [ ] 9. `QuerySafety` property: every blocked namespace is rejected in any expression position
- [ ] 10. Infrastructure property: upsert twice leaves the same rows (in-memory SQLite)
