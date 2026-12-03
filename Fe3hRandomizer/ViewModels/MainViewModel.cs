using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Fe3hRandomizer.Services;
using System.Security.Cryptography;

namespace Fe3hRandomizer.ViewModels;

public partial class MainViewModel(RandomizerWorkspace workspaceService, IFolderPicker folderPicker, ProfileLibrary profileLibrary) : ViewModelBase
{
    private ProfileLibrary ProfilesOnDisk { get; } = profileLibrary;
    private WorkspaceStatus? _workspace;
    private CancellationTokenSource? _workspaceCheck;
    [ObservableProperty] private string _inputFolder = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    private string _outputFolder = string.Empty;
    [ObservableProperty] private string _seed = string.Empty;
    [ObservableProperty] private ProfileSettingsEditor _options = new(RandomizerSettings.UnchangedExport);
    [ObservableProperty] private string _status = "Choose your game dump to get started.";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetails))]
    private string? _details;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    private bool _isWorkspaceValid;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    private bool _isExporting;
    public bool HasDetails => !string.IsNullOrWhiteSpace(Details);
    public bool CanExport => IsWorkspaceValid && !IsExporting && !IsManagingProfiles && !string.IsNullOrWhiteSpace(OutputFolder);

    [RelayCommand]
    private async Task BrowseInputAsync()
    {
        var folder = await folderPicker.PickAsync("Choose your game dump's romfs folder");
        if (folder is null) return;
        if (InputFolder == folder)
            StartWorkspaceCheck(folder);
        else
            InputFolder = folder;
    }

    [RelayCommand] private async Task BrowseOutputAsync() => OutputFolder = await folderPicker.PickAsync("Choose where to save the mod") ?? OutputFolder;

    partial void OnInputFolderChanged(string value) => StartWorkspaceCheck(value);

    private void StartWorkspaceCheck(string input)
    {
        _workspaceCheck?.Cancel();
        _workspaceCheck?.Dispose();
        _workspaceCheck = null;
        _workspace = null;
        IsWorkspaceValid = false;
        Details = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            Status = "Choose your game dump to get started.";
            return;
        }
        _workspaceCheck = new CancellationTokenSource();
        Status = "Checking game files…";
        _ = ValidateWorkspaceAsync(input, _workspaceCheck.Token);
    }

    private async Task ValidateWorkspaceAsync(string input, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(250, cancellationToken);
            var workspace = await workspaceService.LoadAsync(input, cancellationToken);
            if (cancellationToken.IsCancellationRequested) return;
            _workspace = workspace;
            IsWorkspaceValid = _workspace.CanExport;
            if (!IsWorkspaceValid)
            {
                Status = "This folder could not be used. Choose your game dump’s romfs folder.";
                Details = string.Join(Environment.NewLine, _workspace.PersonDataValidation.Diagnostics.Select(d => $"{d.Code}: {d.Message}"));
            }
            else
            {
                Status = "Game files are ready.";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (cancellationToken.IsCancellationRequested) return;
            _workspace = null;
            IsWorkspaceValid = false;
            Status = "Could not read the game folder.";
            Details = exception.Message;
        }
    }

    [RelayCommand]
    private void GenerateSeed()
    {
        Seed = CreateSeed().ToString();
        Status = "New seed generated.";
        Details = null;
    }

    private static int CreateSeed() => RandomNumberGenerator.GetInt32(1, int.MaxValue);

    [RelayCommand]
    private async Task ExportAsync()
    {
        if (IsExporting || IsManagingProfiles) return;
        if (_workspace is not { } workspace || !IsWorkspaceValid) { Status = "Choose a valid game folder before exporting."; return; }
        var output = OutputFolder;
        if (string.IsNullOrWhiteSpace(output)) { Status = "Choose an export folder first."; return; }
        if (!TryCreateProfile(out var profile)) return;
        if (profile.Seed is null && new ExportOptions(profile.ResolveCapModes().Settings).RequiresSeed)
            profile = profile with { Seed = CreateSeed() };
        Details = null;
        IsExporting = true;
        Status = "Exporting your randomization…";
        try
        {
            var result = await Task.Run(() => workspaceService.ExportGeneratedModAsync(workspace, output, profile));
            Status = $"Export complete. Created {Path.GetFileName(result.OutputDirectory)}.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException or ArgumentException)
        {
            Status = "Export failed. Open Details to see what went wrong.";
            Details = exception.Message;
        }
        finally
        {
            IsExporting = false;
        }
    }

    private bool TryCreateProfile(out RandomizerProfile profile)
    {
        profile = RandomizerProfile.Default;
        Details = null;
        if (!int.TryParse(Seed, out var parsedSeed) && !string.IsNullOrWhiteSpace(Seed)) { Status = "Seed must be a whole number, or left empty."; return false; }
        if (!Options.TryBuild(out var settings, out var error))
        {
            Status = error;
            return false;
        }
        profile = profile with { Seed = string.IsNullOrWhiteSpace(Seed) ? null : parsedSeed, Settings = settings };
        return true;
    }
}
