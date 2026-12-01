using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Infrastructure.Http;
using TwStock.Infrastructure.Persistence;
using TwStock.Infrastructure.Providers;

namespace TwStock.Infrastructure.Tests;

/// <summary>Runs only when the environment variable TWSTOCK_LIVE=1, so <c>dotnet test</c> stays offline by default (REQ-TST-2).</summary>
public sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("TWSTOCK_LIVE") != "1")
        {
            Skip = "Live test: set TWSTOCK_LIVE=1 to call the real TWSE and TPEx endpoints.";
        }
    }
}

[Trait("Category", "Live")]
public sealed class LiveTests
{
    /// <req>REQ-INS-2</req>
    /// <req>REQ-DAT-4</req>
    [LiveFact]
    public async Task Live_reference_data_update_against_real_endpoints()
    {
        await using var db = TestDatabase.File();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddTwStockStorage(new DatabaseOptions(db.Path))
            .AddTwStockHttp()          // real throttling, retries and timeouts
            .AddTwStockProviders()
            .BuildServiceProvider();
        await services.GetRequiredService<DatabaseManager>().InitializeAsync();

        var results = await services.GetRequiredService<ReferenceDataUpdater>().UpdateAsync();

        Assert.All(results, r => Assert.True(r.Fetched, $"{r.Dataset}: {r.Error}"));
        var instruments = await services.GetRequiredService<IInstrumentRepository>().GetAllAsync();
        Assert.True(instruments.Count > 2000, $"instruments: {instruments.Count}");
        Assert.True(instruments.Count(i => i.IsEtf) > 300, $"ETFs: {instruments.Count(i => i.IsEtf)}");
        Assert.Contains(instruments, i => i is { Code: "0050", Type: InstrumentType.Etf, Market: Market.Twse });
        Assert.Contains(instruments, i => i is { Code: "00679B", Type: InstrumentType.Etf, Market: Market.Tpex });
        Assert.True((await services.GetRequiredService<IValuationRepository>().GetLatestAsync()).Count > 900);
    }

    /// <req>REQ-DAT-9</req>
    /// <req>REQ-CHP-1</req>
    /// <req>REQ-INS-6</req>
    [LiveFact]
    public async Task Live_realtime_institutional_and_nav()
    {
        await using var services = new ServiceCollection().AddLogging().AddTwStockHttp().AddTwStockProviders()
            .AddTwStockStorage(new DatabaseOptions(":memory:"))
            .BuildServiceProvider();

        // 00955 中信日本商社 is listed on TPEx (上櫃), per the ISIN list.
        var quotes = await services.GetRequiredService<IRealtimeQuoteProvider>().GetAsync([("2330", Market.Twse), ("00679B", Market.Tpex), ("00955", Market.Tpex)]);
        Assert.Equal(3, quotes.Count);
        Assert.All(quotes, q => Assert.True(q.Price > 0 || q.PreviousClose > 0, q.Code));

        // Most recent weekday that is at least 2 days old, so the data is surely published.
        var day = DateOnly.FromDateTime(DateTime.Today).AddDays(-2);
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            day = day.AddDays(-1);
        }

        foreach (var p in services.GetServices<IInstitutionalProvider>())
        {
            var rows = await p.GetDayAsync(day);
            Assert.True(rows.Count > 100 || rows.Count == 0, $"{p.Name} {day}: {rows.Count} rows"); // 0 only on an unlisted holiday
        }

        var navs = await services.GetRequiredService<IEtfNavProvider>().GetLatestAsync();
        Assert.True(navs.Count > 200, $"NAV rows: {navs.Count}");
        Assert.Contains(navs, n => n.Code == "00955");
    }

    /// <req>REQ-DAT-1</req>
    [LiveFact]
    public async Task Live_price_history_from_each_source()
    {
        await using var services = new ServiceCollection().AddLogging().AddTwStockHttp().AddTwStockProviders()
            .AddTwStockStorage(new DatabaseOptions(":memory:"))
            .BuildServiceProvider();
        var month = DateOnly.FromDateTime(DateTime.Today).AddMonths(-1);

        foreach (var provider in services.GetServices<IPriceHistoryProvider>())
        {
            var (code, market) = provider.Supports(Market.Twse) ? ("2330", Market.Twse) : ("00679B", Market.Tpex);
            var rows = await provider.GetMonthAsync(code, market, month.Year, month.Month);
            Assert.True(rows.Count >= 15, $"{provider.Name} {code} {month:yyyy-MM}: {rows.Count} rows");
            Assert.All(rows, r => Assert.True(r.Close > 0));
        }
    }
}
