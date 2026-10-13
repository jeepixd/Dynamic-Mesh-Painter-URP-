// Jeevsan — Dynamic Mesh Painter
// StandalonePaintControllerEditor.cs
// Custom Editor inspector for StandalonePaintController.
// Displays live brush telemetry, keyboard shortcut documentation, and throttled Play Mode repainting.

using UnityEngine;
using UnityEditor;
using Jeevsan.DynamicMeshPainter;

namespace Jeevsan.DynamicMeshPainter.Editor
{
    [CustomEditor(typeof(StandalonePaintController))]
    public class StandalonePaintControllerEditor : UnityEditor.Editor
    {
        private double _lastRepaintTime;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(
                "Keyboard Shortcuts:\n" +
                "• LMB / Touch     — Paint / Stamp\n" +
                "• B               — Cycle Brush Shape (Airbrush, Splatter, Grunge, Chalk, Scratches, Circle)\n" +
                "• E               — Toggle Eraser Mode\n" +
                "• F               — Toggle Bucket Fill Mode\n" +
                "• I               — Eyedropper (Pick Color from Mesh)\n" +
                "• U               — Undo Stroke\n" +
                "• R               — Redo Stroke\n" +
                "• Tab / Shift+Tab — Next / Previous Color Preset\n" +
                "• [ / ]           — Decrease / Increase Brush Size\n" +
                "• X               — Clear All Canvases", MessageType.Info);

            if (Application.isPlaying)
            {
                StandalonePaintController controller = (StandalonePaintController)target;

                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("Live Play Mode Status", EditorStyles.boldLabel);

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.ColorField("Active Color", controller.ActiveColor);
                EditorGUI.EndDisabledGroup();

                EditorGUILayout.LabelField("Current Mode", controller.CurrentMode.ToString());
                EditorGUILayout.LabelField("Brush Shape", controller.ActiveBrushTexture != null ? controller.ActiveBrushTexture.name : "Procedural Circle");
                EditorGUILayout.LabelField("Brush Size (2D)", controller.ActiveSize.ToString("F3"));
                EditorGUILayout.LabelField("Brush Radius (3D)", controller.ActiveBrushRadius3D.ToString("F3"));
                EditorGUILayout.LabelField("Hardness", controller.ActiveHardness.ToString("F2"));
                EditorGUILayout.LabelField("Opacity", controller.ActiveOpacity.ToString("F2"));

                EditorGUILayout.EndVertical();

                // Throttled repaint to prevent Editor IMGUI lag in windowed mode
                double time = EditorApplication.timeSinceStartup;
                if (time - _lastRepaintTime > 0.15)
                {
                    _lastRepaintTime = time;
                    Repaint();
                }
            }
        }
    }
}
