using System.Text;
using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.ViewModels;

namespace Rodeo.PlainText.Tests;

// Unit tests for opening and saving files through the Main View Model. They use real files in a temporary folder,
// which xUnit removes through Dispose after each test (xUnit creates a new instance of this class for every test)
public class FileHandlingUnitTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RodeoTests_" + Guid.NewGuid().ToString("N"));
    private readonly FakeDialogService _dialogs = new();

    public FileHandlingUnitTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private MainViewModel CreateViewModel(string initialText = "") => new MainViewModel(FormatRegistry.CreateDefault(), _dialogs, initialText);

    private string FilePath(string fileName) => Path.Combine(_folder, fileName);

    [Fact]
    public void TestFileHandling_Open_LoadsTextAndPicksFormatFromExtension()
    {
        // Arrange
        File.WriteAllText(FilePath("people.yaml"), "name: Josh");
        _dialogs.OpenPath = FilePath("people.yaml");
        var viewModel = CreateViewModel();
        // Act
        viewModel.OpenCommand.Execute(null);
        // Assert
        Assert.Equal("name: Josh", viewModel.InputText);
        Assert.Equal("YAML", viewModel.SelectedFormat.Name);
        Assert.Equal(FilePath("people.yaml"), viewModel.FilePath);
        Assert.False(viewModel.IsDirty);
        Assert.NotNull(viewModel.TreeNodes);
        Assert.Equal("people.yaml - Plain Text Rodeo", viewModel.WindowTitle);
    }

    [Fact]
    public void TestFileHandling_OpenUnknownExtensionWithUnclearText_KeepsCurrentFormat()
    {
        // Arrange
        File.WriteAllText(FilePath("notes.txt"), "Buy some milk");
        _dialogs.OpenPath = FilePath("notes.txt");
        var viewModel = CreateViewModel();
        // Act
        viewModel.OpenCommand.Execute(null);
        // Assert
        Assert.Equal("JSON", viewModel.SelectedFormat.Name);
        Assert.Equal("Buy some milk", viewModel.InputText);
    }

    [Fact]
    public void TestFileHandling_OpenCancelled_ChangesNothing()
    {
        // Arrange
        _dialogs.OpenPath = null;
        var viewModel = CreateViewModel("keep me");
        // Act
        viewModel.OpenCommand.Execute(null);
        // Assert
        Assert.Equal(1, _dialogs.OpenDialogCount);
        Assert.Equal("keep me", viewModel.InputText);
        Assert.Null(viewModel.FilePath);
    }

    [Fact]
    public void TestFileHandling_OpenMissingFile_ShowsError()
    {
        // Arrange
        _dialogs.OpenPath = FilePath("missing.json");
        var viewModel = CreateViewModel("keep me");
        // Act
        viewModel.OpenCommand.Execute(null);
        // Assert
        Assert.Single(_dialogs.Errors);
        Assert.Equal("keep me", viewModel.InputText);
    }

    [Fact]
    public void TestFileHandling_EditingText_MarksDocumentDirty()
    {
        // Arrange
        var viewModel = CreateViewModel();
        // Act
        viewModel.InputText = "changed";
        // Assert
        Assert.True(viewModel.IsDirty);
        Assert.Equal("Untitled* - Plain Text Rodeo", viewModel.WindowTitle);
    }

    [Fact]
    public void TestFileHandling_ChangingFormat_DoesNotMarkDocumentDirty()
    {
        // Arrange
        var viewModel = CreateViewModel();
        // Act
        viewModel.SelectedFormat = viewModel.Formats.Single(format => format.Name == "YAML");
        // Assert
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void TestFileHandling_SaveNewDocument_AsksForPathAndWritesFile()
    {
        // Arrange
        _dialogs.SavePath = FilePath("new.json");
        var viewModel = CreateViewModel();
        viewModel.InputText = "{\"saved\":true}";
        // Act
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal(1, _dialogs.SaveDialogCount);
        Assert.Equal("Untitled", _dialogs.LastSuggestedFileName);
        Assert.Equal("{\"saved\":true}", File.ReadAllText(FilePath("new.json")));
        Assert.Equal(FilePath("new.json"), viewModel.FilePath);
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void TestFileHandling_SaveOpenedDocument_WritesWithoutAsking()
    {
        // Arrange
        File.WriteAllText(FilePath("data.csv"), "a,b\n1,2");
        _dialogs.OpenPath = FilePath("data.csv");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        viewModel.InputText = "a,b\n3,4";
        // Act
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal(0, _dialogs.SaveDialogCount);
        Assert.Equal("a,b\n3,4", File.ReadAllText(FilePath("data.csv")));
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void TestFileHandling_SaveAsCancelled_LeavesDocumentDirty()
    {
        // Arrange
        _dialogs.SavePath = null;
        var viewModel = CreateViewModel();
        viewModel.InputText = "unsaved";
        // Act
        viewModel.SaveAsCommand.Execute(null);
        // Assert
        Assert.True(viewModel.IsDirty);
        Assert.Null(viewModel.FilePath);
    }

    [Fact]
    public void TestFileHandling_SaveKeepsByteOrderMarkIfFileHadOne()
    {
        // Arrange (a UTF-8 file that starts with a BOM, as Notepad and Visual Studio often write them)
        File.WriteAllText(FilePath("bom.json"), "{}", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        _dialogs.OpenPath = FilePath("bom.json");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        viewModel.InputText = "[]";
        // Act
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF, (byte)'[', (byte)']' }, File.ReadAllBytes(FilePath("bom.json")));
    }

    [Fact]
    public void TestFileHandling_SaveDoesNotAddByteOrderMark()
    {
        // Arrange
        File.WriteAllText(FilePath("plain.json"), "{}", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        _dialogs.OpenPath = FilePath("plain.json");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        viewModel.InputText = "[]";
        // Act
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal(new byte[] { (byte)'[', (byte)']' }, File.ReadAllBytes(FilePath("plain.json")));
    }

    [Fact]
    public void TestFileHandling_Windows1252File_KeepsAccentsAndEncodingWhenSaved()
    {
        // Arrange (0xEB is "ë" in Windows-1252, but on its own it isn't valid UTF-8)
        File.WriteAllBytes(FilePath("names.csv"), [.. "name\nZo"u8, 0xEB]);
        _dialogs.OpenPath = FilePath("names.csv");
        var viewModel = CreateViewModel();
        // Act
        viewModel.OpenCommand.Execute(null);
        var openedText = viewModel.InputText;
        viewModel.InputText = openedText + "!";
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal("name\nZo\u00EB", openedText);
        Assert.Equal([.. "name\nZo"u8, 0xEB, (byte)'!'], File.ReadAllBytes(FilePath("names.csv")));
    }

    [Fact]
    public void TestFileHandling_Utf8FileWithoutByteOrderMark_KeepsAccentsAndEncodingWhenSaved()
    {
        // Arrange (in UTF-8, "ë" is the two bytes 0xC3 0xAB)
        File.WriteAllBytes(FilePath("names.csv"), [.. "name\nZo"u8, 0xC3, 0xAB]);
        _dialogs.OpenPath = FilePath("names.csv");
        var viewModel = CreateViewModel();
        // Act
        viewModel.OpenCommand.Execute(null);
        var openedText = viewModel.InputText;
        viewModel.InputText = openedText + "!";
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal("name\nZo\u00EB", openedText);
        Assert.Equal([.. "name\nZo"u8, 0xC3, 0xAB, (byte)'!'], File.ReadAllBytes(FilePath("names.csv")));
    }

    [Fact]
    public void TestFileHandling_FileThatIsNotUtf8_SavesEveryByteUnchanged()
    {
        // Arrange (every possible byte except the line endings, so nothing is lost even if Windows-1252 is the wrong guess)
        var bytes = Enumerable.Range(0, 256).Select(value => (byte)value).Where(value => value is not (0x0A or 0x0D)).ToArray();
        File.WriteAllBytes(FilePath("bytes.csv"), bytes);
        _dialogs.OpenPath = FilePath("bytes.csv");
        var viewModel = CreateViewModel();
        // Act
        viewModel.OpenCommand.Execute(null);
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal(bytes, File.ReadAllBytes(FilePath("bytes.csv")));
    }

    [Fact]
    public void TestFileHandling_CharacterNotInWindows1252_SavesAsUtf8()
    {
        // Arrange
        File.WriteAllBytes(FilePath("names.csv"), [.. "name\nZo"u8, 0xEB]);
        _dialogs.OpenPath = FilePath("names.csv");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        // Act (U+2192 is a right arrow, which Windows-1252 doesn't have)
        viewModel.InputText = "name\nZo\u00EB\u2192";
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal([.. "name\nZo"u8, 0xC3, 0xAB, 0xE2, 0x86, 0x92], File.ReadAllBytes(FilePath("names.csv")));
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void TestFileHandling_ConvertOpenedFile_CannotOverwriteTheOriginal()
    {
        // Arrange
        File.WriteAllText(FilePath("people.csv"), "a,b\n1,2");
        _dialogs.OpenPath = FilePath("people.csv");
        _dialogs.SavePath = FilePath("people.md");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        // Act
        viewModel.ConvertCommand.Execute(viewModel.Formats.Single(format => format.Name == "Markdown"));
        viewModel.SaveCommand.Execute(null);
        // Assert (Save asks for a name, and suggests one based on the original)
        Assert.Equal("people.md", _dialogs.LastSuggestedFileName);
        Assert.Equal("a,b\n1,2", File.ReadAllText(FilePath("people.csv")));
        Assert.Equal("|a  |b  |\n|---|---|\n|1  |2  |", File.ReadAllText(FilePath("people.md")));
    }

    [Theory]
    // An extension the app doesn't know, so the text decides
    [InlineData("data.txt", "a: 1\nb: 2", "YAML")]
    // The extension wins, even if the text looks like something else
    [InlineData("data.csv", "a: 1\nb: 2", "CSV")]
    // Neither helps, so the format stays as it was
    [InlineData("data.txt", "Hello", "JSON")]
    public void TestFileHandling_Open_DetectsFormatOnlyForUnknownExtensions(string fileName, string text, string expectedFormat)
    {
        // Arrange
        File.WriteAllText(FilePath(fileName), text);
        _dialogs.OpenPath = FilePath(fileName);
        var viewModel = CreateViewModel();
        // Act
        viewModel.OpenCommand.Execute(null);
        // Assert
        Assert.Equal(expectedFormat, viewModel.SelectedFormat.Name);
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void TestFileHandling_PasteOverOpenedFile_KeepsItsFormat()
    {
        // Arrange
        File.WriteAllText(FilePath("data.json"), "{}");
        _dialogs.OpenPath = FilePath("data.json");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        viewModel.InputText = "a: 1\nb: 2";
        // Act
        viewModel.DetectFormatCommand.Execute(null);
        // Assert
        Assert.Equal("JSON", viewModel.SelectedFormat.Name);
    }

    [Fact]
    public void TestFileHandling_OpenWithUnsavedChangesAndCancel_DoesNotOpen()
    {
        // Arrange
        _dialogs.UnsavedChangesAnswer = UnsavedChangesChoice.Cancel;
        var viewModel = CreateViewModel();
        viewModel.InputText = "unsaved";
        // Act
        viewModel.OpenCommand.Execute(null);
        // Assert
        Assert.Equal(1, _dialogs.UnsavedChangesQuestionCount);
        Assert.Equal(0, _dialogs.OpenDialogCount);
        Assert.Equal("unsaved", viewModel.InputText);
    }

    [Fact]
    public void TestFileHandling_OpenWithUnsavedChangesAndSave_SavesThenOpens()
    {
        // Arrange
        File.WriteAllText(FilePath("next.json"), "{\"next\":1}");
        _dialogs.UnsavedChangesAnswer = UnsavedChangesChoice.Save;
        _dialogs.SavePath = FilePath("first.json");
        _dialogs.OpenPath = FilePath("next.json");
        var viewModel = CreateViewModel();
        viewModel.InputText = "{\"first\":1}";
        // Act
        viewModel.OpenCommand.Execute(null);
        // Assert
        Assert.Equal("{\"first\":1}", File.ReadAllText(FilePath("first.json")));
        Assert.Equal("{\"next\":1}", viewModel.InputText);
        Assert.Equal(FilePath("next.json"), viewModel.FilePath);
    }

    [Fact]
    public void TestFileHandling_NewWithUnsavedChangesAndDiscard_ClearsDocument()
    {
        // Arrange
        _dialogs.UnsavedChangesAnswer = UnsavedChangesChoice.Discard;
        File.WriteAllText(FilePath("old.json"), "{}");
        _dialogs.OpenPath = FilePath("old.json");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        viewModel.InputText = "{\"edited\":true}";
        // Act
        viewModel.NewCommand.Execute(null);
        // Assert
        Assert.Equal("", viewModel.InputText);
        Assert.Null(viewModel.FilePath);
        Assert.False(viewModel.IsDirty);
        Assert.Equal("Untitled - Plain Text Rodeo", viewModel.WindowTitle);
    }

    [Fact]
    public void TestFileHandling_ConfirmCanClose_WithNoChanges_DoesNotAsk()
    {
        // Arrange
        var viewModel = CreateViewModel();
        // Act
        var canClose = viewModel.ConfirmCanClose();
        // Assert
        Assert.True(canClose);
        Assert.Equal(0, _dialogs.UnsavedChangesQuestionCount);
    }

    [Theory]
    [InlineData(UnsavedChangesChoice.Discard, true)]
    [InlineData(UnsavedChangesChoice.Cancel, false)]
    public void TestFileHandling_ConfirmCanClose_WithChanges_FollowsTheAnswer(UnsavedChangesChoice answer, bool expected)
    {
        // Arrange
        _dialogs.UnsavedChangesAnswer = answer;
        var viewModel = CreateViewModel();
        viewModel.InputText = "unsaved";
        // Act
        var canClose = viewModel.ConfirmCanClose();
        // Assert
        Assert.Equal(expected, canClose);
    }

    [Fact]
    public void TestFileHandling_FileDialogFilter_ListsEveryFormat()
    {
        // Arrange
        var formats = FormatRegistry.CreateDefault().Formats;
        // Act
        var filter = FileDialogFilter.For(formats);
        // Assert (entries come in Description|Pattern pairs: "All supported files", one per format, then "All files")
        var parts = filter.Split('|');
        Assert.Equal((formats.Count + 2) * 2, parts.Length);
        Assert.Equal("All supported files", parts[0]);
        Assert.Contains("*.yaml;*.yml", parts[1]);
        Assert.Equal("*.*", parts[^1]);
    }

    [Fact]
    public void TestFileHandling_FileDialogFilterIndex_SkipsTheAllSupportedEntry()
    {
        // Arrange
        var formats = FormatRegistry.CreateDefault().Formats;
        // Act & Assert (the index counts from 1, and entry 1 is "All supported files")
        Assert.Equal(2, FileDialogFilter.IndexOf(formats, formats[0]));
        Assert.Equal(3, FileDialogFilter.IndexOf(formats, formats[1]));
    }
    [Fact]
    public void TestFileHandling_Compare_ReportsDifferencesAndChangesNothing()
    {
        // Arrange
        File.WriteAllText(FilePath("a.json"), """{"x":1,"d":123}""");
        File.WriteAllText(FilePath("b.xml"), "<root><d>five hundred</d><a>2</a></root>");
        _dialogs.OpenPath = FilePath("a.json");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        _dialogs.OpenPath = FilePath("b.xml");
        // Act
        viewModel.CompareCommand.Execute(null);
        // Assert
        Assert.Equal("""
            There are 3 differences between a.json and b.xml.

            Only in a.json
              x: 1

            Only in b.xml
              a: 2

            Different values
              d
                  a.json: 123
                  b.xml:  "five hundred"

            Notes
              b.xml has "root" around its data. That was ignored, so the two would line up.
              At least one of these formats doesn't say what type a value is, so 5 and "5" count as the same. So do null and an empty value.
            """.ReplaceLineEndings(), _dialogs.LastComparison);
        Assert.Equal(FilePath("a.json"), viewModel.FilePath);
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void TestFileHandling_CompareWithItsOwnFile_ShowsUnsavedChanges()
    {
        // Arrange
        File.WriteAllText(FilePath("a.json"), "[1]");
        _dialogs.OpenPath = FilePath("a.json");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        viewModel.InputText = "[2]";
        // Act
        viewModel.CompareCommand.Execute(null);
        // Assert
        Assert.StartsWith("There is 1 difference between a.json (open now) and a.json (on disk).", _dialogs.LastComparison);
    }

    [Theory]
    [InlineData("[1", "b.json", "[1]", "Untitled: ")]
    [InlineData("[1]", "b.json", "[1", "b.json: ")]
    [InlineData("[1]", "b.txt", "Buy some milk", "b.txt: " + MainViewModel.UnknownFormatMessage)]
    [InlineData("", "b.json", "[1]", "Untitled: There's no data here.")]
    public void TestFileHandling_CompareWithError_SaysWhichDocumentItIsIn(string text, string fileName, string fileText, string expected)
    {
        // Arrange
        File.WriteAllText(FilePath(fileName), fileText);
        _dialogs.OpenPath = FilePath(fileName);
        // Act
        CreateViewModel(text).CompareCommand.Execute(null);
        // Assert
        Assert.Contains(expected, Assert.Single(_dialogs.Errors));
        Assert.Null(_dialogs.LastComparison);
    }
    [Fact]
    public async Task TestFileHandling_Export_SavesPreviewAndLeavesDocumentAlone()
    {
        // Arrange
        File.WriteAllText(FilePath("notes.md"), "# Hi");
        _dialogs.OpenPath = FilePath("notes.md");
        var viewModel = CreateViewModel();
        viewModel.OpenCommand.Execute(null);
        viewModel.InputText = "# Hello";
        _dialogs.SavePath = FilePath("notes.pdf");
        var exporter = new FakeExporter();
        // Act
        await viewModel.ExportAsync(exporter);
        // Assert
        Assert.Equal("notes", _dialogs.LastSuggestedFileName);
        Assert.Equal(FilePath("notes.pdf"), exporter.Path);
        Assert.Equal(FilePath("notes.md"), viewModel.FilePath);
        Assert.True(viewModel.IsDirty);
        Assert.Equal($"Exported to {FilePath("notes.pdf")}.", viewModel.StatusText);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("notes.pdf", 1)]
    public async Task TestFileHandling_ExportCancelledOrFailed_OnlyReportsFailure(string? fileName, int expectedErrors)
    {
        // Arrange
        _dialogs.SavePath = fileName is null ? null : FilePath(fileName);
        var viewModel = CreateViewModel();
        // Act
        await viewModel.ExportAsync(new FakeExporter { Exception = new InvalidOperationException("Not ready") });
        // Assert
        Assert.Equal(expectedErrors, _dialogs.Errors.Count);
        Assert.DoesNotContain("Exported", viewModel.StatusText);
    }

    private sealed class FakeExporter : IPreviewExporter
    {
        public string? Path { get; private set; }

        public Exception? Exception { get; init; }

        public Task ExportAsync(string path)
        {
            Path = path;
            return Exception is null ? Task.CompletedTask : Task.FromException(Exception);
        }
    }
}
