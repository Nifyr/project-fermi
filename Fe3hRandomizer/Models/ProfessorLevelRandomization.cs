namespace Fe3hRandomizer.Models;

/// <summary>Field-level selection for the characterized ten-rank professor-level table.</summary>
public sealed record ProfessorLevelRandomization(bool LectureExperience, bool ExperienceRequirements, bool MonthlyFunds, bool LecturePoints, bool BattlePoints, bool AdjutantCounts, bool ActivityPoints)
{
    public static ProfessorLevelRandomization All { get; } = new(true, true, true, true, true, true, true);
    public bool AnyEnabled => LectureExperience || ExperienceRequirements || MonthlyFunds || LecturePoints || BattlePoints || AdjutantCounts || ActivityPoints;
}
