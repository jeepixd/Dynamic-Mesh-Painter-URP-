# Changelog

All notable changes to Dynamic Mesh Painter (URP) will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.2.0] - 2026-10-09

### Added
- **Multiplayer Late-Join Synchronization (`NetworkMeshPainter`)** — Added dedicated Unity Netcode for GameObjects (NGO) component. Synchronizes live 2D and 3D strokes in real time with ultra-low bandwidth, and automatically transfers chunked, MTU-safe PNG snapshots to late-joining players.
- **Transform-Invariant 3D Undo/Redo** — 3D projection strokes now record local-space coordinates (`localPos`, `localNormal`). Replaying strokes through Undo/Redo now dynamically evaluates against the object's current world transform, ensuring strokes never miss moving or rotating objects.
- **Per-Frame Mesh Bake Caching** — Optimized `RuntimeMeshPainter` on `SkinnedMeshRenderer`s by caching baked deformed meshes per-frame, reducing CPU baking overhead by up to 50x during multi-step stroke interpolation.
- **Mesh Topology Caching** — Added `MeshTopologyCache` to `SkinnedMeshRaycaster`, eliminating native C++ to managed C# memory copies on every raycast hit.

### Changed
- **Decoupled Collider Requirements** — Removed `[RequireComponent(typeof(MeshCollider))]` from `RuntimeMeshPainter`. The component now natively supports character prefabs with `CapsuleCollider`, `BoxCollider`, or ragdoll bones.
- **3D Sticker Mixamo Fix** — Applied the unified `GetTargetMeshForDraw` baking pipeline to `StampSticker3D`, eliminating bone scale offsets for 3D decal stamps.
- **Flood Fill Safety** — Capped ping-pong dilation iterations to 256 to prevent GPU watchdog/TDR timeouts on mobile and WebGL platforms.

## [1.1.0] - 2026-10-07

### Added
- **True 3D Decal Projection Mode** — Added `Project3D` mode utilizing `PaintBrush3D.shader`. Projects brush strokes based on world-space 3D Euclidean distance instead of 2D UV mapping, seamlessly painting across UV seams and discontinuous islands.
- **Skinned Mesh Painting Support** — Built a high-performance GPU Compute Shader (`SkinnedMeshRaycaster`) that accurately calculates ray-triangle intersections against dynamically deforming animated bones without relying on heavy CPU Physics baking.
- **Flood Fill Mode** — Added `BrushMode.Fill` and a `Jeevsan/FloodFill` shader to instantly bucket-fill meshes.
- **Mixamo Offset Support** — Solved a common character issue where massive bone scaling (e.g., Mixamo's 100x scale factor) causes decal offsets. The engine automatically bakes the exact deformed mesh state to perfectly align the 3D projection.

### Changed
- **Memory-Optimized Undo/Redo Engine** — Completely rewrote `PaintCanvasHistory`. Replaced the VRAM-heavy `RenderTexture` ring buffer (which consumed ~80MB+ per object) with a lightweight `PaintCommand` history struct list. Reduces memory footprint to less than 5MB while maintaining instant stroke replay.
- **Undo / Redo Shortcuts** — Changed from `Ctrl+Z` and `Ctrl+Y` to `U` and `R` to permanently prevent global undo conflicts with the Unity Editor.

## [1.0.0] - 2026-10-02

### Added
- **Save/Load System** — Save painted canvases as PNG or JPG files. Load saved paintings back onto any canvas. PlayerPrefs-based persistence for simple use cases (WebGL, mobile).
- **Eraser Tool** — Toggle eraser mode with `E` key. Eraser restores the canvas base color using the same GPU pipeline as the brush.
- **Custom Brush Shapes** — Support for texture-based brush stamps. Assign any grayscale texture as a brush tip (star, square, scatter, ink, etc.). Procedural circle fallback when no texture is assigned.
- **Color Picker / Eyedropper** — Pick colors directly from the painted canvas. Press `I` to activate, click to sample, auto-returns to paint mode.
- **Events API** — Six C# events for external integration: `OnStrokeBegin`, `OnStrokeEnd`, `OnPaintStamp`, `OnCanvasCleared`, `OnUndo`, `OnRedo`.
- **Custom Editor Inspectors** — Rich Inspector UI for all three core components:
  - `RuntimeMeshPainter`: Live canvas preview, clear/save buttons, undo/redo controls, validation warnings.
  - `PaintBrushSettings`: Visual color palette with swatch editor, size preset visualization, brush texture thumbnails.
  - `StandalonePaintController`: Keyboard shortcut reference, live brush state display.
- **Assembly Definitions** — Proper `Jeevsan.DynamicMeshPainter` and `Jeevsan.DynamicMeshPainter.Editor` assembly definitions for clean compilation isolation.
- **Zero-Alloc Raycasting** — Replaced `Physics.RaycastAll()` with `Physics.RaycastNonAlloc()` and allocation-free insertion sort. Zero GC allocations during painting.

### Changed
- **PaintBrush Shader** — Extended with `_BrushTex` texture sampling and `_UseBrushTex` toggle for custom brush shapes. Single shader handles both procedural and texture-based brushes.
- **RuntimeMeshPainter** — Added `BrushMode` enum (Paint/Erase), stroke lifecycle methods (`BeginStroke`/`EndStroke`), and exposed canvas properties for editor and utility access.
- **StandalonePaintController** — Added eraser toggle (`E`), eyedropper (`I`), mode-aware hover cursor, and multi-mesh collision volume prioritization.
- **PaintBrushSettings** — Added `BrushTextures` array for custom brush shape assets.

### Fixed
- GC allocation spikes during painting caused by `Physics.RaycastAll()` and lambda-based `Array.Sort()`.

## [0.9.0] - 2026-08-12

### Added
- Initial submission. GPU-accelerated UV-space mesh painting for URP.
- Core `RuntimeMeshPainter` component with configurable canvas and brush settings.
- `StandalonePaintController` with mouse/touch input, stroke interpolation, and hover cursor.
- `PaintBrushSettings` ScriptableObject for designer-friendly palette and size presets.
- `PaintBrush.shader` — URP HLSL blit shader with hardness and opacity control.
- Demo scene with paintable primitives.
- Comprehensive README documentation.
