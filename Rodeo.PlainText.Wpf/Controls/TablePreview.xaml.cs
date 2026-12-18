using Rodeo.PlainText.Core.Entities;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Rodeo.PlainText.Wpf.Controls;

/// <summary>
/// Shows a TableData in a read-only grid. Bind Table, and the control rebuilds its columns and rows whenever it changes.
/// </summary>
public partial class TablePreview : UserControl
{
    public static readonly DependencyProperty TableProperty = DependencyProperty.Register(
        nameof(Table), typeof(TableData), typeof(TablePreview), new PropertyMetadata(null, OnTableChanged));

    public TablePreview()
    {
        InitializeComponent();
        dataGrid.LoadingRow += DataGrid_LoadingRow;
    }

    public TableData? Table
    {
        get => (TableData?)GetValue(TableProperty);
        set => SetValue(TableProperty, value);
    }

    private static void OnTableChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((TablePreview)sender).ShowTable();

    private void ShowTable()
    {
        dataGrid.ItemsSource = null;
        dataGrid.Columns.Clear();

        var table = Table;
        if (table == null)
        {
            return;
        }

        for (var column = 0; column < table.Headers.Count; column++)
        {
            var header = table.Headers[column];
            dataGrid.Columns.Add(new DataGridTextColumn
            {
                // A blank header would leave the column unlabelled, so fall back to its position.
                // The text goes in a TextBlock rather than straight into Header, because a plain string header can have its
                // first underscore treated as a keyboard shortcut marker and hidden ("first_name" would show as "firstname")
                Header = new TextBlock { Text = string.IsNullOrWhiteSpace(header) ? $"(column {column + 1})" : header },
                // Each row is a list of strings, so this column shows item [column] of the row.
                // Binding by position rather than by header name means duplicate or odd header names (with dots or brackets in) can't break it
                Binding = new Binding($"[{column}]") { Mode = BindingMode.OneWay }
            });
        }

        dataGrid.ItemsSource = table.Rows;
    }

    // Numbers each row in the row header. With virtualisation, rows are recycled as you scroll, and this runs again each time a row is reused
    private void DataGrid_LoadingRow(object? sender, DataGridRowEventArgs e) => e.Row.Header = (e.Row.GetIndex() + 1).ToString();
}
