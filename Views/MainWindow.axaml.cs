using Avalonia.Controls;
using RengaStdlEditor.Controls;
using RengaStdlEditor.ViewModels;

namespace RengaStdlEditor.Views;

public partial class MainWindow : Window
{
    private readonly ScenePresenter _scene;

    public MainWindow()
    {
        InitializeComponent();
        _scene = new ScenePresenter(Viewport, DynamicInput);
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
                _scene.Attach(vm);
        };
    }
}
