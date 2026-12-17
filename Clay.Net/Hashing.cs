// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using System;
using System.Text;

namespace Clay.Net;

// clay.h lines 1424-1471. Bit-identical to upstream so element ids match the native library.
// Upstream hashes the bytes of a C string with "hash += chars[i]" where chars is a (signed) char,
// so strings are hashed as UTF-8 bytes sign-extended to 32 bits, exactly as on x64/arm64 MSVC/clang.
internal static class Hashing
{
    // clay.h: Clay__HashNumber
    public static ElementId HashNumber(uint offset, uint seed)
    {
        uint hash = seed;
        hash += offset + 48;
        hash += hash << 10;
        hash ^= hash >> 6;
        hash += hash << 3;
        hash ^= hash >> 11;
        hash += hash << 15;
        return new ElementId(hash + 1, offset, seed, null); // Reserve the hash result of zero as "null id"
    }

    // clay.h: Clay__HashString
    public static ElementId HashString(string key, uint seed)
    {
        uint hash = MixBytes(key, seed);
        hash += hash << 3;
        hash ^= hash >> 11;
        hash += hash << 15;
        return new ElementId(hash + 1, 0, hash + 1, key);
    }

    // clay.h: Clay__HashStringWithOffset
    public static ElementId HashStringWithOffset(string key, uint offset, uint seed)
    {
        uint @base = MixBytes(key, seed);
        uint hash = @base;
        hash += offset;
        hash += hash << 10;
        hash ^= hash >> 6;
        hash += hash << 3;
        @base += @base << 3;
        hash ^= hash >> 11;
        @base ^= @base >> 11;
        hash += hash << 15;
        @base += @base << 15;
        return new ElementId(hash + 1, offset, @base + 1, key);
    }

    // The per-byte loop shared by HashString and HashStringWithOffset.
    private static uint MixBytes(string key, uint hash)
    {
        int max = Encoding.UTF8.GetMaxByteCount(key.Length);
        Span<byte> bytes = max <= 512 ? stackalloc byte[max] : new byte[max];
        int length = Encoding.UTF8.GetBytes(key, bytes);
        for (int i = 0; i < length; i++)
        {
            hash += (uint)(sbyte)bytes[i];
            hash += hash << 10;
            hash ^= hash >> 6;
        }
        return hash;
    }
}
