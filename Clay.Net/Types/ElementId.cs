// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net;

// clay.h: Clay_ElementId. Create with ElementId.From / FromIndex (CLAY_ID / CLAY_IDI) or the Local variants.
public readonly record struct ElementId(uint Id, uint Offset, uint BaseId, string? StringId)
{
    public static readonly ElementId None = default;

    // clay.h: CLAY_ID / CLAY_SID / Clay_GetElementId
    public static ElementId From(string label) => Hashing.HashString(label, 0);

    // clay.h: CLAY_IDI / CLAY_SIDI / Clay_GetElementIdWithIndex
    public static ElementId FromIndex(string label, uint index) => Hashing.HashStringWithOffset(label, index, 0);

    // clay.h: CLAY_ID_LOCAL (seed = the currently open element's id)
    public static ElementId Local(string label, uint parentId) => Hashing.HashString(label, parentId);

    // clay.h: CLAY_IDI_LOCAL
    public static ElementId LocalIndex(string label, uint index, uint parentId) => Hashing.HashStringWithOffset(label, index, parentId);
}
