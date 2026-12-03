using CommunityToolkit.Mvvm.ComponentModel;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.ViewModels;

public sealed partial class ClassTierSelectionViewModel(ClassTiers initialSelection) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Monster), nameof(Starter), nameof(Beginner), nameof(Intermediate),
        nameof(Advanced), nameof(Master), nameof(Unique))]
    private ClassTiers _selection = initialSelection;

    public bool Monster { get => Includes(ClassTiers.Monster); set => Select(ClassTiers.Monster, value); }
    public bool Starter { get => Includes(ClassTiers.Starter); set => Select(ClassTiers.Starter, value); }
    public bool Beginner { get => Includes(ClassTiers.Beginner); set => Select(ClassTiers.Beginner, value); }
    public bool Intermediate { get => Includes(ClassTiers.Intermediate); set => Select(ClassTiers.Intermediate, value); }
    public bool Advanced { get => Includes(ClassTiers.Advanced); set => Select(ClassTiers.Advanced, value); }
    public bool Master { get => Includes(ClassTiers.Master); set => Select(ClassTiers.Master, value); }
    public bool Unique { get => Includes(ClassTiers.Unique); set => Select(ClassTiers.Unique, value); }

    private bool Includes(ClassTiers tier) => (Selection & tier) != 0;
    private void Select(ClassTiers tier, bool enabled) => Selection = enabled ? Selection | tier : Selection & ~tier;
}
