# UI Integration Guide — Dynamic Mesh Painter (URP)

Welcome! If you've been hired to build the UI for this asset, your job is incredibly easy. **You do not need to write any raycasting, physics, shader, or painting logic.** The backend engine is completely decoupled and handles 100% of the math (including Compute Shaders for animated characters and 3D Decal Projection).

Your only job is to build a nice Unity Canvas (using uGUI or UI Toolkit) and connect your buttons and sliders to the **`StandalonePaintController`**.

---

## 1. The Core Architecture
* **`StandalonePaintController`**: The "Manager". It sits on the Camera (or an empty GameObject) and tracks the mouse/touch. This is what your UI will talk to.
* **`RuntimeMeshPainter`**: The "Canvas". This sits on the 3D models (like the Zombie or the Wall). It holds the GPU RenderTexture and the Undo history.

---

## 2. API Reference (How to hook up your UI)

All of the following properties exist on the `StandalonePaintController`. You can get a reference to it via Inspector drag-and-drop or `FindObjectOfType<StandalonePaintController>()`.

### Changing the Brush Color (Color Picker)
```csharp
// Just set the color directly. The engine handles the rest.
paintController.ActiveColor = new Color(1f, 0f, 0f, 1f); // Red
```

### Changing the Brush Size (Slider)
```csharp
// For standard 2D UV mode (Range: 0.005f to 0.4f)
paintController.ActiveSize = 0.05f; 

// For True 3D Projection mode (Range: real world Unity meters, e.g., 0.1f = 10cm)
paintController.ActiveBrushRadius3D = 0.15f;
```

### Changing Tools (Buttons)
```csharp
// Switch to Paintbrush
paintController.CurrentMode = BrushMode.Paint;

// Switch to Eraser
paintController.CurrentMode = BrushMode.Erase;

// Switch to Paint Bucket (Flood Fill)
paintController.CurrentMode = BrushMode.Fill;
```

### Switching Projection Modes
```csharp
// The cheap, standard way (fastest, but breaks on UV seams)
paintController.ProjectionMode = PaintProjectionMode.UV2D;

// The AAA way (projects a 3D decal into world space, wraps seamlessly over cuts)
paintController.ProjectionMode = PaintProjectionMode.Project3D;
```

---

## 3. Global Undo / Redo / Clear Actions

When the user clicks "Undo", you don't undo the *controller*, you undo the *canvas* they were painting on. The controller conveniently tracks the last painted canvas for you.

```csharp
public void OnClick_Undo()
{
    RuntimeMeshPainter canvas = paintController.LastPaintedCanvas;
    if (canvas != null)
    {
        canvas.Undo();
    }
}

public void OnClick_Redo()
{
    RuntimeMeshPainter canvas = paintController.LastPaintedCanvas;
    if (canvas != null)
    {
        canvas.Redo();
    }
}

public void OnClick_Clear()
{
    RuntimeMeshPainter canvas = paintController.LastPaintedCanvas;
    if (canvas != null)
    {
        canvas.Clear();
    }
}
```

---

## 4. CRITICAL: Blocking UI Clicks
The most common bug in painting assets is the user clicking a UI button, and the brush accidentally painting on the wall *behind* the UI button.

To prevent this, ensure your Canvas has a **Graphic Raycaster** component, and that an **EventSystem** exists in the scene. 

If you are writing a custom mouse-manager, check if the mouse is over the UI before letting the user paint:
```csharp
if (UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
{
    // The user is clicking a UI button, don't let them paint!
}
```
*(Note: The built-in StandalonePaintController already does basic physics checks, but UI blocking should be managed globally by your game's state machine).*
