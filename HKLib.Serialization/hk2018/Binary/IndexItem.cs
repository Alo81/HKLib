using HKLib.Reflection.hk2018;
using HKLib.Serialization.hk2018.Binary.FormatHandlers;
using HKLib.Serialization.hk2018.Binary.Util;

namespace HKLib.Serialization.hk2018.Binary;

public class IndexItem
{
    public enum ItemKind
    {
        Pointer = 1,
        Array = 2
    }

    public IndexItem(HavokType type, ItemKind kind, long offset, int count)
    {
        Type = type;
        Offset = offset;
        Count = count;
        Kind = kind;
    }

    public IndexItem(HavokType type, ItemKind kind, int count, object[] objects)
    {
        Type = type;
        Count = count;
        Objects = objects;
        Kind = kind;
    }

    public HavokType Type { get; }

    public long Offset { get; set; }

    public int Count { get; }

    public ItemKind Kind { get; }

    public int? AlignmentOverride { get; init; }

    public object[]? Objects { get; private set; }

    public object[] ReadObjects(HavokBinaryReader reader, BinaryDeserializeContext context)
    {
        Objects = new object[Count];
        reader.StepIn(Offset);
        for (int i = 0; i < Count; i++)
        {
            Objects[i] = FormatHandler.Read(reader, Type, context);
        }

        reader.StepOut();
        return Objects;
    }

    /// <summary>
    /// Whether the elements are plain unsigned bytes. Such an item (an animation's data has hundreds of thousands) is read
    /// with <see cref="ReadBytes"/>, without an object for each byte.
    /// </summary>
    internal bool IsBytes => Type is { Kind: HavokType.TypeKind.Int } && Type.Type == typeof(byte) &&
                             (Type.Format >> 10) / 8 == 1 && (Type.Format & 0x200) == 0;

    private byte[]? _bytes;

    /// <summary>The elements of an item of plain bytes (see <see cref="IsBytes"/>), read once.</summary>
    internal byte[] ReadBytes(HavokBinaryReader reader)
    {
        if (_bytes is not null) return _bytes;
        reader.StepIn(Offset);
        _bytes = reader.ReadBytes(Count);
        reader.StepOut();
        return _bytes;
    }

    /// <summary>Whether the item's data has been written (items written inline after their owner are skipped later).</summary>
    public bool Written { get; private set; }

    public void WriteObjects(HavokBinaryWriter writer, BinarySerializeContext context)
    {
        if (Written) return;
        Written = true;
        writer.Pad(AlignmentOverride ?? Type.Alignment);
        Offset = writer.Position;
        if (Objects is null || Objects.Length == 0) throw new InvalidOperationException("Objects haven't been set");

        foreach (object obj in Objects)
        {
            FormatHandler.Write(writer, Type, obj, context);
        }

        // hkRelArray data follows its owner directly (see BinarySerializeContext.EnqueueInline).
        context.WriteInlineItems(writer);
    }
}