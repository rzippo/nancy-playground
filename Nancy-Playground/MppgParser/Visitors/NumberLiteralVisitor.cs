using System.Globalization;
using Unipi.MppgParser.Grammar;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Playground.MppgParser.Visitors;

/// <summary>
/// Reads a number literal as the rational it spells.
/// </summary>
public class NumberLiteralVisitor : MppgBaseVisitor<Rational>
{
    /// <summary>
    /// Reads a number literal, whichever of the forms it is written in.
    /// </summary>
    public override Rational VisitNumberLiteral(Unipi.MppgParser.Grammar.MppgParser.NumberLiteralContext context)
    {
        var numberText = context.GetText();
        var signed = numberText.Length > 0 && (numberText[0] == '+' || numberText[0] == '-');
        var magnitude = signed ? numberText[1..] : numberText;

        Rational value;
        // The four spellings of INFINITE_NUMBER_ABS_LITERAL, matched whole: a substring test read
        // 'Inf' as no infinity at all, the lexer taking it and this refusing it.
        // Keep in step with that lexer rule, which is where the accepted set is decided.
        if (magnitude is "inf" or "Inf" or "infinity" or "Infinity")
        {
            // unsigned reads as positive, as it does for every other literal
            value = numberText[0] == '-' ? Rational.MinusInfinity : Rational.PlusInfinity;
        }
        else if(numberText.Contains('.'))
        {
            value = decimal.Parse(numberText, CultureInfo.InvariantCulture);
        }
        else if (int.TryParse(numberText, NumberStyles.Number, CultureInfo.InvariantCulture, out var numerator))
        {
            value = numerator;
        }
        else
        {
            throw new Exception($"Invalid number literal: {numberText}");
        }

        return value;
    }
}