namespace Unipi.MppgParser.Grammar;

public partial class MppgParser
{
    public partial class FunctionSampleContext
    {
        // The method of a curve that computes this sample: its value at the point, or its limit from the side written.
        internal string MethodName => side?.Type switch
        {
            null => "ValueAt",
            MppgParser.MINUS => "LeftLimitAt",
            MppgParser.PLUS => "RightLimitAt",
            _ => throw new InvalidOperationException("Unknown sample side")
        };
    }
}
