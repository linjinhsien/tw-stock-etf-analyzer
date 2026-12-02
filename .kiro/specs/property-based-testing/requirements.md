# Property-based testing

## Introduction
Example tests pin known values. The domain also has rules that must hold for every input: an RSI is never outside 0 to 100, a parsed ROC date round-trips, portfolio weights add up to 1. Property tests check those rules over generated input and report the smallest failing case.

## Requirements

### Requirement 1: Indicator invariants
**User story:** As an analyst, I want indicators to stay in their valid range for any price series, so that scores and alerts never act on impossible values.

#### Acceptance criteria
1. FOR ANY series, EACH indicator SHALL return an array the same length as its input (REQ-TA-2).
2. FOR ANY series and period, THE SMA SHALL be empty before a full window and SHALL lie between the lowest and highest price of its window (REQ-TA-1).
3. FOR ANY series, THE RSI SHALL be empty for the first `period` positions and SHALL lie between 0 and 100 for both the Wilder and the simple method (REQ-TA-1).
4. FOR ANY series whose closes lie inside their day range, K and D SHALL lie between 0 and 100 (REQ-TA-1).
5. FOR ANY series, THE Bollinger lower band SHALL not exceed the middle band and the middle band SHALL not exceed the upper band (REQ-TA-1).
6. FOR ANY series, THE MACD histogram SHALL equal DIF minus signal wherever both exist, and SHALL be empty elsewhere (REQ-TA-1).
7. FOR ANY series shorter than the period, THE indicator SHALL return only empty values (REQ-TA-2).

### Requirement 2: Parser round trips
**User story:** As a user, I want exchange dates and numbers read exactly, so that prices are not shifted or lost.

#### Acceptance criteria
1. FOR ANY date from ROC year 10 to 200, formatting it as compact ROC, `yyy/MM/dd` or `yyy-MM-dd` and parsing it back SHALL return the same date (REQ-DAT-6).
2. FOR ANY text, `RocDate.TryParse` SHALL not throw (REQ-DAT-6).
3. FOR ANY value with two decimals, parsing its text with thousands separators SHALL return that value (REQ-QRY-4).
4. FOR ANY text that contains a letter, `MarketNumber` SHALL return no value (REQ-QRY-4, REQ-PF-7).
5. FOR ANY number of lots, converting to shares SHALL multiply by 1,000 (REQ-PF-4).

### Requirement 3: Portfolio invariants
**User story:** As an investor, I want portfolio totals to add up for any mix of priced and unpriced holdings.

#### Acceptance criteria
1. FOR ANY holdings and quotes, THE valuation SHALL leave holdings without a quote out of the totals and list them as unpriced (REQ-PF-6).
2. FOR ANY holdings with at least one quote, position weights SHALL add up to 1 (REQ-PF-8).
3. FOR ANY holdings with at least one quote, stock weight plus ETF weight SHALL equal 1 (REQ-PF-8).
4. FOR ANY holdings, THE total market value SHALL equal the sum of position market values (REQ-PF-5).

### Requirement 4: Counterexample policy
1. WHEN a property fails, THE developer SHALL stop and report the counterexample before changing code or the property.
2. THE test suite SHALL not narrow a generator or add a filter to avoid a counterexample.
