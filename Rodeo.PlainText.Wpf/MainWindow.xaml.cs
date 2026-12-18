using System.ComponentModel;
using System.Windows;
using Rodeo.PlainText.ViewModels;

namespace Rodeo.PlainText.Wpf;

/// <summary>
/// The window is layout and bindings (MainWindow.xaml); the behaviour lives in MainViewModel.
/// The two exceptions below are window events with no command to bind to, so they're passed on from here.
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

    // Exit just closes the window, which goes through MainWindow_Closing like any other way of closing it
    private void ExitMenuItem_Click(object sender, RoutedEventArgs e) => Close();
}
