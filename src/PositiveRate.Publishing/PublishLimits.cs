namespace PositiveRate.Publishing;

/// <summary>
/// How much a course may be to get into the catalog: less than a school would take (<see cref="CourseArchive"/>), because the catalog stores,
/// speaks, and serves every course it accepts. The catalog's own limits are <see cref="Default"/>; others are for trying the limits themselves.
/// </summary>
/// <param name="Course">The course as it is sent, before its audio is added. Its voices count.</param>
public sealed record PublishLimits(ArchiveLimits Course, int Lines)
{
    /// <summary>The most lines of one course that are spoken. Ours has 1,529, about 27 KB of audio each.</summary>
    public const int MaxLines = 5_000;

    /// <summary>The largest course taken, as an archive and unpacked. Ours is 2.4 MB without its audio.</summary>
    public const long MaxCourseBytes = 64L * 1024 * 1024;

    /// <summary>The largest single file of a course as it is sent: a picture.</summary>
    public const long MaxFileBytes = 8L * 1024 * 1024;

    /// <summary>The most files and folders of a course as it is sent. Ours has about 350.</summary>
    public const int MaxEntries = 5_000;

    public static PublishLimits Default { get; } = new(new ArchiveLimits(MaxCourseBytes, MaxCourseBytes, MaxFileBytes, MaxEntries), MaxLines);
}
