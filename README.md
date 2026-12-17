# Clay.Net

C# libraries for [Clay](https://github.com/nicbarker/clay), a layout library with flexbox-like sizing. This repository publishes two NuGet packages:

| Package | Project | What it is |
| --- | --- | --- |
| `Hovrawl.Clay.Net` (0.6.0+) | `Clay.Net/` | A **managed C# port** of Clay's layout engine. Pure C#, no native library, no arena or fixed element caps, Native AOT compatible. Use this one. |
| `Hovrawl.Clay.Net.C-Binding` | `Clay-cs/` | The original **P/Invoke binding** to a native `Clay.dll` built from `clay.h`. Kept as the reference the port is tested against. |

`Hovrawl.Clay.Net` 0.5.1 and earlier were the binding; from 0.6.0 that name is the managed port. (`Hovrawl.Clay` 0.1.0 was the port's first name and is superseded.)

- `Clay.Net.Parity/` runs the port and native Clay side by side on thousands of random layouts and compares every render command.
- [`PORTING.md`](PORTING.md) is the catalogue: which part of `clay.h` (pinned upstream commit) is ported to which C# file, the deliberate differences, and how to port upstream changes.

## Managed port (`Hovrawl.Clay.Net`)

```cs
using Clay.Net;

var clay = new ClayContext(new Dimensions(1024, 768), error => Console.WriteLine($"{error.ErrorType}: {error.ErrorText}"));
clay.SetMeasureTextFunction((TextSlice text, in TextElementConfig config, object? _) =>
    new Dimensions(text.Length * config.FontSize * 0.5f, config.FontSize)); // use your font's real metrics

// every frame
clay.LayoutDimensions = new Dimensions(windowWidth, windowHeight);
clay.SetPointerState(new Vector2(mouseX, mouseY), mouseDown);
clay.BeginLayout();
using (clay.Element(ElementId.From("Sidebar"), new ElementDeclaration
{
    BackgroundColor = new Color(25, 0, 25, 255),
    Layout = new LayoutConfig
    {
        Sizing = new Sizing(SizingAxis.Fixed(240), SizingAxis.Grow()),
        Padding = Padding.All(16),
        ChildGap = 8,
        LayoutDirection = LayoutDirection.TopToBottom,
    },
}))
{
    clay.Text("Some text here", new TextElementConfig { FontSize = 16, TextColor = new Color(255, 255, 255, 255) });
}

foreach (ref readonly RenderCommand command in clay.EndLayout(deltaTime))
{
    // draw command.BoundingBox using command.CommandType and command.RenderData
}
```

Differences from the C API worth knowing:

- Each `ClayContext` is independent; there is no global current context and no arena to size.
- Text is plain `string`s; element data comes from `GetElementData(id)`, and `HasActiveTransitions` reports running transitions.
- Extra sizing: `SizingAxis.FitShrink(min, max)` and `SizingAxis.GrowShrink(min, max)` keep their natural size but may shrink below their contents, down to `min` (like flexbox `flex-shrink`). Upstream Clay never shrinks an element below its content.
- No debug view. The full list is in [`PORTING.md`](PORTING.md) (D1–D8).

## C binding (`Hovrawl.Clay.Net.C-Binding`)

The rest of this README covers the binding, a fork of [Orcolom/clay-cs](https://github.com/Orcolom/clay-cs). It mirrors the C API through P/Invoke and needs the native `Clay.dll`.

### Quickstart
Example using RayLib as renderer
The repo also contains a c# copy of the [video example](https://www.youtube.com/watch?v=DYWTw19_8r4) 
```cs
using ZeroElectric.Vinculum;

namespace Clay_cs.Example.Examples;

public class QuickStart
{
	public unsafe void Run()
	{
		// initialize raylib
		Raylib.SetConfigFlags(ConfigFlags.FLAG_WINDOW_RESIZABLE | ConfigFlags.FLAG_WINDOW_HIGHDPI
			| ConfigFlags.FLAG_MSAA_4X_HINT | ConfigFlags.FLAG_VSYNC_HINT);
		Raylib.InitWindow(1024, 768, "C# Quickstart Clay");

		// initialize clay
		using var arena = Clay.CreateArena(Clay.MinMemorySize());
		Clay.Initialize(arena, new Clay_Dimensions(Raylib.GetScreenWidth(), Raylib.GetScreenHeight()), ErrorHandler);
		Clay.SetDebugModeEnabled(true);

		// setup text measuring and fonts
		Clay.SetMeasureTextFunction(RaylibClay.MeasureText);
		RaylibClay.Fonts[0] = Raylib.LoadFont("resources/Roboto-Regular.ttf");
		Raylib.SetTextureFilter(RaylibClay.Fonts[0].texture, TextureFilter.TEXTURE_FILTER_BILINEAR);

		while (Raylib.WindowShouldClose() == false)
		{
			// update these every frame
			Clay.SetLayoutDimensions(new Clay_Dimensions(Raylib.GetScreenWidth(), Raylib.GetScreenHeight()));
			Clay.SetPointerState(Raylib.GetMousePosition(), Raylib.IsMouseButtonDown(0));
			Clay.UpdateScrollContainers(true, Raylib.GetMouseWheelMoveV(), Raylib.GetFrameTime());

			// build your layout
			Clay.BeginLayout();

			using (Clay.Element(new()
			{
				id = Clay.Id("QuickStart"),
				backgroundColor = new Clay_Color(25, 0, 25),
				layout = new()
				{
					sizing = new Clay_Sizing(Clay_SizingAxis.Fixed(100), Clay_SizingAxis.Grow())
				}
			}))
			{
				Clay.OpenTextElement("Some text here", new()
				{
					fontSize = 16,
					textColor = new Clay_Color(255, 255, 255)
				});
			}

			var commands = Clay.EndLayout();

			// draw the layout
			Raylib.BeginDrawing();
			Raylib.ClearBackground(Raylib.BEIGE);
			RaylibClay.RenderCommands(commands);
			Raylib.EndDrawing();
		}
	}

	private static void ErrorHandler(Clay_ErrorData data)
	{
		Console.WriteLine($"{data.errorType}: {data.errorText.ToCSharpString()}");
	}
}
```

## Limitations

- Only dll has been build and tested.
- This package currently has no plans to fully implement any renderers. The example project contains a Raylib renderer (`RaylibClay.cs`). If you want to use this we recommend you to just copy it and modify as you need. 

## Install

### NuGet
`dotnet add package Hovrawl.Clay.Net.C-Binding` (GitHub Packages, `hovrawl` feed)

### Source / Git

- Clone this project locally and include all submodules.
- Add `Clay-cs.csproj` as your dependency

---

## Building Clay.dll

### Requisites
- ClangSharp needs to be installed as a global tool: https://github.com/dotnet/ClangSharp
- Zig needs to be part of your PATH: https://ziglang.org/download/

### Building
- Copy clay.h from the [clay repo](https://github.com/nicbarker/clay) to `Clay.Builder/src/clay.h`
- Ensure the presence off / Add back DLL_EXPORT at the top
```c 
  #ifdef CLAY_DLL
  #define CLAY_DLL_EXPORT() __declspec(dllexport) __stdcall
  #else
  #define CLAY_DLL_EXPORT(null)
  #endif
```
- Ensure the presence off / Add back CLAY_DLL_EXPORT
  - to all public methods under `// Public API functions ---`
  - to all internal methods under `// Internal API functions required by macros`. This is required so we can recreate the macros.
- open Clay.Builder.csproj
- run the project. 
- Clay.dll and the interop files will be copied to their needed destinations in `Clay-cs`

### Verify Clay.dll

You can use a tool like [Dependencies](https://github.com/lucasg/Dependencies) to check if all needed c methods are listed in the Clay.dll
