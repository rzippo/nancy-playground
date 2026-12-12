using Antlr4.Runtime;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// Token text and positions without a reference to the lexer or its input.
/// </summary>
internal readonly record struct DetachedToken(
    string Text, int Type, int Line, int Column, int Channel, int Start, int Stop, int Index)
{
    /// <summary>Captures the token text, kind, channel and positions.</summary>
    public static DetachedToken From(IToken token) => new(
        token.Text, token.Type, token.Line, token.Column, token.Channel,
        token.StartIndex, token.StopIndex, token.TokenIndex);

    /// <summary>Creates a token with the recorded values and no input or token source.</summary>
    public IToken ToToken() => new CommonToken(Type, Text)
    {
        Line = Line, Column = Column, Channel = Channel,
        StartIndex = Start, StopIndex = Stop, TokenIndex = Index
    };

    /// <summary>Copies the token without its input or token source, returning null for a missing token.</summary>
    public static IToken? Copy(IToken? token) => token is null ? null : From(token).ToToken();
}
