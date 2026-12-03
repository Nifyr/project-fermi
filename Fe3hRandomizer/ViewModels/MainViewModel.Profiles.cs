using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.ViewModels;

public partial class MainViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProfiles))]
    private IReadOnlyList<SavedProfile> _savedProfiles = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedProfile), nameof(CanDeleteSelectedProfile), nameof(DeletePrompt))]
    private SavedProfile? _selectedProfile;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSaveProfile))]
    private string _profileName = string.Empty;

    [ObservableProperty] private bool _isConfirmingProfileDelete;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    private bool _isManagingProfiles;

    public bool HasProfiles => SavedProfiles.Count > 0;
    public bool HasSelectedProfile => SelectedProfile is not null;
    public bool CanDeleteSelectedProfile => SelectedProfile is { IsBundled: false };
    public bool CanSaveProfile => !string.IsNullOrWhiteSpace(ProfileName);
    public string DeletePrompt => $"Delete “{SelectedProfile?.Name}”?";

    partial void OnSelectedProfileChanged(SavedProfile? value) => IsConfirmingProfileDelete = false;

    [RelayCommand]
    private void ClearSettings()
    {
        Options = new(RandomizerSettings.UnchangedExport);
        Seed = string.Empty;
        Status = "Current settings cleared.";
        Details = null;
    }

    [RelayCommand]
    private void RefreshProfiles()
    {
        try { ReloadProfiles(SelectedProfile?.Name); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Status = "Could not read the saved settings presets.";
            Details = exception.Message;
        }
    }

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        if (IsManagingProfiles || !CanSaveProfile || !TryCreateProfile(out var profile)) return;
        IsManagingProfiles = true;
        try
        {
            var name = await ProfilesOnDisk.SaveNewAsync(ProfileName, profile);
            ReloadProfiles(name);
            ProfileName = string.Empty;
            Status = $"Saved “{name}”.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            Status = "Could not save the settings preset.";
            Details = exception.Message;
        }
        finally { IsManagingProfiles = false; }
    }

    [RelayCommand]
    private async Task LoadProfileAsync()
    {
        if (IsManagingProfiles || SelectedProfile is not { } selected) return;
        IsManagingProfiles = true;
        try
        {
            var profile = await ProfilesOnDisk.LoadAsync(selected);
            Seed = profile.Seed?.ToString() ?? string.Empty;
            Options = new(profile.Settings);
            Status = Options.TextAndMusic.LoadedMixedTextOptions
                ? $"Loaded “{selected.Name}”. Text shuffling takes priority over text updates in this settings preset."
                : $"Loaded “{selected.Name}”.";
            Details = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            Status = "Could not load the settings preset.";
            Details = exception.Message;
        }
        finally { IsManagingProfiles = false; }
    }

    [RelayCommand]
    private void DeleteProfile() => IsConfirmingProfileDelete = CanDeleteSelectedProfile;

    [RelayCommand]
    private void CancelProfileDelete() => IsConfirmingProfileDelete = false;

    [RelayCommand]
    private void ConfirmProfileDelete()
    {
        if (!IsConfirmingProfileDelete || SelectedProfile is not { IsBundled: false } selected) return;
        IsConfirmingProfileDelete = false;
        try
        {
            ProfilesOnDisk.Delete(selected);
            ReloadProfiles(null);
            Status = $"Deleted “{selected.Name}”.";
            Details = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Status = "Could not delete the settings preset.";
            Details = exception.Message;
        }
    }

    private void ReloadProfiles(string? select)
    {
        SavedProfiles = ProfilesOnDisk.List();
        SelectedProfile = SavedProfiles.FirstOrDefault(profile => string.Equals(profile.Name, select, StringComparison.OrdinalIgnoreCase));
    }
}
