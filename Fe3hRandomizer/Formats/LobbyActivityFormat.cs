using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

/// <summary>Characterization of the fishing reward table in fixed_lobby_activity.bin.</summary>
public sealed class LobbyActivityFormat
{
    public const int CharacterActivityTableIndex = 0;
    public const uint CharacterActivityRecordCount = 50, CharacterActivityRecordLength = 6;
    public const int FishingTableIndex = 7;
    public const uint FishingRecordCount = 32, FishingRecordLength = 60;
    public const int GardeningTableIndex = 8;
    public const uint GardeningRecordCount = 32, GardeningRecordLength = 62;
    public const int CultivationTableIndex = 11;
    public const uint CultivationRecordCount = 6, CultivationRecordLength = 4;
    public const int ProfessorLevelTableIndex = 12;
    public const uint ProfessorLevelRecordCount = 10, ProfessorLevelRecordLength = 20;
    public const int MealTableIndex = 1;
    internal const int AvailableMealCount = 32; // Meal IDs 0 through 31. The remaining rows are reserved.
    public const uint MealRecordCount = 100, MealRecordLength = 18;
    public const int MealPreferenceTableIndex = 2;
    public const uint MealPreferenceRecordCount = 100, MealPreferenceRecordLength = 45;

    public ValidationResult Validate(LobbyActivityDocument document) => document.Bytes.Length == LobbyActivityDocument.ExpectedLength
        ? ValidationResult.Success
        : new([new(DiagnosticSeverity.Error, "ACTIVITY001", $"Invalid fixed_lobby_activity.bin size: {document.Bytes.Length:N0} bytes. Expected exactly {LobbyActivityDocument.ExpectedLength:N0} bytes.")]);

    public ValidationResult ValidateFishingTable(LobbyActivityDocument document)
        => ValidateTable(document, FishingTableIndex, FishingRecordCount, FishingRecordLength);

    public ValidationResult ValidateCharacterActivityTable(LobbyActivityDocument document)
        => ValidateTable(document, CharacterActivityTableIndex, CharacterActivityRecordCount, CharacterActivityRecordLength);

    public ValidationResult ValidateGardeningTable(LobbyActivityDocument document)
        => ValidateTable(document, GardeningTableIndex, GardeningRecordCount, GardeningRecordLength);

    public ValidationResult ValidateCultivationTable(LobbyActivityDocument document)
        => ValidateTable(document, CultivationTableIndex, CultivationRecordCount, CultivationRecordLength);

    public ValidationResult ValidateProfessorLevelTable(LobbyActivityDocument document)
        => ValidateTable(document, ProfessorLevelTableIndex, ProfessorLevelRecordCount, ProfessorLevelRecordLength);

    public ValidationResult ValidateMealTables(LobbyActivityDocument document)
    {
        var diagnostics = new List<Diagnostic>(ValidateTable(document, MealTableIndex, MealRecordCount, MealRecordLength).Diagnostics);
        diagnostics.AddRange(ValidateTable(document, MealPreferenceTableIndex, MealPreferenceRecordCount, MealPreferenceRecordLength).Diagnostics);
        return new(diagnostics);
    }

    private ValidationResult ValidateTable(LobbyActivityDocument document, int tableIndex, uint recordCount, uint recordLength)
    {
        var diagnostics = new List<Diagnostic>(Validate(document).Diagnostics);
        if (diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)) return new(diagnostics);
        diagnostics.AddRange(new ExpandableDataFormat().ValidateTable(document.Bytes, tableIndex, recordCount, recordLength).Diagnostics);
        return new(diagnostics);
    }
}
