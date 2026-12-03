using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

/// <summary>Validated boundary for the supported lobby-common revision. Recruitment fields are characterized separately.</summary>
public sealed class LobbyCommonFormat
{
    public const int RecruitmentTableIndex = 4;
    public const uint RecruitmentRecordCount = 101;
    public const uint RecruitmentRecordLength = 14;
    public ValidationResult Validate(LobbyCommonDocument document) => document.Bytes.Length == LobbyCommonDocument.ExpectedLength
        ? ValidationResult.Success
        : new([new(DiagnosticSeverity.Error, "LOBBY001", $"Invalid fixed_lobby_common.bin size: {document.Bytes.Length:N0} bytes. Expected exactly {LobbyCommonDocument.ExpectedLength:N0} bytes.")]);

    public ValidationResult ValidateRecruitmentTable(LobbyCommonDocument document) => new ExpandableDataFormat().ValidateTable(document.Bytes, RecruitmentTableIndex, RecruitmentRecordCount, RecruitmentRecordLength);
}
