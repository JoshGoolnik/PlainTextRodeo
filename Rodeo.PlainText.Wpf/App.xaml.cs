using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.ViewModels;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Rodeo.PlainText.Wpf;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    // The most typing that can be lost in a crash
    private static readonly TimeSpan DraftInterval = TimeSpan.FromSeconds(5);

    private DraftStore? _draftStore;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // This is the one place where the pieces are put together (often called the "composition root"):
        // the view model gets the formats it can work with, the real dialogs and somewhere to keep drafts, and the window gets the view model
        _draftStore = new DraftStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlainTextRodeo", "Drafts"));
        var viewModel = new MainViewModel(FormatRegistry.CreateDefault(), new WpfDialogService(), draftStore: _draftStore);
        var mainWindow = new MainWindow { DataContext = viewModel };

        // Raised once, when the window has appeared, so the question has something behind it
        mainWindow.ContentRendered += (_, _) => viewModel.OfferToRecoverDraft();
        var draftTimer = new DispatcherTimer { Interval = DraftInterval };
        draftTimer.Tick += (_, _) => viewModel.UpdateDraft();
        draftTimer.Start();
        // Our own bugs. The app still crashes, but not before saving the last few seconds of typing
        DispatcherUnhandledException += (_, _) => viewModel.UpdateDraft();

        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _draftStore?.Dispose();
        base.OnExit(e);
    }
}
