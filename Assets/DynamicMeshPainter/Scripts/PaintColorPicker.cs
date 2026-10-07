// Jeevsan — Dynamic Mesh Painter
// PaintColorPicker.cs
// Static utility for sampling colors from a painted canvas at a specific UV coordinate.
// Used by StandalonePaintController's eyedropper mode.

using UnityEngine;

namespace Jeevsan.DynamicMeshPainter
{
    /// <summary>
    /// Provides static methods to sample colors from a RuntimeMeshPainter canvas.
    /// </summary>
    public static class PaintColorPicker
    {
        /// <summary>
        /// Picks the color at the given UV coordinate from the painter's canvas.
        /// This performs a GPU readback — do not call every frame.
        /// </summary>
        /// <param name="painter">The RuntimeMeshPainter to sample from.</param>
        /// <param name="uv">UV coordinate (0-1 range) to sample.</param>
        /// <returns>The color at the specified UV position, or Color.magenta if sampling failed.</returns>
        public static Color PickColor(RuntimeMeshPainter painter, Vector2 uv)
        {
            if (painter == null || painter.Canvas == null)
            {
                Debug.LogWarning("[PaintColorPicker] Cannot pick color — painter or canvas is null.");
                return Color.magenta;
            }

            // Readback the entire canvas to CPU (expensive but reliable)
            Texture2D tex = painter.ReadbackCanvas();

            // Convert UV to pixel coordinates
            int x = Mathf.Clamp(Mathf.FloorToInt(uv.x * tex.width), 0, tex.width - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(uv.y * tex.height), 0, tex.height - 1);

            Color color = tex.GetPixel(x, y);

            // Clean up temporary texture
            Object.Destroy(tex);

            return color;
        }

        /// <summary>
        /// Picks the color at the given UV coordinate using a single-pixel readback.
        /// More efficient than PickColor() for single samples, but slightly more complex.
        /// </summary>
        /// <param name="canvas">The RenderTexture canvas to sample from.</param>
        /// <param name="uv">UV coordinate (0-1 range) to sample.</param>
        /// <returns>The color at the specified UV position.</returns>
        public static Color PickColorFast(RenderTexture canvas, Vector2 uv)
        {
            if (canvas == null)
            {
                Debug.LogWarning("[PaintColorPicker] Cannot pick color — canvas is null.");
                return Color.magenta;
            }

            // Convert UV to pixel coordinates
            int x = Mathf.Clamp(Mathf.FloorToInt(uv.x * canvas.width), 0, canvas.width - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(uv.y * canvas.height), 0, canvas.height - 1);

            // Read back only a 1x1 pixel region
            var prev = RenderTexture.active;
            RenderTexture.active = canvas;

            Texture2D singlePixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            singlePixel.ReadPixels(new Rect(x, y, 1, 1), 0, 0);
            singlePixel.Apply();

            Color color = singlePixel.GetPixel(0, 0);

            RenderTexture.active = prev;
            Object.Destroy(singlePixel);

            return color;
        }
    }
}
