// Jeevsan — Dynamic Mesh Painter
// PaintBrushSettingsEditor.cs
// Custom Editor inspector for PaintBrushSettings.

using UnityEngine;
using UnityEditor;
using Jeevsan.DynamicMeshPainter;

namespace Jeevsan.DynamicMeshPainter.Editor
{
    [CustomEditor(typeof(PaintBrushSettings))]
    public class PaintBrushSettingsEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField("Color Palette", EditorStyles.boldLabel);
            SerializedProperty paletteProp = serializedObject.FindProperty("ColorPalette");
            
            if (paletteProp != null)
            {
                int count = paletteProp.arraySize;
                
                EditorGUILayout.BeginHorizontal();
                for (int i = 0; i < count; i++)
                {
                    if (i > 0 && i % 5 == 0)
                    {
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.BeginHorizontal();
                    }
                    
                    SerializedProperty colorProp = paletteProp.GetArrayElementAtIndex(i);
                    Rect colorRect = GUILayoutUtility.GetRect(40, 40, GUILayout.ExpandWidth(false));
                    EditorGUI.DrawRect(colorRect, colorProp.colorValue);
                    colorProp.colorValue = EditorGUI.ColorField(colorRect, GUIContent.none, colorProp.colorValue, false, false, false);
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("+", GUILayout.Width(30)))
                {
                    paletteProp.arraySize++;
                }
                if (GUILayout.Button("-", GUILayout.Width(30)) && paletteProp.arraySize > 0)
                {
                    paletteProp.arraySize--;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Size Presets", EditorStyles.boldLabel);
            SerializedProperty sizesProp = serializedObject.FindProperty("SizePresets");
            if (sizesProp != null)
            {
                for (int i = 0; i < sizesProp.arraySize; i++)
                {
                    SerializedProperty sizeProp = sizesProp.GetArrayElementAtIndex(i);
                    sizeProp.floatValue = EditorGUILayout.Slider($"Size {i+1}", sizeProp.floatValue, 0.01f, 10f);
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Brush Textures", EditorStyles.boldLabel);
            SerializedProperty texturesProp = serializedObject.FindProperty("BrushTextures");
            if (texturesProp != null)
            {
                EditorGUILayout.BeginHorizontal();
                for (int i = 0; i < texturesProp.arraySize; i++)
                {
                    if (i > 0 && i % 4 == 0)
                    {
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.BeginHorizontal();
                    }
                    SerializedProperty texProp = texturesProp.GetArrayElementAtIndex(i);
                    texProp.objectReferenceValue = EditorGUILayout.ObjectField(texProp.objectReferenceValue, typeof(Texture2D), false, GUILayout.Width(64), GUILayout.Height(64));
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Defaults", EditorStyles.boldLabel);
            SerializedProperty defaultHardness = serializedObject.FindProperty("DefaultHardness");
            if (defaultHardness != null)
            {
                EditorGUILayout.Slider(defaultHardness, 0f, 1f, "Default Hardness");
            }
            
            SerializedProperty defaultOpacity = serializedObject.FindProperty("DefaultOpacity");
            if (defaultOpacity != null)
            {
                EditorGUILayout.Slider(defaultOpacity, 0f, 1f, "Default Opacity");
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
