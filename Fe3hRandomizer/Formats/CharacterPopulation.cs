namespace Fe3hRandomizer.Formats;

/// <summary>Character-record populations observed by the legacy player-character tables.</summary>
public static class CharacterPopulation
{
    public const int BaseLearnedDataCount = 38;
    private const int DlcCharacterStart = 1040;

    public static bool IsAlliedCharacter(int index) => index is >= 0 and < BaseLearnedDataCount
        or >= DlcCharacterStart and <= 1043 or 1045 or 1046;

    public static int GetCharacterIndex(int learnedRow) =>
        learnedRow < BaseLearnedDataCount ? learnedRow : DlcCharacterStart + learnedRow - BaseLearnedDataCount;

    public static int GetLearnedRow(int character) =>
        character < BaseLearnedDataCount ? character : BaseLearnedDataCount + character - DlcCharacterStart;

    public static bool IsAlliedLearnedRow(int row) => IsAlliedCharacter(GetCharacterIndex(row));

    internal static int? GetFacultyTrainingRow(int learnedRow) =>
        learnedRow < 2 || learnedRow == 37 ? null : learnedRow - (learnedRow < BaseLearnedDataCount ? 2 : 3);

    internal static int? GetSeminarRow(int learnedRow) =>
        learnedRow is >= 35 and <= 37 ? null : learnedRow < BaseLearnedDataCount ? learnedRow : learnedRow - 3;

    internal static int? GetStudyGoalRow(int learnedRow) =>
        learnedRow < 2 || learnedRow is >= 35 and <= 37 ? null : learnedRow - (learnedRow < BaseLearnedDataCount ? 2 : 5);

    public static IEnumerable<int> Select(bool includeAllies, bool includeEnemies)
    {
        for (var index = 0; index < PersonDataLayout.CharacterCount; index++)
            if (IsAlliedCharacter(index) ? includeAllies : includeEnemies) yield return index;
    }

    /// <summary>Learned-data records follow the physical table order, with DLC characters appended after the base entries.</summary>
    public static IEnumerable<int> SelectLearnedData(bool includeAllies, bool includeEnemies)
    {
        for (var row = 0; row < PersonDataLayout.CharacterLearnedDataRecordCount; row++)
            if (IsAlliedLearnedRow(row) ? includeAllies : includeEnemies) yield return row;
    }
}
