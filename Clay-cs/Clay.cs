using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#if NET7_0_OR_GREATER
// DisableRuntimeMarshalling was introduced in .NET7.
[assembly: DisableRuntimeMarshalling]
#endif

namespace Clay_cs;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public unsafe delegate Clay_Dimensions ClayMeasureTextDelegate(Clay_StringSlice slice, Clay_TextElementConfig* config, void* userData);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void ClayErrorDelegate(Clay_ErrorData data);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void ClayOnHoverDelegate(Clay_ElementId id, Clay_PointerData data, nint userData);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public unsafe delegate Clay_Vector2 ClayQueryScrollOffsetDelegate(uint elementId, void* userdata);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate byte ClayTransitionHandlerDelegate(Clay_TransitionCallbackArguments arguments);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate Clay_TransitionData ClayTransitionStateDelegate(Clay_TransitionData state, Clay_TransitionProperty properties);

public static class Clay
{
	internal static readonly ClayStringCollection ClayStrings = new();
	internal static readonly Dictionary<nint, ClayManagedContext> ClayContexts = new();
	private static nint _easeOutHandlerPtr;
#if !NET7_0_OR_GREATER
	private static readonly ClayTransitionHandlerDelegate _easeOutFallbackDelegate = static args => ClayInterop.Clay_EaseOut(args) ? (byte)1 : (byte)0;
#endif

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int GetMaxElementCount()
	{
		return ClayInterop.Clay_GetMaxElementCount();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SetMaxElementCount(int maxElementCount)
	{
		ClayInterop.Clay_SetMaxElementCount(maxElementCount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int GetMaxMeasureTextCacheWordCount()
	{
		return ClayInterop.Clay_GetMaxMeasureTextCacheWordCount();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SetMaxMeasureTextCacheWordCount(int maxMeasureTextCacheWordCount)
	{
		ClayInterop.Clay_SetMaxMeasureTextCacheWordCount(maxMeasureTextCacheWordCount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ResetMeasureTextCache()
	{
		ClayInterop.Clay_ResetMeasureTextCache();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint MinMemorySize() => ClayInterop.Clay_MinMemorySize();

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe ClayArenaHandle CreateArena(uint memorySize)
	{
		var ptr = Marshal.AllocHGlobal((int)memorySize);
		var arena = ClayInterop.Clay_CreateArenaWithCapacityAndMemory(memorySize, (void*)ptr);
		return new ClayArenaHandle { Arena = arena, Memory = ptr };
	}
	
	internal static void FreeArena(ClayArenaHandle handle)
	{
		// use the memory to find the linked context
		nint key = default;
		foreach (var clayContext in ClayContexts)
		{
			if (clayContext.Value.ArenaMemory == handle.Memory)
			{
				key = clayContext.Key;
			}
		}
		
		// free everything
		ClayContexts.Remove(key);
		Marshal.FreeHGlobal(handle.Memory);
	}
	
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe Clay_Context* GetCurrentContext()
	{
		return ClayInterop.Clay_GetCurrentContext();
	}
	
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	internal static unsafe ClayManagedContext GetManagedContext()
	{
		return ClayContexts[(IntPtr)GetCurrentContext()];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe void SetCurrentContext(Clay_Context* context)
	{
		ClayInterop.Clay_SetCurrentContext(context);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe void SetMeasureTextFunction(ClayMeasureTextDelegate measureText, void* userData = null)
	{
		var context = GetManagedContext();
		context.MeasureText = measureText;

		var ptr = Marshal.GetFunctionPointerForDelegate(measureText);
		var castPtr = (delegate* unmanaged[Cdecl]<Clay_StringSlice, Clay_TextElementConfig*, void*, Clay_Dimensions>)ptr;
		ClayInterop.Clay_SetMeasureTextFunction(castPtr, userData);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe void SetMeasureTextFunction(
		delegate* unmanaged[Cdecl]<Clay_StringSlice, Clay_TextElementConfig*, void*, Clay_Dimensions> measureText,
		void* userData = null)
	{
		var context = GetManagedContext();
		context.MeasureText = null;
		ClayInterop.Clay_SetMeasureTextFunction(measureText, userData);
	}

	public static unsafe Clay_Context* Initialize(
		ClayArenaHandle handle,
		Clay_Dimensions dimensions,
		ClayErrorDelegate errorHandler,
		void* errorUserData = null)
	{
		var ptr = Marshal.GetFunctionPointerForDelegate(errorHandler);
		var castPtr = (delegate* unmanaged[Cdecl]<Clay_ErrorData, void>)ptr;

		var context = ClayInterop.Clay_Initialize(handle.Arena, dimensions, new Clay_ErrorHandler
		{
			errorHandlerFunction = castPtr,
			userData = errorUserData,
		});

		ClayContexts[(IntPtr)context] = new ClayManagedContext
		{
			ErrorHandler = errorHandler,
			ArenaMemory = handle.Memory,
		};

		return context;
	}

	public static unsafe Clay_Context* Initialize(
		ClayArenaHandle handle,
		Clay_Dimensions dimensions,
		delegate* unmanaged[Cdecl]<Clay_ErrorData, void> errorHandler,
		void* errorUserData = null)
	{
		var context = ClayInterop.Clay_Initialize(handle.Arena, dimensions, new Clay_ErrorHandler
		{
			errorHandlerFunction = errorHandler,
			userData = errorUserData,
		});

		ClayContexts[(IntPtr)context] = new ClayManagedContext
		{
			ErrorHandler = null,
			ArenaMemory = handle.Memory,
		};

		return context;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool HasActiveTransitions()
	{
		return ClayInterop.Clay_HasActiveTransitions() != 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ClearScrollContainers()
	{
		ClayInterop.Clay_ClearScrollContainers();
	}

	/// <summary>
	/// Arena size for <c>Initialize</c> followed by
	/// <see cref="SetMaxClipContainerCount"/> with <paramref name="count"/>. Uses the current element limits, like <see cref="MinMemorySize"/>.
	/// </summary>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint MinMemorySizeWithClipContainers(int count)
	{
		return ClayInterop.Clay_MinMemorySizeWithClipContainers(count);
	}

	/// <summary>
	/// Sizes the clip/scroll container table, which clay.h fixes at 100. Every clipped element uses one entry
	/// per frame. Call after Initialize and between layouts, with an arena sized by
	/// <see cref="MinMemorySizeWithClipContainers"/>. Returns false, changing nothing, when the arena has no room.
	/// </summary>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool SetMaxClipContainerCount(int count)
	{
		return ClayInterop.Clay_SetMaxClipContainerCount(count) != 0;
	}

	/// <summary>Capacity of the clip/scroll container table (100 unless changed).</summary>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int GetMaxClipContainerCount()
	{
		return ClayInterop.Clay_GetMaxClipContainerCount();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SetCullingEnabled(bool state)
	{
		ClayInterop.Clay_SetCullingEnabled(state);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SetDebugModeEnabled(bool state)
	{
		ClayInterop.Clay_SetDebugModeEnabled(state);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsDebugModeEnabled()
	{
		return ClayInterop.Clay_IsDebugModeEnabled();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void BeginLayout()
	{
		var context = GetManagedContext();
		context.OnHover.Clear();
		ClayInterop.Clay_BeginLayout();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_RenderCommandArray EndLayout(float deltaTime = 0f)
	{
		return ClayInterop.Clay_EndLayout(deltaTime);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe Clay_RenderCommand* RenderCommandArrayGet(Clay_RenderCommandArray arr, int index)
	{
		return ClayInterop.Clay_RenderCommandArray_Get(&arr, index);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SetPointerState(Vector2 position, bool isMouseDown)
	{
		ClayInterop.Clay_SetPointerState(position, isMouseDown);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_PointerData GetPointerState()
	{
		return ClayInterop.Clay_GetPointerState();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsPointerOver(Clay_ElementId elementId)
	{
		return ClayInterop.Clay_PointerOver(elementId);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementIdArray GetPointerOverIds()
	{
		return ClayInterop.Clay_GetPointerOverIds();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsHovered()
	{
		return ClayInterop.Clay_Hovered();
	}

	public static unsafe void OnHover(ClayOnHoverDelegate onHover, nint userData = 0)
	{
		var context = GetManagedContext();
		context.OnHover.Add(onHover);

		var ptr = Marshal.GetFunctionPointerForDelegate(onHover);
		var castPtr = (delegate* unmanaged[Cdecl]<Clay_ElementId, Clay_PointerData, void*, void>)ptr;
		ClayInterop.Clay_OnHover(castPtr, (void*)userData);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ScrollContainerData GetScrollContainerData(Clay_ElementId id)
	{
		return ClayInterop.Clay_GetScrollContainerData(id);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void UpdateScrollContainers(bool enableDragScrolling, Vector2 moveDelta, float timeDelta)
	{
		ClayInterop.Clay_UpdateScrollContainers(enableDragScrolling, moveDelta, timeDelta);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 GetScrollOffset()
	{
		return ClayInterop.Clay_GetScrollOffset();
	}

	public static unsafe void SetQueryScrollOffsetFunction(ClayQueryScrollOffsetDelegate queryScrollOffsetFunction, void* userData = null)
	{
		var context = GetManagedContext();
		context.QueryScrollOffset = queryScrollOffsetFunction;

		var ptr = Marshal.GetFunctionPointerForDelegate(queryScrollOffsetFunction);
		var castPtr = (delegate* unmanaged[Cdecl]<uint, void*, Clay_Vector2>)ptr;
		ClayInterop.Clay_SetQueryScrollOffsetFunction(castPtr, userData);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SetLayoutDimensions(Clay_Dimensions dimensions)
	{
		ClayInterop.Clay_SetLayoutDimensions(dimensions);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_Dimensions GetLayoutDimensions()
	{
		return ClayInterop.Clay_GetLayoutDimensions();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool EaseOut(Clay_TransitionCallbackArguments arguments)
	{
		return ClayInterop.Clay_EaseOut(arguments);
	}

	/// <summary>
	/// Native function pointer to Clay's built-in <c>Clay_EaseOut</c> transition handler.
	/// </summary>
	public static unsafe delegate* unmanaged[Cdecl]<Clay_TransitionCallbackArguments, byte> EaseOutHandler
	{
		get
		{
			var ptr = _easeOutHandlerPtr;
			if (ptr == 0)
			{
#if NET7_0_OR_GREATER
				var library = NativeLibrary.Load("Clay", typeof(Clay).Assembly, null);
				ptr = NativeLibrary.GetExport(library, "Clay_EaseOut");
#else
				ptr = Marshal.GetFunctionPointerForDelegate(_easeOutFallbackDelegate);
#endif
				_easeOutHandlerPtr = ptr;
			}

			return (delegate* unmanaged[Cdecl]<Clay_TransitionCallbackArguments, byte>)ptr;
		}
	}

	/// <summary>
	/// Pins and caches a managed transition handler for the active Clay context and returns its unmanaged function pointer.
	/// For zero-overhead Native AOT callbacks, prefer a static <c>[UnmanagedCallersOnly]</c> method returning <c>byte</c>.
	/// </summary>
	public static unsafe delegate* unmanaged[Cdecl]<Clay_TransitionCallbackArguments, byte> CreateTransitionHandler(
		ClayTransitionHandlerDelegate handler)
	{
		if (handler is null) throw new ArgumentNullException(nameof(handler));
		return (delegate* unmanaged[Cdecl]<Clay_TransitionCallbackArguments, byte>)GetOrPinTransitionCallback(handler);
	}

	/// <summary>
	/// Pins and caches a managed transition enter/exit state callback for the active Clay context and returns its unmanaged function pointer.
	/// For zero-overhead Native AOT callbacks, prefer a static <c>[UnmanagedCallersOnly]</c> method.
	/// </summary>
	public static unsafe delegate* unmanaged[Cdecl]<Clay_TransitionData, Clay_TransitionProperty, Clay_TransitionData> CreateTransitionStateCallback(
		ClayTransitionStateDelegate callback)
	{
		if (callback is null) throw new ArgumentNullException(nameof(callback));
		return (delegate* unmanaged[Cdecl]<Clay_TransitionData, Clay_TransitionProperty, Clay_TransitionData>)GetOrPinTransitionCallback(callback);
	}

	private static nint GetOrPinTransitionCallback<TDelegate>(TDelegate callback) where TDelegate : Delegate
	{
		var context = GetManagedContext();
		if (!context.TransitionCallbacks.TryGetValue(callback, out var ptr))
		{
			ptr = Marshal.GetFunctionPointerForDelegate<TDelegate>(callback);
			context.TransitionCallbacks[callback] = ptr;
		}

		return ptr;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId GetElementId(Clay_String idString)
	{
		return ClayInterop.Clay_GetElementId(idString);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId GetElementId(Clay_String idString, uint index)
	{
		return ClayInterop.Clay_GetElementIdWithIndex(idString, index);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementData GetElementData(Clay_ElementId id)
	{
		return ClayInterop.Clay_GetElementData(id);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ClayElement OpenElement() => ClayElement.Open();
	
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ClayElement OpenElement(Clay_ElementId id) => ClayElement.Open(id);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void TextElement(string text, Clay_TextElementConfig c)
	{
		TextElement(ClayStrings.Get(text), c);
	}

	/// <remarks>
	/// Ensure the byte span remains valid until referenced within render functions.
	/// u8 string literals are allocated globally and will remain valid for the duration of the program.
	/// </remarks>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe void TextElement(ReadOnlySpan<byte> text, Clay_TextElementConfig c)
	{
		fixed (byte* pText = text)
		{
			TextElement(new Clay_String { chars = (sbyte*)pText, length = text.Length }, c);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void TextElement(Clay_String text, Clay_TextElementConfig c)
	{
		ClayInterop.Clay__OpenTextElement(text, c);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ConfigureOpenElement(Clay_ElementDeclaration declaration)
	{
		ClayInterop.Clay__ConfigureOpenElement(declaration);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void CloseElement()
	{
		ClayInterop.Clay__CloseElement();
	}

	public static ClayElement Element(Clay_ElementDeclaration declaration)
	{
		return ClayElement.Open().Configure(declaration);
	}

	public static ClayElement Element(Clay_ElementId id, Clay_ElementDeclaration declaration)
	{
		return ClayElement.Open(id).Configure(declaration);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint GetOpenElementId()
	{
		return ClayInterop.Clay_GetOpenElementId();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint GetParentElementId()
	{
		return GetOpenElementId();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId Id(string text)
	{
		return Id(ClayStrings.Get(text));
	}

	/// <remarks>
	/// Ensure the byte span remains valid until referenced within render functions.
	/// u8 string literals are allocated globally and will remain valid for the duration of the program.
	/// </remarks>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe Clay_ElementId Id(ReadOnlySpan<byte> text)
	{
		fixed (byte* pText = text)
		{
			return Id(new Clay_String { chars = (sbyte*)pText, length = text.Length });
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId Id(Clay_String text)
	{
		return ClayInterop.Clay__HashString(text, 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId Id(string text, int offset)
	{
		return Id(ClayStrings.Get(text), offset);
	}

	/// <remarks>
	/// Ensure the byte span remains valid until referenced within render functions.
	/// u8 string literals are allocated globally and will remain valid for the duration of the program.
	/// </remarks>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe Clay_ElementId Id(ReadOnlySpan<byte> text, int offset)
	{
		fixed (byte* pText = text)
		{
			return Id(new Clay_String { chars = (sbyte*)pText, length = text.Length }, offset);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId Id(Clay_String text, int offset)
	{
		return ClayInterop.Clay__HashStringWithOffset(text, (uint)offset, 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId IdLocal(string text)
	{
		return IdLocal(ClayStrings.Get(text));
	}

	/// <remarks>
	/// Ensure the byte span remains valid until referenced within render functions.
	/// u8 string literals are allocated globally and will remain valid for the duration of the program.
	/// </remarks>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe Clay_ElementId IdLocal(ReadOnlySpan<byte> text)
	{
		fixed (byte* pText = text)
		{
			return IdLocal(new Clay_String { chars = (sbyte*)pText, length = text.Length });
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId IdLocal(Clay_String text)
	{
		return ClayInterop.Clay__HashString(text, GetOpenElementId());
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId IdLocal(string text, int offset)
	{
		return IdLocal(ClayStrings.Get(text), offset);
	}

	/// <remarks>
	/// Ensure the byte span remains valid until referenced within render functions.
	/// u8 string literals are allocated globally and will remain valid for the duration of the program.
	/// </remarks>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static unsafe Clay_ElementId IdLocal(ReadOnlySpan<byte> text, int offset)
	{
		fixed (byte* pText = text)
		{
			return IdLocal(new Clay_String { chars = (sbyte*)pText, length = text.Length }, offset);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Clay_ElementId IdLocal(Clay_String text, int offset)
	{
		return ClayInterop.Clay__HashStringWithOffset(text, (uint)offset, GetOpenElementId());
	}
}
