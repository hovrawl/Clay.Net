// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using System;

namespace Clay.Net.Internal;

// Replaces upstream's arena-backed Clay__int32_tArray of element indices. Holds element references,
// grows on demand, and keeps its identity when it grows so (list, start, count) slices stay valid.
internal sealed class ElementList
{
    public LayoutElement[] Items;
    public int Count;

    public ElementList(int capacity = 64)
    {
        Items = new LayoutElement[Math.Max(capacity, 4)];
    }

    public LayoutElement this[int index] => Items[index];

    public void Add(LayoutElement element)
    {
        if (Count == Items.Length)
        {
            Array.Resize(ref Items, Items.Length * 2);
        }
        Items[Count++] = element;
    }

    public void EnsureCapacity(int capacity)
    {
        if (Items.Length < capacity)
        {
            Array.Resize(ref Items, Math.Max(capacity, Items.Length * 2));
        }
    }

    // clay.h: Clay__*Array_RemoveSwapback
    public LayoutElement RemoveSwapback(int index)
    {
        Count--;
        LayoutElement removed = Items[index];
        Items[index] = Items[Count];
        return removed;
    }

    public void Clear()
    {
        // Keep references; the pool owns the objects. Only the count matters.
        Count = 0;
    }
}
