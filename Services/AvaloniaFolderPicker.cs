using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace RengaStdlEditor.Services;

public sealed class AvaloniaFolderPicker : IFolderPicker
{
    public async Task<string?> PickFolderAsync()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return null;

        var storage = desktop.MainWindow?.StorageProvider;
        if (storage is null)
            return null;

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Папка для экспорта STDL",
            AllowMultiple = false
        });

        if (folders.Count == 0)
            return null;

        return folders[0].TryGetLocalPath();
    }
}
