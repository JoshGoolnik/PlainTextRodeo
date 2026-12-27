using System.Text.Json;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// Keeps a draft of the current document in a folder, and finds the drafts left behind by a copy of the app that crashed.
/// </summary>
/// <remarks>
/// The app can be open more than once, so each copy writes its own draft, named with a random ID: {id}.draft.
/// It also holds {id}.lock open for as long as it's running. Windows closes that file however the app ends, so a draft whose lock file isn't in use has been abandoned.
/// Drafts are a safety net. If one can't be written (the disk is full, say), that shouldn't interrupt anybody, so the methods return false or null instead of throwing.
/// </remarks>
public sealed class DraftStore(string folder) : IDisposable
{
    private const string DraftExtension = ".draft";

    private readonly string _path = Path.Combine(folder, Guid.NewGuid().ToString("N") + DraftExtension);
    private FileStream? _lock;

    // What's in the draft file now, or null if there isn't one
    private Draft? _saved;

    // Writes the draft, replacing the last one. Returns false if it couldn't be written
    public bool Save(Draft draft)
    {
        // Called every few seconds, and most of the time nothing has changed
        if (draft == _saved)
        {
            return true;
        }

        try
        {
            Directory.CreateDirectory(folder);
            _lock ??= OpenLock(_path);

            // Written to a second file and then swapped, so a crash halfway through can't damage the draft that's already there.
            // Flush(true) waits until it's really on the disk, in case the "crash" is a power cut
            var temporaryPath = TemporaryPath(_path);
            using (var stream = File.Create(temporaryPath))
            {
                JsonSerializer.Serialize(stream, draft);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporaryPath, _path, overwrite: true);
            _saved = draft;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // For when there's nothing unsaved any more
    public void Delete()
    {
        if (_saved is not null && TryDelete(_path))
        {
            _saved = null;
        }
    }

    /// <summary>
    /// Returns the drafts that no running copy of the app is using, newest first. Dispose each one before asking for the next.
    /// Until then it's locked, so another copy starting at the same moment can't offer it as well.
    /// </summary>
    public IEnumerable<AbandonedDraft> FindAbandoned()
    {
        FileInfo[] files;
        try
        {
            files = new DirectoryInfo(folder).GetFiles("*" + DraftExtension);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Usually because the folder doesn't exist yet
            yield break;
        }

        foreach (var file in files.OrderByDescending(file => file.LastWriteTimeUtc))
        {
            if (TryClaim(file) is { } abandoned)
            {
                yield return abandoned;
            }
        }
    }

    public void Dispose()
    {
        _lock?.Dispose();
        _lock = null;
    }

    private static AbandonedDraft? TryClaim(FileInfo file)
    {
        FileStream? fileLock = null;
        try
        {
            fileLock = OpenLock(file.FullName);
            using var stream = file.OpenRead();
            if (JsonSerializer.Deserialize<Draft>(stream) is { Text: not null, FormatName: not null } draft)
            {
                return new AbandonedDraft(draft, file.LastWriteTime, file.FullName, fileLock);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // In use by another copy of the app, or not something this version can read
        }

        fileLock?.Dispose();
        return null;
    }

    // Fails with an IOException if anything else has the lock file open
    private static FileStream OpenLock(string draftPath) =>
        new(Path.ChangeExtension(draftPath, ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);

    private static string TemporaryPath(string draftPath) => Path.ChangeExtension(draftPath, ".tmp");

    private static bool TryDelete(string draftPath)
    {
        try
        {
            File.Delete(draftPath);
            File.Delete(TemporaryPath(draftPath));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// A draft from a copy of the app that didn't close properly. Disposing it lets go of it, but leaves it there for next time unless Delete was called.
    /// </summary>
    public sealed class AbandonedDraft(Draft draft, DateTime savedAt, string path, FileStream fileLock) : IDisposable
    {
        public Draft Draft => draft;

        // In local time
        public DateTime SavedAt => savedAt;

        public void Delete() => TryDelete(path);

        public void Dispose() => fileLock.Dispose();
    }
}
