using System.Text;
using System.Text.Json;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
namespace TwStock.Query.Tests;

public class ResultPresentationTests
{
    private readonly FakeSource _data = new();

    private async Task<QueryResult> Run(string code, bool inMemory = false) => await new QueryEngine(_data).RunAsync(code, inMemory);

    /// <req>REQ-QRY-7</req>
    [Fact]
    public void REQ_QRY_7_builder_reads_anonymous_type_columns_in_declaration_order()
    {
        var r = ResultTableBuilder.Build(new[] { new { Code = "2330", Price = 1.5m, Lots = 3 } });
        Assert.Equal(QueryOutcome.Table, r.Outcome);
        Assert.Equal(["Code", "Price", "Lots"], r.Columns);
        Assert.Equal(["2330", 1.5m, 3], r.Rows[0]);
    }

    /// <req>REQ-QRY-7</req>
    [Fact]
    public void REQ_QRY_7_builder_scalar_null_and_simple_values()
    {
        Assert.Equal(QueryOutcome.Scalar, ResultTableBuilder.Build(42).Outcome);
        Assert.Equal(QueryOutcome.Empty, ResultTableBuilder.Build(null).Outcome);
        var r = ResultTableBuilder.Build(new[] { 1, 2, 3 });
        Assert.Equal(["Value"], r.Columns);
        Assert.Equal(3, r.Rows.Count);
    }

    /// <req>REQ-QRY-7</req>
    /// <req>REQ-PF-12</req>
    /// <req>REQ-QRY-14</req>
    [Fact]
    public async Task REQ_PF_12_holdings_join_sample_runs_with_the_expected_columns()
    {
        var sample = QuerySamples.All.Single(s => s.TitleKey == "QuerySample_HoldingsYield");
        var r = await Run(sample.Code);
        Assert.Equal(QueryOutcome.Table, r.Outcome);
        Assert.Equal(["Code", "Name", "Shares", "PEratio", "DividendYield"], r.Columns);
        Assert.Equal(["2834", "2886"], r.Rows.Select(x => x[0]));
    }

    /// <req>REQ-QRY-12</req>
    [Fact]
    public async Task REQ_QRY_12_csv_starts_with_utf8_bom_and_keeps_chinese_text()
    {
        var r = await Run("from s in STOCKJSONs where s.Code == \"2330\" select new { s.Code, s.Name, s.PEratio }");
        var bytes = ResultExporter.ToCsv(r);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3));
        Assert.Equal("Code,Name,PEratio\r\n2330,台積電,23.21\r\n", Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
    }

    /// <req>REQ-QRY-12</req>
    [Fact]
    public void REQ_QRY_12_csv_quotes_special_characters_and_neutralises_formulas()
    {
        var r = ResultTableBuilder.Build(new[] { new { A = "a,b", B = "say \"hi\"", C = "=1+1", D = -5, E = (string?)null } });
        var text = Encoding.UTF8.GetString(ResultExporter.ToCsv(r)).TrimStart('\uFEFF');
        Assert.Equal("A,B,C,D,E\r\n\"a,b\",\"say \"\"hi\"\"\",'=1+1,-5,\r\n", text);
    }

    /// <req>REQ-QRY-12</req>
    [Fact]
    public async Task REQ_QRY_12_json_is_an_array_of_objects_and_scalars_become_a_value()
    {
        var table = await Run("from h in Holdings orderby h.Code select new { h.Code, h.Shares }");
        using var doc = JsonDocument.Parse(ResultExporter.ToJson(table));
        Assert.Equal(3, doc.RootElement.GetArrayLength());
        Assert.Equal("00955", doc.RootElement[0].GetProperty("Code").GetString());
        Assert.Equal(2000, doc.RootElement[0].GetProperty("Shares").GetInt64());

        var scalar = await Run("Holdings.Count()");
        using var doc2 = JsonDocument.Parse(ResultExporter.ToJson(scalar));
        Assert.Equal(3, doc2.RootElement[0].GetProperty("Value").GetInt32());
    }

    /// <req>REQ-QRY-12</req>
    [Fact]
    public async Task REQ_QRY_12_json_writes_dates_as_iso_and_chinese_unescaped()
    {
        var r = await Run("from s in STOCKJSONs where s.Code == \"2330\" select new { s.Date, s.Name }");
        var json = ResultExporter.ToJson(r);
        Assert.Contains("\"2026-11-30\"", json, StringComparison.Ordinal);
        Assert.Contains("台積電", json, StringComparison.Ordinal);
    }

    /// <req>REQ-STO-5</req>
    [Fact]
    public async Task REQ_STO_5_translation_failure_is_reported_and_can_rerun_in_memory()
    {
        var factory = new UntranslatableFactory(_data);
        var engine = new QueryEngine(factory);
        var first = await engine.RunAsync("Holdings.Count()");
        Assert.Equal(QueryOutcome.TranslationError, first.Outcome);
        Assert.False(first.Succeeded);
        Assert.Contains("could not be translated", first.Message, StringComparison.Ordinal);

        var second = await engine.RunAsync("Holdings.Count()", inMemory: true);
        Assert.Equal(QueryOutcome.Scalar, second.Outcome);
        Assert.Equal(3, second.Scalar);
    }

    /// <summary>Stands in for EF Core: SQL mode throws the "could not be translated" error that the console must catch.</summary>
    private sealed class UntranslatableFactory(FakeSource inner) : IQueryDataSourceFactory
    {
        public Task<IQueryDataSource> CreateAsync(bool inMemory, CancellationToken ct = default) =>
            Task.FromResult<IQueryDataSource>(inMemory ? inner : new Failing(inner));
    }

    private sealed class Failing(FakeSource inner) : IQueryDataSource
    {
        public IQueryable<StockValuation> STOCKJSONs => inner.STOCKJSONs;
        public IQueryable<Instrument> Instruments => inner.Instruments;
        public IQueryable<DailyPrice> Prices => inner.Prices;
        public IQueryable<WatchlistEntry> Watchlist => inner.Watchlist;
        public IQueryable<Holding> Holdings => throw new InvalidOperationException("The LINQ expression 'x' could not be translated.");
        public IQueryable<InstitutionalFlow> InstitutionalFlows => inner.InstitutionalFlows;
        public IReadOnlyList<TwStock.Core.Portfolio.PositionValuation> Positions => inner.Positions;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

public class QueryLibraryTests
{
    private sealed class MemoryRepository : IQueryRepository
    {
        private readonly Dictionary<int, SavedQuery> _items = [];
        public Task<IReadOnlyList<SavedQuery>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SavedQuery>>(_items.Values.OrderBy(x => x.Name).ToList());
        public Task<SavedQuery?> GetAsync(int id, CancellationToken ct = default) => Task.FromResult(_items.GetValueOrDefault(id));
        public Task<SavedQuery> SaveAsync(SavedQuery query, CancellationToken ct = default)
        {
            var saved = query.Id == 0 ? query with { Id = _items.Count + 1 } : query;
            _items[saved.Id] = saved;
            return Task.FromResult(saved);
        }
        public Task<bool> DeleteAsync(int id, CancellationToken ct = default) => Task.FromResult(_items.Remove(id));
    }

    private readonly MemoryRepository _repo = new();

    /// <req>REQ-QRY-11</req>
    [Fact]
    public async Task REQ_QRY_11_save_open_update_and_delete()
    {
        var library = new QueryLibrary(_repo, new FixedClock(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)));
        var saved = await library.SaveAsync("  高殖利率 ", "Holdings.Count()");
        Assert.NotEqual(0, saved.Id);
        Assert.Equal("高殖利率", saved.Name);
        Assert.Equal(new DateTime(2026, 12, 1), saved.UpdatedAt);

        var updated = await library.SaveAsync("高殖利率", "Holdings.Count() + 1", saved.Id);
        Assert.Equal(saved.Id, updated.Id);
        Assert.Equal("Holdings.Count() + 1", (await library.OpenAsync(saved.Id))!.Text);
        Assert.Single(await library.ListAsync());

        Assert.True(await library.DeleteAsync(saved.Id));
        Assert.Null(await library.OpenAsync(saved.Id));
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public void REQ_QRY_11_linq_text_round_trips_name_and_multiline_query()
    {
        const string code = "from h in Holdings\nwhere h.Shares > 1000\nselect new { h.Code, Note = \"<a & b>\" }";
        var text = QueryLibrary.ToLinq("持股 & <殖利率>", code);
        Assert.StartsWith("<Query Kind=\"Expression\">", text, StringComparison.Ordinal);
        var (name, body) = QueryLibrary.FromLinq(text);
        Assert.Equal("持股 & <殖利率>", name);
        Assert.Equal(code, body);
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public void REQ_QRY_11_headerless_text_and_crlf_files_import_as_plain_queries()
    {
        Assert.Equal((null, "Holdings.Count()"), QueryLibrary.FromLinq("\uFEFFHoldings.Count()"));
        var (name, body) = QueryLibrary.FromLinq("<Query Kind=\"Statements\">\r\n  <Name>x</Name>\r\n</Query>\r\n\r\nvar n = 1;\r\nn");
        Assert.Equal("x", name);
        Assert.Equal("var n = 1;\nn", body);
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public async Task REQ_QRY_11_export_then_import_a_linq_file_and_the_query_still_runs()
    {
        var path = Path.Combine(Path.GetTempPath(), $"twstock-{Guid.NewGuid():N}.linq");
        try
        {
            var sample = QuerySamples.All.Single(s => s.TitleKey == "QuerySample_HoldingsYield");
            await QueryLibrary.ExportFileAsync(path, "Holdings join", sample.Code);
            Assert.NotEqual(0xEF, (await File.ReadAllBytesAsync(path))[0]);

            var imported = await new QueryLibrary(_repo).ImportFileAsync(path);
            Assert.Equal("Holdings join", imported.Name);
            var result = await new QueryEngine(new FakeSource()).RunAsync(imported.Text);
            Assert.Equal(QueryOutcome.Table, result.Outcome);

            var plain = Path.ChangeExtension(path, ".txt");
            await File.WriteAllTextAsync(plain, "Holdings.Count()");
            Assert.Equal(Path.GetFileNameWithoutExtension(plain), (await new QueryLibrary(_repo).ImportFileAsync(plain)).Name);
            File.Delete(plain);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
