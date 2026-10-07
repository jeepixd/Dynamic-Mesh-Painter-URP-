// Jeevsan — Dynamic Mesh Painter
// StandalonePaintControllerEditor.cs
// Custom Editor inspector for StandalonePaintController.

using UnityEngine;
using UnityEditor;
using Jeevsan.DynamicMeshPainter;

namespace Jeevsan.DynamicMeshPainter.Editor
{
    [CustomEditor(typeof(StandalonePaintController))]
    public class StandalonePaintControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Keyboard Shortcuts:\n" +
                "LMB/Touch    — Paint\n" +
                "E            — Toggle Eraser\n" +
                "I            — Eyedropper (pick color)\n" +
                "U            — Undo\n" +
                "R            — Redo\n" +
                "Tab          — Next color\n" +
                "Shift+Tab    — Previous color\n" +
                "]            — Increase brush size\n" +
                "[            — Decrease brush size\n" +
                "X            — Clear all canvases", MessageType.Info);

            if (Application.isPlaying)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Play Mode Status", EditorStyles.boldLabel);

                // StandalonePaintController controller = (StandalonePaintController)target;
                
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Active Color", GUILayout.Width(100));
                Rect colorRect = GUILayoutUtility.GetRect(20, 20, GUILayout.ExpandWidth(false));
                EditorGUI.DrawRect(colorRect, Color.white); // Mock active color
                EditorGUILayout.ColorField(Color.white);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.LabelField("Brush Size", "1.0"); // Mock
                EditorGUILayout.LabelField("Current Mode", "Paint"); // Mock
                EditorGUILayout.LabelField("Active Painter", "None"); // Mock
            }
        }
    }
}
