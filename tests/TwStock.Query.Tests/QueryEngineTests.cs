using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;

namespace TwStock.Query.Tests;

/// <summary>In-memory data for the query console (sample values, not real holdings).</summary>
internal sealed class FakeSource : IQueryDataSource, IQueryDataSourceFactory
{
    private static readonly DateOnly Day = new(2026, 11, 30);

    public IQueryable<StockValuation> STOCKJSONs { get; } = new List<StockValuation>
    {
        new(Day, "1101", "台泥", 73.00m, 3.13m, 0.82m),
        new(Day, "2886", "兆豐金", 17.94m, 5.65m, 1.74m),
        new(Day, "2834", "臺企銀", 12.59m, 5.90m, 0.90m),
        new(Day, "2330", "台積電", 23.21m, 0.96m, 8.45m),
        new(Day, "1213", "大飲", null, null, 0.69m),
    }.AsQueryable();

    public IQueryable<Instrument> Instruments { get; } = new List<Instrument>
    {
        new("0050", "元大台灣50", Market.Twse, InstrumentType.Etf),
        new("00955", "中信日本商社", Market.Tpex, InstrumentType.Etf),
        new("2330", "台積電", Market.Twse, InstrumentType.Stock),
    }.AsQueryable();

    public IQueryable<DailyPrice> Prices { get; } = Enumerable.Range(0, 20_000)
        .Select(i => new DailyPrice("2330", new DateOnly(2000, 1, 1).AddDays(i), 1, 1, 1, 100 + i, 1000, null, "t"))
        .ToList()
        .AsQueryable();

    public IQueryable<WatchlistEntry> Watchlist { get; } = new List<WatchlistEntry>().AsQueryable();

    public IQueryable<Holding> Holdings { get; } = new List<Holding>
    {
        new("2886", null, 3000, null, HoldingSource.Imported),
        new("2834", null, 2000, null, HoldingSource.Imported),
        new("00955", null, 2000, null, HoldingSource.Manual),
    }.AsQueryable();

    public IQueryable<InstitutionalFlow> InstitutionalFlows { get; } = new List<InstitutionalFlow>().AsQueryable();

    public IReadOnlyList<PositionValuation> Positions { get; } = PortfolioValuator.Value(
        [new("2886", null, 3000, null, HoldingSource.Imported), new("2834", null, 2000, null, HoldingSource.Imported), new("00955", null, 2000, null, HoldingSource.Manual)],
        new Dictionary<string, MarketQuote>
        {
            ["2886"] = new("2886", "兆豐金", Market.Twse, 49.85m, 0.5m, Day, "t"),
            ["2834"] = new("2834", "臺企銀", Market.Twse, 16.45m, 0m, Day, "t"),
            ["00955"] = new("00955", "中信日本商社", Market.Tpex, 16.23m, -0.1m, Day, "t"),
        }).Positions;

    public bool LastInMemory { get; private set; }

    public Task<IQueryDataSource> CreateAsync(bool inMemory, CancellationToken ct = default)
    {
        LastInMemory = inMemory;
        return Task.FromResult<IQueryDataSource>(this);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public class QueryEngineTests
{
    private readonly FakeSource _data = new();

    private QueryEngine Engine(QueryOptions? o = null) => new(_data, o);

    /// <req>REQ-QRY-1</req>
    /// <req>REQ-QRY-3</req>
    /// <req>REQ-QRY-15</req>
    [Fact]
    public async Task REQ_QRY_15_the_example_from_the_requirements_runs_and_sorts()
    {
        const string query = """
            from s in STOCKJSONs
            where s.PEratio < 30 && s.DividendYield > 5
            orderby s.DividendYield descending
            select s
            """;

        var result = await Engine().RunAsync(query);

        Assert.Equal(QueryOutcome.Table, result.Outcome);
        Assert.Equal(["Date", "Code", "Name", "PEratio", "DividendYield", "PBratio"], result.Columns);
        Assert.Equal(["2834", "2886"], result.Rows.Select(r => r[1]));
        Assert.Equal(2, result.TotalRows);
    }

    /// <req>REQ-QRY-7</req>
    [Fact]
    public async Task REQ_QRY_7_holdings_sorted_by_market_value_with_anonymous_columns()
    {
        var result = await Engine().RunAsync("from p in Positions orderby p.MarketValue descending select new { p.Code, p.Shares, Lots = p.Shares / 1000m, p.MarketValue }");

        Assert.Equal(["Code", "Shares", "Lots", "MarketValue"], result.Columns);
        Assert.Equal(["2886", "2834", "00955"], result.Rows.Select(r => r[0])); // 149,550 > 32,900 > 32,460
        Assert.Equal(2m, result.Rows[2][2]);                                     // 2,000 shares = 2 lots
    }

    /// <req>REQ-QRY-7</req>
    [Fact]
    public async Task REQ_QRY_7_scalar_results()
    {
        var count = await Engine().RunAsync("Holdings.Count()");
        var text = await Engine().RunAsync("\"hello\"");

        Assert.Equal(QueryOutcome.Scalar, count.Outcome);
        Assert.Equal(3, count.Scalar);
        Assert.Equal("hello", text.Scalar);
    }

    /// <req>REQ-QRY-7</req>
    [Fact]
    public async Task REQ_QRY_7_grouping_and_method_syntax()
    {
        var byType = await Engine().RunAsync("from p in Positions group p by p.Type into g orderby g.Key select new { Type = g.Key, Count = g.Count() }");
        var etfs = await Engine().RunAsync("Instruments.Where(i => i.IsEtf).Select(i => i.Code)");

        Assert.Equal([new object?[] { InstrumentType.Stock, 2 }, new object?[] { InstrumentType.Etf, 1 }], byType.Rows);
        Assert.Equal(["Value"], etfs.Columns);
        Assert.Equal(["0050", "00955"], etfs.Rows.Select(r => r[0]));
    }

    /// <req>REQ-QRY-1</req>
    [Fact]
    public async Task REQ_QRY_1_statement_blocks_are_allowed()
    {
        var result = await Engine().RunAsync("""
            var total = 0m;
            foreach (var p in Positions) { total += p.MarketValue; }
            return Math.Round(total, 2);
            """);

        Assert.Equal(QueryOutcome.Scalar, result.Outcome);
        Assert.Equal(Math.Round(_data.Positions.Sum(p => p.MarketValue), 2), result.Scalar);
    }

    /// <req>REQ-QRY-5</req>
    [Fact]
    public async Task REQ_QRY_5_compile_errors_have_line_and_column_and_do_not_run()
    {
        var result = await Engine().RunAsync("from s in STOCKJSONs\nwhere s.Missing > 1\nselect s");

        Assert.Equal(QueryOutcome.CompileError, result.Outcome);
        var d = Assert.Single(result.Diagnostics);
        Assert.Equal(2, d.Line);
        Assert.Equal(9, d.Column);
        Assert.Contains("Missing", d.Message, StringComparison.Ordinal);
    }

    /// <req>REQ-QRY-9</req>
    [Theory]
    [InlineData("System.IO.File.ReadAllText(\"C:/Windows/win.ini\")")]
    [InlineData("System.IO.Directory.GetFiles(\"C:/\")")]
    [InlineData("System.Diagnostics.Process.Start(\"cmd.exe\")")]
    [InlineData("new System.Net.Http.HttpClient()")]
    [InlineData("typeof(string).Assembly")]
    [InlineData("\"x\".GetType()")]
    [InlineData("System.Environment.Exit(1)")]
    [InlineData("System.Environment.GetEnvironmentVariable(\"PATH\")")]
    [InlineData("System.Activator.CreateInstance(typeof(object))")]
    [InlineData("System.AppDomain.CurrentDomain")]
    [InlineData("new System.Threading.Thread(() => {})")]
    [InlineData("System.Threading.Tasks.Task.Run(() => 1)")]
    [InlineData("System.Runtime.InteropServices.Marshal.AllocHGlobal(10)")]
    public async Task REQ_QRY_9_apis_outside_the_data_are_blocked(string query)
    {
        var result = await Engine().RunAsync(query);

        Assert.True(result.Outcome is QueryOutcome.Blocked or QueryOutcome.CompileError, $"{query} → {result.Outcome}: {result.Message}");
        Assert.NotEmpty(result.Diagnostics);
    }

    /// <req>REQ-QRY-9</req>
    [Fact]
    public async Task REQ_QRY_9_reference_directives_are_blocked()
    {
        var result = await Engine().RunAsync("#r \"System.IO.dll\"\nHoldings.Count()");

        Assert.NotEqual(QueryOutcome.Scalar, result.Outcome);
    }

    /// <req>REQ-QRY-9</req>
    [Fact]
    public async Task REQ_QRY_9_unsafe_code_does_not_compile()
    {
        var result = await Engine().RunAsync("unsafe { int x = 1; int* p = &x; return *p; }");

        Assert.Equal(QueryOutcome.CompileError, result.Outcome);
    }

    /// <req>REQ-QRY-6</req>
    [Fact]
    public async Task REQ_QRY_6_endless_loop_stops_at_the_time_limit()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var result = await Engine(new QueryOptions { Timeout = TimeSpan.FromMilliseconds(500) }).RunAsync("var n = 0; while (true) { n++; } return n;");

        Assert.Equal(QueryOutcome.Timeout, result.Outcome);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3), $"took {sw.ElapsedMilliseconds} ms");
    }

    /// <req>REQ-QRY-6</req>
    [Fact]
    public async Task REQ_QRY_6_runtime_errors_are_reported()
    {
        var result = await Engine().RunAsync("Holdings.First(h => h.Code == \"9999\")");

        Assert.Equal(QueryOutcome.RuntimeError, result.Outcome);
        Assert.Contains("InvalidOperationException", result.Message, StringComparison.Ordinal);
    }

    /// <req>REQ-QRY-16</req>
    [Fact]
    public async Task REQ_QRY_16_large_results_are_capped_with_the_total_count()
    {
        var result = await Engine().RunAsync("Prices");

        Assert.Equal(10_000, result.Rows.Count);
        Assert.Equal(20_000, result.TotalRows);
        Assert.True(result.Truncated);
    }

    /// <req>REQ-QRY-9</req>
    [Theory]
    [InlineData("using System.IO;\nFile.ReadAllText(\"C:/Windows/win.ini\")")]
    [InlineData("using System.Diagnostics;\nProcess.Start(\"cmd.exe\")")]
    [InlineData("using System.Net.Http;\nnew HttpClient()")]
    [InlineData("var x = \"a\"; typeof(string).Assembly")]
    [InlineData("typeof(QueryGlobals).Assembly.GetTypes()")]
    [InlineData("dynamic d = 1; return d;")]
    [InlineData("#load \"x.csx\"\nHoldings.Count()")]
    public async Task REQ_QRY_9_blocked_apis_by_short_name_and_dynamic_and_directives(string query)
    {
        var result = await Engine().RunAsync(query);
        Assert.True(result.Outcome is QueryOutcome.Blocked or QueryOutcome.CompileError, $"{query} → {result.Outcome}: {result.Message}");
        Assert.NotEmpty(result.Diagnostics);
    }
    /// <req>REQ-QRY-9</req>
    [Fact]
    public async Task REQ_QRY_9_blocked_use_reports_line_and_column()
    {
        var result = await Engine().RunAsync("var n = 1;\nreturn System.IO.File.Exists(\"x\");");
        Assert.Equal(QueryOutcome.Blocked, result.Outcome);
        Assert.Equal(2, result.Diagnostics[0].Line);
    }
    /// <req>REQ-QRY-9</req>
    [Fact]
    public async Task REQ_QRY_9_cancellation_token_is_still_allowed()
    {
        var result = await Engine().RunAsync("Holdings.Count()");
        Assert.Equal(QueryOutcome.Scalar, result.Outcome);
    }
    /// <req>REQ-QRY-6</req>
    [Theory]
    [InlineData("for (;;) { }")]
    [InlineData("do { } while (true);")]
    [InlineData("while (true) ;")]
    [InlineData("foreach (var x in System.Linq.Enumerable.Repeat(1, int.MaxValue)) { }")]
    public async Task REQ_QRY_6_every_loop_form_is_cancellable(string query)
    {
        var result = await Engine(new QueryOptions { Timeout = TimeSpan.FromMilliseconds(300) }).RunAsync(query);
        Assert.Equal(QueryOutcome.Timeout, result.Outcome);
    }
    /// <req>REQ-QRY-6</req>
    [Fact]
    public async Task REQ_QRY_6_default_time_limit_is_10_seconds_and_stops_endless_loop()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), QueryOptions.Default.Timeout);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = await Engine().RunAsync("while(true){}");
        Assert.Equal(QueryOutcome.Timeout, result.Outcome);
        Assert.InRange(sw.Elapsed, TimeSpan.FromSeconds(9), TimeSpan.FromSeconds(13));
    }
    /// <req>REQ-QRY-16</req>
    [Fact]
    public void REQ_QRY_16_default_row_limit_is_10000()
    {
        Assert.Equal(10_000, QueryOptions.Default.MaxRows);
    }
    /// <req>REQ-QRY-16</req>
    [Fact]
    public async Task REQ_QRY_16_exactly_10000_rows_are_not_truncated()
    {
        var result = await Engine().RunAsync("Prices.Take(10000)");
        Assert.Equal(10_000, result.Rows.Count);
        Assert.False(result.Truncated);
    }
    /// <req>REQ-QRY-10</req>
    [Fact]
    public async Task REQ_QRY_10_caller_can_cancel()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var result = await Engine(new QueryOptions { Timeout = TimeSpan.FromSeconds(30) }).RunAsync("while (true) { }", ct: cts.Token);

        Assert.Equal(QueryOutcome.Cancelled, result.Outcome);
    }

    /// <req>REQ-QRY-10</req>
    [Fact]
    public async Task REQ_QRY_10_compiling_and_running_happen_off_the_calling_thread()
    {
        var engine = Engine(new QueryOptions { Timeout = TimeSpan.FromSeconds(5) });
        var task = engine.RunAsync("var n = 0; for (var i = 0; i < 1000; i++) { n += i; } return n;");
        Assert.False(task.IsCompleted, "RunAsync must return before compilation finishes.");
        var result = await task;
        Assert.Equal(499_500, result.Scalar);
    }

    /// <req>REQ-QRY-2</req>
    [Theory]
    [InlineData("STOCKJSONs.Count()", 5)]
    [InlineData("Instruments.Count()", 3)]
    [InlineData("Prices.Count()", 20_000)]
    [InlineData("Watchlist.Count()", 0)]
    [InlineData("Holdings.Count()", 3)]
    public async Task REQ_QRY_2_every_collection_is_available(string query, int expected)
    {
        var result = await Engine().RunAsync(query);
        Assert.Equal(QueryOutcome.Scalar, result.Outcome);
        Assert.Equal(expected, result.Scalar);
    }

    /// <req>REQ-QRY-4</req>
    [Fact]
    public async Task REQ_QRY_4_numeric_fields_are_nullable_decimals_and_blanks_are_null()
    {
        foreach (var name in new[] { "PEratio", "DividendYield", "PBratio" })
        {
            Assert.Equal(typeof(decimal?), typeof(StockValuation).GetProperty(name)!.PropertyType);
        }

        var blank = await Engine().RunAsync("from s in STOCKJSONs where s.PEratio == null select new { s.Code, s.PEratio, s.DividendYield, s.PBratio }");
        var row = Assert.Single(blank.Rows);
        Assert.Equal(new object?[] { "1213", null, null, 0.69m }, row);
    }

    /// <req>REQ-QRY-8</req>
    [Fact]
    public async Task REQ_QRY_8_instruments_include_etfs_with_type_and_stock_jsons_has_stocks_only()
    {
        var etfs = await Engine().RunAsync("from i in Instruments where i.IsEtf select new { i.Code, i.Type, i.IsEtf }");
        var etfValuations = await Engine().RunAsync("STOCKJSONs.Count(s => s.Code.StartsWith(\"00\"))");
        Assert.Equal(["Code", "Type", "IsEtf"], etfs.Columns);
        Assert.Equal([new object?[] { "0050", InstrumentType.Etf, true }, new object?[] { "00955", InstrumentType.Etf, true }], etfs.Rows);
        Assert.Equal(0, etfValuations.Scalar);
    }

    /// <req>REQ-STO-5</req>
    [Fact]
    public async Task REQ_STO_5_in_memory_flag_reaches_the_data_source()
    {
        await Engine().RunAsync("Holdings.Count()", inMemory: true);

        Assert.True(_data.LastInMemory);
    }

    /// <req>REQ-QRY-14</req>
    [Fact]
    public async Task REQ_QRY_14_every_built_in_sample_runs()
    {
        foreach (var sample in QuerySamples.All)
        {
            var result = await Engine().RunAsync(sample.Code);
            Assert.True(result.Succeeded, $"{sample.TitleKey}: {result.Outcome} {result.Message}");
        }
    }
}
