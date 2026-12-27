using System.Windows;

namespace Rodeo.PlainText.Wpf;

/// <summary>
/// Shows how two documents differ. The view model writes the report, so this only has to display it.
/// </summary>
public partial class ComparisonWindow : Window
{
    public ComparisonWindow() => InitializeComponent();

    public required string Report
    {
        get => reportText.Text;
        init => reportText.Text = value;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
