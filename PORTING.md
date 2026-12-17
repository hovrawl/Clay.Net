# Porting Clay to .NET

This repository holds two separate things:

| Project | Package | What it is |
|---|---|---|
| `Clay-cs/` | `Hovrawl.Clay.Net` | The existing binding: P/Invoke to the native `clay.dll` built from upstream `clay.h`. It is kept unchanged and is the **reference** the port is checked against. |
| `Clay.Net/` (planned) | `Hovrawl.Clay` (name to confirm) | A **managed port** of Clay's layout engine. Pure C#, no native code, no arena, no fixed element caps. This is what ScratchGround.Ui will consume. |
| `Clay.Net.Parity/` (planned) | (test only) | Runs the same layout trees through both and asserts identical bounding boxes. |

The port is a translation, not a redesign: each C# method keeps the upstream
function name in a `// clay.h: Clay__SizeContainersAlongAxis` comment, and keeps the
upstream control flow closely enough that an upstream diff can be applied by hand.
Places where the port deliberately differs are listed under [Deliberate differences](#deliberate-differences).

## Upstream pin

| | |
|---|---|
| Upstream | https://github.com/nicbarker/clay |
| Pinned commit | `e6cc36941ab2af5d81107617039d6f527a1c660b` (2026-05-20) |
| File | `clay.h` (5,058 lines) |
| Submodule | `Clay.Builder/src/clay` (same commit, used to build the reference DLL) |
| Last checked against upstream `main` | 2026-12-18: no newer commits |

The port and the reference binding must always be at the **same** upstream commit,
otherwise the parity tests compare different engines.

## Status key

- **P1** – needed for ScratchGround.Ui to switch from the binding to the port (feature parity with what the adapter uses today).
- **P2** – not used today, but worth picking up (see [Features to pick up](#features-to-pick-up)).
- **Skip** – not ported; reason given.
- Status column: `todo`, `wip`, `done`, `partial` (with a note).

## Catalogue

Line numbers refer to `clay.h` at the pinned commit.

### Public types (lines 196–930)

| Upstream | Lines | C# target | Plan | Status | Notes |
|---|---|---|---|---|---|
| `Clay_String`, `Clay_StringSlice` | 198–213 | — | Skip | — | Replaced by `string` / `ReadOnlySpan<char>`. |
| `Clay_Arena` | 219–223 | — | Skip | — | Managed memory; see differences. |
| `Clay_Dimensions`, `Clay_Vector2`, `Clay_BoundingBox`, `Clay_Color` | 225–240 | `Clay.Net/Types/Geometry.cs` | P1 | todo | `readonly record struct`s. |
| `Clay_ElementId`, `Clay_ElementIdArray` | 245–258 | `Clay.Net/Types/ElementId.cs` | P1 | todo | |
| `Clay_CornerRadius` | 262–267 | `Clay.Net/Types/Render.cs` | P2 | todo | Only carried through to render commands. |
| `Clay_LayoutDirection`, `Clay_LayoutAlignmentX/Y`, `Clay_ChildAlignment` | 270–315 | `Clay.Net/Types/Layout.cs` | P1 | todo | |
| `Clay__SizingType`, `Clay_SizingMinMax`, `Clay_SizingAxis`, `Clay_Sizing` | 300–337 | `Clay.Net/Types/Sizing.cs` | P1 | todo | Fit/Grow/Fixed are P1, Percent is P2. |
| `Clay_Padding`, `Clay_LayoutConfig` | 341–358 | `Clay.Net/Types/Layout.cs` | P1 | todo | |
| `Clay_TextElementConfig` and enums | 362–409 | `Clay.Net/Types/Text.cs` | P2 | todo | Needed only if we adopt Clay's text wrapping. |
| `Clay_AspectRatioElementConfig` | 416–418 | `Clay.Net/Types/Layout.cs` | P2 | todo | |
| `Clay_ImageElementConfig` | 425–427 | `Clay.Net/Types/Render.cs` | Skip | — | ScratchGround draws images itself; aspect ratio covers the layout part. |
| `Clay_Floating*` (attach points, pointer capture, attach/clip to element) | 431–514 | `Clay.Net/Types/Floating.cs` | P2 | todo | |
| `Clay_CustomElementConfig` | 521–525 | — | Skip | — | ScratchGround owns its element payloads. |
| `Clay_ClipElementConfig` | 532–536 | `Clay.Net/Types/Clip.cs` | P1 | todo | |
| `Clay_BorderWidth`, `Clay_BorderElementConfig` | 543–558 | `Clay.Net/Types/Render.cs` | Skip | — | Borders are drawn by ScratchGround; `betweenChildren` borders could be P2. |
| `Clay_Transition*` | 562–640 | `Clay.Net/Types/Transitions.cs` | P2 | todo | Only if they replace ScratchGround's own animation. |
| `Clay_*RenderData`, `Clay_RenderCommand*` | 647–818 | `Clay.Net/Types/Render.cs` | P1 (partial) | todo | P1 needs only bounding box + id + type per element. |
| `Clay_ScrollContainerData`, `Clay_ElementData` | 740–760 | `Clay.Net/Types/Queries.cs` | P1 | todo | |
| `Clay_PointerData*` | 822–842 | `Clay.Net/Types/Pointer.cs` | P2 | todo | |
| `Clay_ElementDeclaration` | 844–872 | `Clay.Net/Types/ElementDeclaration.cs` | P1 | todo | |
| `Clay_ErrorType`, `Clay_ErrorData`, `Clay_ErrorHandler` | 876–926 | `Clay.Net/Errors.cs` | P1 | todo | Capacity errors disappear; id collisions etc. remain. |
| Sizing/id macros (`CLAY_SIZING_*`, `CLAY_ID*`, `CLAY_SID*`) | 66–110 | static factories on `SizingAxis`, `ElementId` | P1 | todo | |

### Internal data structures (lines 1055–1400)

| Upstream | Lines | C# target | Plan | Status | Notes |
|---|---|---|---|---|---|
| `CLAY__ARRAY_DEFINE` arrays, `Clay__Array_*` | 1066–1158, 3955–4025 | — | Skip | — | `List<T>` / pooled arrays. |
| `Clay_BooleanWarnings`, `Clay__Warning*` | 1160–1179 | `Clay.Net/Errors.cs` | P1 | todo | |
| `Clay__WrappedTextLine`, `Clay__TextElementData` | 1194–1205 | `Clay.Net/Text/` | P2 | todo | |
| `Clay_LayoutElement`, `Clay__LayoutElementChildren` | 1207–1229 | `Clay.Net/Internal/LayoutElement.cs` | P1 | todo | |
| `Clay__ScrollContainerDataInternal` | 1233–1246 | `Clay.Net/Internal/ScrollContainer.cs` | P1 | todo | No 100-entry table: one per clip element. |
| `Clay__TransitionDataInternal` | 1251–1265 | `Clay.Net/Internal/Transition.cs` | P2 | todo | |
| `Clay_LayoutElementHashMapItem` + hash map | 1269–1282 | `Dictionary<uint, ElementState>` | P1 | todo | |
| `Clay__MeasuredWord`, `Clay__MeasureTextCacheItem` | 1286–1304 | `Clay.Net/Text/MeasureCache.cs` | P2 | todo | |
| `Clay__LayoutElementTreeNode/Root` | 1308–1323 | `Clay.Net/Internal/Tree.cs` | P1 | todo | |
| `struct Clay_Context` | 1327–1378 | `Clay.Net/ClayContext.cs` | P1 | todo | Instance class; no global "current context". |
| `Clay__WriteStringToCharBuffer`, `Clay__IntToString` | 1390–1396, 2515–2544 | — | Skip | — | Only used for debug strings. |

### Ids and hashing (lines 1406–1600)

| Upstream | Lines | C# target | Plan | Status | Notes |
|---|---|---|---|---|---|
| `Clay__GetOpenLayoutElement`, `Clay__GetParentElement(Id)` | 1406–1419 | `ClayContext` | P1 | todo | |
| `Clay__HashNumber`, `Clay__HashString`, `Clay__HashStringWithOffset` | 1424–1470 | `Clay.Net/Hashing.cs` | P1 | todo | Must be bit-identical so ids match the reference in parity tests. |
| `Clay__HashData` (SSE2 / NEON / scalar) | 1472–1592 | `Clay.Net/Hashing.cs` | P2 | todo | Port the scalar path only; only used for text cache keys. |
| `Clay__HashStringContentsWithConfig` | 1594–1623 | `Clay.Net/Text/MeasureCache.cs` | P2 | todo | |

### Text measurement (lines 1625–1780)

| Upstream | Lines | C# target | Plan | Status | Notes |
|---|---|---|---|---|---|
| `Clay__AddMeasuredWord`, `Clay__MeasureTextCached` | 1625–1778 | `Clay.Net/Text/MeasureCache.cs` | P2 | todo | Word splitting + cache. Measurement callback becomes an interface. |

### Element tree building (lines 1780–2220)

| Upstream | Lines | C# target | Plan | Status | Notes |
|---|---|---|---|---|---|
| `Clay__PointIsInsideRect` | 1780–1782 | `Geometry.cs` | P2 | todo | |
| `Clay__AddHashMapItem`, `Clay__GetHashMapItem` | 1784–1855 | `ClayContext` | P1 | todo | Duplicate-id error kept. |
| `Clay__UpdateAspectRatioBox` | 1857–1865 | `Clay.Net/Layout/AspectRatio.cs` | P2 | todo | |
| `Clay__CloseElement` | 1867–2039 | `Clay.Net/Building/ElementBuilder.cs` | P1 | todo | Fit sizing and min-size accumulation happen here; **the clip "exclude min size" rule** the adapter relies on is at ~1935–1955. |
| `Clay__OpenElement`, `Clay__OpenElementWithId` | 2041–2081 | `ElementBuilder.cs` | P1 | todo | |
| `Clay__OpenTextElement` | 2083–2110 | `ElementBuilder.cs` | P2 | todo | |
| `Clay__ConfigureOpenElementPtr`, `Clay__ConfigureOpenElement` | 2112–2218 | `ElementBuilder.cs` | P1 | todo | Floating/transition branches are P2. |
| `Clay__InitializeEphemeralMemory`, `Clay__InitializePersistentMemory` | 2220–2265 | — | Skip | — | Arena setup; replaced by constructors. The 100-entry clip table at 2251 goes away. |

### Layout (lines 2267–3195)

| Upstream | Lines | C# target | Plan | Status | Notes |
|---|---|---|---|---|---|
| `Clay__FloatEqual`, `Clay__GetElementSizing` | 2267–2279 | `Clay.Net/Layout/Sizing.cs` | P1 | todo | |
| `Clay__SizeContainersAlongAxis` | 2281–2513 | `Clay.Net/Layout/Sizing.cs` | P1 | todo | The core grow/shrink algorithm. Percent branch is P2. |
| `Clay__AddRenderCommand`, `Clay__ElementIsOffscreen` | 2546–2571 | `Clay.Net/Layout/RenderCommands.cs` | P1 | todo | Culling is P2. |
| `Clay__CalculateFinalLayout` → sizing along X | 2576–2582 | `Clay.Net/Layout/FinalLayout.cs` | P1 | todo | |
| → wrap text | 2583–2637 | `Clay.Net/Text/Wrap.cs` | P2 | todo | Would replace the adapter's two-pass wrap. |
| → aspect ratio (vertical) | 2638–2644 | `FinalLayout.cs` | P2 | todo | |
| → propagate heights to parents | 2645–2692 | `FinalLayout.cs` | P1 | todo | |
| → sizing along Y | 2693–2695 | `FinalLayout.cs` | P1 | todo | |
| → aspect ratio (horizontal) | 2696–2701 | `FinalLayout.cs` | P2 | todo | |
| → sort roots by z-index | 2702–2715 | `FinalLayout.cs` | P2 | todo | Only matters with floating roots. |
| → position floating roots | 2726–2800 | `Clay.Net/Layout/Floating.cs` | P2 | todo | |
| → DFS positions, scroll offsets (2948), render commands (2968), alignment (3097, 3142) | 2716–3194 | `FinalLayout.cs` | P1 | todo | Border/rectangle/image render-command emission is Skip. |

### Debug view (lines 3196–3955)

| Upstream | Lines | C# target | Plan | Status | Notes |
|---|---|---|---|---|---|
| `Clay_GetPointerOverIds` | 3196–3210 | `Clay.Net/Pointer.cs` | P2 | todo | Not debug-only despite its location. |
| `Clay__Debug*`, `Clay__RenderDebug*` | 3212–3953 | — | Skip | — | Clay's debug overlay draws with Clay itself. ScratchGround would build its own inspector from `ElementData`. |

### Public API (lines 4027–5032)

| Upstream | Lines | C# target | Plan | Status | Notes |
|---|---|---|---|---|---|
| `Clay_MinMemorySize`, `Clay_CreateArenaWithCapacityAndMemory` | 4027–4056 | — | Skip | — | No arena. |
| `Clay_SetMeasureTextFunction`, `Clay_SetQueryScrollOffsetFunction` | 4058–4069 | `ClayContext` (interfaces / delegates) | P2 | todo | |
| `Clay_SetLayoutDimensions`, `Clay_GetLayoutDimensions` | 4071–4082 | `ClayContext.LayoutDimensions` | P1 | todo | |
| `Clay_SetPointerState`, `Clay_GetPointerState` | 4084–4182 | `Clay.Net/Pointer.cs` | P2 | todo | Hover and hit-testing. |
| `Clay_Initialize`, `Clay_Get/SetCurrentContext` | 4184–4223 | `new ClayContext(...)` | P1 | todo | |
| `Clay_GetScrollOffset` | 4225–4239 | `ClayContext` | P1 | todo | |
| `Clay_UpdateScrollContainers` | 4241–4353 | `Clay.Net/Scrolling.cs` | P2 | todo | Wheel + touch drag + momentum. |
| `Clay_BeginLayout` | 4355–4372 | `ClayContext.BeginLayout` | P1 | todo | |
| `Clay__CloneElementsWithExitTransition`, `Clay_ApplyTransitionedPropertiesToElement` | 4374–4446 | `Clay.Net/Transitions.cs` | P2 | todo | |
| `Clay_EndLayout` (layout + transition bookkeeping 4459–4810) | 4448–4817 | `ClayContext.EndLayout` | P1 (transitions P2) | todo | |
| `Clay_GetOpenElementId`, `Clay_GetElementId(WithIndex)` | 4819–4831 | `ClayContext` / `ElementId` | P1 | todo | |
| `Clay_Hovered`, `Clay_OnHover`, `Clay_PointerOver` | 4833–4868 | `Clay.Net/Pointer.cs` | P2 | todo | |
| `Clay_GetScrollContainerData` | 4870–4889 | `ClayContext` | P2 | todo | |
| `Clay_GetElementData` | 4891–4902 | `ClayContext` | P1 | todo | The adapter reads every box through this today. |
| `Clay_Set/IsDebugModeEnabled` | 4904–4914 | — | Skip | — | |
| `Clay_SetCullingEnabled` | 4916–4920 | `ClayContext` | P2 | todo | |
| `Clay_SetExternalScrollHandlingEnabled` | 4922–4926 | `ClayContext` | P2 | todo | |
| `Clay_Get/SetMaxElementCount`, `Clay_Get/SetMaxMeasureTextCacheWordCount`, `Clay_ResetMeasureTextCache` | 4928–4975 | — | Skip (cache reset P2) | — | No caps in the port. |
| `Clay_EaseOut` | 4977–4990 | `Clay.Net/Transitions.cs` | P2 | todo | |

### Fork-only exports (`Clay.Builder/src/clay.c`)

| Export | C# target | Plan | Notes |
|---|---|---|---|
| `Clay_HasActiveTransitions` | `ClayContext.HasActiveTransitions` | P1 | ScratchGround uses it to decide whether to keep animating. |
| `Clay_ClearScrollContainers` | — | Skip | Exists only to free the fixed clip table. |

## What ScratchGround.Ui uses today

From `ScratchGround.Ui/Layout/ClayLayoutAdapter.cs`: Fit, Grow and Fixed sizing,
padding, child gap, layout direction, horizontal clip (as the "measurement clip" trick
for shrinkable Fit text), `BeginLayout`, `EndLayout`, `GetElementData`,
`HasActiveTransitions`, and the arena / max-element / text-cache setup calls.
Alignment, floating, text, borders and scrolling are handled by ScratchGround itself.
That is the whole **P1** set.

## Features to pick up

In rough order of value to ScratchGround:

1. **Grow-and-shrink sizing as a first-class option.** Today a Fit label that must be
   able to shrink gets a hidden clip child. In the port this becomes an explicit sizing
   flag (natural size, can shrink to a minimum), and the clip trick goes away. This is a
   **deliberate extension** and is listed below.
2. **Clay's own text wrapping** (2583–2637 plus the measure cache). Removes the adapter's
   second layout pass for wrapped text.
3. **Percent sizing and min/max** on Grow/Fit (already in Clay, unused by the adapter).
4. **Child alignment** and **floating elements** (attach points, z-index, clip to parent,
   pointer capture), if ScratchGround's own positioning for menus and tooltips moves into
   layout.
5. **Pointer hit-testing** (`SetPointerState`, `PointerOver`, `GetPointerOverIds`).
6. **Scroll containers** with drag and momentum (`UpdateScrollContainers`).
7. **Aspect ratio** for images.
8. **Culling** of offscreen elements.
9. **Transitions**, only if they replace ScratchGround's animation code rather than
   duplicate it.

## Deliberate differences

Every intentional divergence from upstream behaviour goes here, so it is not mistaken
for a porting bug when diffing.

| # | Difference | Why |
|---|---|---|
| D1 | No arena, no max element count, no clip-table size. Capacity errors never fire. | Managed memory; removes the 100-clip and 2047-element limits. |
| D2 | No global current context; `ClayContext` is an instance. | Thread-safety and testability. |
| D3 | Strings are .NET `string`/spans; no dynamic string buffer. | |
| D4 | (planned) Shrinkable sizing flag. | Feature 1 above. Off by default so parity tests still match upstream. |

## Checking upstream for changes

Do this periodically (for example monthly, or when upstream tags a release):

1. `cd Clay.Builder/src/clay && git fetch origin main`
2. `git log --oneline <pinned>..origin/main -- clay.h` to see what changed.
3. `git diff <pinned> origin/main -- clay.h` and, for each hunk, find the enclosing
   function in the catalogue above. Rows marked Skip can be ignored unless the change
   affects a P1/P2 function they call.
4. Port each relevant hunk into the C# file listed, keeping the `// clay.h:` comments.
5. Move the submodule to the new commit, rebuild the reference DLL, and run the parity
   tests. Any new mismatch is either a porting bug or a new deliberate difference.
6. Update the pin table, every changed line range in the catalogue, and add new rows
   for new functions or types.
7. Note the upstream commit range in `CHANGELOG.md`.

## Parity testing

- A shared set of layout fixtures (trees of declarations plus a fake text measurer)
  runs through `Hovrawl.Clay.Net` and the port, and every element's bounding box must
  match exactly (floats compared with a tiny tolerance).
- Fixtures cover each P1 row, then each P2 row as it is ported.
- Randomised trees (fuzzing) catch cases the hand-written fixtures miss.
- The reference DLL is win-x64 today. Building a linux-x64 `libclay.so` with zig in CI
  lets the parity tests run on Linux runners too.

## Licence

Clay is © 2024 Nic Barker under the zlib licence. The port is an altered version of
that source and must say so: every file in `Clay.Net/` carries a header naming Clay as
the origin and stating that it is a C# port, and `Clay.Net/LICENSE-clay.md` keeps the
original notice.
