# Design: ETF dividends

## Components

```text
TwStock.Core
  Models/EtfDistribution            record(Code, ExDate, PayDate?, AmountPerUnit)
  Analysis/EtfYield                 pure: TrailingYield(distributions, close, asOf)
  Abstractions/IEtfDividendProvider Task<IReadOnlyList<EtfDistribution>> GetAsync(code, ct)
  Abstractions/IEtfDistributionRepository

TwStock.Infrastructure
  Providers/<chosen source>         implements IEtfDividendProvider (after the spike)
  Persistence/EtfDistributionRepository + migration "AddEtfDistributions"

TwStock.UI
  Analysis page, ETF only: distribution table and trailing yield card
  SharedResource keys in en-US and zh-TW
```

## Yield rule
`TrailingYield = sum(AmountPerUnit where asOf - 12 months <= ExDate <= asOf) / close * 100`.
It is a pure function in Core so it is covered by property tests and needs no network.

## Decisions
- ExDate decides the window, because the amount belongs to the holder on that date.
- Amounts are `decimal`.
- The provider is optional like `MisEtfNavProvider`: a failure gives "N/A" and a warning, not an exception.

## Risks
- No verified data source yet. If no public endpoint with stable fields exists, the feature stays optional and the requirement stays deferred in `docs/manual-verification.md`.
