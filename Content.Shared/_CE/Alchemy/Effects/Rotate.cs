using System.Numerics;

using System.Globalization;

namespace Content.Shared._CE.Alchemy.Effects;

/// <summary>
/// Modifier: rotates the accumulated marker position around the center of the map.
/// </summary>
public sealed partial class Rotate : CEAlchemyEffect
{
    /// <summary>
    /// Degrees per unit of the reagent; positive is clockwise on screen (the Y axis points down),
    /// negative is counterclockwise.
    /// </summary>
    [DataField(required: true)]
    public float DegreesPerUnit;

    /// <summary>
    /// Largest rotation of one pour in degrees, in either direction: the sign is ignored. Zero means no limit.
    /// </summary>
    [DataField]
    public float MaxDegrees;

    public override string GuidebookText()
    {
        // Positive degrees are clockwise on screen
        var text = Loc.GetString(DegreesPerUnit >= 0 ? "ce-alchemy-effect-rotate-clockwise" : "ce-alchemy-effect-rotate-counterclockwise",
            ("degrees", MathF.Abs(DegreesPerUnit).ToString("0.##", CultureInfo.InvariantCulture)));

        var limit = MathF.Abs(MaxDegrees);
        if (limit <= 0)
            return text;

        return text + " " + Loc.GetString("ce-alchemy-effect-rotate-limit",
            ("degrees", limit.ToString("0.##", CultureInfo.InvariantCulture)));
    }

    public override void Apply(ref CEAlchemyState state, CEAlchemyApplyArgs args)
    {
        if (state.Carriers <= 0)
            return;

        var degrees = DegreesPerUnit * args.Amount;
        var limit = MathF.Abs(MaxDegrees);
        if (limit > 0)
            degrees = Math.Clamp(degrees, -limit, limit);

        var angle = MathHelper.DegreesToRadians(degrees);
        var cos = MathF.Cos(angle);
        var sin = MathF.Sin(angle);
        state.Pos = new Vector2(state.Pos.X * cos - state.Pos.Y * sin, state.Pos.X * sin + state.Pos.Y * cos);
    }
}
