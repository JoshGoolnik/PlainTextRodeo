using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.ViewModels;

namespace Rodeo.PlainText.Tests;

public class MainViewModelUnitTests
{
    private const string ValidJson = "{\"name\":\"Josh\"}";

    private static MainViewModel CreateViewModel(string initialText) => new MainViewModel(FormatRegistry.CreateDefault(), new FakeDialogService(), initialText);

    private static PlainTextFormat FindFormat(MainViewModel viewModel, string name) => viewModel.Formats.Single(format => format.Name == name);

    // Unit tests for the Main View Model
    [Fact]
    public void TestMainViewModel_ValidInitialJson_ShowsTree()
    {
        // Arrange & Act
        var viewModel = CreateViewModel(ValidJson);
        // Assert
        Assert.Equal("JSON", viewModel.SelectedFormat.Name);
        Assert.NotNull(viewModel.TreeNodes);
        Assert.Equal("Josh", viewModel.TreeNodes[0].Children.FirstOrDefault(n => n.Name == "name")?.Value);
        Assert.Equal(PreviewKind.Tree, viewModel.ActivePreview);
        Assert.True(viewModel.IsTreePreviewVisible);
        Assert.False(viewModel.IsMarkdownPreviewVisible);
        Assert.Equal(MainViewModel.ValidInputMessage, viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_InvalidInput_KeepsLastGoodTreeAndReportsLine()
    {
        // Arrange
        var viewModel = CreateViewModel(ValidJson);
        var goodTree = viewModel.TreeNodes;
        // Act
        viewModel.InputText = "{\"name\":";
        // Assert
        Assert.Same(goodTree, viewModel.TreeNodes);
        Assert.Equal(PreviewKind.Tree, viewModel.ActivePreview);
        Assert.StartsWith("Line ", viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_ChangingFormat_ClearsPreviousPreview()
    {
        // Arrange (valid JSON, which is not valid XML)
        var viewModel = CreateViewModel(ValidJson);
        // Act
        viewModel.SelectedFormat = FindFormat(viewModel, "XML");
        // Assert
        Assert.Null(viewModel.TreeNodes);
        Assert.Equal(PreviewKind.None, viewModel.ActivePreview);
        Assert.NotEqual(MainViewModel.ValidInputMessage, viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_MarkdownFormat_ShowsMarkdownPreview()
    {
        // Arrange
        var viewModel = CreateViewModel("# Hello");
        // Act
        viewModel.SelectedFormat = FindFormat(viewModel, "Markdown");
        // Assert
        Assert.NotNull(viewModel.MarkdownHtml);
        Assert.Contains("Hello</h1>", viewModel.MarkdownHtml);
        Assert.Null(viewModel.TreeNodes);
        Assert.Equal(PreviewKind.Markdown, viewModel.ActivePreview);
        Assert.True(viewModel.IsMarkdownPreviewVisible);
        Assert.False(viewModel.IsTreePreviewVisible);
        Assert.Equal(MainViewModel.ValidInputMessage, viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_EmptyInput_ShowsNothingToDisplay()
    {
        // Arrange
        var viewModel = CreateViewModel(ValidJson);
        // Act
        viewModel.InputText = "";
        // Assert
        Assert.Null(viewModel.TreeNodes);
        Assert.Null(viewModel.MarkdownHtml);
        Assert.Equal(PreviewKind.None, viewModel.ActivePreview);
        Assert.Equal(MainViewModel.NothingToDisplayMessage, viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_ChangingInput_RaisesPropertyChanged()
    {
        // Arrange
        var viewModel = CreateViewModel("");
        var changedProperties = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName);
        // Act
        viewModel.InputText = ValidJson;
        // Assert (these are the notifications the window's bindings rely on)
        Assert.Contains(nameof(MainViewModel.InputText), changedProperties);
        Assert.Contains(nameof(MainViewModel.TreeNodes), changedProperties);
        Assert.Contains(nameof(MainViewModel.StatusText), changedProperties);
        Assert.Contains(nameof(MainViewModel.IsTreePreviewVisible), changedProperties);
    }

    [Fact]
    public void TestMainViewModel_SettingSameInput_DoesNotRaisePropertyChanged()
    {
        // Arrange
        var viewModel = CreateViewModel(ValidJson);
        var changedProperties = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName);
        // Act
        viewModel.InputText = ValidJson;
        // Assert
        Assert.Empty(changedProperties);
    }

    [Fact]
    public void TestMainViewModel_SettingSelectedFormatToNull_IsIgnored()
    {
        // Arrange
        var viewModel = CreateViewModel(ValidJson);
        // Act (the ! tells the compiler we're passing null on purpose)
        viewModel.SelectedFormat = null!;
        // Assert
        Assert.Equal("JSON", viewModel.SelectedFormat.Name);
        Assert.NotNull(viewModel.TreeNodes);
    }

    [Fact]
    public void TestMainViewModel_CsvFormat_ShowsTablePreview()
    {
        // Arrange
        var viewModel = CreateViewModel("name,role\nJosh,Developer\nClaude,Assistant");
        // Act
        viewModel.SelectedFormat = FindFormat(viewModel, "CSV");
        // Assert
        Assert.NotNull(viewModel.Table);
        Assert.Equal("name", viewModel.Table.Headers[0]);
        Assert.Equal("Developer", viewModel.Table.Rows[0][1]);
        Assert.Equal(PreviewKind.Table, viewModel.ActivePreview);
        Assert.True(viewModel.IsTablePreviewVisible);
        Assert.False(viewModel.IsTreePreviewVisible);
        Assert.False(viewModel.IsMarkdownPreviewVisible);
        Assert.Equal($"{MainViewModel.ValidInputMessage} 2 rows, 2 columns", viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_InvalidCsv_KeepsLastGoodTableAndReportsLine()
    {
        // Arrange
        var viewModel = CreateViewModel("a,b\n1,2");
        viewModel.SelectedFormat = FindFormat(viewModel, "CSV");
        var goodTable = viewModel.Table;
        // Act
        viewModel.InputText = "a,b\n1,2\n3";
        // Assert
        Assert.Same(goodTable, viewModel.Table);
        Assert.Equal(PreviewKind.Table, viewModel.ActivePreview);
        Assert.StartsWith("Line 3:", viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_InvalidInput_SetsErrorLineNumber()
    {
        // Arrange
        var viewModel = CreateViewModel("a,b\n1,2");
        viewModel.SelectedFormat = FindFormat(viewModel, "CSV");
        // Act
        viewModel.InputText = "a,b\n1,2\n3";
        // Assert
        Assert.Equal(3, viewModel.ErrorLineNumber);
    }

    [Fact]
    public void TestMainViewModel_FixingInput_ClearsErrorLineNumber()
    {
        // Arrange
        var viewModel = CreateViewModel("{\"name\":");
        Assert.NotNull(viewModel.ErrorLineNumber);
        // Act
        viewModel.InputText = ValidJson;
        // Assert
        Assert.Null(viewModel.ErrorLineNumber);
    }

    [Fact]
    public void TestMainViewModel_ErrorWithoutLineNumber_LeavesErrorLineNumberNull()
    {
        // Arrange (XML with no root element is an error that comes without a line number)
        var viewModel = CreateViewModel("");
        viewModel.SelectedFormat = FindFormat(viewModel, "XML");
        // Act
        viewModel.InputText = "<?xml version=\"1.0\"?>";
        // Assert
        Assert.NotEqual(MainViewModel.ValidInputMessage, viewModel.StatusText);
        Assert.Null(viewModel.ErrorLineNumber);
    }

    [Fact]
    public void TestMainViewModel_Beautify_TidiesTextAndMarksDocumentAsChanged()
    {
        // Arrange
        var viewModel = CreateViewModel("[1,\n2]");
        var documentNumber = viewModel.DocumentNumber;
        // Act
        viewModel.BeautifyCommand.Execute(null);
        // Assert (the document number stays the same, so the editor keeps its undo history)
        Assert.Equal("[\n  1,\n  2\n]", viewModel.InputText);
        Assert.True(viewModel.IsDirty);
        Assert.Equal(MainViewModel.ValidInputMessage, viewModel.StatusText);
        Assert.Equal(documentNumber, viewModel.DocumentNumber);
    }

    [Fact]
    public void TestMainViewModel_BeautifyInvalidInput_ChangesNothingAndExplainsWhy()
    {
        // Arrange
        var viewModel = CreateViewModel("[1,\n2");
        var error = viewModel.StatusText;
        // Act (twice, to check the explanation isn't added twice)
        viewModel.BeautifyCommand.Execute(null);
        viewModel.BeautifyCommand.Execute(null);
        // Assert
        Assert.Equal("[1,\n2", viewModel.InputText);
        Assert.False(viewModel.IsDirty);
        Assert.Equal(MainViewModel.CannotBeautifyMessage + error, viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_BeautifyTidyText_ChangesNothing()
    {
        // Arrange
        var viewModel = CreateViewModel("[]");
        // Act
        viewModel.BeautifyCommand.Execute(null);
        // Assert
        Assert.False(viewModel.IsDirty);
        Assert.Equal(MainViewModel.NothingToBeautifyMessage, viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_BeautifyCommand_IsOnlyAvailableForFormatsWithABeautifier()
    {
        // Arrange
        var viewModel = CreateViewModel("");
        var changes = 0;
        viewModel.BeautifyCommand.CanExecuteChanged += (_, _) => changes++;
        // Act & Assert
        Assert.True(viewModel.BeautifyCommand.CanExecute(null));
        viewModel.SelectedFormat = FindFormat(viewModel, "CSV");
        Assert.False(viewModel.BeautifyCommand.CanExecute(null));
        Assert.Equal(1, changes);
    }

    [Fact]
    public void TestMainViewModel_New_ChangesDocumentNumber()
    {
        // Arrange
        var viewModel = CreateViewModel("[]");
        var documentNumber = viewModel.DocumentNumber;
        // Act
        viewModel.NewCommand.Execute(null);
        // Assert
        Assert.NotEqual(documentNumber, viewModel.DocumentNumber);
    }

    [Fact]
    public void TestMainViewModel_Convert_ReplacesTextAndSwitchesFormat()
    {
        // Arrange
        var viewModel = CreateViewModel("[{\"a\": 1}]");
        var documentNumber = viewModel.DocumentNumber;
        // Act
        viewModel.ConvertCommand.Execute(FindFormat(viewModel, "CSV"));
        // Assert (the document number stays the same, so the editor keeps its undo history)
        Assert.Equal(["a", "1"], viewModel.InputText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal("CSV", viewModel.SelectedFormat.Name);
        Assert.True(viewModel.IsTablePreviewVisible);
        Assert.True(viewModel.IsDirty);
        Assert.Equal("Converted from JSON to CSV.", viewModel.StatusText);
        Assert.Equal(documentNumber, viewModel.DocumentNumber);
    }

    [Fact]
    public void TestMainViewModel_ConvertNotPossible_ChangesNothingAndExplainsWhy()
    {
        // Arrange
        var viewModel = CreateViewModel("[]");
        // Act
        viewModel.ConvertCommand.Execute(FindFormat(viewModel, "CSV"));
        // Assert
        Assert.Equal("[]", viewModel.InputText);
        Assert.Equal("JSON", viewModel.SelectedFormat.Name);
        Assert.False(viewModel.IsDirty);
        Assert.Equal("Couldn't convert to CSV. There's no data to lay out as a table.", viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_ConvertCommand_IsNotAvailableForTheCurrentFormat()
    {
        // Arrange
        var viewModel = CreateViewModel("");
        // Act & Assert
        Assert.False(viewModel.ConvertCommand.CanExecute(FindFormat(viewModel, "JSON")));
        Assert.True(viewModel.ConvertCommand.CanExecute(FindFormat(viewModel, "CSV")));
    }

    [Fact]
    public void TestMainViewModel_DetectFormat_SwitchesFormatAndSaysSo()
    {
        // Arrange
        var viewModel = CreateViewModel("");
        viewModel.InputText = "a: 1\nb: 2";
        // Act
        viewModel.DetectFormatCommand.Execute(null);
        // Assert
        Assert.Equal("YAML", viewModel.SelectedFormat.Name);
        Assert.Equal("This looks like YAML. " + MainViewModel.ValidInputMessage, viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_DetectFormatOfUnclearText_KeepsTheCurrentFormat()
    {
        // Arrange
        var viewModel = CreateViewModel("");
        viewModel.SelectedFormat = FindFormat(viewModel, "Markdown");
        viewModel.InputText = "Hello, World!";
        // Act
        viewModel.DetectFormatCommand.Execute(null);
        // Assert
        Assert.Equal("Markdown", viewModel.SelectedFormat.Name);
        Assert.Equal(MainViewModel.ValidInputMessage, viewModel.StatusText);
    }

    [Fact]
    public void TestMainViewModel_EmptyRegistry_Throws()
    {
        // Arrange, Act & Assert
        Assert.Throws<ArgumentException>(() => new MainViewModel(new FormatRegistry([]), new FakeDialogService()));
    }
}
