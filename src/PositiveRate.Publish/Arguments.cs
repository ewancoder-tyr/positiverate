namespace PositiveRate.Publish;

/// <summary>A command line taken apart: the words that stand alone, in order, and the options that begin with two dashes.</summary>
public sealed class Arguments
{
    private readonly Dictionary<string, string?> _options = new(StringComparer.Ordinal);

    /// <param name="flags">The options that take no value. Every other option takes the word after it.</param>
    /// <exception cref="ArgumentException">An option is given twice, or one that takes a value has none.</exception>
    public Arguments(IReadOnlyList<string> args, params string[] flags)
    {
        var words = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                words.Add(arg);
                continue;
            }

            var isFlag = flags.Contains(arg);
            if (!isFlag && i + 1 >= args.Count) throw new ArgumentException($"{arg} needs a value.");
            if (!_options.TryAdd(arg, isFlag ? null : args[++i])) throw new ArgumentException($"{arg} is given twice.");
        }

        Words = words;
    }

    public IReadOnlyList<string> Words { get; }

    public bool Has(string flag) => _options.ContainsKey(flag);

    /// <summary>Null when the option was not given.</summary>
    public string? Value(string option) => _options.GetValueOrDefault(option);

    /// <summary>The first option that is not among those a command knows. Null when all are known.</summary>
    public string? Unknown(params string[] known) => _options.Keys.FirstOrDefault(option => !known.Contains(option));
}
