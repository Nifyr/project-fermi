namespace Fe3hRandomizer.Models;

public enum DiagnosticSeverity { Error, Warning, Information }
public sealed record Diagnostic(DiagnosticSeverity Severity, string Code, string Message);
