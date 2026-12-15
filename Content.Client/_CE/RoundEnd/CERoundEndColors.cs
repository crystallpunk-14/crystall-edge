namespace Content.Client._CE.RoundEnd;

public static class CERoundEndColors
{
    private const float MinLuminance = 0.6f;

    /// <summary>
    /// Department colors are picked for icons, some are too dark to read as text on the window background:
    /// those are lightened until they are legible, bright ones are left alone.
    /// </summary>
    public static Color Readable(Color color)
    {
        var luminance = 0.299f * color.R + 0.587f * color.G + 0.114f * color.B;
        if (luminance >= MinLuminance)
            return color;

        var t = (MinLuminance - luminance) / (1f - luminance);
        return Color.InterpolateBetween(color, Color.White, t);
    }
}
