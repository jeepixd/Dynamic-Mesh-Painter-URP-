# Dynamic Mesh Painter (URP)

Package documentation for `Assets/DynamicMeshPainter/` (aligned with committed `main` at `5120431`). For repository-wide setup, downloads, and full technical notes, see the [root README](../../README.md).

[![Unity](https://img.shields.io/badge/Unity-6000.3.24f1-blue.svg)](https://unity.com/)
[![URP](https://img.shields.io/badge/URP-17.3.0-orange.svg)](https://unity.com/srp/Universal-Render-Pipeline)
[![CHANGELOG](https://img.shields.io/badge/CHANGELOG-1.2.0-green.svg)](CHANGELOG.md)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](../../LICENSE)

> **Version note:** `CHANGELOG.md` and `RuntimeMeshPainterEditor.cs` report version `1.2.0`, while later commits on `main` added the UI controller/builder, `NGOPaintNetworkAdapter`, `IPaintNetworkAdapter`, `PaintStrokeData`, `StarterPackGenerator`, and automated tests without a new changelog entry. The separate archived `DynamicMeshPainter_v1.0.unitypackage` release (`2026-08-12`, commit `905ae3f`) contains only the 9 original v1.0 files.

## Table of Contents

1. [Overview](#overview)
2. [Key Features](#key-features)
3. [Requirements](#requirements)
4. [Quick Start Guide](#quick-start-guide)
5. [Custom Setup](#custom-setup)
6. [Brush Settings](#brush-settings)
7. [Undo / Redo System](#undo--redo-system)
8. [Save / Load System](#save--load-system)
9. [Eraser and Flood Fill](#eraser-and-flood-fill)
10. [Custom Brush Shapes and Decals](#custom-brush-shapes-and-decals)
11. [Color Picker / Eyedropper](#color-picker--eyedropper)
12. [Events API](#events-api)
13. [Keyboard Shortcuts](#keyboard-shortcuts)
14. [API Reference](#api-reference)
15. [File Structure](#file-structure)
16. [License and Third-Party Notices](#license-and-third-party-notices)
17. [Support and Contact](#support-and-contact)

---

## Overview

Dynamic Mesh Painter (URP) paints brush stamps, decals, and bucket fills directly into GPU-resident `RenderTexture` canvases bound to a target material texture property (default `_BaseMap`).

It supports:

- **`UV2D` (default)**: Fast 2D UV-space blitting via `Jeevsan/PaintBrush`.
- **`Project3D`**: Mesh-rasterized 3D spherical distance brushing and oriented bounding box (OBB) decal stamping via `Jeevsan/PaintBrush3D`, eliminating UV seam clipping and gutter bleed.

Related package docs:

- [CHANGELOG.md](CHANGELOG.md) - version history up to `[1.2.0] - 2026-10-09`.
- [UI_INTEGRATION_GUIDE.md](UI_INTEGRATION_GUIDE.md) - UI wiring guide (note: predates `PaintingUIController` updates on `5120431` and recommends obsolete `FindObjectOfType`).
- [Documentation.pdf](Documentation.pdf) - legacy PDF reference.

---

## Key Features

- **GPU Painting Pipeline**: `Jeevsan/PaintBrush` (`UV2D`), `Jeevsan/PaintBrush3D` (`Project3D`), and `Jeevsan/FloodFill` (3-pass ping-pong dilation capped at `64..256` iterations).
- **Skinned Mesh Raycasting**: `SkinnedMeshRaycaster` dispatches `SkinnedMeshRaycast.compute` against deformed vertex buffers with `MeshTopologyCache`. Note: raycasting performs synchronous buffer readback (`GetData`), and `Project3D` drawing calls `SkinnedMeshRenderer.BakeMesh` once per frame (cached per frame).
- **Command-Replay Undo / Redo**: `PaintCanvasHistory` stores lightweight `PaintCommand` structs (`Stamp2D`, `Stamp3D`, `Fill`, `Clear`) replayed over a single baked `_baseLayer` `RenderTexture`. 3D commands store local coordinates for transform-invariant replay.
- **Optional Multiplayer (NGO)**: `Jeevsan.DynamicMeshPainter.Netcode` (enabled via `DMP_NETCODE_SUPPORT` when `com.unity.netcode.gameobjects >= 1.0.0`) provides `NetworkMeshPainter` (live 2D/3D stroke events plus chunked PNG late-join sync) and `NGOPaintNetworkAdapter` (21-byte `PaintStrokeData` 2D stroke replication).
- **Save / Load System**: Export canvases to PNG or JPG files, load images from disk, or persist Base64 PNG strings in `PlayerPrefs`.
- **Eraser and Flood Fill**: `BrushMode.Erase` restores `canvasBaseColor`; `BrushMode.Fill` executes GPU flood fill (in `UV2D` mode via `StandalonePaintController`, or directly via `FloodFillAtUV`).
- **Custom Brushes and Stickers**: Procedural circle fallback, alpha mask brush textures, rotated 2D UV decals (`PaintDecalAtUV`), and 3D OBB stickers (`StampSticker3D`).
- **Eyedropper / Color Picker**: `PaintColorPicker.PickColor` (full canvas readback) and `PickColorFast` (1x1 pixel readback).
- **uGUI Controller**: `PaintingUIController` connects tool buttons (paint, erase, pick, fill, undo, redo, clear), projection toggle (`UV2D` / `Project3D`), brush size slider, and generated HSV color picker.
- **Events API**: 7 C# events on `RuntimeMeshPainter` (`OnStrokeBegin`, `OnStrokeEnd`, `OnPaintStamp`, `OnPaintStamp3D`, `OnCanvasCleared`, `OnUndo`, `OnRedo`).
- **Editor Tooling**: 1-Click Setup wizard, UV diagnostics, custom inspectors, UI prefab generator, and starter pack generator (5 brushes, 5 stickers).
- **Assembly Isolation**: Split into `Jeevsan.DynamicMeshPainter`, `.Editor`, `.Netcode`, and `.Tests`.

---

## Requirements

| Requirement | Specification | Notes |
|---|---|---|
| **Unity Version** | Tested on `6000.3.24f1 (4e7b9b5b6244)` | `Editor/PaintingUIBuilder.cs` uses `Color.darkGray` (Unity 6 API; incompatible with Unity 2022.3 LTS). |
| **Render Pipeline** | URP (`17.3.0`) | Shaders include `Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl`. Not compatible with Built-in RP or HDRP. |
| **Input Handling** | Legacy Input Manager (`UnityEngine.Input`) | Committed `main` uses `UnityEngine.Input`. Project `activeInputHandler` is `2` (Both). |
| **UI Dependency** | `UnityEngine.UI` (`com.unity.ugui: 2.0.0`) | `Demo/PaintDemo.unity` also uses `TMPro.TextMeshProUGUI` (bundled with `com.unity.ugui` 2.0.0 in Unity 6). |
| **Netcode (Optional)** | `com.unity.netcode.gameobjects >= 1.0.0` | Tested on `2.13.2`; automatically defines `DMP_NETCODE_SUPPORT`. |
| **Mesh UV Mapping** | UV Channel 0 (`UV0`) | Non-overlapping UVs avoid mirrored strokes in `UV2D` mode. |
| **Physics Collider** | `MeshCollider` for static meshes; primitive collider allowed for skinned meshes | `SkinnedMeshRenderer` raycasts use `SkinnedMeshRaycast.compute` when assigned on `StandalonePaintController`. |
| **Material / Shader** | URP shader exposing `_BaseMap` (or `_MainTex`) | Assign the three shaders on `RuntimeMeshPainter` or add them to Always Included Shaders for player builds. |

---

## Quick Start Guide

1. Open `Assets/DynamicMeshPainter/Demo/PaintDemo.unity` in Unity.
2. Confirm **Project Settings > Player > Other Settings > Active Input Handling** allows the Legacy Input Manager (`Input Manager (Old)` or `Both`).
3. Press **Play** and left-click/drag (or touch) across the paintable surfaces.
4. Try the shortcuts listed in [Keyboard Shortcuts](#keyboard-shortcuts).

---

## Custom Setup

1. Select a GameObject with a `MeshRenderer` or `SkinnedMeshRenderer`.
2. Add **`RuntimeMeshPainter`**. It enforces `[RequireComponent(typeof(Renderer))]` only (it does not add `MeshCollider` automatically).
3. Click **1-Click Setup Paintable Mesh** in the Inspector (or run **GameObject > Dynamic Mesh Painter > Convert Selected to Paintable Mesh**):
   - Adds and configures a `MeshCollider` if the object uses a `MeshRenderer`.
   - Links `Jeevsan/PaintBrush`, `Jeevsan/PaintBrush3D`, and `Jeevsan/FloodFill`.
   - Detects `_BaseMap` (falling back to `_MainTex`).
4. For animated `SkinnedMeshRenderer` characters, ensure a collider exists on the hierarchy and assign `Shaders/SkinnedMeshRaycast.compute` to `StandalonePaintController.skinnedMeshRaycastShader`.
5. Add **`StandalonePaintController`** to an empty GameObject or camera and optionally assign a `PaintBrushSettings` asset.

Note: On committed `main`, `StandalonePaintController` does not call `EventSystem.current.IsPointerOverGameObject()`, so UI click blocking should be handled externally if UI panels overlap paintable meshes.

### Custom Input Script Example (`main`)

```csharp
using UnityEngine;
using Jeevsan.DynamicMeshPainter;

public class CustomPainterInput : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    private RuntimeMeshPainter _currentPainter;

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            if (Physics.Raycast(playerCamera.ScreenPointToRay(Input.mousePosition), out RaycastHit hit))
            {
                _currentPainter = hit.collider.GetComponentInParent<RuntimeMeshPainter>();
                if (_currentPainter != null)
                {
                    _currentPainter.BeginStroke();
                    _currentPainter.BrushColor = Color.cyan;
                    _currentPainter.BrushSize = 0.05f;
                    _currentPainter.PaintAtUV(hit.textureCoord);
                }
            }
        }
        else if (Input.GetMouseButton(0) && _currentPainter != null)
        {
            if (Physics.Raycast(playerCamera.ScreenPointToRay(Input.mousePosition), out RaycastHit hit) &&
                hit.collider.GetComponentInParent<RuntimeMeshPainter>() == _currentPainter)
            {
                _currentPainter.PaintAtUV(hit.textureCoord);
            }
        }
        else if (Input.GetMouseButtonUp(0) && _currentPainter != null)
        {
            _currentPainter.EndStroke();
            _currentPainter = null;
        }
    }
}
```

---

## Brush Settings

Create a preset asset via **Assets > Create > Jeevsan > DynamicMeshPainter > PaintBrushSettings**.

| Field | Type | Description |
|---|---|---|
| `ColorPalette` | `Color[]` | Palette cycled via `Tab` / `Shift + Tab`. |
| `BrushSizePresets` | `float[]` | UV-space radii cycled via `]` / `[`. (Note: `PaintBrushSettingsEditor.cs` line 55 currently queries `"SizePresets"` instead of `"BrushSizePresets"`, hiding this section in the custom Inspector.) |
| `DefaultHardness` | `float` (`0..1`) | Initial edge hardness (`0` = soft, `1` = hard). |
| `DefaultOpacity` | `float` (`0..1`) | Initial opacity (`0` = transparent, `1` = opaque). |
| `BrushTextures` | `Texture2D[]` | Optional stamp masks cycled via `B` (tooltip text incorrectly mentions `Shift+]`/`Shift+[`). |

Direct runtime configuration:

```csharp
painter.ProjectionMode   = PaintProjectionMode.Project3D;
painter.BrushRadius3D    = 0.15f;
painter.BrushColor       = Color.magenta;
painter.BrushSize        = 0.06f;
painter.BrushHardness    = 0.95f;
painter.BrushOpacity     = 0.85f;
painter.BrushTexture     = myTexture; // null for procedural circle
painter.CurrentBrushMode = BrushMode.Paint;
```

---

## Undo / Redo System

`PaintCanvasHistory` stores recorded `PaintCommand` structs (`Stamp2D`, `Stamp3D`, `Fill`, `Clear`) and replays them over a single `_baseLayer` `RenderTexture`. When the stroke count exceeds `maxUndoSteps` (Inspector range `5..50`, default `20`; constructor clamps `Mathf.Max(2, maxSteps)`), the oldest stroke is baked into `_baseLayer`.

- `Stamp3D` commands store local-space position and normal so strokes replay accurately on moved or rotated objects.
- On committed `main`, `PaintDecalAtUV` and `StampSticker3D` are not recorded as dedicated command types in `PaintCanvasHistory`, and `Clear()` clears to `canvasBaseColor` rather than re-blitting `startingTexture`.

```csharp
if (painter.CanUndo) painter.Undo();
if (painter.CanRedo) painter.Redo();

int undoCount = painter.UndoStepsAvailable;
int redoCount = painter.RedoStepsAvailable;
```

---

## Save / Load System

`PaintCanvasSaver` provides static persistence helpers:

```csharp
using Jeevsan.DynamicMeshPainter;

string pngPath = PaintCanvasSaver.GetDefaultSavePath("painting_01", "png");
PaintCanvasSaver.SaveToPNG(painter, pngPath);

string jpgPath = PaintCanvasSaver.GetDefaultSavePath("artwork", "jpg");
PaintCanvasSaver.SaveToJPG(painter, jpgPath, quality: 85);

PaintCanvasSaver.LoadFromFile(painter, pngPath);

const string saveKey = "PlayerSlot_1_Painting";
PaintCanvasSaver.SaveToPlayerPrefs(painter, saveKey);
if (PaintCanvasSaver.HasSavedData(saveKey))
{
    PaintCanvasSaver.LoadFromPlayerPrefs(painter, saveKey);
}
PaintCanvasSaver.DeleteSavedData(saveKey);
```

---

## Eraser and Flood Fill

- **Eraser (`E`)**: Restores `canvasBaseColor` using active brush parameters.
  ```csharp
  painter.CurrentBrushMode = BrushMode.Erase;
  painter.PaintAtUV(uvCoord);
  // Or without mutating CurrentBrushMode:
  painter.EraseAtUV(uvCoord);
  ```
- **Flood Fill (`F`)**: Runs the 3-pass `Jeevsan/FloodFill` shader (capped at `64..256` ping-pong iterations). Calls `PaintColorPicker.PickColorFast` to sample the seed color synchronously.
  ```csharp
  painter.FloodFillAtUV(uvCoord, Color.blue);
  ```
  Note: On committed `main`, `StandalonePaintController` routes `Project3D` before checking `BrushMode.Fill`, and `PaintAt3D` returns early on `BrushMode.Fill`. Use `UV2D` mode or call `FloodFillAtUV` directly.

---

## Custom Brush Shapes and Decals

1. Import grayscale/alpha textures with **Wrap Mode: Clamp** and **Filter Mode: Bilinear**.
2. Assign `painter.BrushTexture = myBrushTex;` (or `null` for the procedural circle).
3. For oriented decals:
   - 2D UV decal: `painter.PaintDecalAtUV(uv, decal, rotationDegrees, size, opacity);`
   - 3D OBB sticker: `painter.StampSticker3D(decal, worldPoint, worldNormal, upDirection, size, tint, opacity);`
   - Controller routing: `controller.StampStickerAtScreen(screenPos, decal, rotationDegrees, size, opacity);`

Use **Dynamic Mesh Painter > Generate Starter Asset Pack** to regenerate the 5 brush masks and 5 stickers under `Textures/`. (The generator also runs on `[InitializeOnLoad]` if `Brush_SoftAirbrush.png` is missing.)

---

## Color Picker / Eyedropper

Press **`I`** in `StandalonePaintController` to sample a pixel on the next click and automatically exit eyedropper mode, or call `PaintColorPicker` directly:

```csharp
Color fastSample = PaintColorPicker.PickColorFast(painter.Canvas, uv); // 1x1 ReadPixels
Color fullSample = PaintColorPicker.PickColor(painter, uv);              // full canvas readback
```

Both methods perform synchronous GPU readbacks and should not be called every frame.

---

## Events API

`RuntimeMeshPainter` exposes 7 C# events:

- `OnStrokeBegin(RuntimeMeshPainter)`
- `OnStrokeEnd(RuntimeMeshPainter)`
- `OnPaintStamp(RuntimeMeshPainter, Vector2)` (note: on `main`, `PaintAt3D` and `StampSticker3D` also invoke this with `Vector2.zero`)
- `OnPaintStamp3D(RuntimeMeshPainter, Vector3, Vector3)`
- `OnCanvasCleared(RuntimeMeshPainter)`
- `OnUndo(RuntimeMeshPainter)`
- `OnRedo(RuntimeMeshPainter)`

---

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `LMB` / Touch | Paint / Stamp |
| `E` | Toggle Eraser mode |
| `F` | Toggle Bucket Fill mode (`UV2D` mode on `main`) |
| `I` | Toggle Eyedropper mode |
| `B` | Cycle brush texture |
| `U` | Undo last stroke |
| `R` | Redo last undone stroke |
| `Tab` | Next palette color |
| `Shift + Tab` | Previous palette color |
| `]` | Next brush size preset |
| `[` | Previous brush size preset |
| `X` | Clear all `RuntimeMeshPainter` instances in scene |

---

## API Reference

### `RuntimeMeshPainter` (`Jeevsan.DynamicMeshPainter`)

- **Properties**: `ProjectionMode`, `BrushRadius3D`, `BrushColor`, `BrushSize`, `BrushHardness`, `BrushOpacity`, `BrushTexture`, `CurrentBrushMode`, `Canvas`, `CanvasWidth`, `CanvasHeight`, `CanvasBaseColor`, `StartingTexture`, `CanUndo`, `CanRedo`, `UndoStepsAvailable`, `RedoStepsAvailable`.
- **Methods**: `BeginStroke()`, `EndStroke()`, `PaintAtScreen(Vector2)`, `PaintLineScreen(Vector2, Vector2, int = 10)`, `PaintAtUV(Vector2)`, `PaintAtUV(Vector2, Color, float, float, BrushMode)`, `FloodFillAtUV(Vector2, Color)`, `EraseAtUV(Vector2)`, `PaintDecalAtUV(Vector2, Texture2D, float, float, float)`, `PaintAt3D(Vector3, Vector3)`, `PaintAt3D(Vector3, Vector3, Color, float, float, BrushMode = BrushMode.Draw)`, `StampSticker3D(Texture2D, Vector3, Vector3, Vector3, Vector3, Color? = null, float = 1f)`, `StampSticker3D(..., float size, ...)`, `GetTargetMesh()`, `GetTargetMeshForDraw(out Matrix4x4)`, `SaveSnapshot()` (obsolete no-op), `Undo()`, `Redo()`, `ReplayStrokeOnTarget(PaintStroke, RenderTexture)`, `Clear()`, `ResetHistoryToBase()`, `ClearCanvas(Color)`, `ReadbackCanvas()`.

### `StandalonePaintController` (`Jeevsan.DynamicMeshPainter`)

- **Properties**: `PaintCamera`, `ProjectionMode`, `ActiveBrushRadius3D`, `ActiveColor`, `ActiveSize`, `CurrentMode`, `ActiveHardness`, `ActiveOpacity`, `ActiveBrushTexture`, `LastPaintedCanvas`.
- **Methods**: `SetProjectionMode(PaintProjectionMode)`, `RaycastPaintSurface(Vector2)` -> `PaintHitResult`, `StampStickerAtScreen(Vector2, Texture2D, float = 0f, float = 0.1f, float = 1f)`, `StampSticker(PaintHitResult, Texture2D, float = 0f, float = 0.1f, float = 1f)`, `CycleColor(int)`, `CycleSize(int)`, `CycleBrushTexture(int)`, `SetColor(Color)`, `SetBrushSize(float)`, `SetBrushMode(BrushMode)`, `EnableEyedropper()`, `ClearActivePainters()`.

### `PaintBrushSettings` (`Jeevsan.DynamicMeshPainter`)

- `ColorPalette`, `BrushSizePresets`, `DefaultHardness`, `DefaultOpacity`, `BrushTextures`, `GetColorByIndex(int)`, `GetSizeByIndex(int)`, `GetBrushTextureByIndex(int)`, `ColorCount`, `SizePresetCount`, `BrushTextureCount`.

### `PaintCanvasHistory` (`Jeevsan.DynamicMeshPainter`)

- `CanUndo`, `CanRedo`, `UndoStepsAvailable`, `RedoStepsAvailable`, `RecordCommand(PaintCommand)`, `BeginStroke()`, `EndStroke()`, `Undo(RenderTexture)`, `Redo(RenderTexture)`, `Clear()`, `Dispose()`.

### `PaintCanvasSaver` and `PaintColorPicker` (`Jeevsan.DynamicMeshPainter`)

- `PaintCanvasSaver`: `SaveToPNG`, `SaveToJPG`, `LoadFromFile`, `SaveToPlayerPrefs`, `LoadFromPlayerPrefs`, `HasSavedData`, `DeleteSavedData`, `GetDefaultSavePath`.
- `PaintColorPicker`: `PickColor`, `PickColorFast`.

### `SkinnedMeshRaycaster` (`Jeevsan.DynamicMeshPainter`)

- `Raycast(SkinnedMeshRenderer, Ray, ComputeShader)` -> `SkinnedRaycastHit`, `Cleanup()`.

### `PaintingUIController` (`Jeevsan.DynamicMeshPainter.UI`)

- **Fields**: `paintController`, `btnPaint`, `btnErase`, `btnPick`, `btnFill`, `btnUndo`, `btnRedo`, `btnClearAll`, `btnToggleProjection`, `sliderBrushSize`, `colorPickerImage`, `colorPreview`, `colorPickerTexture`, `uv2dSprite`, `project3dSprite`.
- **Public methods**: `OnClick_Undo()`, `OnClick_Redo()`, `OnClick_Clear()` (clears `LastPaintedCanvas`), `OnColorPickerPointerDown(BaseEventData)`, `OnColorPickerDrag(BaseEventData)`.

### Networking

- `IPaintNetworkAdapter` (`Jeevsan.DynamicMeshPainter.Networking`): `IsConnected`, `IsServer`, `IsClient`, `SendStroke(Vector2, Color, float, float, BrushMode)`, `OnRemoteStrokeReceived`.
- `NGOPaintNetworkAdapter` (`Jeevsan.DynamicMeshPainter.Networking`, `#if DMP_NETCODE_SUPPORT`): `TargetPainter`, `PredictLocally`, `MaxAllowedBrushSize`, `IsConnected`, `NetworkManager`, `IsServer`, `IsClient`, `OnRemoteStrokeReceived`, `SendStroke` (2 overloads).
- `NetworkMeshPainter` (`Jeevsan.DynamicMeshPainter`, `#if DMP_NETCODE_SUPPORT`): `OnLateJoinSyncCompleted`, `SendPaint2D`, `SendPaint3D`, `SendClear`, `SendUndo`, `SendRedo`.
- `PaintStrokeData` (`Jeevsan.DynamicMeshPainter.Networking`, `#if DMP_NETCODE_SUPPORT`): 21-byte `INetworkSerializable` / `IEquatable<PaintStrokeData>` (`UV`, `Color`, `Size`, `Hardness`, `Mode` valid `0..2`; finite out-of-bounds UVs accepted).

### Shaders and Compute Shader

- `Jeevsan/PaintBrush` (`Shaders/PaintBrush.shader`)
- `Jeevsan/PaintBrush3D` (`Shaders/PaintBrush3D.shader`, passes `SphericalBrush3D`, `DecalStamp3D`)
- `Jeevsan/FloodFill` (`Shaders/FloodFill.shader`, passes `InitSeed`, `PingPongMask`, `ApplyMask`)
- `Shaders/SkinnedMeshRaycast.compute` (kernel `RaycastMesh`)

Note: `Editor/PaintingUIBuilder.cs` uses namespace `Jeevsan.DynamicMeshPainter.EditorScripts` (the other 4 editor scripts use `Jeevsan.DynamicMeshPainter.Editor`). `Jeevsan.DynamicMeshPainter.Tests.asmdef` currently omits `DMP_NETCODE_SUPPORT` from `defineConstraints`, so projects without Netcode for GameObjects should exclude `Tests/`.

---

## File Structure

```text
Assets/DynamicMeshPainter/
|-- CHANGELOG.md
|-- Documentation.pdf
|-- Jeevsan.DynamicMeshPainter.asmdef
|-- README.md
|-- UI_INTEGRATION_GUIDE.md
|-- Demo/
|   |-- DemoPaintBrushSettings.asset
|   |-- PaintDemo.unity
|   |-- Models/
|   |   |-- Model.fbx
|   |   |-- Paladin WProp J Nordstrom.fbx
|   |   `-- X Bot.fbx
|   `-- Prefabs/
|       `-- PaintableCharacter.prefab
|-- Editor/
|   |-- Jeevsan.DynamicMeshPainter.Editor.asmdef
|   |-- PaintBrushSettingsEditor.cs
|   |-- PaintingUIBuilder.cs
|   |-- RuntimeMeshPainterEditor.cs
|   |-- StandalonePaintControllerEditor.cs
|   `-- StarterPackGenerator.cs
|-- Integrations/
|   `-- Netcode/
|       |-- Jeevsan.DynamicMeshPainter.Netcode.asmdef
|       |-- NGOPaintNetworkAdapter.cs
|       |-- NetworkMeshPainter.cs
|       `-- PaintStrokeData.cs
|-- Materials/
|   |-- green 1.mat
|   |-- green.mat
|   `-- red.mat
|-- Prefabs/
|   `-- PaintingUI.prefab
|-- Scripts/
|   |-- Networking/
|   |   `-- IPaintNetworkAdapter.cs
|   |-- UI/
|   |   `-- PaintingUIController.cs
|   |-- PaintBrushSettings.cs
|   |-- PaintCanvasHistory.cs
|   |-- PaintCanvasSaver.cs
|   |-- PaintColorPicker.cs
|   |-- RuntimeMeshPainter.cs
|   |-- SkinnedMeshRaycaster.cs
|   `-- StandalonePaintController.cs
|-- Shaders/
|   |-- FloodFill.shader
|   |-- PaintBrush.shader
|   |-- PaintBrush3D.shader
|   `-- SkinnedMeshRaycast.compute
|-- Tests/
|   |-- Jeevsan.DynamicMeshPainter.Tests.asmdef
|   |-- FloodFillBugCheck.cs
|   |-- FloodFillTests.cs
|   |-- MultiplayerSyncTests.cs
|   |-- PaintStrokeStressTests.cs
|   `-- SeamCrossingTests.cs
`-- Textures/
    |-- Brushes/
    |   |-- Brush_ChalkRough.png
    |   |-- Brush_Grunge.png
    |   |-- Brush_Grunge 1.png
    |   |-- Brush_PaintSplatter.png
    |   |-- Brush_PaintSplatter 1.png
    |   |-- Brush_Scratches.png
    |   `-- Brush_SoftAirbrush.png
    `-- Stickers/
        |-- Sticker_Hazard.png
        |-- Sticker_InkSplash.png
        |-- Sticker_Smiley.png
        |-- Sticker_Star.png
        `-- Sticker_TargetCrosshair.png
```

---

## License and Third-Party Notices

Dynamic Mesh Painter code, shaders, editor tools, tests, documentation, and procedurally generated starter textures are licensed under the **MIT License** - see [../../LICENSE](../../LICENSE) (`Copyright (c) 2026 Jeevsan Shrestha`).

The following demo models are excluded from the MIT License grant:

- `Demo/Models/Paladin WProp J Nordstrom.fbx` and `Demo/Models/X Bot.fbx` (contain Adobe Mixamo metadata; governed by Adobe Mixamo terms).
- `Demo/Models/Model.fbx` (exported from Blender; verify separate provenance/licensing before redistributing outside this demo).

External project directories outside `Assets/DynamicMeshPainter/` (`Assets/Assets Store/` and `Packages/com.unity.asset-store-tools/`) are also excluded from the MIT License.

---

## Support and Contact

- **Issues and feedback**: [GitHub Issues](https://github.com/jeepixd/Dynamic-Mesh-Painter-URP-/issues)
- **Developer**: Jeevsan Shrestha
- **Email**: [jeevsanshrestha.dev@gmail.com](mailto:jeevsanshrestha.dev@gmail.com)
