// Jeevsan — Dynamic Mesh Painter
// PaintBrushSettings.cs
// ScriptableObject asset holding color palette and brush size presets.
// Assign an instance of this to StandalonePaintController for designer-friendly tweaking.

using UnityEngine;

namespace Jeevsan.DynamicMeshPainter
{
    /// <summary>
    /// Data asset that stores color palette and brush size presets.
    /// Create via: Assets > Create > Jeevsan > DynamicMeshPainter > PaintBrushSettings
    /// </summary>
    [CreateAssetMenu(fileName = "PaintBrushSettings",
                     menuName = "Jeevsan/DynamicMeshPainter/PaintBrushSettings",
                     order = 0)]
    public class PaintBrushSettings : ScriptableObject
    {
        [Header("Color Palette")]
        [Tooltip("List of colors available to the painter. StandalonePaintController cycles through these.")]
        public Color[] ColorPalette = new Color[]
        {
            Color.red,
            new Color(1f, 0.5f, 0f),  // Orange
            Color.yellow,
            Color.green,
            Color.cyan,
            Color.blue,
            new Color(0.6f, 0f, 1f),  // Purple
            Color.white,
            Color.black,
        };

        [Header("Brush Size Presets (UV scale, 0.005 – 0.4)")]
        [Tooltip("Preset brush sizes. StandalonePaintController cycles through these.")]
        public float[] BrushSizePresets = new float[] { 0.02f, 0.05f, 0.1f, 0.2f };

        [Header("Brush Defaults")]
        [Tooltip("Initial hardness (0 = fully feathered, 1 = hard edge).")]
        [Range(0f, 1f)]
        public float DefaultHardness = 0.8f;

        [Tooltip("Initial opacity (0 = transparent, 1 = fully opaque).")]
        [Range(0f, 1f)]
        public float DefaultOpacity = 1.0f;

        // ========================= Accessors =================================

        /// <summary>Returns the color at index i, clamped to palette bounds. Falls back to red.</summary>
        public Color GetColorByIndex(int i)
            => (i >= 0 && i < ColorPalette.Length) ? ColorPalette[i] : Color.red;

        /// <summary>Returns the brush size at index i, clamped to preset bounds. Falls back to 0.04.</summary>
        public float GetSizeByIndex(int i)
            => (i >= 0 && i < BrushSizePresets.Length) ? BrushSizePresets[i] : 0.04f;

        /// <summary>Total number of colors in the palette.</summary>
        public int ColorCount => ColorPalette != null ? ColorPalette.Length : 0;

        /// <summary>Total number of size presets.</summary>
        public int SizePresetCount => BrushSizePresets != null ? BrushSizePresets.Length : 0;
    }
}
