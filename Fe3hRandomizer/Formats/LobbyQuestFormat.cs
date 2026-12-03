using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

public sealed class LobbyQuestFormat
{
    public const int QuestTableIndex = 0;
    public const uint QuestRecordCount = 151, QuestRecordLength = 52;
    public const int AnnaQuestTableIndex = 2;
    public const uint AnnaQuestRecordCount = 20, AnnaQuestRecordLength = 10;

    public ValidationResult Validate(LobbyQuestDocument document) => document.Bytes.Length == LobbyQuestDocument.ExpectedLength
        ? ValidationResult.Success
        : new([new(DiagnosticSeverity.Error, "QUEST001", $"Invalid fixed_lobby_quest.bin size: {document.Bytes.Length:N0} bytes. Expected exactly {LobbyQuestDocument.ExpectedLength:N0} bytes.")]);

    public ValidationResult ValidateRewardTables(LobbyQuestDocument document)
    {
        var diagnostics = new List<Diagnostic>(Validate(document).Diagnostics);
        if (diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)) return new(diagnostics);
        var expandable = new ExpandableDataFormat();
        diagnostics.AddRange(expandable.ValidateTable(document.Bytes, QuestTableIndex, QuestRecordCount, QuestRecordLength).Diagnostics);
        diagnostics.AddRange(expandable.ValidateTable(document.Bytes, AnnaQuestTableIndex, AnnaQuestRecordCount, AnnaQuestRecordLength).Diagnostics);
        return new(diagnostics);
    }
}
