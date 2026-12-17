// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net;

// clay.h: Clay_Dimensions
public record struct Dimensions
{
    public float Width;
    public float Height;

    public Dimensions(float width, float height)
    {
        Width = width;
        Height = height;
    }
}

// clay.h: Clay_Vector2
public record struct Vector2
{
    public float X;
    public float Y;

    public Vector2(float x, float y)
    {
        X = x;
        Y = y;
    }
}

// clay.h: Clay_Color. Conventionally 0-255 per channel; interpretation is up to the renderer.
public record struct Color
{
    public float R;
    public float G;
    public float B;
    public float A;

    public Color(float r, float g, float b, float a)
    {
        R = r;
        G = g;
        B = b;
        A = a;
    }
}

// clay.h: Clay_BoundingBox
public record struct BoundingBox
{
    public float X;
    public float Y;
    public float Width;
    public float Height;

    public BoundingBox(float x, float y, float width, float height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }
}

// clay.h: Clay_CornerRadius
public record struct CornerRadius(float TopLeft, float TopRight, float BottomLeft, float BottomRight)
{
    public static CornerRadius All(float radius) => new(radius, radius, radius, radius);
}
