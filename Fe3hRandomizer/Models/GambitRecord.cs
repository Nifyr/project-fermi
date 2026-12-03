namespace Fe3hRandomizer.Models;

/// <summary>Paired primary and companion-table fields for one fixed_data.bin gambit.</summary>
public sealed record GambitRecord(int Index, byte MaximumRange, byte MinimumRange, byte StatusEffect, byte Effectiveness, byte Might, byte Hit, byte Properties, byte Uses, byte MovementEffect, byte AreaOfEffect);
