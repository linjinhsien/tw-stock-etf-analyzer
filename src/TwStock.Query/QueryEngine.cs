using System.Collections;
using System.Diagnostics;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;

namespace TwStock.Query;

/// <summary>
/// Compiles and runs C# LINQ queries against the local data (REQ-QRY-1 to REQ-QRY-10, REQ-QRY-16).
/// Runs on a background thread with a time limit; results are turned into a table.
/// </summary>
public sealed class QueryEngine(IQueryDataSourceFactory sources, QueryOptions? options = null)
{
    private static readonly string[] Imports =
    [
        "System", "System.Linq", "System.Collections.Generic", "TwStock.Core.Models", "TwStock.Core.Portfolio",
    ];

    private static readonly Lazy<ScriptOptions> Script = new(() => ScriptOptions.Default
        .WithReferences(
            typeof(object).Assembly,
            Assembly.Load("System.Runtime"),
            Assembly.Load("System.Collections"),
            typeof(Enumerable).Assembly,
            typeof(Queryable).Assembly,
            typeof(Holding).Assembly,
            typeof(QueryGlobals).Assembly)
        .WithImports(Imports)
        .WithAllowUnsafe(false)
        .WithOptimizationLevel(OptimizationLevel.Release)
        .WithEmitDebugInformation(false));

    private readonly QueryOptions _options = options ?? QueryOptions.Default;

    /// <param name="inMemory">Run against in-memory copies of the data (after a <see cref="QueryOutcome.TranslationError"/>).</param>
    /// <remarks>
    /// Compiling, checking and running all happen on a thread-pool thread, so the caller (the UI thread) is never blocked,
    /// even by the first Roslyn compilation, which takes about a second (REQ-QRY-10).
    /// </remarks>
    public Task<QueryResult> RunAsync(string code, bool inMemory = false, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(code);
        return Task.Run(
            async () =>
            {
                var clock = Stopwatch.StartNew();
                try
                {
                    return await RunCoreAsync(code, inMemory, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    // Cancelled while compiling or checking, before the query started.
                    return QueryResult.Fail(QueryOutcome.Cancelled, "The query was cancelled.", clock.Elapsed);
                }
            },
            CancellationToken.None);
    }

    private async Task<QueryResult> RunCoreAsync(string code, bool inMemory, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();

        if (string.IsNullOrWhiteSpace(code))
        {
            return QueryResult.Fail(QueryOutcome.Empty, "The query is empty.", clock.Elapsed);
        }

        // 1. Compile the user's text as written so error positions match what they typed (REQ-QRY-5).
        var original = CSharpScript.Create<object>(code, Script.Value, typeof(QueryGlobals));
        var compilation = original.GetCompilation();
        var errors = compilation.GetDiagnostics(ct).Where(d => d.Severity == DiagnosticSeverity.Error).Select(Diagnostic).ToList();
        if (errors.Count > 0)
        {
            return QueryResult.Fail(QueryOutcome.CompileError, errors[0].Message, clock.Elapsed, errors);
        }

        // 2. Block APIs outside the data (REQ-QRY-9).
        var blocked = QuerySafety.Check(compilation);
        if (blocked.Count > 0)
        {
            return QueryResult.Fail(QueryOutcome.Blocked, blocked[0].Message, clock.Elapsed, blocked);
        }

        // 3. Make loops cancellable, then run on a background thread with a time limit (REQ-QRY-6, REQ-QRY-10).
        var tree = compilation.SyntaxTrees.Single();
        var rewritten = new LoopCancellationRewriter().Visit(tree.GetRoot(ct)).ToFullString();
        var script = CSharpScript.Create<object>(rewritten, Script.Value, typeof(QueryGlobals));

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(_options.Timeout);
        var work = Task.Run(() => ExecuteAsync(script, inMemory, limit.Token), CancellationToken.None);

        try
        {
            var result = await work.WaitAsync(_options.Timeout + TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
            return result with { Elapsed = clock.Elapsed };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return QueryResult.Fail(QueryOutcome.Cancelled, "The query was cancelled.", clock.Elapsed);
        }
        catch (TimeoutException)
        {
            // The query ignored cancellation (e.g. a long single SQL statement); it is abandoned.
            return QueryResult.Fail(QueryOutcome.Timeout, TimeoutMessage(), clock.Elapsed);
        }
        catch (OperationCanceledException)
        {
            return QueryResult.Fail(QueryOutcome.Timeout, TimeoutMessage(), clock.Elapsed);
        }
    }

    private async Task<QueryResult> ExecuteAsync(Script<object> script, bool inMemory, CancellationToken ct)
    {
        await using var source = await sources.CreateAsync(inMemory, ct).ConfigureAwait(false);
        try
        {
            var state = await script.RunAsync(new QueryGlobals(source, ct), cancellationToken: ct).ConfigureAwait(false);
            return ResultTableBuilder.Build(state.ReturnValue, _options, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e) when (IsTranslationFailure(e))
        {
            return QueryResult.Fail(QueryOutcome.TranslationError, Unwrap(e).Message, TimeSpan.Zero);
        }
        catch (Exception e)
        {
            var inner = Unwrap(e);
            if (inner is OperationCanceledException)
            {
                throw inner;
            }

            return QueryResult.Fail(QueryOutcome.RuntimeError, $"{inner.GetType().Name}: {inner.Message}", TimeSpan.Zero);
        }
    }

    private static bool IsTranslationFailure(Exception e) =>
        Unwrap(e) is InvalidOperationException ioe && ioe.Message.Contains("could not be translated", StringComparison.OrdinalIgnoreCase);

    private static Exception Unwrap(Exception e) =>
        e is TargetInvocationException { InnerException: { } inner } ? Unwrap(inner) : e is AggregateException { InnerExceptions.Count: 1 } a ? Unwrap(a.InnerExceptions[0]) : e;

    private static QueryDiagnostic Diagnostic(Diagnostic d)
    {
        var pos = d.Location.GetLineSpan().StartLinePosition;
        return new QueryDiagnostic(pos.Line + 1, pos.Character + 1, $"{d.Id}: {d.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}");
    }

    private string TimeoutMessage() => $"The query ran longer than {_options.Timeout.TotalSeconds:0} seconds and was stopped.";
}
