// Jeevsan — Dynamic Mesh Painter
// RuntimeMeshPainterEditor.cs
// Custom Editor inspector for RuntimeMeshPainter.
// Shows validation warnings, live canvas preview, and painting controls in Play Mode.

using UnityEngine;
using UnityEditor;
using Jeevsan.DynamicMeshPainter;

namespace Jeevsan.DynamicMeshPainter.Editor
{
    [CustomEditor(typeof(RuntimeMeshPainter))]
    public class RuntimeMeshPainterEditor : UnityEditor.Editor
    {
        private Texture2D _previewTexture;
        private bool _showProperties = true;

        public override void OnInspectorGUI()
        {
            RuntimeMeshPainter painter = (RuntimeMeshPainter)target;

            serializedObject.Update();

            // ===================== Default Properties Foldout =====================
            _showProperties = EditorGUILayout.Foldout(_showProperties, "Properties", true);
            if (_showProperties)
            {
                EditorGUI.indentLevel++;
                SerializedProperty prop = serializedObject.GetIterator();
                if (prop.NextVisible(true))
                {
                    do
                    {
                        if (prop.name != "m_Script")
                            EditorGUILayout.PropertyField(prop, true);
                    }
                    while (prop.NextVisible(false));
                }
                EditorGUI.indentLevel--;
            }

            serializedObject.ApplyModifiedProperties();

            // ===================== Validation =====================
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);

            if (painter.GetComponent<MeshCollider>() == null)
            {
                EditorGUILayout.HelpBox(
                    "This GameObject requires a MeshCollider for raycast-based painting. " +
                    "Primitive colliders (Box, Sphere, Capsule) do not provide UV coordinates.",
                    MessageType.Error);
            }

            if (painter.GetComponent<Renderer>() == null)
            {
                EditorGUILayout.HelpBox(
                    "This GameObject requires a Renderer component.",
                    MessageType.Error);
            }

            SerializedProperty brushShaderProp = serializedObject.FindProperty("brushShader");
            if (brushShaderProp != null && brushShaderProp.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox(
                    "Brush Shader is not assigned. It will be auto-detected at runtime via Shader.Find(). " +
                    "For builds, assign the shader directly to ensure it is included.",
                    MessageType.Warning);
            }

            // ===================== Play Mode Controls =====================
            if (Application.isPlaying && painter.Canvas != null)
            {
                EditorGUILayout.Space(10);
                EditorGUILayout.LabelField("Play Mode Controls", EditorStyles.boldLabel);

                // --- Canvas Preview ---
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Refresh Preview", GUILayout.Width(120)))
                {
                    if (_previewTexture != null)
                        DestroyImmediate(_previewTexture);
                    _previewTexture = painter.ReadbackCanvas();
                }
                EditorGUILayout.EndHorizontal();

                if (_previewTexture != null)
                {
                    EditorGUILayout.Space(4);
                    Rect rect = GUILayoutUtility.GetRect(128, 128, GUILayout.ExpandWidth(false));
                    rect.x = (EditorGUIUtility.currentViewWidth - 128) / 2f;
                    EditorGUI.DrawPreviewTexture(rect, _previewTexture);
                    EditorGUILayout.Space(4);
                }

                // --- Action Buttons ---
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Clear Canvas"))
                {
                    painter.Clear();
                    RefreshPreview(painter);
                }
                if (GUILayout.Button("Save as PNG..."))
                {
                    string path = EditorUtility.SaveFilePanel("Save Canvas as PNG", "", "painting", "png");
                    if (!string.IsNullOrEmpty(path))
                    {
                        PaintCanvasSaver.SaveToPNG(painter, path);
                    }
                }
                EditorGUILayout.EndHorizontal();

                // --- Undo / Redo ---
                EditorGUILayout.Space(4);
                EditorGUILayout.BeginHorizontal();
                GUI.enabled = painter.CanUndo;
                if (GUILayout.Button($"Undo ({painter.UndoStepsAvailable} steps)"))
                {
                    painter.Undo();
                    RefreshPreview(painter);
                }
                GUI.enabled = painter.CanRedo;
                if (GUILayout.Button($"Redo ({painter.RedoStepsAvailable} steps)"))
                {
                    painter.Redo();
                    RefreshPreview(painter);
                }
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();

                // --- Brush Status ---
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("Brush Status", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Mode", painter.CurrentBrushMode.ToString());
                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.ColorField("Color", painter.BrushColor);
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.LabelField("Size", painter.BrushSize.ToString("F3"));
                EditorGUILayout.LabelField("Hardness", painter.BrushHardness.ToString("F2"));
                EditorGUILayout.LabelField("Opacity", painter.BrushOpacity.ToString("F2"));

                if (painter.BrushTexture != null)
                    EditorGUILayout.LabelField("Brush Shape", painter.BrushTexture.name);
                else
                    EditorGUILayout.LabelField("Brush Shape", "Procedural Circle");

                // Force continuous repaint in play mode for live status
                Repaint();
            }
        }

        private void RefreshPreview(RuntimeMeshPainter painter)
        {
            if (_previewTexture != null)
                DestroyImmediate(_previewTexture);
            _previewTexture = painter.ReadbackCanvas();
        }

        private void OnDisable()
        {
            if (_previewTexture != null)
            {
                DestroyImmediate(_previewTexture);
                _previewTexture = null;
            }
        }
    }
}
