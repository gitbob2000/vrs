using cli.Parsing;

namespace cli;

/// <summary>
/// An option the program understands: the parser definition + what to do when it appears on the command line.
/// </summary>
public sealed class CliOption(
    char? shortName,
    string longName,
    string description,
    string? valueName,
    Func<CliContext, string?, int> handler)
{
    public OptionSpec Spec { get; } = new(shortName, longName, description, valueName);

    /// <summary>
    /// Receives the context and the option's value (null for flags). Returns an exit code.
    /// </summary>
    public Func<CliContext, string?, int> Handler { get; } = handler;
}