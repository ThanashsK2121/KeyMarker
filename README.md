# Key Marker (SPT 5.0.0+)

A lightweight, real-time 3D door & container waypoint mod for **Single Player Tarkov (SPT 5.0.0+ / IL2CPP)**. Right-click any key, keycard, or safe key in-raid to mark its corresponding lock on your HUD with distance, floor indicators, custom 2D icons, and off-screen directional arrows.

---

## Features

- **In-Raid Right-Click Marking:** Adds a `MARK DOOR` / `UNMARK DOOR` button directly to the top of the context menu for any key or keycard while in a raid.
- **Multi-Mark & Auto-Mark Support:** Mark multiple keys simultaneously, or enable **Auto-Mark Carried Keys** in the F12 menu to automatically track all keys inside your pockets, rig, backpack, secure container, and keycases (SICC, Docs, Keytool).
- **Custom 2D Lock Icons:** Automatically distinguishes between **Mechanical Keys**, **Electronic Keycards**, and **Safes / Locked Containers** with dedicated 2D icons and customizable colors.
- **Smart Navigation & HUD:**
  - **Floor Indicators (`▲` / `▼`):** Shows whether the locked door is above or below your current elevation.
  - **Off-Screen Edge Arrows (`◀` / `▶` / `▲` / `▼`):** Points you toward marked doors behind or beside your field of view.
  - **Anti-Overlap Stacking:** Automatically aligns nearby markers vertically so labels never overlap at long range.
  - **Wall Occlusion Fade:** Dims markers behind walls or terrain and highlights them in full opacity when in direct line of sight.
  - **Compact Mode:** Optionally hides key names until you look or aim (ADS) near the marker.
- **Auto-Clear & Hotkeys:** Automatically removes markers when a door is unlocked, plus configurable hotkeys to quickly clear all marks or toggle HUD visibility.
- **Zero FPS / ADS Impact:** Scans doors once on raid start and skips UI raycasts during gameplay/aiming for zero micro-stutters.

---

## Installation

1. Download the latest `KeyMarker_1.0.0.zip` from the [Releases](../../releases) page.
2. Extract the archive directly into your **SPT root folder** (so that `KeyMarker.dll` is placed inside `BepInEx\plugins\`).
3. Launch the game and press **`F12`** to customize colors, icons, distances, and hotkeys.

---

## Configuration (`F12` Menu)

### 1. General
- **Enable Mod:** Toggle the mod on/off.
- **Auto-Mark Carried Keys:** Automatically mark doors for all keys currently in your inventory or keycases.
- **Clear Mark On Unlock:** Automatically remove a marker once its door is unlocked.
- **Quick Unmark All Shortcut:** Hotkey to clear all active markers.
- **Toggle HUD Visibility Shortcut:** Hotkey to temporarily hide/show markers without clearing them.

### 2. Appearance
- **Show 2D Lock Icons (Key / Card / Safe):** Enable custom 2D icons and per-type colors.
- **Icon Size (Pixels):** Adjust the size of the 2D icons (`12px` – `28px`).
- **Key / Keycard / Safe / Distance Colors:** Full RGBA color pickers for every element.
- **Font Size & Text Shadow Outline:** Customize text size and drop-shadow readability.
- **Show Dark Background & Opacity:** Toggle and adjust the dark badge behind markers.
- **Vertical Offset & Car Trunk / Safe Height Boost:** Fine-tune marker height on doors and low containers.

### 3. Behavior & Distance
- **Hide Closer Than / Max Distance:** Control minimum and maximum visibility range (`0m` – `1500m`).
- **Dynamic Distance Scaling:** Smoothly scales text down at long distances.
- **Prevent Overlapping Labels:** Stacks overlapping markers cleanly.
- **Show Key Name / Show Distance:** Toggle individual text elements.
- **Show Floor Indicator (`▲`/`▼`) & Height Threshold:** Configure elevation arrows.
- **Show Off-Screen Edge Arrows & Padding:** Configure directional edge indicators.
- **Compact Mode & Require ADS For Name:** Reveal key names only when looking or aiming near them.
- **Fade Behind Walls & Occluded Opacity:** Dim markers obstructed by geometry.

---

## Building from Source

1. Clone this repository.
2. Open `src/KeyMarker.csproj` and update the `<HintPath>` references to point to your SPT `BepInEx\core` and `BepInEx\interop` assemblies.
3. Build in **Release** mode (`dotnet build -c Release`).
