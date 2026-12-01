namespace TwStock.Query;

public enum QueryOutcome
{
    /// <summary>The result is a sequence, shown as a table.</summary>
    Table,

    /// <summary>The result is a single value (e.g. <c>Holdings.Count()</c>).</summary>
    Scalar,

    /// <summary>The query returned null or nothing.</summary>
    Empty,

    /// <summary>C# compile errors (REQ-QRY-5).</summary>
    CompileError,

    /// <summary>The query uses an API that is not allowed (REQ-QRY-9).</summary>
    Blocked,

    /// <summary>The query threw while running (REQ-QRY-6).</summary>
    RuntimeError,

    /// <summary>The query ran longer than the time limit and was cancelled (REQ-QRY-6).</summary>
    Timeout,

    /// <summary>EF Core could not translate the query to SQL; it can be run in memory instead (REQ-STO-5).</summary>
    TranslationError,

    Cancelled,
}

/// <summary>A compile error or blocked use, with 1-based line and column in the query text (REQ-QRY-5).</summary>
public sealed record QueryDiagnostic(int Line, int Column, string Message);

/// <summary>
/// Outcome of one run. For tables, <see cref="Rows"/> holds at most <see cref="QueryOptions.MaxRows"/> rows and
/// <see cref="TotalRows"/> is the full count (REQ-QRY-7, REQ-QRY-16).
/// </summary>
public sealed record QueryResult(
    QueryOutcome Outcome,
    IReadOnlyList<string> Columns,
    IReadOnlyList<object?[]> Rows,
    long TotalRows,
    object? Scalar,
    IReadOnlyList<QueryDiagnostic> Diagnostics,
    string? Message,
    TimeSpan Elapsed)
{
    public bool Truncated => TotalRows > Rows.Count;

    public bool Succeeded => Outcome is QueryOutcome.Table or QueryOutcome.Scalar or QueryOutcome.Empty;

    internal static QueryResult Fail(QueryOutcome outcome, string message, TimeSpan elapsed, IReadOnlyList<QueryDiagnostic>? diagnostics = null) =>
        new(outcome, [], [], 0, null, diagnostics ?? [], message, elapsed);
}

public sealed record QueryOptions
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Rows kept for display (REQ-QRY-16).</summary>
    public int MaxRows { get; init; } = 10_000;

    /// <summary>Rows counted beyond <see cref="MaxRows"/> to report the total.</summary>
    public long MaxCount { get; init; } = 1_000_000;

    public static QueryOptions Default { get; } = new();
}
