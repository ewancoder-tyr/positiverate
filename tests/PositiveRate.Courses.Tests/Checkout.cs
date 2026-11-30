namespace PositiveRate.Courses.Tests;

/// <summary>The checkout the tests run in, for the courses and the recordings kept in it.</summary>
public static class Checkout
{
    public const string OurCourse = "positive-rate-ppl";

    /// <summary>The id of C172 PPL: Extreme conditions, the smallest of our courses: the one a test takes when it needs a whole real course.</summary>
    public const string Extreme = "positive-rate-ppl-extreme";

    public static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "PositiveRate.slnx"))) dir = dir.Parent;
        return dir.FullName;
    }

    public static string CoursesDir => Path.Combine(Root(), "courses");

    public static string ExtremeFolder => Path.Combine(CoursesDir, Extreme);

    public static CoursePackage ExtremeCourse { get; } = new(ExtremeFolder);

    /// <summary>
    /// The folder of the three-line course, a fixture of the tests and no course of the school: two short level-flight exercises that say
    /// three lines between them. For the tests that name every line a course says, which none of ours allows.
    /// </summary>
    public static string ThreeLinesFolder => Path.Combine(Root(), "tests", "fixtures", "courses", "test");

    public static CoursePackage ThreeLines { get; } = new(ThreeLinesFolder);
}
