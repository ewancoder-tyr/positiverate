namespace PositiveRate.Authoring;

/// <summary>
/// A course being worked on as the archive every school takes (<see cref="CourseArchiveWriter"/>). It is written whole to
/// a temporary file first, so a course that can't be packed is an error and never half a download.
/// </summary>
public sealed class DraftArchive(DraftFolders folders, TimeProvider time)
{
    /// <returns>The archive, at its start. Closing it deletes it.</returns>
    /// <exception cref="AuthoringException">No course of that id is being worked on, or its files can't be read.</exception>
    public Stream Of(string id)
    {
        var folder = folders.Existing(id);
        var file = new FileStream(folders.WorkFile(), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
        try
        {
            CourseArchiveWriter.Write(folder, file, time.GetLocalNow());
            file.Position = 0;
            return file;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            file.Dispose();
            throw AuthoringException.Conflict($"The course's files couldn't be read: {e.Message}");
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }
}
