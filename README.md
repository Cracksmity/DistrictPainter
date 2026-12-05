# District Painter (Cities: Skylines 1)

**English** | [Español](README.es.md)

A real-time color styling mod for **Cities: Skylines 1** that lets you recolor **entire districts, Parklife/Campus/Industry park areas, and individual buildings** directly in-game without opening the Asset Editor.

- **Version:** `1.0.0`
- **Requirement:** [Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) (Steam Workshop ID `2040656402`)
- **Languages:** English & Spanish (auto-detected from the game's active language)
- **Savegame safe:** All palettes, overrides, and prefab rules are stored inside your `.crp` savegame. Disabling the mod never breaks existing saves.

---

## Features

- **District & Park/Campus Palettes:** Assign 1 to 6 custom colors (RGB sliders + HEX input) to any city district or park area (Parklife / Campus / Industries), complete with 12 built-in architectural & themed presets (*Mediterranean*, *Nordic Coastal*, *Colonial Town*, *Historic Brick*, *Garden Sage*, *Coastal Harbor*, *Jaipur Terracotta*, *Warm Cream*, *Sakura Pastel*, *Pink Heart*, *Lavender Rose*, *Fuchsia Pop*), tint intensity slider, and deterministic shuffle seed.
- **3D Paint Brush, Eyedropper & Inspector:** Paint single buildings or drag across neighborhoods with adjustable brush radii (`1 bldg`, `20 m`, `45 m`, `80 m`, `120 m`), sample existing tones with the eyedropper, erase manual overrides, inspect native color mask coverage, and automatically propagate colors to sub-buildings.
- **Smart Mask Engine (`_ACIMap`):** Unlocks recoloring on monuments, unique buildings, and Workshop assets that lack a native color mask — while preserving reflective windows (`_XYSMap`), night illumination, and aerial LOD consistency.
- **Dark-Facade Lightening (`_MainTex`):** Desaturates and lifts dark diffuse textures in memory (without modifying any game files on disk) so light and pastel palettes look crisp instead of muddy brown.
- **Lock-free O(1) Render Path:** Fixed-size lookup arrays avoid allocations and locking inside `BuildingAI.GetColor`.

---

## Controls & Shortcuts

| Input | Action |
|---|---|
| **Floating palette button** or `Alt + P` | Open / close the panel (hotkey configurable in Mod Options) |
| **Right-click + drag** on button | Reposition button (saved in `DistrictPainter.xml`) |
| **Left-click / drag** (3D Brush) | Paint, sample color, erase, or inspect depending on active mode |
| **Right-click** (3D Brush) | Clear manual override on hovered building |
| `[` / `]` (or `-` / `+`) | Decrease / increase brush radius |
| `Esc` | Exit 3D tool / cancel zone picker |

---

## Requirements

- **[Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402)** (Steam Workshop ID `2040656402`) enabled in **Content Manager → Mods**.

---

## Installation

### From Releases
1. Subscribe to and enable **Harmony 2** (`2040656402`).
2. Download the release archive (`DistrictPainter.dll` + `CitiesHarmony.API.dll`) from GitHub Releases.
3. Extract both DLLs into:
   ```text
   %LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\DistrictPainter\
   ```
4. Launch Cities: Skylines and enable **District Painter** in **Content Manager → Mods**.

### Build from Source (Windows)
Requires Cities: Skylines + Harmony 2 subscribed via Steam and Windows .NET Framework 4.x (`csc.exe`).

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This compiles `bin\DistrictPainter.dll` and installs both `DistrictPainter.dll` and `CitiesHarmony.API.dll` into `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\DistrictPainter\`.

Options:
- `-NoInstall` — compile `bin\DistrictPainter.dll` only without copying to the local Mods folder.
- `-GameDir "C:\Path\To\Cities_Skylines"` — specify a custom game installation directory.
- `-HarmonyDll "..."` / `-HarmonyApiDll "..."` — specify custom paths to `CitiesHarmony.Harmony.dll` or `CitiesHarmony.API.dll` (also auto-detected in `.\lib\`, local Mods, or Steam Workshop).

---

## Project Structure

| Path | Responsibility |
|---|---|
| `build.ps1` | Standalone PowerShell build script using `csc.exe` (.NET 3.5 / C# 5 target). |
| `src/Mod.cs` | `IUserMod` entry point, mod options, Harmony 2 bootstrap, and building lifecycle hooks. |
| `src/Patches.cs` | Harmony 2 patches hooking building color resolution and prefab rendering. |
| `src/ColorStore.cs` & `ColorResolver.cs` | Lock-free O(1) runtime storage and priority resolution (Manual → Park → District → Vanilla). |
| `src/ColorSerializer.cs` | Safe `.crp` savegame serialization (`DistrictPainter_v1`). |
| `src/SmartMaskEngine.cs` | Runtime `_ACIMap` smart mask generation and `_MainTex` dark-facade lightening (main mesh + LOD). |
| `src/Palettes.cs` | 12 built-in architectural & creative color presets plus color/HEX utilities. |
| `src/PaintTool.cs` | Interactive 3D brush, eyedropper, eraser, inspector, and map zone picker (`ToolBase`). |
| `src/Settings.cs` & `src/Loc.cs` | XML persistence (`DistrictPainter.xml`) and automatic EN/ES localization. |
| `src/UI/*` | Procedural icon atlas, draggable launcher button, two-tab UI panel, and controller. |

If you encounter any issues, look for `[DistrictPainter]` in `Cities_Data\output_log.txt`.

## License

MIT — see [LICENSE](LICENSE).
