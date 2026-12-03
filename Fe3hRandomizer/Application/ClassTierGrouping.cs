using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Centralizes the optional legacy policy that lets special classes share advanced-class pools.</summary>
internal static class ClassTierGrouping
{
    public static int Get(byte tierCode, RandomizerProfile profile)
        => profile.Settings.TreatSpecialClassesAsAdvanced && tierCode == 5 ? 3 : tierCode;
}
