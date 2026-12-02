# Design: property-based testing

## Tooling
FsCheck.Xunit 3.3.2 (version in `Directory.Packages.props`). Tests use `[Property]` and run 100 cases by default. The suite lives in `tests/TwStock.Core.Tests/Properties/`.

## Generators
FsCheck generates plain arrays and integers. `Generators` maps them to valid domain input so a property needs no custom `Arbitrary`:

| Helper | Maps to |
|---|---|
| `Prices(int[])` | positive prices from 1.00 to 1000.99 |
| `Period(int, max)` | period from 1 to `max` |
| `RocRangeDate(int)` | date with ROC year 10 to 200 (6 or 7 digit compact text) |

Every mapping accepts any input, so no case is discarded. This keeps the number of real cases at 100 and avoids filters that could hide a counterexample.

## Properties and requirements

| File | Properties | Requirements |
|---|---|---|
| `IndicatorProperties.cs` | SMA length and null prefix; SMA within window; RSI range; KD range; Bollinger order; MACD histogram; short series | REQ-TA-1, REQ-TA-2 |
| `ParsingAndTimeProperties.cs` | ROC round trip; `TryParse` no throw; number round trip; letters give null; whole-number `ParseLong`; lots to shares | REQ-DAT-6, REQ-QRY-4, REQ-PF-7, REQ-PF-4 |
| `PortfolioProperties.cs` | weights sum to 1; unpriced left out; totals equal sums | REQ-PF-5, REQ-PF-6, REQ-PF-8 |

## Does a property catch a real bug?
`tools/mutation-check.ps1` changes `Indicators.cs` one way at a time and runs the properties. A mutation that no property fails is a gap.

| Mutation | Killed by |
|---|---|
| SMA divides by period + 1 | SMA within window |
| RSI formula can exceed 100 | RSI range; simple RSI equals its definition |
| Bollinger lower band above middle | Bollinger order |

The first run left the RSI mutation alive, because random prices rarely give an extreme RSI. The property "simple RSI equals 100 × gains / (gains + losses)" was added to close the gap, and it also exposed a real rounding bug in `RsiMethod.Simple` (fixed; regression test `REQ_TA_1_simple_rsi_of_a_flat_window_after_losses_is_50`).

## Not covered yet
- `TwStock.Query`: `QuerySafety` should reject every blocked namespace in any expression position, and `LoopCancellationRewriter` should keep the result of any loop-free script unchanged.
- `TwStock.Infrastructure`: repository upsert should be idempotent (running it twice leaves the same rows).
- `HoldingDiff`: applying a diff to the old holdings should give the new holdings.
