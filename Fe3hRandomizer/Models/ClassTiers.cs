namespace Fe3hRandomizer.Models;

[Flags]
public enum ClassTiers
{
    None = 0,
    Monster = 1 << 0,
    Starter = 1 << 1,
    Beginner = 1 << 2,
    Intermediate = 1 << 3,
    Advanced = 1 << 4,
    Master = 1 << 5,
    Unique = 1 << 6,
    Certification = Beginner | Intermediate | Advanced | Master,
    NonMonster = Starter | Certification | Unique,
    All = Monster | NonMonster
}
