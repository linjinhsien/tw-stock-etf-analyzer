namespace TwStock.Query;

/// <summary>Why an import file was refused.</summary>
public enum QueryImportError
{
    BadExtension,
    TooLarge,
    NotUtf8,
}

/// <summary>Result of <see cref="QueryLibrary.ParseImport"/>: the query, or the reason it was refused.</summary>
public sealed record QueryImport(string? Name, string Text, QueryImportError? Error)
{
    public bool Succeeded => Error is null;
}
