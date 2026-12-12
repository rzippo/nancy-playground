namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// Something written before the <c>:=</c> of an assignment besides the name it assigns to, as the stray brackets in <c>( f := affine(7/4, 2)</c> and <c>n ( := 1</c>.
/// </summary>
/// <remarks>
/// The reading is on the error as <see cref="ParserError.WrittenBeforeAnAssignment"/>, which other matchers have to keep quiet about.
/// </remarks>
internal sealed class WrittenBeforeAnAssignmentMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "written before an assignment";

    /// <inheritdoc/>
    public bool Recognises(ParserError error) => error.WrittenBeforeAnAssignment is not null;

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
    {
        var (stray, name) = error.WrittenBeforeAnAssignment!.Value;
        if (stray.TokenIndex < name.TokenIndex)
            return new($"unexpected '{stray.Text}' before the assignment to '{name.Text}'", Position: stray);
        else
            return new($"unexpected '{stray.Text}' between '{name.Text}' and ':='", Position: stray);
    }
}
