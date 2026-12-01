using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TwStock.Query;

/// <summary>
/// Rejects queries that reach outside the data (REQ-QRY-9): files, network, processes, reflection, threads, environment
/// and dynamic code. Limiting references is not enough (System.IO.File lives in the core library), so every name in the
/// query is resolved with the semantic model and checked. This limits mistakes; it is not a sandbox (design §9.2).
/// </summary>
internal static class QuerySafety
{
    private static readonly string[] BlockedNamespaces =
    [
        "System.IO", "System.Net", "System.Diagnostics", "System.Reflection", "System.Runtime", "System.Threading",
        "System.Security", "System.Linq.Expressions", "System.Resources", "System.CodeDom", "Microsoft",
    ];

    private static readonly HashSet<string> BlockedTypes = new(StringComparer.Ordinal)
    {
        "System.Environment", "System.AppDomain", "System.AppContext", "System.Activator", "System.Type", "System.GC",
        "System.Console", "System.Delegate", "System.MulticastDelegate", "System.RuntimeTypeHandle", "System.TypedReference",
    };

    /// <summary>Allowed although its namespace is blocked.</summary>
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.Ordinal)
    {
        "System.Threading.CancellationToken",
    };

    public static IReadOnlyList<QueryDiagnostic> Check(Compilation compilation)
    {
        var problems = new List<QueryDiagnostic>();
        foreach (var tree in compilation.SyntaxTrees)
        {
            var root = tree.GetRoot();
            foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
            {
                if (trivia.IsKind(SyntaxKind.ReferenceDirectiveTrivia) || trivia.IsKind(SyntaxKind.LoadDirectiveTrivia))
                {
                    problems.Add(At(trivia.GetLocation(), "#r and #load directives are not allowed."));
                }
            }

            var model = compilation.GetSemanticModel(tree);
            foreach (var node in root.DescendantNodes())
            {
                if (node is not (SimpleNameSyntax or ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax))
                {
                    continue;
                }

                var info = model.GetSymbolInfo(node);
                var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                if (symbol is not null && Reason(symbol) is { } reason)
                {
                    problems.Add(At(node.GetLocation(), reason));
                }
            }
        }

        return problems.DistinctBy(p => (p.Line, p.Column)).ToList();
    }

    private static string? Reason(ISymbol symbol)
    {
        if (symbol is IMethodSymbol { Name: "GetType" or "MemberwiseClone" or "Finalize" })
        {
            return $"'{symbol.Name}' is not allowed in queries.";
        }

        if (symbol is IDynamicTypeSymbol)
        {
            return "'dynamic' is not allowed in queries.";
        }

        var type = symbol switch
        {
            ITypeSymbol t => t,
            IMethodSymbol { MethodKind: MethodKind.Constructor } m => m.ContainingType,
            _ => symbol.ContainingType,
        };

        if (type is null)
        {
            return null;
        }

        var name = Full(type);
        if (AllowedTypes.Contains(name))
        {
            return null;
        }

        if (BlockedTypes.Contains(name))
        {
            return $"'{name}' is not allowed in queries.";
        }

        var ns = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        var blocked = BlockedNamespaces.FirstOrDefault(b => ns == b || ns.StartsWith(b + ".", StringComparison.Ordinal));
        return blocked is null ? null : $"'{name}' ({blocked}) is not allowed in queries.";
    }

    private static string Full(ITypeSymbol type) =>
        (type is INamedTypeSymbol { IsGenericType: true } g ? g.ConstructedFrom : type)
            .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", string.Empty, StringComparison.Ordinal)
            .Split('<')[0];

    private static QueryDiagnostic At(Location location, string message)
    {
        var pos = location.GetLineSpan().StartLinePosition;
        return new QueryDiagnostic(pos.Line + 1, pos.Character + 1, message);
    }
}

/// <summary>Inserts <c>__ct.ThrowIfCancellationRequested();</c> at the start of every loop body so endless loops stop on timeout (REQ-QRY-6).</summary>
internal sealed class LoopCancellationRewriter : CSharpSyntaxRewriter
{
    private static readonly StatementSyntax Check = SyntaxFactory.ParseStatement("__ct.ThrowIfCancellationRequested();");

    public override SyntaxNode? VisitWhileStatement(WhileStatementSyntax node) =>
        ((WhileStatementSyntax)base.VisitWhileStatement(node)!).WithStatement(Guard(node.Statement));

    public override SyntaxNode? VisitDoStatement(DoStatementSyntax node) =>
        ((DoStatementSyntax)base.VisitDoStatement(node)!).WithStatement(Guard(node.Statement));

    public override SyntaxNode? VisitForStatement(ForStatementSyntax node) =>
        ((ForStatementSyntax)base.VisitForStatement(node)!).WithStatement(Guard(node.Statement));

    public override SyntaxNode? VisitForEachStatement(ForEachStatementSyntax node) =>
        ((ForEachStatementSyntax)base.VisitForEachStatement(node)!).WithStatement(Guard(node.Statement));

    private StatementSyntax Guard(StatementSyntax original)
    {
        var body = (StatementSyntax)Visit(original)!;
        return body is BlockSyntax block
            ? block.WithStatements(block.Statements.Insert(0, Check))
            : SyntaxFactory.Block(Check, body);
    }
}
