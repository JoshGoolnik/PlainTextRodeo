using System.Text;
using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.ViewModels;

namespace Rodeo.PlainText.Tests;

// Unit tests for keeping drafts of unsaved work and offering them back. Each "app" is a view model with its own draft store, as in App.xaml.cs.
// Disposing the store without closing the window first is what a crash looks like: the lock is gone but the draft is still there
public class DraftRecoveryUnitTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RodeoTests_" + Guid.NewGuid().ToString("N"));
    private readonly FakeDialogService _dialogs = new();
    private readonly List<DraftStore> _stores = [];

    public DraftRecoveryUnitTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        _stores.ForEach(store => store.Dispose());
        Directory.Delete(_folder, recursive: true);
    }

    private string DraftFolder => Path.Combine(_folder, "Drafts");

    private string[] DraftFiles => Directory.Exists(DraftFolder) ? Directory.GetFiles(DraftFolder, "*.draft") : [];

    private string FilePath(string fileName) => Path.Combine(_folder, fileName);

    private MainViewModel StartApp()
    {
        _stores.Add(new DraftStore(DraftFolder));
        return new MainViewModel(FormatRegistry.CreateDefault(), _dialogs, string.Empty, _stores[^1]);
    }

    private void Crash() => _stores[^1].Dispose();

    private MainViewModel OpenFile(string fileName)
    {
        var viewModel = StartApp();
        _dialogs.OpenPath = FilePath(fileName);
        viewModel.OpenCommand.Execute(null);
        return viewModel;
    }

    private void CrashWithUnsavedText(string text)
    {
        var viewModel = StartApp();
        viewModel.InputText = text;
        viewModel.UpdateDraft();
        Crash();
    }

    [Fact]
    public void TestDraftRecovery_UntitledDocument_IsRecovered()
    {
        // Arrange
        var crashed = StartApp();
        crashed.SelectedFormat = crashed.Formats.Single(format => format.Name == "YAML");
        crashed.InputText = "a: 1\r\nb: \"é→\"";
        crashed.UpdateDraft();
        Crash();
        _dialogs.DraftAnswer = DraftChoice.Recover;
        var viewModel = StartApp();
        // Act
        viewModel.OfferToRecoverDraft();
        // Assert
        Assert.Equal(["Untitled"], _dialogs.DraftQuestions);
        Assert.Equal("a: 1\r\nb: \"é→\"", viewModel.InputText);
        Assert.Equal("YAML", viewModel.SelectedFormat.Name);
        Assert.Null(viewModel.FilePath);
        Assert.True(viewModel.IsDirty);
        Assert.StartsWith(MainViewModel.RecoveredMessage, viewModel.StatusText);
        // The new window has its own draft now, in place of the old one
        Assert.Single(DraftFiles);
    }

    [Fact]
    public void TestDraftRecovery_File_KeepsItsPathAndEncoding()
    {
        // Arrange (0xE9 is "é" in Windows-1252, and not valid UTF-8)
        File.WriteAllBytes(FilePath("a.csv"), [(byte)'x', 0xE9]);
        var crashed = OpenFile("a.csv");
        crashed.InputText = "yé";
        crashed.UpdateDraft();
        Crash();
        _dialogs.DraftAnswer = DraftChoice.Recover;
        var viewModel = StartApp();
        // Act
        viewModel.OfferToRecoverDraft();
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal(["a.csv"], _dialogs.DraftQuestions);
        Assert.Equal([(byte)'y', 0xE9], File.ReadAllBytes(FilePath("a.csv")));
        Assert.Equal(0, _dialogs.SaveDialogCount);
        Assert.Empty(DraftFiles);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TestDraftRecovery_FileWithOrWithoutByteOrderMark_IsSavedTheSameWay(bool hasByteOrderMark)
    {
        // Arrange
        File.WriteAllText(FilePath("a.json"), "{}", new UTF8Encoding(hasByteOrderMark));
        var crashed = OpenFile("a.json");
        crashed.InputText = "[]";
        crashed.UpdateDraft();
        Crash();
        _dialogs.DraftAnswer = DraftChoice.Recover;
        var viewModel = StartApp();
        // Act
        viewModel.OfferToRecoverDraft();
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Equal(hasByteOrderMark ? 5 : 2, File.ReadAllBytes(FilePath("a.json")).Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TestDraftRecovery_FileChangedOrDeletedSince_BecomesNewDocument(bool deleted)
    {
        // Arrange
        File.WriteAllText(FilePath("a.json"), "{}");
        var crashed = OpenFile("a.json");
        crashed.InputText = "[1]";
        crashed.UpdateDraft();
        Crash();
        if (deleted)
        {
            File.Delete(FilePath("a.json"));
        }
        else
        {
            File.WriteAllText(FilePath("a.json"), "[2]");
            File.SetLastWriteTimeUtc(FilePath("a.json"), DateTime.UtcNow.AddMinutes(1));
        }
        _dialogs.DraftAnswer = DraftChoice.Recover;
        var viewModel = StartApp();
        // Act
        viewModel.OfferToRecoverDraft();
        // Assert (Save has to ask where to put it, with the old name as a suggestion)
        Assert.Equal("[1]", viewModel.InputText);
        Assert.Null(viewModel.FilePath);
        Assert.Contains("a.json has been changed or moved", viewModel.StatusText);
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("a.json", _dialogs.LastSuggestedFileName);
    }

    [Theory]
    [InlineData(DraftChoice.Delete, 0)]
    [InlineData(DraftChoice.DecideLater, 1)]
    public void TestDraftRecovery_NotRecovered_IsOnlyDeletedIfAsked(DraftChoice answer, int expectedDrafts)
    {
        // Arrange
        CrashWithUnsavedText("[1]");
        _dialogs.DraftAnswer = answer;
        var viewModel = StartApp();
        // Act
        viewModel.OfferToRecoverDraft();
        // Assert
        Assert.Equal(string.Empty, viewModel.InputText);
        Assert.False(viewModel.IsDirty);
        Assert.Equal(expectedDrafts, DraftFiles.Length);
    }

    [Fact]
    public void TestDraftRecovery_SeveralDrafts_AreOfferedNewestFirstUntilOneIsRecovered()
    {
        // Arrange
        CrashWithUnsavedText("[1]");
        File.SetLastWriteTimeUtc(DraftFiles.Single(), DateTime.UtcNow.AddMinutes(-5));
        CrashWithUnsavedText("[2]");
        _dialogs.DraftAnswer = DraftChoice.Recover;
        // Act
        var first = StartApp();
        first.OfferToRecoverDraft();
        var second = StartApp();
        second.OfferToRecoverDraft();
        // Assert (the second one isn't offered the first one's draft, because the first is still running)
        Assert.Equal("[2]", first.InputText);
        Assert.Equal("[1]", second.InputText);
        Assert.Equal(2, _dialogs.DraftQuestions.Count);
    }

    [Fact]
    public void TestDraftRecovery_AnotherCopyStillRunning_IsNotAskedAbout()
    {
        // Arrange
        var running = StartApp();
        running.InputText = "[1]";
        running.UpdateDraft();
        // Act
        StartApp().OfferToRecoverDraft();
        // Assert
        Assert.Single(DraftFiles);
        Assert.Empty(_dialogs.DraftQuestions);
    }

    [Fact]
    public void TestDraftRecovery_Saved_DeletesDraft()
    {
        // Arrange
        var viewModel = StartApp();
        viewModel.InputText = "[1]";
        viewModel.UpdateDraft();
        Assert.Single(DraftFiles);
        _dialogs.SavePath = FilePath("a.json");
        // Act
        viewModel.SaveCommand.Execute(null);
        // Assert
        Assert.Empty(DraftFiles);
    }

    [Theory]
    [InlineData(UnsavedChangesChoice.Discard, 0)]
    [InlineData(UnsavedChangesChoice.Cancel, 1)]
    public void TestDraftRecovery_Closing_DeletesDraftOnlyIfItReallyCloses(UnsavedChangesChoice answer, int expectedDrafts)
    {
        // Arrange
        var viewModel = StartApp();
        viewModel.InputText = "[1]";
        viewModel.UpdateDraft();
        _dialogs.UnsavedChangesAnswer = answer;
        // Act
        viewModel.ConfirmCanClose();
        // Assert
        Assert.Equal(expectedDrafts, DraftFiles.Length);
    }

    [Fact]
    public void TestDraftRecovery_NewDocumentAfterDiscarding_DeletesDraft()
    {
        // Arrange
        var viewModel = StartApp();
        viewModel.InputText = "[1]";
        viewModel.UpdateDraft();
        _dialogs.UnsavedChangesAnswer = UnsavedChangesChoice.Discard;
        // Act
        viewModel.NewCommand.Execute(null);
        // Assert
        Assert.Empty(DraftFiles);
    }

    [Fact]
    public void TestDraftRecovery_NothingUnsaved_WritesNothing()
    {
        // Arrange
        var viewModel = StartApp();
        // Act
        viewModel.UpdateDraft();
        viewModel.InputText = "   ";
        viewModel.UpdateDraft();
        // Assert
        Assert.False(Directory.Exists(DraftFolder));
    }

    [Fact]
    public void TestDraftRecovery_DamagedDraft_IsSkipped()
    {
        // Arrange
        Directory.CreateDirectory(DraftFolder);
        File.WriteAllText(Path.Combine(DraftFolder, "bad.draft"), "{ \"Text\": ");
        File.WriteAllText(Path.Combine(DraftFolder, "empty.draft"), "{}");
        // Act
        StartApp().OfferToRecoverDraft();
        // Assert
        Assert.Empty(_dialogs.DraftQuestions);
    }

    [Fact]
    public void TestDraftRecovery_FolderCannotBeCreated_CarriesOn()
    {
        // Arrange (a file with the folder's name is in the way)
        File.WriteAllText(DraftFolder, string.Empty);
        var viewModel = StartApp();
        viewModel.InputText = "[1]";
        // Act
        viewModel.OfferToRecoverDraft();
        // Assert
        Assert.False(viewModel.UpdateDraft());
    }
}
