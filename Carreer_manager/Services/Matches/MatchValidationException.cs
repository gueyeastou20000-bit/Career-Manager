namespace Carreer_manager.Services.Matches;

/// <summary>
/// Levée lorsqu'une donnée du module matchs est incohérente.
/// Aucune écriture n'a été effectuée lorsque cette exception est levée.
/// </summary>
public sealed class MatchValidationException : Exception
{
    public MatchValidationException(IReadOnlyList<string> errors)
        : base(string.Join(Environment.NewLine, errors))
    {
        Errors = errors;
    }

    public MatchValidationException(string error)
        : this(new[] { error })
    {
    }

    public IReadOnlyList<string> Errors { get; }

    internal static void ThrowIfAny(List<string> errors)
    {
        if (errors.Count > 0)
            throw new MatchValidationException(errors);
    }
}
