using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>
/// Which installed courses the constructor put into the school as a trial, to be flown while they are worked on. A file in the school's data
/// remembers each: the fingerprint of the folder the trial left (<see cref="SchoolAuthoringHost"/> writes it). Publishing a course forgets it.
/// </summary>
public sealed class CourseTrials(IConfiguration config)
{
    private readonly string _folder = Path.Combine(Path.GetFullPath(config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required.")), "trials");

    /// <summary>The file that remembers the last trial of a course.</summary>
    public string File(string courseId) => Path.Combine(_folder, courseId + ".txt");

    /// <summary>Whether the last thing that put the course into the school was a trial.</summary>
    public bool IsTrial(string courseId) => System.IO.File.Exists(File(courseId));
}
