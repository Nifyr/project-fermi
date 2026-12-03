namespace Fe3hRandomizer.Models;

public sealed record ValidationResult(IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsValid => Diagnostics.All(diagnostic => diagnostic.Severity != DiagnosticSeverity.Error);
    public static ValidationResult Success { get; } = new([]);
}
