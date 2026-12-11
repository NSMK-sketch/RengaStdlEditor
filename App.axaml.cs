using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RengaStdlEditor.Services;
using RengaStdlEditor.ViewModels;
using RengaStdlEditor.Views;

namespace RengaStdlEditor;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel(new AvaloniaFolderPicker(), new StdlExportService())
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
