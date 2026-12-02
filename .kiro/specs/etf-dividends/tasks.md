# Tasks: ETF dividends

- [ ] 1. Spike: find a public TWSE or TPEx endpoint for ETF distributions, record a sample under `tests/TwStock.Infrastructure.Tests/resources`, and write the verified fields in the project notes (Requirement 2.1)
- [ ] 2. `EtfDistribution` model and `EtfYield.TrailingYield` in Core (Requirement 1.2)
- [ ] 3. Property tests for the three yield properties (Requirement 3.1 to 3.3)
- [ ] 4. `IEtfDividendProvider` and the provider for the chosen source; add the host to the allowlist and its test (Requirement 2.1, 2.2)
- [ ] 5. EF Core migration and `EtfDistributionRepository`; fetch only missing distributions (Requirement 2.3)
- [ ] 6. Analysis page: table, yield card, N/A state, hide for stocks, localization keys in both resx files (Requirement 1.1, 1.3 to 1.5)
- [ ] 7. bUnit tests for ETF, stock and N/A states in both languages
- [ ] 8. Remove REQ-INS-7 from the deferred list in `docs/manual-verification.md`; run `tools/check-traceability.ps1`
