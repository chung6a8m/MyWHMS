namespace MyWHMS.Common;

public partial class ExactDecimalEditorAttribute
{
    public ExactDecimalEditorAttribute(string minimum, string maximum, int scale)
        : this()
    {
        SetOption("minimum", minimum);
        SetOption("maximum", maximum);
        SetOption("scale", scale);
    }
}
