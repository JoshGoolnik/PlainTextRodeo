using System.ComponentModel;
using System.Windows;
using Rodeo.PlainText.ViewModels;

namespace Rodeo.PlainText.Wpf;

/// <summary>
/// The window is layout and bindings (MainWindow.xaml); the behaviour lives in MainViewModel.
/// The exceptions below need something that only the window has, so they're passed on from here.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Closing += MainWindow_Closing;
    }

    // Closing can be cancelled. The view model decides, after asking about unsaved changes if there are any
    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && !viewModel.ConfirmCanClose())
        {
            e.Cancel = true;
        }
    }

    // The view model decides where to save it, and the preview does the saving. async void is fine because ExportAsync deals with its own errors
    private async void ExportMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            await viewModel.ExportAsync(markdownPreview);
        }
    }

    // Exit just closes the window, which goes through MainWindow_Closing like any other way of closing it
    private void ExitMenuItem_Click(object sender, RoutedEventArgs e) => Close();
}
