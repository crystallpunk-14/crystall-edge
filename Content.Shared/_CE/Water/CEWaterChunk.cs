using System.Numerics;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Water;

/// <summary>
/// Water depth (0..<see cref="MaxDepth"/>) of an 8x8 block of tiles. Depth is stored as three bit planes,
/// so a chunk is three numbers both in a saved map and on the network.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class CEWaterChunk
{
    public const int Size = 8;

    /// <summary>
    /// A tile filled with water up to the full height of its z-level.
    /// </summary>
    public const byte MaxDepth = 7;

    [DataField]
    public ulong Bit0;

    [DataField]
    public ulong Bit1;

    [DataField]
    public ulong Bit2;

    /// <summary>
    /// Currents of the tiles as x, y pairs scaled so that ±127 is
    /// <see cref="CESharedWaterCurrentController.MaxCurrent"/>.
    /// Null while the water of the whole chunk is still. Only sent to clients, never saved.
    /// </summary>
    public sbyte[]? Current;

    /// <summary>
    /// Tiles that are a river: they always look like a lake, whatever they join up with. Only sent to clients.
    /// </summary>
    public ulong River;

    /// <summary>
    /// How hard water falls into each tile from the level above, 0..<see cref="FallLevels"/> (see
    /// <see cref="QuantizeFall"/>). Null while no water falls into the chunk. Only sent to clients, never saved.
    /// </summary>
    public byte[]? Fall;

    /// <summary>
    /// A chunk with water falling through it holds something to show even if the water never stays long enough to
    /// be seen, as in a shaft through several levels.
    /// </summary>
    public bool IsEmpty => (Bit0 | Bit1 | Bit2) == 0 && Fall == null;

    public CEWaterChunk()
    {
    }

    public CEWaterChunk(CEWaterChunk other)
    {
        Bit0 = other.Bit0;
        Bit1 = other.Bit1;
        Bit2 = other.Bit2;
        Current = other.Current == null ? null : (sbyte[]) other.Current.Clone();
        River = other.River;
        Fall = other.Fall == null ? null : (byte[]) other.Fall.Clone();
    }

    public byte Get(int index)
    {
        return (byte) (((Bit0 >> index) & 1) | (((Bit1 >> index) & 1) << 1) | (((Bit2 >> index) & 1) << 2));
    }

    public void Set(int index, byte depth)
    {
        var mask = 1UL << index;
        Bit0 = (depth & 1) != 0 ? Bit0 | mask : Bit0 & ~mask;
        Bit1 = (depth & 2) != 0 ? Bit1 | mask : Bit1 & ~mask;
        Bit2 = (depth & 4) != 0 ? Bit2 | mask : Bit2 & ~mask;
    }

    public Vector2 GetCurrent(int index)
    {
        if (Current == null)
            return Vector2.Zero;

        return new Vector2(Current[index * 2], Current[index * 2 + 1]) * CurrentScale;
    }

    public void SetCurrent(int index, Vector2 current)
    {
        var (x, y) = QuantizeCurrent(current);
        if (x == 0 && y == 0 && Current == null)
            return;

        Current ??= new sbyte[Size * Size * 2];
        Current[index * 2] = x;
        Current[index * 2 + 1] = y;
    }

    /// <summary>
    /// How hard water falls into the tile, from 0 (it doesn't) to 1 (<see cref="MaxFallRate"/> or more).
    /// </summary>
    public float GetFall(int index)
    {
        return Fall == null ? 0f : Fall[index] / (float) FallLevels;
    }

    public void SetFall(int index, float rate)
    {
        var level = QuantizeFall(rate);
        if (level == 0 && Fall == null)
            return;

        Fall ??= new byte[Size * Size];
        Fall[index] = level;
    }

    /// <summary>
    /// Water falling at this rate (mass per second, 1 fills a tile) or faster shows as the heaviest waterfall.
    /// A full tile next to a hole pours about 4 per second into it from one side.
    /// </summary>
    public const float MaxFallRate = 16f;

    /// <summary>
    /// Steps of fall strength sent to clients.
    /// </summary>
    public const byte FallLevels = 15;

    /// <summary>
    /// A fall rate as it is sent to clients. The square root keeps trickles and torrents both visibly apart from the
    /// falls next to them in strength; any fall at all is at least level 1.
    /// </summary>
    public static byte QuantizeFall(float rate)
    {
        if (rate <= 0)
            return 0;

        var level = (int) MathF.Round(MathF.Sqrt(MathF.Min(rate / MaxFallRate, 1f)) * FallLevels);
        return (byte) Math.Clamp(level, 1, FallLevels);
    }

    private const float CurrentScale = CESharedWaterCurrentController.MaxCurrent / 127f;

    /// <summary>
    /// A current as it is sent to clients.
    /// </summary>
    public static (sbyte X, sbyte Y) QuantizeCurrent(Vector2 current)
    {
        var x = (int) MathF.Round(current.X / CurrentScale);
        var y = (int) MathF.Round(current.Y / CurrentScale);
        return ((sbyte) Math.Clamp(x, -127, 127), (sbyte) Math.Clamp(y, -127, 127));
    }

    /// <summary>
    /// Water thinner than this doesn't show.
    /// </summary>
    public const float MinVisibleMass = 0.04f;

    /// <summary>
    /// Visible depth (0..7) of a tile holding this much water,
    /// where 1 fills the tile up to the full height of its z-level.
    /// </summary>
    public static byte DepthFromMass(float mass)
    {
        if (mass < MinVisibleMass)
            return 0;

        var depth = (int) MathF.Round(mass * MaxDepth, MidpointRounding.AwayFromZero);
        return (byte) Math.Clamp(depth, 1, MaxDepth);
    }

    public static Vector2i GetChunkIndices(Vector2i tile)
    {
        return new Vector2i((int) MathF.Floor(tile.X / (float) Size), (int) MathF.Floor(tile.Y / (float) Size));
    }

    public static int GetIndex(Vector2i tile)
    {
        var x = ((tile.X % Size) + Size) % Size;
        var y = ((tile.Y % Size) + Size) % Size;
        return x + y * Size;
    }

    public static Vector2i GetTile(Vector2i chunkIndices, int index)
    {
        return chunkIndices * Size + new Vector2i(index % Size, index / Size);
    }
}

/// <summary>
/// Server → client: new depths of water chunks on a grid. A null chunk means it became empty.
/// </summary>
[Serializable, NetSerializable]
public sealed class CEWaterChunksUpdateEvent(NetEntity grid, Dictionary<Vector2i, CEWaterChunk?> chunks)
    : EntityEventArgs
{
    public NetEntity Grid = grid;
    public Dictionary<Vector2i, CEWaterChunk?> Chunks = chunks;
}
