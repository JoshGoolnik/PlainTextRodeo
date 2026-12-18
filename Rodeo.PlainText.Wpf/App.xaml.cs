using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.ViewModels;
using System.Windows;

namespace Rodeo.PlainText.Wpf;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // This is the one place where the pieces are put together (often called the "composition root"):
        // the view model gets the formats it can work with and the real dialogs, and the window gets the view model
        var viewModel = new MainViewModel(FormatRegistry.CreateDefault(), new WpfDialogService());
        var mainWindow = new MainWindow { DataContext = viewModel };
        mainWindow.Show();
    }
}
