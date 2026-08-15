# Dynamic Mesh Painter

**GPU-Accelerated Runtime Mesh Painting for Unity (URP)**

---

## 1. Overview

Dynamic Mesh Painter is a highly optimized, GPU-accelerated runtime mesh painting system built exclusively for the **Universal Render Pipeline (URP)**. It allows you to paint directly onto any 3D mesh at runtime using UV-space texture compositing — no baked textures, no CPU readbacks during gameplay, and zero per-frame allocations.

The system is designed for performance-critical applications including mobile games, interactive product configurators, educational tools, and any project that requires real-time surface painting.

### Table of Contents

1. [Overview](#1-overview)
2. [Requirements](#2-requirements)
3. [Quick Start Guide (Demo)](#3-quick-start-guide-demo)
4. [Custom Setup](#4-custom-setup)
5. [Brush Settings](#5-brush-settings)
6. [API Reference](#6-api-reference)
7. [File Structure](#7-file-structure)
8. [Support](#8-support)

---

### Key Features

- **GPU-only pipeline** — all brush compositing happens on the GPU via a custom blit shader; the CPU never touches pixel data during painting.
- **Works on any mesh** — cubes, spheres, characters, vehicles, architecture — if it has UVs and a `MeshCollider`, it's paintable.
- **Mobile-ready** — tested and optimized for Android and iOS with minimal draw call and memory overhead.
- **Designer-friendly** — brush colors, sizes, and presets are driven by a `ScriptableObject` asset that designers can tweak without touching code.
- **Zero dependencies** — no networking libraries, no third-party plugins, no assembly definitions to configure. Drop it in and go.

---

## 2. Requirements

| Requirement | Details |
|---|---|
| **Unity Version** | Unity 2022.3 LTS or newer (Unity 6+ recommended) |
| **Render Pipeline** | **Universal Render Pipeline (URP)** — the included shader uses URP's HLSL libraries and will not compile under Built-in RP or HDRP. |
| **UV Mapping** | Custom 3D models **must have proper, non-overlapping UV mapping** (UV channel 0). Overlapping UVs will cause the paint to appear in multiple places simultaneously. Most modeling tools (Blender, Maya, 3ds Max) generate clean UVs by default for simple meshes. |
| **Collider** | Each paintable mesh requires a `MeshCollider` so that raycasts can return `textureCoord` (UV hit data). Primitive colliders (`BoxCollider`, `SphereCollider`, etc.) do **not** provide UV coordinates and will not work. |

---

## 3. Quick Start Guide (Demo)

The fastest way to see the system in action:

1. Open the scene **`Assets/MecchaPaintSystem/Demo/PaintDemo.unity`**.
2. Press **Play**.
3. **Click and drag** on the Cube or Sphere to paint.
4. Use the keyboard shortcuts below to change colors and brush sizes:

| Key | Action |
|---|---|
| **Hold LMB / Touch** | Paint on any surface |
| **X** | Clear all canvases |
| **Tab** | Next color in palette |
| **Shift + Tab** | Previous color in palette |
| **]** | Increase brush size |
| **[** | Decrease brush size |

The demo scene includes two paintable primitives, a camera, a directional light, and a pre-configured `StandalonePaintController` with a `PaintBrushSettings` asset already assigned.

---

## 4. Custom Setup

Follow these steps to make any 3D model in your project paintable at runtime.

### Step 1 — Add a MeshCollider

Select your 3D model in the scene and add a **`MeshCollider`** component. This is required because Unity's raycast system only returns UV coordinates (`RaycastHit.textureCoord`) when the ray hits a `MeshCollider`.

> **Note:** If your model already has a different collider (e.g. `BoxCollider`), you can keep it for physics but you must also add a `MeshCollider` for painting to work.

### Step 2 — Attach the RuntimeMeshPainter Script

Add the **`RuntimeMeshPainter`** component (`Jeevsan.DynamicMeshPainter.RuntimeMeshPainter`) to the same GameObject. The script will automatically require a `Renderer` and `MeshCollider` via `[RequireComponent]`.

In the Inspector, configure:

| Field | Description |
|---|---|
| **Canvas Width / Height** | Resolution of the paint texture (default: 1024×1024). Lower values save memory on mobile. |
| **Canvas Base Color** | The background color of the canvas before any paint is applied. |
| **Starting Texture** | Optional `Texture2D` to use as the initial canvas instead of a flat color. |
| **Material Index** | Which material slot to paint on (for multi-material meshes). |
| **Texture Property Name** | The shader property that receives the paint texture (default: `_BaseMap` for URP Lit). |
| **Brush Shader** | Assign the included `Jeevsan/PaintBrush` shader. If left empty, the script falls back to `Shader.Find()`. |

### Step 3 — Ensure the Material is Opaque

Set your model's material **Surface Type** to **Opaque**. The paint system composites brush strokes by blending RGB channels on the canvas texture. Transparent surface types may produce unexpected blending artifacts.

### Step 4 — Paint via Raycast

To paint at runtime, perform a `Physics.Raycast` from your camera, check if the hit object has a `RuntimeMeshPainter`, and call `PaintAtUV()` with the UV coordinate from the hit:

```csharp
using UnityEngine;
using Jeevsan.DynamicMeshPainter;

public class MyPaintInput : MonoBehaviour
{
    [SerializeField] private Camera paintCamera;

    private void Update()
    {
        if (!Input.GetMouseButton(0)) return;

        Ray ray = paintCamera.ScreenPointToRay(Input.mousePosition);

        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            var painter = hit.collider.GetComponentInParent<RuntimeMeshPainter>();
            if (painter != null)
            {
                painter.BrushColor = Color.blue;
                painter.BrushSize  = 0.05f;
                painter.PaintAtUV(hit.textureCoord);
            }
        }
    }
}
```

For a production-ready input controller with touch support, stroke interpolation, and palette cycling, see the included **`StandalonePaintController.cs`**.

---

## 5. Brush Settings

Brush parameters can be configured in two ways:

### Option A — Direct API (Code)

Set properties directly on any `RuntimeMeshPainter` instance:

```csharp
painter.BrushColor    = Color.red;
painter.BrushSize     = 0.08f;   // UV scale, range: 0.005 – 0.4
painter.BrushHardness = 0.9f;    // 0 = soft feathered edge, 1 = hard pixel-perfect edge
painter.BrushOpacity  = 1.0f;    // 0 = fully transparent, 1 = fully opaque
```

### Option B — PaintBrushSettings ScriptableObject (Designer-Friendly)

For a data-driven workflow, create a **`PaintBrushSettings`** asset:

1. In the Project window, right-click → **Create → Jeevsan → DynamicMeshPainter → PaintBrushSettings**.
2. Configure the color palette, brush size presets, default hardness, and default opacity in the Inspector.
3. Assign the asset to the `StandalonePaintController`'s **Brush Settings** field.

The `StandalonePaintController` reads colors and sizes from the assigned `PaintBrushSettings` asset, allowing designers to iterate on the palette and brush feel without modifying any code.

| PaintBrushSettings Field | Description |
|---|---|
| **Color Palette** | Array of colors available for painting. The controller cycles through them with Tab / Shift+Tab. |
| **Brush Size Presets** | Array of UV-scale sizes. The controller cycles through them with `]` / `[`. |
| **Default Hardness** | Initial brush hardness applied at the start of each stroke. |
| **Default Opacity** | Initial brush opacity applied at the start of each stroke. |

---

## 6. API Reference

### RuntimeMeshPainter

| Member | Type | Description |
|---|---|---|
| `BrushColor` | `Color` | Get/set the active brush color. |
| `BrushSize` | `float` | Get/set the brush radius in UV space (0.005–0.4). |
| `BrushHardness` | `float` | Get/set the brush edge hardness (0–1). |
| `BrushOpacity` | `float` | Get/set the brush stroke opacity (0–1). |
| `Canvas` | `RenderTexture` | Read-only access to the GPU paint canvas. |
| `PaintAtUV(Vector2 uv)` | `void` | Paints a single stamp at the given UV coordinate. |
| `PaintAtScreen(Vector2 screenPos)` | `bool` | Raycasts from screen position and paints if this object is hit. |
| `PaintLineScreen(Vector2 from, Vector2 to, int steps)` | `void` | Interpolated stroke between two screen positions. |
| `Clear()` | `void` | Resets the canvas to the base color. |
| `ClearCanvas(Color col)` | `void` | Resets the canvas to a specific color. |
| `ReadbackCanvas()` | `Texture2D` | Copies the GPU canvas to a CPU texture (slow — use sparingly). |

### StandalonePaintController

| Member | Type | Description |
|---|---|---|
| `ActiveColor` | `Color` | Currently selected brush color. |
| `ActiveSize` | `float` | Currently selected brush size. |
| `CycleColor(int direction)` | `void` | Steps through the `PaintBrushSettings` color palette. |
| `CycleSize(int direction)` | `void` | Steps through the `PaintBrushSettings` size presets. |
| `SetColor(Color color)` | `void` | Directly sets the brush color (bypasses palette). |
| `SetBrushSize(float size)` | `void` | Directly sets the brush size (bypasses presets). |
| `ClearActivePainters()` | `void` | Clears all `RuntimeMeshPainter` canvases in the scene. |

---

## 7. File Structure

```
Assets/MecchaPaintSystem/
├── README.md                          ← You are here
├── Scripts/
│   ├── RuntimeMeshPainter.cs            ← Core GPU painter component
│   ├── PaintBrushSettings.cs          ← ScriptableObject for brush presets
│   └── StandalonePaintController.cs   ← Single-player input controller
├── Shaders/
│   └── PaintBrush.shader              ← URP blit shader for brush compositing
├── Prefabs/                           ← (Create your own prefabs here)
└── Demo/
    ├── PaintDemo.unity                ← Ready-to-play demo scene
    └── DemoPaintBrushSettings.asset   ← Pre-configured brush settings
```

---

## 8. Support

For questions, bug reports, or feature requests, please contact:

**Jeevsan Shrestha** — [jeevsanshrestha.dev@gmail.com](mailto:jeevsanshrestha.dev@gmail.com)

---

*Dynamic Mesh Painter — Paint anything, anywhere, at runtime.*
