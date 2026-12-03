using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Services;
using Fe3hRandomizer.ViewModels;
using Fe3hRandomizer.Views;

namespace Fe3hRandomizer;

public partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            var classFormat = new ClassDataFormat();
            var verifier = new ExportVerifier();
            var patchFormat = new PatchInfoFormat();
            var data0Format = new Data0Format();
            var patchResolver = new PatchReplacementResolver(data0Format);
            var patchExporter = new PatchLayerExporter(patchResolver, new PatchReplacementFactory(), new PatchMetadataBuilder(patchFormat), new PatchMetadataWriter());
            var gameFileLoader = new GameFileLoader(data0Format, patchResolver);
            var itemFormat = new ItemDataFormat();
            var viewModel = new MainViewModel(new RandomizerWorkspace(new PersonDataFormat(), classFormat, new GrowthDataFormat(), new ScenarioDataFormat(), itemFormat, new PatchMetadataWorkspace(patchFormat, data0Format, patchResolver), new GameFileCatalog(), gameFileLoader, patchExporter, new MaddeningGrowthAmplifier(new GrowthDataFormat(), new ScenarioDataFormat()), new ScenarioLevelScaler(new ScenarioDataFormat()), new WeaponStatRandomizer(itemFormat), new CharacterGrowthRandomizer(), new CharacterBaseRandomizer(), new CharacterCapRandomizer(), new CharacterMovementRandomizer(), new CharacterCrestRandomizer(), new CharacterStartingRankRandomizer(), new CharacterProficiencyRandomizer(), new CharacterSpellRandomizer(), new CharacterSkillRandomizer(), new CharacterCombatArtRandomizer(), new CharacterWeaponLoadoutRandomizer(), new ClassPlayerGrowthRandomizer(classFormat), new ClassStatBoostRandomizer(classFormat), new ClassBaseStatRandomizer(classFormat), new ClassUtilityDataRandomizer(classFormat), new ClassEnemyGrowthRandomizer(classFormat), new ClassMountBoostRandomizer(classFormat), new ClassDefaultSpellRandomizer(classFormat), new ClassAbilityRandomizer(classFormat), new ClassDefaultEquippedAbilityRandomizer(classFormat), new ClassCertificationItemRandomizer(classFormat), new ClassCertificationRequirementRandomizer(classFormat), new ClassGenderRestrictionRemover(), verifier), new AvaloniaFolderPicker(window), new ProfileLibrary(new ProfileStore(), Path.Combine(AppContext.BaseDirectory, "profiles")));
            window.DataContext = viewModel;
            var folderPreferences = new FolderPreferencesStore(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Fe3hRandomizer", "folders.json"));
            var savedFolders = folderPreferences.Load();
            window.Opened += (_, _) =>
            {
                viewModel.OutputFolder = savedFolders.ExportFolder ?? string.Empty;
                viewModel.InputFolder = savedFolders.DumpFolder ?? string.Empty;
                viewModel.RefreshProfilesCommand.Execute(null);
            };
            desktop.Exit += (_, _) =>
            {
                var currentFolders = new FolderPreferences(viewModel.InputFolder, viewModel.OutputFolder);
                if (currentFolders != savedFolders) folderPreferences.Save(currentFolders);
            };
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
