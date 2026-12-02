# ETF dividends (T-27, REQ-INS-7)

## Introduction
Investors in high-dividend ETFs (0056, 00878, 00919, 00929) want the last 12 months of distributions and the trailing yield on the ETF analysis page. This is an optional requirement in `docs/requirements-ears.md`.

## Requirements

### Requirement 1: Show distributions
**User story:** As an ETF investor, I want to see the last 12 months of distributions, so that I can judge the income of an ETF.

#### Acceptance criteria
1. WHERE dividend data is available for an ETF, THE analysis page SHALL list each distribution of the last 12 months with ex-dividend date, pay date when known, and amount per unit (REQ-INS-7).
2. WHERE dividend data is available, THE page SHALL show the trailing yield as the sum of the last 12 months of distributions divided by the latest close (REQ-INS-7).
3. WHILE a stock is selected, THE page SHALL not show the distribution list (REQ-INS-9).
4. IF no distribution was paid in the last 12 months, THEN THE page SHALL say so and show a yield of 0.
5. IF dividend data is not available, THEN THE page SHALL show "N/A" with the reason and SHALL not hide the rest of the analysis.

### Requirement 2: Source and storage
1. THE system SHALL read dividend data through `IEtfDividendProvider` in `TwStock.Core.Abstractions` (REQ-STO-2).
2. THE provider SHALL use only hosts in the HTTPS allowlist (REQ-SEC-2). Adding a host requires a change to the allowlist and its test.
3. THE system SHALL store distributions in SQLite through an EF Core migration and a repository, and SHALL fetch only distributions it does not have (REQ-DAT-4).
4. IF the provider fails, THEN THE system SHALL keep stored distributions and report the cause (REQ-DAT-3).

### Requirement 3: Correctness properties
1. FOR ANY list of distributions and any close above 0, THE trailing yield SHALL equal the sum of amounts in the 12-month window divided by the close.
2. FOR ANY list, a distribution on the day exactly 12 months before the reference date SHALL be counted once, and one a day earlier SHALL not be counted.
3. FOR ANY list, adding a distribution outside the window SHALL not change the yield.

## Open decision
The data source is not chosen. No TWSE or TPEx dividend endpoint has been verified yet (see the verified endpoints in the project notes). Task 1 is a spike that records a sample response and decides.
