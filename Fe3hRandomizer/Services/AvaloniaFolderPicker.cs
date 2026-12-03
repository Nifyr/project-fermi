using Avalonia.Controls;
using Avalonia.Platform.Storage;
namespace Fe3hRandomizer.Services;
public sealed class AvaloniaFolderPicker(Window owner) : IFolderPicker
{
    public async Task<string?> PickAsync(string title)
    {
        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }
}
