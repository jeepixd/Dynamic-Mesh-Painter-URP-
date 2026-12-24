# Dynamic Mesh Painter (URP)

GPU-accelerated runtime 3D surface painting package for Unity's Universal Render Pipeline (URP).

[![Unity](https://img.shields.io/badge/Unity-6000.3.24f1-blue.svg)](https://unity.com/)
[![URP](https://img.shields.io/badge/URP-17.3.0-orange.svg)](https://unity.com/srp/Universal-Render-Pipeline)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Release](https://img.shields.io/badge/Release-v1.0-lightgrey.svg)](https://github.com/jeepixd/Dynamic-Mesh-Painter-URP-/releases/tag/v1.0)

## Table of Contents

1. [Overview](#overview)
2. [Key Features](#key-features)
3. [Requirements and Compatibility](#requirements-and-compatibility)
4. [Installation](#installation)
5. [Quick Start and Custom Setup](#quick-start-and-custom-setup)
6. [Controls and Keyboard Shortcuts](#controls-and-keyboard-shortcuts)
7. [Architecture and Public API Reference](#architecture-and-public-api-reference)
8. [Optional Multiplayer Setup (NGO)](#optional-multiplayer-setup-ngo)
9. [Package and Repository Structure](#package-and-repository-structure)
10. [Known Limitations and Technical Notes](#known-limitations-and-technical-notes)
11. [Contributing and Testing](#contributing-and-testing)
12. [License and Third-Party Notices](#license-and-third-party-notices)
13. [Support and Contact](#support-and-contact)

---

## Overview

Dynamic Mesh Painter (URP) renders brush strokes, decals, and bucket fills directly into GPU-resident `RenderTexture` canvases bound to a material texture property (default `_BaseMap`).

It supports two projection modes:

- **`UV2D` (default)**: Blits brush stamps and decals in 2D UV coordinate space using `Jeevsan/PaintBrush`.
- **`Project3D`**: Rasterizes the mesh into UV space while evaluating world-space spherical distance (`SphericalBrush3D` pass) or oriented bounding box decal projection (`DecalStamp3D` pass) using `Jeevsan/PaintBrush3D`, allowing strokes and stickers to cross UV seams without UV gutter bleed.

For animated `SkinnedMeshRenderer` targets, `SkinnedMeshRaycaster` dispatches a compute shader (`SkinnedMeshRaycast.compute`) to intersect rays against deformed vertex buffers, while `PaintCanvasHistory` stores lightweight `PaintCommand` lists for stroke-replay undo and redo instead of one `RenderTexture` per undo step.

This README documents the committed `main` branch (`5120431`). Package-level docs are located at [Assets/DynamicMeshPainter/README.md](Assets/DynamicMeshPainter/README.md), [CHANGELOG.md](Assets/DynamicMeshPainter/CHANGELOG.md), [UI_INTEGRATION_GUIDE.md](Assets/DynamicMeshPainter/UI_INTEGRATION_GUIDE.md), and [Documentation.pdf](Assets/DynamicMeshPainter/Documentation.pdf).

---

## Key Features

- **GPU-Accelerated Painting (`UV2D` and `Project3D`)**: Fullscreen UV blit shader (`Jeevsan/PaintBrush`) and 3D mesh-rasterization decal shader (`Jeevsan/PaintBrush3D`).
- **Animated Skinned Mesh Raycasting**: Compute shader ray-triangle intersection (`SkinnedMeshRaycast.compute`) with `MeshTopologyCache` so skinned meshes can use primitive colliders instead of a `MeshCollider`.
- **Command-Replay Undo / Redo**: `PaintCanvasHistory` records `PaintCommand` structs (`Stamp2D`, `Stamp3D`, `Fill`, `Clear`) on top of a single baked `_baseLayer` `RenderTexture`. 3D stamps record local-space coordinates for transform-invariant replay.
- **Flood Fill (Bucket Fill)**: GPU ping-pong dilation shader (`Jeevsan/FloodFill`) with iterations clamped to `64..256` to reduce GPU watchdog/TDR risk.
- **Procedural and Texture Brushes / Decals**: Procedural feathered circle fallback, custom brush alpha masks, 2D rotated UV decals (`PaintDecalAtUV`), and 3D OBB stickers (`StampSticker3D`). Includes an Editor starter pack generator (`5` brushes and `5` stickers).
- **Eraser Mode**: Restores `canvasBaseColor` using the active brush size, hardness, and projection mode.
- **Eyedropper / Color Picker**: `PaintColorPicker.PickColor` (full readback) and `PickColorFast` (1x1 readback).
- **Save / Load Persistence**: `PaintCanvasSaver` exports PNG/JPG files, loads image files from disk, and saves/loads Base64 PNG strings in `PlayerPrefs`.
- **uGUI Integration**: `PaintingUIController` wires paint, erase, eyedropper, fill, undo, redo, clear, brush-size slider, procedural HSV color picker, color preview, and `UV2D` / `Project3D` projection toggle button with sprite swapping.
- **Optional Netcode for GameObjects (NGO)**: Dedicated `Jeevsan.DynamicMeshPainter.Netcode` assembly gated by `DMP_NETCODE_SUPPORT` (`com.unity.netcode.gameobjects >= 1.0.0`), providing `NetworkMeshPainter` (live 2D/3D events plus chunked PNG late-join sync) and `NGOPaintNetworkAdapter` (21-byte `PaintStrokeData` 2D stroke sync with validation and prediction).
- **Events API**: 7 C# events on `RuntimeMeshPainter` (`OnStrokeBegin`, `OnStrokeEnd`, `OnPaintStamp`, `OnPaintStamp3D`, `OnCanvasCleared`, `OnUndo`, `OnRedo`).
- **Editor Tooling and NUnit Tests**: Custom Inspectors, 1-Click Setup wizard, UV diagnostics, UI prefab builder, and EditMode/PlayMode test suites under `Tests/`.

---

## Requirements and Compatibility

| Requirement | Project Baseline / Details |
|---|---|
| **Unity Editor** | Tested on **`6000.3.24f1 (4e7b9b5b6244)`**. (Older docs mention Unity 2022.3 LTS, but see `Color.darkGray` caveat in [Known Limitations](#known-limitations-and-technical-notes).) |
| **Render Pipeline** | **Universal Render Pipeline (URP) `17.3.0`** (`Core.hlsl`). Not compatible with Built-in RP or HDRP. |
| **Color Space** | Project is configured for **Linear** (`m_ActiveColorSpace: 1`). |
| **Input Handling** | Committed `main` uses **Legacy Input Manager (`UnityEngine.Input`)**. Project `activeInputHandler` is set to **`2` (Both)**. |
| **UI Dependency** | `UnityEngine.UI` (`com.unity.ugui: 2.0.0`). `Demo/PaintDemo.unity` also uses `TMPro.TextMeshProUGUI` (bundled with `com.unity.ugui` 2.0.0 in Unity 6). |
| **Netcode (Optional)** | `com.unity.netcode.gameobjects` >= `1.0.0` (tested on `2.13.2`) enables `DMP_NETCODE_SUPPORT`. |
| **Test Runner (Optional)** | `com.unity.test-framework` `1.6.0` (see `Tests.asmdef` Netcode caveat below). |
| **Mesh UV Mapping** | Valid **UV Channel 0 (`UV0`)** is required. Non-overlapping UVs prevent mirrored painting in `UV2D` mode. |
| **Colliders** | Static `MeshRenderer` objects require a `MeshCollider` to obtain `hit.textureCoord`. `SkinnedMeshRenderer` objects may use primitive colliders (for example `CapsuleCollider` or `BoxCollider`) when `StandalonePaintController.skinnedMeshRaycastShader` is assigned. |
| **Material Property** | Target material must expose a texture property (default `_BaseMap` for URP Lit / Simple Lit / Unlit; Editor 1-Click Setup falls back to `_MainTex` if present). |
| **Player Build Shaders** | `ProjectSettings/GraphicsSettings.asset` does **not** include `Jeevsan/*` shaders in `m_AlwaysIncludedShaders`. Assign the three shader fields directly on `RuntimeMeshPainter` (or use 1-Click Setup) or add them to Always Included Shaders before building a player. |

---

## Installation

### Option A: Legacy v1.0 `.unitypackage` Download (GitHub Releases)

- **Release page**: [v1.0 Release](https://github.com/jeepixd/Dynamic-Mesh-Painter-URP-/releases/tag/v1.0)
- **Direct download**: [DynamicMeshPainter_v1.0.unitypackage](https://github.com/jeepixd/Dynamic-Mesh-Painter-URP-/releases/download/v1.0/DynamicMeshPainter_v1.0.unitypackage)
- **File size**: `294,616` bytes
- **SHA-256**: `3075CD329EE42D90332D0926CD241286B8B44003E0FDD51EF215AFC758BA208F`
- **Build date / source tag**: Built `2026-08-12`, tagged at commit `905ae3f`

> **Important:** `DynamicMeshPainter_v1.0.unitypackage` is a **legacy v1.0 archive** containing only **9 core asset files** (`PaintBrush.shader`, `RuntimeMeshPainter.cs`, `StandalonePaintController.cs`, `PaintBrushSettings.cs`, `DemoPaintBrushSettings.asset`, `PaintDemo.unity`, `Model.fbx`, `PaintableCharacter.prefab`, and the v1.0 `README.md`).
>
> It does **not** include `.asmdef` files, Editor tools, Undo/Redo (`PaintCanvasHistory`), Save/Load (`PaintCanvasSaver`), Color Picker (`PaintColorPicker`), `Project3D` decal projection, Flood Fill, `SkinnedMeshRaycaster`, `PaintingUIController`/`PaintingUI.prefab`, Netcode multiplayer, automated tests, or starter brush/sticker textures. It also requires URP and the **Legacy Input Manager**.

To import the legacy package into a Unity URP project:

1. Download `DynamicMeshPainter_v1.0.unitypackage` from the release link above.
2. In Unity, select **Assets > Import Package > Custom Package...** and import the file.
3. Open `Assets/DynamicMeshPainter/Demo/PaintDemo.unity` and press **Play**.

### Option B: Latest Source from `main` (Recommended for Current Features)

UPM git URL installation (`?path=/Assets/DynamicMeshPainter`) is **not currently configured** because no `package.json` exists at the repository root or inside `Assets/DynamicMeshPainter/`.

To use the current `main` source:

1. Clone this repository or download the source archive from GitHub:
   ```sh
   git clone https://github.com/jeepixd/Dynamic-Mesh-Painter-URP-.git
   ```
2. Copy `Assets/DynamicMeshPainter/` into your Unity URP project's `Assets/` folder.
3. Ensure `com.unity.ugui` is installed (and ensure `activeInputHandler` allows the Legacy Input Manager: `0` or `2`).
4. If you do **not** have `com.unity.netcode.gameobjects` installed, remove or exclude `Assets/DynamicMeshPainter/Tests/` (see [Known Limitations](#known-limitations-and-technical-notes)).
5. Open `Assets/DynamicMeshPainter/Demo/PaintDemo.unity` and press **Play**.

---

## Quick Start and Custom Setup

### Demo Scene

1. Open `Assets/DynamicMeshPainter/Demo/PaintDemo.unity`.
2. Verify `activeInputHandler` is set to **Input Manager (Old)** (`0`) or **Both** (`2`) under **Project Settings > Player > Other Settings**.
3. Press **Play** and left-click/drag (or touch) on a paintable surface.

### Making a GameObject Paintable

1. Add `RuntimeMeshPainter` to a GameObject with a `MeshRenderer` or `SkinnedMeshRenderer` (`[RequireComponent(typeof(Renderer))]`; `MeshCollider` is not required by the attribute).
2. In the Inspector, click **1-Click Setup Paintable Mesh** (or run **GameObject > Dynamic Mesh Painter > Convert Selected to Paintable Mesh**):
   - Adds and assigns a `MeshCollider` for static `MeshRenderer` objects.
   - Auto-links `Jeevsan/PaintBrush`, `Jeevsan/PaintBrush3D`, and `Jeevsan/FloodFill`.
   - Sets `texturePropertyName` to `_BaseMap` (or `_MainTex` if `_BaseMap` is absent).
3. For animated `SkinnedMeshRenderer` characters, ensure a collider exists on the character hierarchy (a primitive collider such as `CapsuleCollider` is sufficient) and assign `Assets/DynamicMeshPainter/Shaders/SkinnedMeshRaycast.compute` to `StandalonePaintController.skinnedMeshRaycastShader`.
4. Add `StandalonePaintController` to a scene GameObject or camera and optionally assign a `PaintBrushSettings` asset created via **Assets > Create > Jeevsan > DynamicMeshPainter > PaintBrushSettings**.

### Minimal Programmatic Example (`main`)

```csharp
using UnityEngine;
using Jeevsan.DynamicMeshPainter;

public class CustomPainterInput : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    private RuntimeMeshPainter _activePainter;

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            if (Physics.Raycast(playerCamera.ScreenPointToRay(Input.mousePosition), out RaycastHit hit))
            {
                _activePainter = hit.collider.GetComponentInParent<RuntimeMeshPainter>();
                if (_activePainter != null)
                {
                    _activePainter.BeginStroke();
                    _activePainter.BrushColor = Color.cyan;
                    _activePainter.BrushSize = 0.05f;
                    _activePainter.PaintAtUV(hit.textureCoord);
                }
            }
        }
        else if (Input.GetMouseButton(0) && _activePainter != null)
        {
            if (Physics.Raycast(playerCamera.ScreenPointToRay(Input.mousePosition), out RaycastHit hit) &&
                hit.collider.GetComponentInParent<RuntimeMeshPainter>() == _activePainter)
            {
                _activePainter.PaintAtUV(hit.textureCoord);
            }
        }
        else if (Input.GetMouseButtonUp(0) && _activePainter != null)
        {
            _activePainter.EndStroke();
            _activePainter = null;
        }
    }
}
```

For `Project3D` strokes, call `_activePainter.PaintAt3D(hit.point, hit.normal)` or `_activePainter.PaintAt3D(worldPoint, worldNormal, color, radius, hardness, mode)`.

---

## Controls and Keyboard Shortcuts

Default bindings in `StandalonePaintController` on `main`:

| Input | Action |
|---|---|
| `LMB` / Touch | Paint / Stamp on the targeted surface |
| `E` | Toggle Eraser mode (`BrushMode.Erase` / `BrushMode.Paint`) |
| `F` | Toggle Bucket Fill mode (`BrushMode.Fill` / `BrushMode.Paint`; `UV2D` mode on `main`) |
| `I` | Toggle Eyedropper mode (samples surface color via `PickColorFast` and exits eyedropper) |
| `B` | Cycle brush shape texture from `PaintBrushSettings.BrushTextures` (plus procedural circle) |
| `U` | Undo last stroke on `LastPaintedCanvas` (avoids Unity Editor `Ctrl+Z` conflict) |
| `R` | Redo last undone stroke on `LastPaintedCanvas` (avoids Unity Editor `Ctrl+Y` conflict) |
| `Tab` | Next color in `PaintBrushSettings.ColorPalette` |
| `Shift + Tab` | Previous color in `PaintBrushSettings.ColorPalette` |
| `]` | Next brush size preset in `PaintBrushSettings.BrushSizePresets` |
| `[` | Previous brush size preset in `PaintBrushSettings.BrushSizePresets` |
| `X` | Clear all `RuntimeMeshPainter` instances in the active scene |

---

## Architecture and Public API Reference

### Assembly Definitions

| Assembly Definition | `rootNamespace` | References | Constraints / Version Defines |
|---|---|---|---|
| `Jeevsan.DynamicMeshPainter.asmdef` | `Jeevsan.DynamicMeshPainter` | `UnityEngine.UI` | None (`autoReferenced: true`) |
| `Editor/Jeevsan.DynamicMeshPainter.Editor.asmdef` | `Jeevsan.DynamicMeshPainter.Editor` | `Jeevsan.DynamicMeshPainter`, `UnityEngine.UI` | `includePlatforms: ["Editor"]` |
| `Integrations/Netcode/Jeevsan.DynamicMeshPainter.Netcode.asmdef` | `Jeevsan.DynamicMeshPainter.Networking` | `Jeevsan.DynamicMeshPainter`, `Unity.Netcode.Runtime` | `defineConstraints: ["DMP_NETCODE_SUPPORT"]` (`com.unity.netcode.gameobjects >= 1.0.0`) |
| `Tests/Jeevsan.DynamicMeshPainter.Tests.asmdef` | `Jeevsan.DynamicMeshPainter.Tests` | `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `Jeevsan.DynamicMeshPainter`, `Jeevsan.DynamicMeshPainter.Netcode`, `UnityEngine.UI`, `Unity.Netcode.Runtime`, `Unity.Networking.Transport`, `nunit.framework.dll` | `defineConstraints: ["UNITY_INCLUDE_TESTS"]`; `versionDefines`: `com.unity.netcode.gameobjects >= 1.0.0` -> `DMP_NETCODE_SUPPORT` |

### Enums

- `PaintProjectionMode` (`Jeevsan.DynamicMeshPainter`): `UV2D = 0`, `Project3D = 1`
- `BrushMode` (`Jeevsan.DynamicMeshPainter`): `Paint = 0`, `Draw = 0` (alias), `Erase = 1`, `Fill = 2`
- `PaintCommandType` (`Jeevsan.DynamicMeshPainter`): `Stamp2D`, `Stamp3D`, `Fill`, `Clear`

### Core Classes (`Jeevsan.DynamicMeshPainter`)

- **`RuntimeMeshPainter`** (`[RequireComponent(typeof(Renderer))]`, `partial class`):
  - **Properties**: `ProjectionMode`, `BrushRadius3D`, `BrushColor`, `BrushSize` (`0.005..0.4`), `BrushHardness` (`0..1`), `BrushOpacity` (`0..1`), `BrushTexture`, `CurrentBrushMode`, `Canvas`, `CanvasWidth`, `CanvasHeight`, `CanvasBaseColor`, `StartingTexture`, `CanUndo`, `CanRedo`, `UndoStepsAvailable`, `RedoStepsAvailable`.
  - **Events (7)**: `OnStrokeBegin(painter)`, `OnStrokeEnd(painter)`, `OnPaintStamp(painter, uv)`, `OnPaintStamp3D(painter, worldPoint, worldNormal)`, `OnCanvasCleared(painter)`, `OnUndo(painter)`, `OnRedo(painter)`.
  - **Methods**: `BeginStroke()`, `EndStroke()`, `PaintAtScreen(Vector2)`, `PaintLineScreen(Vector2, Vector2, int = 10)`, `PaintAtUV(Vector2)`, `PaintAtUV(Vector2, Color, float, float, BrushMode)`, `FloodFillAtUV(Vector2, Color)`, `EraseAtUV(Vector2)`, `PaintDecalAtUV(Vector2, Texture2D, float, float, float)`, `PaintAt3D(Vector3, Vector3)`, `PaintAt3D(Vector3, Vector3, Color, float, float, BrushMode = BrushMode.Draw)`, `StampSticker3D(Texture2D, Vector3, Vector3, Vector3, Vector3, Color? = null, float = 1f)`, `StampSticker3D(..., float size, ...)`, `GetTargetMesh()`, `GetTargetMeshForDraw(out Matrix4x4)`, `SaveSnapshot()` (obsolete no-op), `Undo()`, `Redo()`, `ReplayStrokeOnTarget(PaintStroke, RenderTexture)`, `Clear()`, `ResetHistoryToBase()`, `ClearCanvas(Color)`, `ReadbackCanvas()`.
- **`StandalonePaintController`**:
  - **Nested struct**: `PaintHitResult { isValid, painter, textureCoord, worldPoint, worldNormal }`.
  - **Properties**: `PaintCamera`, `ProjectionMode`, `ActiveBrushRadius3D`, `ActiveColor`, `ActiveSize`, `CurrentMode`, `ActiveHardness`, `ActiveOpacity`, `ActiveBrushTexture`, `LastPaintedCanvas`.
  - **Methods**: `SetProjectionMode(PaintProjectionMode)`, `RaycastPaintSurface(Vector2)`, `StampStickerAtScreen(Vector2, Texture2D, float = 0f, float = 0.1f, float = 1f)`, `StampSticker(PaintHitResult, Texture2D, float = 0f, float = 0.1f, float = 1f)`, `CycleColor(int)`, `CycleSize(int)`, `CycleBrushTexture(int)`, `SetColor(Color)`, `SetBrushSize(float)`, `SetBrushMode(BrushMode)`, `EnableEyedropper()`, `ClearActivePainters()`.
- **`PaintBrushSettings`** (`ScriptableObject`):
  - **Menu**: `Assets > Create > Jeevsan > DynamicMeshPainter > PaintBrushSettings`
  - **Fields**: `ColorPalette`, `BrushSizePresets`, `DefaultHardness`, `DefaultOpacity`, `BrushTextures`.
  - **Members**: `GetColorByIndex(int)`, `GetSizeByIndex(int)`, `GetBrushTextureByIndex(int)`, `ColorCount`, `SizePresetCount`, `BrushTextureCount`.
- **`PaintCanvasHistory`**:
  - **Constructor**: `PaintCanvasHistory(RuntimeMeshPainter painter, int width, int height, int maxSteps = 20)` (`maxSteps` clamped with `Mathf.Max(2, maxSteps)`).
  - **Members**: `CanUndo`, `CanRedo`, `UndoStepsAvailable`, `RedoStepsAvailable`, `RecordCommand(PaintCommand)`, `BeginStroke()`, `EndStroke()`, `Undo(RenderTexture)`, `Redo(RenderTexture)`, `Clear()`, `Dispose()`.
- **`PaintCanvasSaver`** (static): `SaveToPNG`, `SaveToJPG(quality = 75)`, `LoadFromFile`, `SaveToPlayerPrefs`, `LoadFromPlayerPrefs`, `HasSavedData`, `DeleteSavedData`, `GetDefaultSavePath`.
- **`PaintColorPicker`** (static): `PickColor(RuntimeMeshPainter, Vector2)`, `PickColorFast(RenderTexture, Vector2)`.
- **`SkinnedMeshRaycaster`** (static) + `SkinnedRaycastHit`: `Raycast(SkinnedMeshRenderer, Ray, ComputeShader)`, `Cleanup()` (auto-called on `Application.quitting` and `ExitingPlayMode`).

### UI Controller (`Jeevsan.DynamicMeshPainter.UI`)

- **`PaintingUIController`** (`Scripts/UI/PaintingUIController.cs`):
  - **Public fields**: `paintController`, `btnPaint`, `btnErase`, `btnPick`, `btnFill`, `btnUndo`, `btnRedo`, `btnClearAll`, `btnToggleProjection`, `sliderBrushSize`, `colorPickerImage`, `colorPreview`, `colorPickerTexture`, `uv2dSprite`, `project3dSprite`.
  - **Public methods**: `OnClick_Undo()`, `OnClick_Redo()`, `OnClick_Clear()`, `OnColorPickerPointerDown(BaseEventData)`, `OnColorPickerDrag(BaseEventData)`.
  - Note: `OnClick_Clear()` clears `paintController.LastPaintedCanvas` (a single canvas, despite the field name `btnClearAll`).

### Networking (`Jeevsan.DynamicMeshPainter.Networking` and `Jeevsan.DynamicMeshPainter`)

- **`IPaintNetworkAdapter`** (`Jeevsan.DynamicMeshPainter.Networking`, always compiled): `IsConnected`, `IsServer`, `IsClient`, `SendStroke(Vector2, Color, float, float, BrushMode)`, `OnRemoteStrokeReceived`.
- **`NGOPaintNetworkAdapter`** (`Jeevsan.DynamicMeshPainter.Networking`, `#if DMP_NETCODE_SUPPORT`): `[RequireComponent(typeof(NetworkObject))]`; properties `TargetPainter`, `PredictLocally`, `MaxAllowedBrushSize` (default `0.5f`), `IsConnected`, `NetworkManager`, `IsServer`, `IsClient`; event `OnRemoteStrokeReceived`; methods `SendStroke(Vector2, Color, float, float, BrushMode)` and `SendStroke(PaintStrokeData)`.
- **`NetworkMeshPainter`** (`Jeevsan.DynamicMeshPainter`, `#if DMP_NETCODE_SUPPORT`): `[RequireComponent(typeof(RuntimeMeshPainter))]`; inspector fields `autoSyncLocalEvents`, `chunkSizeBytes` (`16384`), `verboseLogging`; event `OnLateJoinSyncCompleted`; methods `SendPaint2D`, `SendPaint3D`, `SendClear`, `SendUndo`, `SendRedo`.
- **`PaintStrokeData`** (`Jeevsan.DynamicMeshPainter.Networking`, `#if DMP_NETCODE_SUPPORT`): 21-byte `INetworkSerializable` / `IEquatable<PaintStrokeData>` struct (`UV` 8B, `Color32` 4B, `Size` 4B, `Hardness` 4B, `Mode` 1B valid `0..2`). Out-of-bounds finite UVs are intentionally accepted for border stamps and tiled meshes.

### Shaders and Compute Shader

- **`Jeevsan/PaintBrush`** (`Shaders/PaintBrush.shader`, URP `Core.hlsl`): `_MainTex`, `_BrushTex`, `_BrushColor`, `_BrushPos`, `_BrushSize`, `_BrushHard`, `_BrushOpa`, `_AspectRatio`, `_UseBrushTex`, `_BrushRotation`, `_IsDecal`.
- **`Jeevsan/PaintBrush3D`** (`Shaders/PaintBrush3D.shader`, URP `Core.hlsl`, passes `SphericalBrush3D` and `DecalStamp3D`): `_BrushColor`, `_BrushWorldPos`, `_BrushWorldNormal`, `_BrushRadius`, `_BrushHardness`, `_BrushOpacity`, `_NormalAngleCutoff`, `_DecalTex` (plus matrix uniforms `_UVProjMatrix`, `_WorldToDecalMatrix`).
- **`Jeevsan/FloodFill`** (`Shaders/FloodFill.shader`, URP `Core.hlsl`, passes `InitSeed`, `PingPongMask`, `ApplyMask`): `_MainTex`, `_CanvasTex`, `_MaskTex`, `_TargetColor`, `_FillColor`, `_Tolerance`, `_SeedUV`.
- **`SkinnedMeshRaycast.compute`** (`Shaders/SkinnedMeshRaycast.compute`): kernel `RaycastMesh` (`[numthreads(64, 1, 1)]`), inputs `_RayOrigin`, `_RayDirection`, `_TriangleCount`, `_VertexStride`, `_IndexFormat`, `_VertexBuffer`, `_IndexBuffer`, output `AppendStructuredBuffer<RaycastHitResult> _HitBuffer`.

### Editor Menu Items

- **Assets > Create > Jeevsan > DynamicMeshPainter > PaintBrushSettings** (`PaintBrushSettings.cs`)
- **GameObject > Dynamic Mesh Painter > Convert Selected to Paintable Mesh** (`RuntimeMeshPainterEditor.cs`)
- **CONTEXT > RuntimeMeshPainter > 1-Click Setup Paintable Mesh** (`RuntimeMeshPainterEditor.cs`)
- **Tools > Dynamic Mesh Painter > Generate UI Prefab** (`PaintingUIBuilder.cs`, writes `Assets/DynamicMeshPainter/Prefabs/PaintingUI.prefab`)
- **Dynamic Mesh Painter > Generate Starter Asset Pack** (`StarterPackGenerator.cs`, generates 5 brushes and 5 stickers; also triggers on `[InitializeOnLoad]` if `Brush_SoftAirbrush.png` is missing)

---

## Optional Multiplayer Setup (NGO)

1. Install **`com.unity.netcode.gameobjects` >= `1.0.0`** via Unity Package Manager (tested on `2.13.2`).
2. `Jeevsan.DynamicMeshPainter.Netcode.asmdef` automatically defines `DMP_NETCODE_SUPPORT` via `versionDefines` and compiles.
3. Choose an integration component on your networked paintable prefab (with `NetworkObject` and `RuntimeMeshPainter`):
   - **`NetworkMeshPainter`**: Hooks `RuntimeMeshPainter` events for live 2D and 3D stroke replication, Clear/Undo/Redo sync, and chunked PNG late-join canvas snapshots.
   - **`NGOPaintNetworkAdapter`**: Implements `IPaintNetworkAdapter` for explicit 2D `PaintStrokeData` RPC submission with server-side validation, size clamping (`MaxAllowedBrushSize`), and optional client prediction (`PredictLocally`).
4. Note: `Jeevsan.DynamicMeshPainter.Tests.asmdef` references `Jeevsan.DynamicMeshPainter.Netcode`, `Unity.Netcode.Runtime`, and `Unity.Networking.Transport` without a `DMP_NETCODE_SUPPORT` `defineConstraints` entry. Projects without NGO must remove or exclude `Assets/DynamicMeshPainter/Tests/`.

---

## Package and Repository Structure

```text
Dynamic-Mesh-Painter-URP-/
|-- LICENSE                                      # MIT License (Dynamic Mesh Painter only)
|-- README.md                                    # Repository documentation
|-- Assets/
|   |-- DynamicMeshPainter/                      # Core package (56 non-.meta files at 5120431)
|   |   |-- CHANGELOG.md
|   |   |-- Documentation.pdf
|   |   |-- Jeevsan.DynamicMeshPainter.asmdef
|   |   |-- README.md
|   |   |-- UI_INTEGRATION_GUIDE.md
|   |   |-- Demo/
|   |   |   |-- DemoPaintBrushSettings.asset
|   |   |   |-- PaintDemo.unity
|   |   |   |-- Models/
|   |   |   |   |-- Model.fbx
|   |   |   |   |-- Paladin WProp J Nordstrom.fbx # Third-party Adobe Mixamo asset
|   |   |   |   `-- X Bot.fbx                     # Third-party Adobe Mixamo asset
|   |   |   `-- Prefabs/
|   |   |       `-- PaintableCharacter.prefab
|   |   |-- Editor/
|   |   |   |-- Jeevsan.DynamicMeshPainter.Editor.asmdef
|   |   |   |-- PaintBrushSettingsEditor.cs
|   |   |   |-- PaintingUIBuilder.cs
|   |   |   |-- RuntimeMeshPainterEditor.cs
|   |   |   |-- StandalonePaintControllerEditor.cs
|   |   |   `-- StarterPackGenerator.cs
|   |   |-- Integrations/
|   |   |   `-- Netcode/
|   |   |       |-- Jeevsan.DynamicMeshPainter.Netcode.asmdef
|   |   |       |-- NGOPaintNetworkAdapter.cs
|   |   |       |-- NetworkMeshPainter.cs
|   |   |       `-- PaintStrokeData.cs
|   |   |-- Materials/
|   |   |   |-- green 1.mat
|   |   |   |-- green.mat
|   |   |   `-- red.mat
|   |   |-- Prefabs/
|   |   |   `-- PaintingUI.prefab
|   |   |-- Scripts/
|   |   |   |-- Networking/
|   |   |   |   `-- IPaintNetworkAdapter.cs
|   |   |   |-- UI/
|   |   |   |   `-- PaintingUIController.cs
|   |   |   |-- PaintBrushSettings.cs
|   |   |   |-- PaintCanvasHistory.cs
|   |   |   |-- PaintCanvasSaver.cs
|   |   |   |-- PaintColorPicker.cs
|   |   |   |-- RuntimeMeshPainter.cs
|   |   |   |-- SkinnedMeshRaycaster.cs
|   |   |   `-- StandalonePaintController.cs
|   |   |-- Shaders/
|   |   |   |-- FloodFill.shader
|   |   |   |-- PaintBrush.shader
|   |   |   |-- PaintBrush3D.shader
|   |   |   `-- SkinnedMeshRaycast.compute
|   |   |-- Tests/
|   |   |   |-- Jeevsan.DynamicMeshPainter.Tests.asmdef
|   |   |   |-- FloodFillBugCheck.cs
|   |   |   |-- FloodFillTests.cs
|   |   |   |-- MultiplayerSyncTests.cs
|   |   |   |-- PaintStrokeStressTests.cs
|   |   |   `-- SeamCrossingTests.cs
|   |   `-- Textures/
|   |       |-- Brushes/
|   |       |   |-- Brush_ChalkRough.png
|   |       |   |-- Brush_Grunge.png
|   |       |   |-- Brush_Grunge 1.png           # Duplicate-named copy present at 5120431
|   |       |   |-- Brush_PaintSplatter.png
|   |       |   |-- Brush_PaintSplatter 1.png    # Duplicate-named copy present at 5120431
|   |       |   |-- Brush_Scratches.png
|   |       |   `-- Brush_SoftAirbrush.png
|   |       `-- Stickers/
|   |           |-- Sticker_Hazard.png
|   |           |-- Sticker_InkSplash.png
|   |           |-- Sticker_Smiley.png
|   |           |-- Sticker_Star.png
|   |           `-- Sticker_TargetCrosshair.png
|   `-- Assets Store/                            # Separate third-party assets (excluded from MIT)
|-- Packages/
|   |-- com.unity.asset-store-tools/             # Separate Unity tooling (excluded from MIT)
|   `-- manifest.json
`-- ProjectSettings/
```

The repository also contains standard Unity project files (`.gitattributes`, `.gitignore`, `.vscode/`, `.vsconfig`, and two identical `.slnx` files). Only `Assets/DynamicMeshPainter/` is part of Dynamic Mesh Painter itself.

---

## Known Limitations and Technical Notes

- **Synchronous GPU readbacks**: `FloodFillAtUV` calls `PaintColorPicker.PickColorFast` (1x1 `ReadPixels`), and `SkinnedMeshRaycaster.Raycast` calls `_countBuffer.GetData` and `_hitBuffer.GetData` synchronously (up to 16 overlapping hits). `SaveToPNG`/`SaveToJPG`/`SaveToPlayerPrefs` and `ReadbackCanvas` perform full-canvas readbacks.
- **Skinned mesh baking in `Project3D`**: `RuntimeMeshPainter.GetTargetMeshForDraw` calls `SkinnedMeshRenderer.BakeMesh` once per frame (cached per frame) for 3D projection and 3D sticker passes.
- **No built-in UI click blocking on `main`**: `StandalonePaintController` on `main` does not check `EventSystem.current.IsPointerOverGameObject()`. Manage UI blocking externally if your canvas overlaps paintable meshes.
- **Flood Fill in `Project3D` mode on `main`**: `StandalonePaintController.HandlePaintInput` checks `Project3D` before `BrushMode.Fill`, and `PaintAt3D` returns early on `BrushMode.Fill`. Switch to `UV2D` mode (or call `FloodFillAtUV` directly) for bucket fill.
- **History behavior on `main`**: `PaintDecalAtUV` and `StampSticker3D` are not recorded as separate command types in `PaintCanvasHistory`, `Clear()` clears to `canvasBaseColor` rather than re-blitting `startingTexture`, and `PaintAt3D` / `StampSticker3D` also invoke `OnPaintStamp(this, Vector2.zero)` alongside `OnPaintStamp3D`.
- **Player build shader inclusion**: `Jeevsan/*` shaders are not listed in `ProjectSettings/GraphicsSettings.asset` `m_AlwaysIncludedShaders`. Link them on components or add them manually before building.
- **`Tests.asmdef` portability**: `Jeevsan.DynamicMeshPainter.Tests.asmdef` lacks `DMP_NETCODE_SUPPORT` in `defineConstraints` despite referencing Netcode assemblies.
- **Minor code and doc discrepancies on `main`**:
  - `Editor/PaintBrushSettingsEditor.cs` line 55 calls `FindProperty("SizePresets")`, whereas `PaintBrushSettings.cs` line 36 declares `BrushSizePresets`.
  - `Editor/PaintingUIBuilder.cs` line 159 uses `Color.darkGray` (Unity 6 API; not available in Unity 2022.3 LTS).
  - `Scripts/PaintBrushSettings.cs` line 48 tooltip says `Shift+] and Shift+[` for cycling brush textures; the actual binding in `StandalonePaintController.cs` is `B`.
  - `Scripts/RuntimeMeshPainter.cs` line 11 comment and line 97 tooltip still refer to a `RenderTexture` ring buffer / one `RenderTexture` per step instead of command-replay history.
  - `Scripts/RuntimeMeshPainter.cs` line 278 assigns `_rend.materials = mats;` in `BindCanvasToRenderer`.
  - `Scripts/SkinnedMeshRaycaster.cs` reads `mesh.triangles.Length / 3` and allocates `new uint[1]` per raycast.
  - `Tests/FloodFillBugCheck.cs` line 34 writes `bug_result.txt` to the working directory when executed.
  - `Tests/MultiplayerSyncTests.cs` line 556 assertion message states `"Mode > 1 should be invalid."`, whereas `PaintStrokeData.IsValid()` permits `Mode <= 2` (`BrushMode.Fill`).
  - `Integrations/Netcode/NetworkMeshPainter.cs` declares namespace `Jeevsan.DynamicMeshPainter` (not `.Networking`), and `Editor/PaintingUIBuilder.cs` declares `Jeevsan.DynamicMeshPainter.EditorScripts` (not `.Editor`).
  - `Assets/DynamicMeshPainter/UI_INTEGRATION_GUIDE.md` references obsolete `FindObjectOfType<StandalonePaintController>()` and does not list `btnFill`, `btnUndo`, `btnRedo`, `btnClearAll`, `btnToggleProjection`, or `CurrentMode` syncing.
  - `Assets/DynamicMeshPainter/Textures/Brushes/` contains duplicate-named copies `Brush_Grunge 1.png` and `Brush_PaintSplatter 1.png` added in commit `5120431`.
  - `NGOPaintNetworkAdapter` and `NetworkMeshPainter` use `[ServerRpc(RequireOwnership = false)]` / `[ClientRpc]` (obsolete warnings in NGO 2.x; `NGOPaintNetworkAdapter` suppresses `CS0618`).
- **`v1.0` package vs `main`**: The published `v1.0` `.unitypackage` (`2026-08-12`) predates `main` features and documentation; see [Installation](#installation).

---

## Contributing and Testing

1. Open the repository in Unity `6000.3.24f1` (URP `17.3.0`).
2. Open **Window > General > Test Runner** and run the NUnit suites under `Assets/DynamicMeshPainter/Tests/`:
   - `SeamCrossingTests.cs` (PlayMode `Project3D` seam crossing, `UV2D` baseline, decals, normal cutoff, 3D erase, undo/redo)
   - `FloodFillTests.cs` and `FloodFillBugCheck.cs` (note: `FloodFillBugCheck` writes `bug_result.txt`)
   - `MultiplayerSyncTests.cs` and `PaintStrokeStressTests.cs` (compiled when `DMP_NETCODE_SUPPORT` is active; require Netcode for GameObjects)
3. Open a pull request against `main` with clear reproduction steps and test results. Do not include third-party paid assets or unrelated `ProjectSettings/` churn in PRs.

---

## License and Third-Party Notices

- **Dynamic Mesh Painter (URP)**: Licensed under the **MIT License** - see [LICENSE](LICENSE) (`Copyright (c) 2026 Jeevsan Shrestha`). The MIT License applies **only** to the Dynamic Mesh Painter code, shaders, editor scripts, tests, documentation, and procedurally generated starter textures authored for this package.
- **Excluded third-party directories and assets** (not covered by this repository's MIT License):
  - `Assets/Assets Store/` (`FImpossible Creations` assets): separate third-party Asset Store package; retain/use only under its original license terms.
  - `Packages/com.unity.asset-store-tools/` (`com.unity.asset-store-tools` v12.0.5): Unity tooling covered by its own `LICENSE.md`.
  - `Assets/DynamicMeshPainter/Demo/Models/Paladin WProp J Nordstrom.fbx` and `Assets/DynamicMeshPainter/Demo/Models/X Bot.fbx`: third-party character models containing Adobe Mixamo metadata; subject to Adobe Mixamo terms rather than the MIT License.
  - `Assets/DynamicMeshPainter/Demo/Models/Model.fbx`: exported from Blender; verify separate asset provenance/licensing before redistributing outside the demo context.

---

## Support and Contact

- **Issues and feature requests**: [GitHub Issues](https://github.com/jeepixd/Dynamic-Mesh-Painter-URP-/issues)
- **Developer**: Jeevsan Shrestha
- **Email**: [jeevsanshrestha.dev@gmail.com](mailto:jeevsanshrestha.dev@gmail.com)
