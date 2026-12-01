using System.Collections;
using System.Reflection;
namespace TwStock.Query;

/// <summary>
/// Turns a query's return value into a table (REQ-QRY-7). Reflection runs on the host side, so anonymous types work:
/// a sequence gets one column per public property of its element type, a scalar gets a single value.
/// </summary>
public static class ResultTableBuilder
{
    public static QueryResult Build(object? value, QueryOptions? options = null, CancellationToken ct = default)
    {
        options ??= QueryOptions.Default;
        if (value is null)
        {
            return new QueryResult(QueryOutcome.Empty, [], [], 0, null, [], null, TimeSpan.Zero);
        }
        if (value is string || value is not IEnumerable sequence)
        {
            return new QueryResult(QueryOutcome.Scalar, ["Value"], [], 0, value, [], null, TimeSpan.Zero);
        }
        var elementType = ElementType(value.GetType());
        Func<object?, object?[]>? project = elementType is null ? null : Projector(elementType);
        IReadOnlyList<string> columns = elementType is null ? [] : Columns(elementType);
        var rows = new List<object?[]>();
        long total = 0;
        foreach (var item in sequence)
        {
            ct.ThrowIfCancellationRequested();
            if (project is null && item is not null)
            {
                elementType = item.GetType();
                project = Projector(elementType);
                columns = Columns(elementType);
            }
            if (rows.Count < options.MaxRows)
            {
                rows.Add(project is null ? [item] : project(item));
            }
            if (++total >= options.MaxCount)
            {
                break;
            }
        }
        if (columns.Count == 0)
        {
            columns = ["Value"];
        }
        return new QueryResult(QueryOutcome.Table, columns, rows, total, null, [], null, TimeSpan.Zero);
    }

    /// <summary>Simple values show as one "Value" column; other types show one column per public property.</summary>
    internal static IReadOnlyList<string> Columns(Type type) =>
        IsSimple(type) ? ["Value"] : Properties(type).Select(p => p.Name).ToList();

    private static Func<object?, object?[]> Projector(Type type)
    {
        if (IsSimple(type))
        {
            return item => [item];
        }
        var props = Properties(type);
        return item => item is null ? new object?[props.Count] : props.Select(p => p.GetValue(item)).ToArray();
    }

    private static List<PropertyInfo> Properties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .OrderBy(p => p.MetadataToken)
            .ToList();

    private static bool IsSimple(Type type)
    {
        var t = Nullable.GetUnderlyingType(type) ?? type;
        return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(DateOnly) || t == typeof(TimeOnly)
            || t == typeof(DateTime) || t == typeof(DateTimeOffset) || t == typeof(TimeSpan) || t == typeof(Guid);
    }

    private static Type? ElementType(Type type)
    {
        var enumerable = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)
            ? type
            : type.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        var element = enumerable?.GetGenericArguments()[0];
        return element == typeof(object) ? null : element;
    }
}
