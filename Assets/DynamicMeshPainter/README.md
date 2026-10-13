# Dynamic Mesh Painter (URP)

**High-Performance GPU-Accelerated Runtime Mesh Painting for Unity**

[![Unity Version](https://img.shields.io/badge/Unity-2022.3%2B%20%7C%20Unity%206-blue.svg)](https://unity.com/)
[![Render Pipeline](https://img.shields.io/badge/Render%20Pipeline-URP-orange.svg)](https://unity.com/srp/Universal-Render-Pipeline)
[![Version](https://img.shields.io/badge/Version-1.0.0-green.svg)](CHANGELOG.md)
[![License](https://img.shields.io/badge/License-Commercial-lightgrey.svg)](#support)

---

## Table of Contents

1. [Overview](#1-overview)
2. [Key Features](#2-key-features)
3. [Requirements](#3-requirements)
4. [Quick Start Guide](#4-quick-start-guide)
5. [Custom Setup (4 Steps)](#5-custom-setup)
6. [Brush Settings](#6-brush-settings)
7. [Undo / Redo System](#7-undo--redo-system)
8. [Save / Load System](#8-save--load-system)
9. [Eraser Tool](#9-eraser-tool)
10. [Custom Brush Shapes](#10-custom-brush-shapes)
11. [Color Picker / Eyedropper](#11-color-picker--eyedropper)
12. [Events API](#12-events-api)
13. [Keyboard Shortcuts](#13-keyboard-shortcuts)
14. [API Reference](#14-api-reference)
15. [File Structure](#15-file-structure)
16. [Support & Contact](#16-support--contact)

---

## 1. Overview

**Dynamic Mesh Painter** is a lightweight, mobile-first, GPU-accelerated runtime 3D surface painting solution built natively for Unity's **Universal Render Pipeline (URP)**.

Unlike traditional CPU-based texture painting solutions that incur costly readbacks and per-frame memory allocations, Dynamic Mesh Painter renders brush strokes directly into GPU-resident `RenderTexture` canvases in UV space using custom HLSL blit shaders. The CPU never manipulates pixel buffers during painting, enabling buttery smooth 60+ FPS performance even on mobile and standalone VR devices.

Whether you are building interactive coloring games, character customization suites, vehicle livery designers, dynamic wound/blood decal effects, or architectural design configurators, Dynamic Mesh Painter provides a complete, production-grade foundation.

---

## 2. Key Features

- **GPU-Only Painting Pipeline** — All brush blending, feathering, and stamp compositing execute entirely on the GPU via custom HLSL blit passes. Zero CPU readback during active gameplay.
- **True 3D Decal Projection** — Flawlessly paint across UV seams and discontinuous islands using spherical 3D Euclidean distance rasterization (`Project3D` mode).
- **Animated Skinned Mesh Support** — A dedicated high-performance Compute Shader (`SkinnedMeshRaycaster`) calculates ray-triangle intersections against dynamically deforming bones without CPU baking.
- **Multiplayer Ready (Unity NGO)** — Full Netcode for GameObjects synchronization via `NetworkMeshPainter`. Streams live delta-strokes with minimal bandwidth and automatically syncs full canvas state to late-joining players via chunked PNG snapshots.
- **Memory-Optimized Undo / Redo** — Replays mathematical `PaintCommand` structs instead of caching heavy RenderTextures. Stores 50+ undo steps using less than 5MB of VRAM with transform-invariant local coordinate support.
- **Zero GC Allocations** — Non-allocating physics queries (`Physics.RaycastNonAlloc`) paired with in-place sorting eliminate garbage collection spikes during continuous painting.
- **Comprehensive Save / Load System** — Export painted meshes directly to PNG or JPG files on disk, or serialize to Base64 strings in `PlayerPrefs` for WebGL and sandboxed platforms.
- **Dedicated Eraser Tool** — Non-destructive eraser mode that restores the canvas base color while respecting active brush size, shape, and edge hardness.
- **Custom Texture Brush Shapes** — Seamlessly switch between procedural feathered circular brushes and custom grayscale alpha stamp textures (stars, ink splatters, chalk, foliage, etc.).
- **Interactive Eyedropper / Color Picker** — Sample surface colors directly from painted 3D meshes and immediately continue painting with the sampled shade.
- **Rich Events API** — Six decoupled C# events (`OnStrokeBegin`, `OnStrokeEnd`, `OnPaintStamp`, `OnCanvasCleared`, `OnUndo`, `OnRedo`) for easy integration with sound systems, UI counters, achievement trackers, and network sync.
- **Designer-Friendly ScriptableObject Presets** — Easily define and switch color palettes, brush size presets, and stamp libraries through `PaintBrushSettings`.
- **Custom Inspector UI** — Polished Unity Editor inspectors featuring live canvas previews, manual action triggers (Clear, Save, Undo, Redo), palette swatches, and setup validation warnings.
- **Clean Assembly Definitions** — Encapsulated under `Jeevsan.DynamicMeshPainter` and `Jeevsan.DynamicMeshPainter.Editor` for optimal project compilation times and clean namespace separation.

---

## 3. Requirements

| Requirement | Specification | Notes |
|---|---|---|
| **Unity Version** | **2022.3 LTS** or newer (Unity 6+ fully supported) | Tested on Windows, macOS, Android, iOS, and WebGL. |
| **Render Pipeline** | **Universal Render Pipeline (URP)** | Shaders utilize URP HLSL core libraries. Not compatible with Built-in RP or HDRP. |
| **Mesh UV Mapping** | Non-overlapping UVs on **UV Channel 0** | Overlapping or mirrored UV shells (like Mixamo models) will cause paint to mirror. Use Unity's "Generate Lightmap UVs" to automatically unwrap complex models if required. |
| **Physics Collider** | Any Collider (`MeshCollider` preferred) | Standard static meshes require a `MeshCollider`. However, animated `SkinnedMeshRenderers` can use primitive colliders (Capsule, Box) as the Compute Shader handles exact vertex mapping automatically. |
| **Material / Shader** | URP Lit, Simple Lit, or Unlit | Target material must expose a texture property (defaults to `_BaseMap`). Surface Type must be set to **Opaque**. |

---

## 4. Quick Start Guide

Get up and painting in under 5 minutes using the included demo scene:

1. Open the project in Unity (URP template or existing URP project).
2. Navigate to **`Assets/DynamicMeshPainter/Demo/`**.
3. Open the **`PaintDemo.unity`** scene.
4. Press **Play** in the Unity Editor.
5. **Left-click and drag** (or touch on mobile) across the paintable objects (Cube, Sphere, Character) to draw.
6. Test keyboard controls:
   - Press **`E`** to toggle Eraser mode.
   - Press **`I`** to activate the Eyedropper, then click any point to pick its color.
   - Press **`U`** to Undo, and **`R`** to Redo.
   - Press **`Tab`** / **`Shift + Tab`** to cycle palette colors.
   - Press **`]`** / **`[`** to increase or decrease brush size.
   - Press **`X`** to clear the canvas.

---

## 5. Custom Setup

Follow these 4 simple steps to make any 3D model paintable:

### Step 1: Add a MeshCollider
Select your 3D model in the hierarchy and add a **`MeshCollider`** component. Unity's physics engine requires a `MeshCollider` to resolve surface UV coordinates (`hit.textureCoord`) from raycasts.

> **Tip:** If your object uses simple primitive colliders for gameplay collisions, you can add an additional non-convex `MeshCollider` exclusively on a dedicated layer for painting raycasts.

### Step 2: Attach the RuntimeMeshPainter Component
Add the **`RuntimeMeshPainter`** component to your object:
- The script automatically adds `[RequireComponent(typeof(Renderer))]` and `[RequireComponent(typeof(MeshCollider))]`.
- In the Inspector:
  - **Canvas Width / Height**: Set your canvas texture resolution (e.g., `1024` x `1024` or `512` x `512` for mobile).
  - **Canvas Base Color**: Default background color (e.g., White `#FFFFFF`).
  - **Starting Texture**: (Optional) Assign a default base texture (e.g., diffuse character skin).
  - **Material Index**: Material slot index on the Renderer receiving the canvas (default: `0`).
  - **Texture Property Name**: Shader property name to bind to (default: `_BaseMap`).
  - **Brush Shader**: Automatically detects `Jeevsan/PaintBrush`.

### Step 3: Verify Material Settings
Ensure your material uses a URP shader (e.g., **Universal Render Pipeline/Lit**) with **Surface Type** set to **Opaque**. The painter modifies the diffuse/albedo texture map assigned to `_BaseMap`.

### Step 4: Add Input Handling
Attach the included **`StandalonePaintController`** to an empty GameObject or your main camera, and assign your `PaintBrushSettings` asset.

Alternatively, paint programmatically from your own custom input scripts:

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
            if (Physics.Raycast(playerCamera.ScreenPointToRay(Input.mousePosition), out RaycastHit hit))
            {
                if (hit.collider.GetComponentInParent<RuntimeMeshPainter>() == _currentPainter)
                {
                    _currentPainter.PaintAtUV(hit.textureCoord);
                }
            }
        }
        else if (Input.GetMouseButtonUp(0) && _currentPainter != null)
        {
            _currentPainter.EndStroke(); // Automatically records an undo snapshot
            _currentPainter = null;
        }
    }
}
```

---

## 6. Brush Settings

Dynamic Mesh Painter supports both data-driven asset configurations and dynamic code-level modifications.

### Option A: PaintBrushSettings ScriptableObject (Designer Workflow)
Create reusable preset assets via:  
**Assets → Create → Jeevsan → DynamicMeshPainter → PaintBrushSettings**

| Setting | Type | Description |
|---|---|---|
| **Color Palette** | `Color[]` | Array of colors cycled via `Tab` / `Shift+Tab`. |
| **Brush Size Presets** | `float[]` | Preset sizes in UV space (e.g. `0.02`, `0.05`, `0.1`, `0.2`) cycled via `]` and `[`. |
| **Default Hardness** | `float` (0–1) | Initial brush hardness (`0.0` = soft feathered edge, `1.0` = crisp, sharp edge). |
| **Default Opacity** | `float` (0–1) | Initial stroke opacity (`0.0` = transparent, `1.0` = fully opaque). |

Assign this asset to `StandalonePaintController.brushSettings` in the Inspector.

### Option B: Direct Runtime API
Modify brush parameters directly on any `RuntimeMeshPainter` instance in real time:

```csharp
painter.BrushColor    = Color.magenta; // Active stamp color
painter.BrushSize     = 0.06f;         // UV scale radius (0.005 to 0.4)
painter.BrushHardness = 0.95f;         // Feathering factor (0.0 to 1.0)
painter.BrushOpacity  = 0.85f;         // Blending opacity (0.0 to 1.0)
painter.BrushTexture  = myTexture;     // Null for procedural circle, or Texture2D for stamps
```

---

## 7. Undo / Redo System

The undo/redo engine is powered by **`PaintCanvasHistory`**, an ultra-optimized mathematical stroke-replay system.

### How It Works
- Instead of caching heavy 80MB+ arrays of `RenderTextures` (like legacy painting assets do), Dynamic Mesh Painter records your individual brush stamps as lightweight `PaintCommand` structs.
- When `Undo()` is called, the system resets the active canvas to a baked base layer, and instantly re-runs the mathematical commands on the GPU up to the new history index. 
- This results in a massive VRAM saving (up to 95% reduction), allowing Mobile and VR games to support 50+ undo steps with virtually zero memory overhead.

### Configuration
In `RuntimeMeshPainter`:
- **Enable History**: Check or uncheck in Inspector.
- **Max Undo Steps**: Configurable between `5` and `50` steps (default: `20`). Older strokes are automatically baked into the permanent base layer.

### Code Example
```csharp
// Undo the last stroke
if (painter.CanUndo)
{
    painter.Undo();
}

// Redo the previous stroke
if (painter.CanRedo)
{
    painter.Redo();
}

// Check history counts
int undoStepsLeft = painter.UndoStepsAvailable;
int redoStepsLeft = painter.RedoStepsAvailable;
```

---

## 8. Save / Load System

The **`PaintCanvasSaver`** static utility class handles cross-platform texture persistence with support for PNG, JPG, and PlayerPrefs storage.

### 1. Save to PNG
```csharp
using Jeevsan.DynamicMeshPainter;

// Save canvas to PNG file in persistent data path
string filePath = PaintCanvasSaver.GetDefaultSavePath("painting_01", "png");
bool success = PaintCanvasSaver.SaveToPNG(painter, filePath);
```

### 2. Save to JPG (Configurable Quality)
```csharp
// Save canvas to JPG with 85% compression quality
string filePath = PaintCanvasSaver.GetDefaultSavePath("artwork", "jpg");
bool success = PaintCanvasSaver.SaveToJPG(painter, filePath, quality: 85);
```

### 3. Load from Image File
```csharp
// Load any PNG or JPG from disk back onto the canvas
string filePath = PaintCanvasSaver.GetDefaultSavePath("painting_01", "png");
bool success = PaintCanvasSaver.LoadFromFile(painter, filePath);
```

### 4. PlayerPrefs Persistence (WebGL / Mobile)
For platforms without direct filesystem write permissions (like WebGL), encode the canvas to a Base64 string directly in `PlayerPrefs`:

```csharp
string saveKey = "PlayerSlot_1_Painting";

// Save
PaintCanvasSaver.SaveToPlayerPrefs(painter, saveKey);

// Check if save exists
if (PaintCanvasSaver.HasSavedData(saveKey))
{
    // Load
    PaintCanvasSaver.LoadFromPlayerPrefs(painter, saveKey);
}

// Delete saved data
PaintCanvasSaver.DeleteSavedData(saveKey);
```

---

## 9. Eraser Tool

The eraser tool enables users to wipe paint off meshes and reveal the canvas base color (`canvasBaseColor`), matching the appearance of a physical eraser.

### How It Works
Rather than requiring complex multi-layered alpha blending, the eraser operates through the same GPU blit shader pass by substituting the active brush color with the configured `canvasBaseColor`. This ensures the eraser shares identical size, hardness, and stamp shape mechanics as the paint brush.

### Usage
- **Keyboard Shortcut**: Press **`E`** while using `StandalonePaintController` to toggle eraser mode.
- **Code API**:
  ```csharp
  // Switch mode directly:
  painter.CurrentBrushMode = BrushMode.Erase;
  painter.PaintAtUV(uvCoord);

  // Or use the one-line helper method:
  painter.EraseAtUV(uvCoord);
  ```

---

## 10. Custom Brush Shapes

By default, Dynamic Mesh Painter uses an optimized procedural distance function to render anti-aliased circular stamps with controllable hardness.

You can also assign custom textures to paint complex shapes such as stars, hearts, scratches, sponge textures, or leaves.

### Creating Brush Textures
1. Create or import a texture with an alpha channel or grayscale values (e.g. white shape on transparent or black background).
2. In the Unity Inspector for the texture asset:
   - **Texture Type**: `Default` or `Sprite (2D and UI)`
   - **Alpha Source**: `Input Texture Alpha` (or `From Gray Scale`)
   - **Wrap Mode**: `Clamp`
   - **Filter Mode**: `Bilinear`
3. Assign the texture:
   ```csharp
   painter.BrushTexture = starStampTexture;
   ```
4. To revert to the procedural circular brush, assign `null`:
   ```csharp
   painter.BrushTexture = null;
   ```

---

## 11. Color Picker / Eyedropper

Dynamic Mesh Painter includes an eyedropper tool via **`PaintColorPicker`** to sample colors directly from any painted surface at runtime.

### How to Use
- **Keyboard Shortcut**: Press **`I`** to toggle eyedropper mode. Click on any painted surface to sample its color. The controller immediately updates the active brush color and switches back to painting mode.
- **Code API**:
  ```csharp
  // Fast single-pixel readback from canvas:
  Color sampledColor = PaintColorPicker.PickColorFast(painter.Canvas, hit.textureCoord);

  // Or full canvas sampling:
  Color sampledColor = PaintColorPicker.PickColor(painter, hit.textureCoord);
  ```

> [!NOTE]
> GPU readbacks (`Texture2D.ReadPixels`) introduce a minor CPU sync stall. `PickColorFast` optimizes this by reading back a single 1x1 pixel region rather than the entire canvas texture.

---

## 12. Events API

Subscribe to `RuntimeMeshPainter` C# events to drive particle effects, sound effects, UI state, or analytics:

```csharp
using UnityEngine;
using Jeevsan.DynamicMeshPainter;

public class PaintEventListener : MonoBehaviour
{
    [SerializeField] private RuntimeMeshPainter painter;
    [SerializeField] private AudioSource paintAudio;

    private void OnEnable()
    {
        painter.OnStrokeBegin    += HandleStrokeBegin;
        painter.OnStrokeEnd      += HandleStrokeEnd;
        painter.OnPaintStamp     += HandlePaintStamp;
        painter.OnCanvasCleared  += HandleCanvasCleared;
        painter.OnUndo           += HandleUndo;
        painter.OnRedo           += HandleRedo;
    }

    private void OnDisable()
    {
        painter.OnStrokeBegin    -= HandleStrokeBegin;
        painter.OnStrokeEnd      -= HandleStrokeEnd;
        painter.OnPaintStamp     -= HandlePaintStamp;
        painter.OnCanvasCleared  -= HandleCanvasCleared;
        painter.OnUndo           -= HandleUndo;
        painter.OnRedo           -= HandleRedo;
    }

    private void HandleStrokeBegin(RuntimeMeshPainter p) => paintAudio.Play();
    private void HandleStrokeEnd(RuntimeMeshPainter p)   => paintAudio.Stop();
    private void HandlePaintStamp(RuntimeMeshPainter p, Vector2 uv) { /* Spawn splatter particle */ }
    private void HandleCanvasCleared(RuntimeMeshPainter p) => Debug.Log("Canvas Cleared!");
    private void HandleUndo(RuntimeMeshPainter p) => Debug.Log("Undo executed!");
    private void HandleRedo(RuntimeMeshPainter p) => Debug.Log("Redo executed!");
}
```

---

## 13. Keyboard Shortcuts

| Shortcut | Action | Description |
|---|---|---|
| **Hold LMB / Touch** | **Paint** | Paints continuous strokes across any valid paintable surface. |
| **`E`** | **Toggle Eraser** | Toggles between Paint and Erase modes. |
| **`I`** | **Color Picker** | Enters Eyedropper mode. Click surface to sample color and resume painting. |
| **`U`** | **Undo** | Restores the previous canvas snapshot before the last stroke. |
| **`R`** | **Redo** | Reapplies the previously undone stroke. |
| **`Tab`** | **Next Color** | Advances to the next color in the `PaintBrushSettings` palette. |
| **`Shift + Tab`** | **Previous Color** | Moves to the previous color in the palette. |
| **`]`** | **Increase Brush Size** | Cycles to the next larger brush preset or increments brush scale. |
| **`[`** | **Decrease Brush Size** | Cycles to the next smaller brush preset or decrements brush scale. |
| **`X`** | **Clear Canvas** | Clears all active `RuntimeMeshPainter` canvases in the scene. |

---

## 14. API Reference

### `RuntimeMeshPainter`
*Core component attached to paintable GameObjects.*

| Member | Type | Description |
|---|---|---|
| `BrushColor` | `Color` (get/set) | The active color used when painting stamps. |
| `BrushSize` | `float` (get/set) | Brush radius in UV coordinate space (clamped to 0.005 – 0.4). |
| `BrushHardness` | `float` (get/set) | Edge feathering factor (0.0 = soft, 1.0 = sharp). |
| `BrushOpacity` | `float` (get/set) | Stroke blending opacity (0.0 to 1.0). |
| `BrushTexture` | `Texture2D` (get/set) | Stamp tip shape texture (null = procedural circle). |
| `CurrentBrushMode` | `BrushMode` (get/set) | Active tool mode: `BrushMode.Paint` or `BrushMode.Erase`. |
| `Canvas` | `RenderTexture` (get) | Direct read-only access to the GPU canvas. |
| `CanvasWidth` | `int` (get) | Width in pixels of the paint canvas. |
| `CanvasHeight` | `int` (get) | Height in pixels of the paint canvas. |
| `CanvasBaseColor` | `Color` (get) | Default background color. |
| `StartingTexture` | `Texture2D` (get) | Optional starting texture assigned in the inspector. |
| `CanUndo` | `bool` (get) | True if there is at least one undo step available. |
| `CanRedo` | `bool` (get) | True if there is at least one redo step available. |
| `UndoStepsAvailable` | `int` (get) | Number of remaining undo steps in the history buffer. |
| `RedoStepsAvailable` | `int` (get) | Number of remaining redo steps in the history buffer. |
| `BeginStroke()` | `void` | Signals the beginning of a stroke (pointer down). |
| `EndStroke()` | `void` | Signals stroke completion (pointer up) and saves an undo snapshot. |
| `PaintAtUV(Vector2 uv)` | `void` | Renders a single brush stamp at the given 2D UV coordinate. |
| `PaintAt3D(Vector3 worldPoint, Vector3 worldNormal, Color color, float radius, float hardness, BrushMode mode)` | `void` | Renders a 3D decal brush stamp based on world-space distance. |
| `EraseAtUV(Vector2 uv)` | `void` | Renders an eraser stamp restoring base color at the given UV coordinate. |
| `PaintAtScreen(Vector2 screenPos)` | `bool` | Raycasts from screen position and paints if this object is hit. |
| `PaintLineScreen(Vector2 from, Vector2 to, int steps)` | `void` | Interpolates multiple stamps between two screen points. |
| `Undo()` | `bool` | Restores previous stroke state. Returns true if successful. |
| `Redo()` | `bool` | Restores next stroke state. Returns true if successful. |
| `Clear()` | `void` | Clears canvas to base color and resets undo history. |
| `ClearCanvas(Color col)` | `void` | Clears canvas to a specified color without clearing history. |
| `ReadbackCanvas()` | `Texture2D` | Downloads GPU canvas to a CPU `Texture2D` (for saving). |

---

### `StandalonePaintController`
*Player input controller managing raycasts, stroke smoothing, and shortcuts.*

| Member | Type | Description |
|---|---|---|
| `ActiveColor` | `Color` (get) | Active brush color. |
| `ActiveSize` | `float` (get) | Active brush size in UV scale. |
| `CycleColor(int direction)` | `void` | Cycles through palette colors (+1 forward, -1 backward). |
| `CycleSize(int direction)` | `void` | Cycles through brush size presets (+1 larger, -1 smaller). |
| `SetColor(Color color)` | `void` | Sets the brush color directly. |
| `SetBrushSize(float size)` | `void` | Sets the brush size directly in UV space (0.005–0.4). |
| `RaycastPaintSurface(Vector2 screenPos)` | `PaintHitResult` | Raycasts through colliders to locate the closest paintable surface. |
| `ClearActivePainters()` | `void` | Clears all `RuntimeMeshPainter` objects in the active scene. |

---

### `PaintBrushSettings`
*ScriptableObject asset storing designer presets.*

| Member | Type | Description |
|---|---|---|
| `ColorPalette` | `Color[]` | Array of selectable palette colors. |
| `BrushSizePresets` | `float[]` | Array of selectable brush radius presets. |
| `DefaultHardness` | `float` | Default brush hardness (0.0–1.0). |
| `DefaultOpacity` | `float` | Default brush opacity (0.0–1.0). |
| `GetColorByIndex(int i)` | `Color` | Safely retrieves a color with bounds clamping. |
| `GetSizeByIndex(int i)` | `float` | Safely retrieves a brush size with bounds clamping. |
| `ColorCount` | `int` (get) | Total count of colors in the palette. |
| `SizePresetCount` | `int` (get) | Total count of brush size presets. |

---

### `PaintCanvasSaver`
*Static persistence utility for saving and loading canvas data.*

| Method | Return Type | Description |
|---|---|---|
| `SaveToPNG(RuntimeMeshPainter painter, string filePath)` | `bool` | Exports canvas to a PNG file on disk. |
| `SaveToJPG(RuntimeMeshPainter painter, string filePath, int quality = 75)` | `bool` | Exports canvas to a JPG file on disk. |
| `LoadFromFile(RuntimeMeshPainter painter, string filePath)` | `bool` | Loads an image file (PNG/JPG) onto the canvas. |
| `SaveToPlayerPrefs(RuntimeMeshPainter painter, string key)` | `bool` | Encodes canvas to Base64 and writes to `PlayerPrefs`. |
| `LoadFromPlayerPrefs(RuntimeMeshPainter painter, string key)` | `bool` | Decodes Base64 string from `PlayerPrefs` onto canvas. |
| `HasSavedData(string key)` | `bool` | Returns true if `PlayerPrefs` contains data for key. |
| `DeleteSavedData(string key)` | `void` | Removes saved data from `PlayerPrefs`. |
| `GetDefaultSavePath(string fileName, string extension = "png")` | `string` | Helper returning path in `Application.persistentDataPath`. |

---

### `PaintColorPicker`
*Static color sampling utility.*

| Method | Return Type | Description |
|---|---|---|
| `PickColor(RuntimeMeshPainter painter, Vector2 uv)` | `Color` | Samples pixel color at UV coordinate via full canvas readback. |
| `PickColorFast(RenderTexture canvas, Vector2 uv)` | `Color` | Samples pixel color at UV coordinate via optimized 1x1 readback. |

---

### `PaintCanvasHistory`
*Mathematical command history engine for memory-optimized stroke replay.*

| Member | Type | Description |
|---|---|---|
| `CanUndo` | `bool` (get) | True if an undo operation can be performed. |
| `CanRedo` | `bool` (get) | True if a redo operation can be performed. |
| `UndoStepsAvailable` | `int` (get) | Count of undo steps currently stored. |
| `RedoStepsAvailable` | `int` (get) | Count of redo steps currently stored. |
| `BeginStroke()` | `void` | Opens a new mathematical stroke block. |
| `RecordCommand(PaintCommand cmd)` | `void` | Appends a mathematical paint command to the active stroke. |
| `Undo(RenderTexture canvas)` | `bool` | Restores base layer and replays stroke commands. |
| `Redo(RenderTexture canvas)` | `bool` | Advances command index and replays the redo stroke. |
| `Clear()` | `void` | Clears all recorded strokes. |
| `Dispose()` | `void` | Releases the baked base layer RenderTexture. |

---

## 15. File Structure

```
Assets/DynamicMeshPainter/
├── Jeevsan.DynamicMeshPainter.asmdef       # Runtime Assembly Definition
├── CHANGELOG.md                           # Version history & release notes
├── README.md                              # Main package documentation
├── Documentation.pdf                      # PDF documentation guide
├── Scripts/                               # Core C# runtime scripts
│   ├── RuntimeMeshPainter.cs              # Main GPU painter component & events
│   ├── NetworkMeshPainter.cs              # Netcode for GameObjects multiplayer sync
│   ├── StandalonePaintController.cs       # Mouse/touch controller & shortcuts
│   ├── SkinnedMeshRaycaster.cs            # Compute Shader raycaster for animated bones
│   ├── PaintBrushSettings.cs              # ScriptableObject for palette/size presets
│   ├── PaintCanvasHistory.cs              # Mathematical command undo/redo manager
│   ├── PaintCanvasSaver.cs                # PNG/JPG/PlayerPrefs save & load system
│   └── PaintColorPicker.cs                # Surface color sampling utility
├── Editor/                                # Custom editor inspectors & tooling
│   └── Jeevsan.DynamicMeshPainter.Editor.asmdef
├── Shaders/                               # URP GPU compositing shaders
│   └── PaintBrush.shader                  # Core blit shader (procedural & texture)
└── Demo/                                  # Ready-to-play demonstration assets
    ├── PaintDemo.unity                    # Interactive demonstration scene
    ├── DemoPaintBrushSettings.asset       # Pre-configured brush settings asset
    ├── Models/                            # Demo 3D models with clean UV unwraps
    │   └── Model.fbx
    └── Prefabs/                           # Paintable character & object prefabs
        └── PaintableCharacter.prefab
```

---

## 16. Support & Contact

If you have questions, feedback, need technical support, or want to suggest new features for future updates, please feel free to reach out:

- **Developer**: Jeevsan Shrestha
- **Email**: [jeevsanshrestha.dev@gmail.com](mailto:jeevsanshrestha.dev@gmail.com)
- **Asset Store**: [Dynamic Mesh Painter (URP)](https://assetstore.unity.com/)

---

*Dynamic Mesh Painter (URP) — Fast, flexible, and zero-allocation runtime mesh painting.*
