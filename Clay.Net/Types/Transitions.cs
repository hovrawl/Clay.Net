// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using System;

namespace Clay.Net;

// clay.h: Clay_TransitionData
public struct TransitionData
{
    public BoundingBox BoundingBox;
    public Color BackgroundColor;
    public Color OverlayColor;
    public Color BorderColor;
    public BorderWidth BorderWidth;
}

// clay.h: Clay_TransitionState
public enum TransitionState
{
    Idle,
    Entering,
    Transitioning,
    Exiting,
}

// clay.h: Clay_TransitionProperty
[Flags]
public enum TransitionProperty
{
    None = 0,
    X = 1,
    Y = 2,
    Position = X | Y,
    Width = 4,
    Height = 8,
    Dimensions = Width | Height,
    BoundingBox = Position | Dimensions,
    BackgroundColor = 16,
    OverlayColor = 32,
    CornerRadius = 64,
    BorderColor = 128,
    BorderWidth = 256,
    Border = BorderColor | BorderWidth,
}

// clay.h: Clay_TransitionCallbackArguments. Current is a reference the handler writes to.
public ref struct TransitionCallbackArguments
{
    public TransitionState TransitionState;
    public TransitionData Initial;
    public ref TransitionData Current;
    public TransitionData Target;
    public float ElapsedTime;
    public float Duration;
    public TransitionProperty Properties;
}

// Returns true when the transition is complete.
public delegate bool TransitionHandler(TransitionCallbackArguments arguments);

// clay.h: Clay_TransitionEnterTriggerType
public enum TransitionEnterTriggerType : byte
{
    SkipOnFirstParentFrame,
    TriggerOnFirstParentFrame,
}

// clay.h: Clay_TransitionExitTriggerType
public enum TransitionExitTriggerType : byte
{
    SkipWhenParentExits,
    TriggerWhenParentExits,
}

// clay.h: Clay_TransitionInteractionHandlingType
public enum TransitionInteractionHandlingType : byte
{
    DisableInteractionsWhileTransitioningPosition,
    AllowInteractionsWhileTransitioningPosition,
}

// clay.h: Clay_ExitTransitionSiblingOrdering
public enum ExitTransitionSiblingOrdering : byte
{
    UnderneathSiblings,
    NaturalOrder,
    AboveSiblings,
}

public struct TransitionEnterConfig
{
    public Func<TransitionData, TransitionProperty, TransitionData>? SetInitialState;
    public TransitionEnterTriggerType Trigger;
}

public struct TransitionExitConfig
{
    public Func<TransitionData, TransitionProperty, TransitionData>? SetFinalState;
    public TransitionExitTriggerType Trigger;
    public ExitTransitionSiblingOrdering SiblingOrdering;
}

// clay.h: Clay_TransitionElementConfig
public struct TransitionElementConfig
{
    public TransitionHandler? Handler;
    public float Duration;
    public TransitionProperty Properties;
    public TransitionInteractionHandlingType InteractionHandling;
    public TransitionEnterConfig Enter;
    public TransitionExitConfig Exit;
}

public static class Transitions
{
    private static float Lerp(float from, float to, float mix) => from + (to - from) * mix;

    private static Color Lerp(Color from, Color to, float mix) =>
        new(Lerp(from.R, to.R, mix), Lerp(from.G, to.G, mix), Lerp(from.B, to.B, mix), Lerp(from.A, to.A, mix));

    // clay.h: Clay_EaseOut (cubic ease out)
    public static bool EaseOut(TransitionCallbackArguments arguments)
    {
        float ratio = 1;
        if (arguments.Duration > 0)
        {
            ratio = MathF.Min(arguments.ElapsedTime / arguments.Duration, 1);
        }
        float inverse = 1.0f - ratio;
        float lerpAmount = 1.0f - inverse * inverse * inverse;
        TransitionProperty p = arguments.Properties;
        ref TransitionData current = ref arguments.Current;
        if ((p & TransitionProperty.X) != 0) current.BoundingBox.X = Lerp(arguments.Initial.BoundingBox.X, arguments.Target.BoundingBox.X, lerpAmount);
        if ((p & TransitionProperty.Y) != 0) current.BoundingBox.Y = Lerp(arguments.Initial.BoundingBox.Y, arguments.Target.BoundingBox.Y, lerpAmount);
        if ((p & TransitionProperty.Width) != 0) current.BoundingBox.Width = Lerp(arguments.Initial.BoundingBox.Width, arguments.Target.BoundingBox.Width, lerpAmount);
        if ((p & TransitionProperty.Height) != 0) current.BoundingBox.Height = Lerp(arguments.Initial.BoundingBox.Height, arguments.Target.BoundingBox.Height, lerpAmount);
        if ((p & TransitionProperty.BackgroundColor) != 0) current.BackgroundColor = Lerp(arguments.Initial.BackgroundColor, arguments.Target.BackgroundColor, lerpAmount);
        if ((p & TransitionProperty.OverlayColor) != 0) current.OverlayColor = Lerp(arguments.Initial.OverlayColor, arguments.Target.OverlayColor, lerpAmount);
        if ((p & TransitionProperty.BorderColor) != 0) current.BorderColor = Lerp(arguments.Initial.BorderColor, arguments.Target.BorderColor, lerpAmount);
        if ((p & TransitionProperty.BorderWidth) != 0)
        {
            BorderWidth from = arguments.Initial.BorderWidth;
            BorderWidth to = arguments.Target.BorderWidth;
            current.BorderWidth = new BorderWidth(
                (ushort)Lerp(from.Left, to.Left, lerpAmount),
                (ushort)Lerp(from.Right, to.Right, lerpAmount),
                (ushort)Lerp(from.Top, to.Top, lerpAmount),
                (ushort)Lerp(from.Bottom, to.Bottom, lerpAmount),
                (ushort)Lerp(from.BetweenChildren, to.BetweenChildren, lerpAmount));
        }
        return ratio >= 1;
    }
}
