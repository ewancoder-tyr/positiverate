using System.Text.Json;
using System.Text.Json.Serialization;

namespace PositiveRate.Exams;

/// <summary>Reads an exam from JSON, strictly: a misspelt property or a faulty exam is an error that names the file.</summary>
public static class ExamJson
{
    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <param name="name">What to call the source in an error, such as its file name.</param>
    /// <exception cref="InvalidDataException">The JSON is malformed, or the exam it describes is faulty. The message lists every problem.</exception>
    public static Exam Read(Stream json, string name)
    {
        Exam exam;
        try
        {
            exam = JsonSerializer.Deserialize<Exam>(json, Strict) ?? throw new InvalidDataException($"{name} is empty.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{name}: {e.Message}", e);
        }

        var problems = ExamValidator.Problems(exam).ToList();
        return problems.Count == 0 ? exam : throw new InvalidDataException($"{name}: {string.Join(" ", problems)}");
    }
}
