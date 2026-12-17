# 0.5.2
- Added: `Clay.SetMaxClipContainerCount(int)`, `Clay.GetMaxClipContainerCount()` and `Clay.MinMemorySizeWithClipContainers(int)` native exports. clay.h fixes the clip/scroll container table at 100 entries, and every clipped element uses one per frame, so more than 100 clips in a layout raised `CLAY_ERROR_TYPE_INTERNAL_ERROR`. The table can now be sized by the host (for example to the element limit) without changing clay.h
- Native library rebuilt with Zig 0.13.0, `-Doptimize=ReleaseFast`

# 0.5.1
- Added: `Clay.HasActiveTransitions()` native export to check whether any transition in the current context is non-idle (for demand-driven frame scheduling)
- Added: `Clay.ClearScrollContainers()` native export to clear accumulated scroll/clip container entries without reinitializing the arena or wiping transition state
- Added: Zero-overhead Native AOT overloads for `Clay.Initialize` and `Clay.SetMeasureTextFunction` accepting `delegate* unmanaged[Cdecl]` function pointers

# 0.5.0
- UPDATED CLAY: from `c13feb2` to `nicbarker/clay` `e6cc369` (Transition API + bug fixes)
- Added: Transition API support (`Clay.EndLayout(float deltaTime = 0f)`, `Clay.EaseOut`, `Clay.EaseOutHandler`, `Clay.CreateTransitionHandler`, `Clay.CreateTransitionStateCallback`, `Clay_TransitionElementConfig.EaseOut`/`Create`/`WithEnter`/`WithExit`, `[Flags]` on `Clay_TransitionProperty`)
- Added: Native AOT blittable transition handler function pointers (`delegate* unmanaged[Cdecl]<Clay_TransitionCallbackArguments, byte>`)
- Added: `Clay.GetOpenElementId()`, `Clay.GetLayoutDimensions()`, `Clay.GetPointerState()`, `Clay.GetPointerOverIds()`
- Added: Optional `void* userData` parameters on `Initialize`, `SetMeasureTextFunction`, `SetQueryScrollOffsetFunction`, and `ReadOnlySpan<byte>` (`u8` literal) overloads for `TextElement`, `Id`, `IdLocal` (from `Orcolom/Clay-cs#10`)
- Fixed: Quoted ClangSharp paths and Zig `root_module` builder updates (from `Orcolom/Clay-cs#11`)

# 0.4.1
- Fixed: Native AOT reverse-P/Invoke crash by backing `bool` interop struct fields with `byte`
- Configured `Hovrawl.Clay.Net` NuGet packaging and GitHub Packages publishing

# 0.4.x - 2025-11-15
- UPDATED CLAY: from 0.13.0 `b33ba4f` to 0.14.0 `c13feb2`
- Fixed: MeasureTextDelegate now gets cached correctly to avoid being collected by Gc
- BREAKING: Merged `Clay.Element()` (without argument) into `Clay.OpenElement` to avoid confusion with `Clay.Element(Clay_ElementDeclaration)` as using `Clay.Element()` would cause unrecoverable exceptions if not closed.
- BREAKING: Renamed `Clay.OpenTextElement` to `Clay.TextElement` as you don't have to close it.
- Added: `Clay_CornerRadius` utility methods `Top()`, `Bottom()`, `Left()`,  `Right()`
- Added support for `netstandard2.1`.

# 0.3.1 - 2024-03-02
- First automated release
- Added: nugget package to readme
- Added: Clay.Builder can now build multiple targets.

# 0.3.0 - 2024-02-25
- Added: Nuget package
- Added: Easier ClayElement shorthands `Clay.Element()` and `Clay.Element(...)`. These mimic `ClayElement.Open()` and `ClayElement.OpenAndConfigure()` respectively. 
- Fixed: Callbacks no longer get garbage collected.
- Fixed: Clay.Builder did not account for the moved clay.h file

# 0.2.0 - 2024-02-19
- clay 0.13.0
- Added clay.h as a submodule
- Added support for .net8

# 0.1.0 - 2024-02-01
- Clay 0.11.0
- Published project
