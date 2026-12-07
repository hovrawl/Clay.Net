using System.Numerics;
using System.Runtime.CompilerServices;

namespace Clay_cs;

public partial struct Clay_Color
{
	public Clay_Color(float r, float g, float b, float a = 255)
	{
		this.r = r;
		this.g = g;
		this.b = b;
		this.a = a;
	}
}

public partial struct Clay_SizingAxis
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_SizingAxis Grow() => Grow(0, 0);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_SizingAxis Grow(float value) => Grow(value, value);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_SizingAxis Grow(float min, float max) => new()
	{
		type = Clay__SizingType.CLAY__SIZING_TYPE_GROW,
		size = new ClaySizingUnion
		{
			minMax = new Clay_SizingMinMax
			{
				min = min, max = max
			}
		}
	};

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_SizingAxis Fit(float min, float max)
	{
		return new Clay_SizingAxis
		{
			type = Clay__SizingType.CLAY__SIZING_TYPE_FIT,
			size = new ClaySizingUnion
			{
				minMax = new Clay_SizingMinMax
				{
					min = min, max = max
				}
			}
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_SizingAxis Fixed(float size) => new()
	{
		type = Clay__SizingType.CLAY__SIZING_TYPE_FIXED,
		size = new ClaySizingUnion
		{
			minMax = new Clay_SizingMinMax
			{
				min = size,
				max = size,
			}
		}
	};

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_SizingAxis Percent(float percent) => new()
	{
		type = Clay__SizingType.CLAY__SIZING_TYPE_PERCENT,
		size = new ClaySizingUnion
		{
			percent = percent,
		}
	};
}

public partial struct Clay_Padding
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_Padding HorVer(ushort leftRight, ushort topBot) => new()
	{
		left = leftRight,
		right = leftRight,
		top = topBot,
		bottom = topBot,
	};

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_Padding Hor(ushort value) => new()
	{
		left = value,
		right = value,
	};

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_Padding Ver(ushort value) => new()
	{
		top = value,
		bottom = value,
	};

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_Padding All(ushort value) => new()
	{
		bottom = value,
		left = value,
		right = value,
		top = value,
	};
}

public partial struct Clay_CornerRadius
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_CornerRadius All(ushort value) => new()
	{
		bottomLeft = value,
		bottomRight = value,
		topLeft = value,
		topRight = value,
	};
	
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_CornerRadius Top(ushort value) => new()
	{
		topLeft = value,
		topRight = value,
	};
	
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_CornerRadius Bottom(ushort value) => new()
	{
		bottomLeft = value,
		bottomRight = value,
	};
	
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_CornerRadius Left(ushort value) => new()
	{
		bottomLeft = value,
		topLeft = value,
	};
	
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_CornerRadius Right(ushort value) => new()
	{
		bottomRight = value,
		topRight = value,
	};
}

public partial struct Clay_Sizing
{
	public Clay_Sizing(Clay_SizingAxis width, Clay_SizingAxis height)
	{
		this.width = width;
		this.height = height;
	}
}

public partial struct Clay_ChildAlignment
{
	public Clay_ChildAlignment(Clay_LayoutAlignmentX x, Clay_LayoutAlignmentY y)
	{
		this.x = x;
		this.y = y;
	}
}

public partial struct Clay_Vector2
{
	public static implicit operator Clay_Vector2(Vector2 v) => new Clay_Vector2 { x = v.X, y = v.Y };
	public static implicit operator Vector2(Clay_Vector2 v) => new Vector2(v.x, v.y);
}

public partial struct Clay_Dimensions
{
	public Clay_Dimensions(float width, float height)
	{
		this.width = width;
		this.height = height;
	}
}

public unsafe partial struct Clay_TransitionElementConfig
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_TransitionElementConfig EaseOut(
		float duration,
		Clay_TransitionProperty properties = Clay_TransitionProperty.CLAY_TRANSITION_PROPERTY_BOUNDING_BOX,
		Clay_TransitionInteractionHandlingType interactionHandling = Clay_TransitionInteractionHandlingType.CLAY_TRANSITION_DISABLE_INTERACTIONS_WHILE_TRANSITIONING_POSITION)
	{
		return Create(Clay.EaseOutHandler, duration, properties, interactionHandling);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_TransitionElementConfig Create(
		delegate* unmanaged[Cdecl]<Clay_TransitionCallbackArguments, byte> handler,
		float duration,
		Clay_TransitionProperty properties = Clay_TransitionProperty.CLAY_TRANSITION_PROPERTY_BOUNDING_BOX,
		Clay_TransitionInteractionHandlingType interactionHandling = Clay_TransitionInteractionHandlingType.CLAY_TRANSITION_DISABLE_INTERACTIONS_WHILE_TRANSITIONING_POSITION)
	{
		return new Clay_TransitionElementConfig
		{
			handler = handler,
			duration = duration,
			properties = properties,
			interactionHandling = interactionHandling,
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_TransitionElementConfig Create(
		ClayTransitionHandlerDelegate handler,
		float duration,
		Clay_TransitionProperty properties = Clay_TransitionProperty.CLAY_TRANSITION_PROPERTY_BOUNDING_BOX,
		Clay_TransitionInteractionHandlingType interactionHandling = Clay_TransitionInteractionHandlingType.CLAY_TRANSITION_DISABLE_INTERACTIONS_WHILE_TRANSITIONING_POSITION)
	{
		return Create(Clay.CreateTransitionHandler(handler), duration, properties, interactionHandling);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public readonly Clay_TransitionElementConfig WithEnter(
		delegate* unmanaged[Cdecl]<Clay_TransitionData, Clay_TransitionProperty, Clay_TransitionData> setInitialState,
		Clay_TransitionEnterTriggerType trigger = Clay_TransitionEnterTriggerType.CLAY_TRANSITION_ENTER_SKIP_ON_FIRST_PARENT_FRAME)
	{
		var copy = this;
		copy.enter = new _enter_e__Struct
		{
			setInitialState = setInitialState,
			trigger = trigger,
		};
		return copy;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public readonly Clay_TransitionElementConfig WithEnter(
		ClayTransitionStateDelegate setInitialState,
		Clay_TransitionEnterTriggerType trigger = Clay_TransitionEnterTriggerType.CLAY_TRANSITION_ENTER_SKIP_ON_FIRST_PARENT_FRAME)
	{
		return WithEnter(Clay.CreateTransitionStateCallback(setInitialState), trigger);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public readonly Clay_TransitionElementConfig WithExit(
		delegate* unmanaged[Cdecl]<Clay_TransitionData, Clay_TransitionProperty, Clay_TransitionData> setFinalState,
		Clay_TransitionExitTriggerType trigger = Clay_TransitionExitTriggerType.CLAY_TRANSITION_EXIT_SKIP_WHEN_PARENT_EXITS,
		Clay_ExitTransitionSiblingOrdering siblingOrdering = Clay_ExitTransitionSiblingOrdering.CLAY_EXIT_TRANSITION_ORDERING_UNDERNEATH_SIBLINGS)
	{
		var copy = this;
		copy.exit = new _exit_e__Struct
		{
			setFinalState = setFinalState,
			trigger = trigger,
			siblingOrdering = siblingOrdering,
		};
		return copy;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public readonly Clay_TransitionElementConfig WithExit(
		ClayTransitionStateDelegate setFinalState,
		Clay_TransitionExitTriggerType trigger = Clay_TransitionExitTriggerType.CLAY_TRANSITION_EXIT_SKIP_WHEN_PARENT_EXITS,
		Clay_ExitTransitionSiblingOrdering siblingOrdering = Clay_ExitTransitionSiblingOrdering.CLAY_EXIT_TRANSITION_ORDERING_UNDERNEATH_SIBLINGS)
	{
		return WithExit(Clay.CreateTransitionStateCallback(setFinalState), trigger, siblingOrdering);
	}
}
