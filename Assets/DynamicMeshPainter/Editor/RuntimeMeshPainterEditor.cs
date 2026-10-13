// Jeevsan — Dynamic Mesh Painter
// RuntimeMeshPainterEditor.cs
// Enhanced Custom Editor inspector for RuntimeMeshPainter.
// Features 1-Click Setup Wizard, Mesh UV Diagnostic Validator, and Play Mode Controls.

using System.Collections.Generic;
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
        private bool _showDiagnostics = true;
        private double _lastRepaintTime;

        // Cached UV diagnosis results
        private Mesh _lastDiagnosedMesh;
        private UVDiagnosisResult _diagnosisResult = UVDiagnosisResult.NotRun;
        private string _diagnosisMessage = "";

        private enum UVDiagnosisResult
        {
            NotRun,
            ValidUniqueUVs,
            MirroredOrOverlappingUVs,
            MissingUVs,
            OutOfBoundsUVs
        }

        public override void OnInspectorGUI()
        {
            RuntimeMeshPainter painter = (RuntimeMeshPainter)target;

            serializedObject.Update();

            // ===================== 1-Click Setup Wizard Header =====================
            DrawSetupWizardHeader(painter);

            EditorGUILayout.Space(8);

            // ===================== Default Properties Foldout =====================
            _showProperties = EditorGUILayout.Foldout(_showProperties, "Painter Settings", true, EditorStyles.foldoutHeader);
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

            EditorGUILayout.Space(8);

            // ===================== Validation & Status =====================
            DrawValidationSection(painter);

            EditorGUILayout.Space(8);

            // ===================== Mesh & UV Diagnostics ===================
            DrawUVDiagnosticsSection(painter);

            // ===================== Play Mode Controls =====================
            if (Application.isPlaying && painter.Canvas != null)
            {
                DrawPlayModeControls(painter);
            }
        }

        // =========================================================================
        // Setup Wizard Toolbar
        // =========================================================================

        private void DrawSetupWizardHeader(RuntimeMeshPainter painter)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Dynamic Mesh Painter", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            GUILayout.Label("v1.2.0", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(
                "Click below to automatically configure shaders, materials, and colliders for this object.",
                MessageType.None);

            GUI.backgroundColor = new Color(0.35f, 0.85f, 0.45f);
            if (GUILayout.Button("⚡ 1-Click Setup Paintable Mesh", GUILayout.Height(32)))
            {
                ExecuteOneClickSetup(painter);
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.EndVertical();
        }

        public static void ExecuteOneClickSetup(RuntimeMeshPainter painter)
        {
            if (painter == null) return;

            Undo.RecordObject(painter, "1-Click Setup Paintable Mesh");
            GameObject go = painter.gameObject;

            // 1. Detect Renderer Type
            Renderer rend = go.GetComponent<Renderer>();
            if (rend == null)
            {
                EditorUtility.DisplayDialog(
                    "Renderer Missing",
                    "This GameObject does not have a Renderer component (MeshRenderer or SkinnedMeshRenderer). Please add one first.",
                    "OK");
                return;
            }

            // 2. Handle Colliders for Static Meshes
            if (rend is MeshRenderer)
            {
                MeshFilter mf = go.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    MeshCollider mc = go.GetComponent<MeshCollider>();
                    if (mc == null)
                    {
                        mc = Undo.AddComponent<MeshCollider>(go);
                    }
                    if (mc != null && mc.sharedMesh == null)
                    {
                        Undo.RecordObject(mc, "Assign MeshCollider Mesh");
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
            }
            else if (rend is SkinnedMeshRenderer)
            {
                // SkinnedMeshRenderer uses GPU Compute raycasting; ensure vertexBufferTarget is accessible
                // and explain to user no MeshCollider is needed.
            }

            // 3. Auto-link Shaders
            SerializedObject so = new SerializedObject(painter);
            so.Update();

            SerializedProperty brushShaderProp = so.FindProperty("brushShader");
            if (brushShaderProp != null && brushShaderProp.objectReferenceValue == null)
            {
                Shader bs = Shader.Find("Jeevsan/PaintBrush");
                if (bs != null) brushShaderProp.objectReferenceValue = bs;
            }

            SerializedProperty brush3DShaderProp = so.FindProperty("brush3DShader");
            if (brush3DShaderProp != null && brush3DShaderProp.objectReferenceValue == null)
            {
                Shader b3s = Shader.Find("Jeevsan/PaintBrush3D");
                if (b3s != null) brush3DShaderProp.objectReferenceValue = b3s;
            }

            SerializedProperty floodFillShaderProp = so.FindProperty("floodFillShader");
            if (floodFillShaderProp != null && floodFillShaderProp.objectReferenceValue == null)
            {
                Shader ffs = Shader.Find("Jeevsan/FloodFill");
                if (ffs != null) floodFillShaderProp.objectReferenceValue = ffs;
            }

            // 4. Verify Material Texture Property Name
            SerializedProperty texProp = so.FindProperty("texturePropertyName");
            if (rend.sharedMaterial != null && texProp != null)
            {
                if (rend.sharedMaterial.HasProperty("_BaseMap"))
                {
                    texProp.stringValue = "_BaseMap"; // Standard URP Lit
                }
                else if (rend.sharedMaterial.HasProperty("_MainTex"))
                {
                    texProp.stringValue = "_MainTex"; // Standard Legacy / Unlit
                }
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(painter);

            Debug.Log($"[RuntimeMeshPainter] Successfully configured '{go.name}' for runtime mesh painting!");
        }

        // =========================================================================
        // Validation & Warnings Section
        // =========================================================================

        private void DrawValidationSection(RuntimeMeshPainter painter)
        {
            EditorGUILayout.LabelField("Component Validation", EditorStyles.boldLabel);

            Renderer rend = painter.GetComponent<Renderer>();
            if (rend == null)
            {
                EditorGUILayout.HelpBox("Missing Renderer component (MeshRenderer or SkinnedMeshRenderer required).", MessageType.Error);
                return;
            }

            if (rend is MeshRenderer)
            {
                MeshCollider mc = painter.GetComponent<MeshCollider>();
                if (mc == null)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    EditorGUILayout.HelpBox(
                        "Static Mesh detected without a MeshCollider. Raycast painting requires a MeshCollider.",
                        MessageType.Warning);
                    if (GUILayout.Button("Add & Configure MeshCollider"))
                    {
                        Undo.RecordObject(painter.gameObject, "Add MeshCollider");
                        MeshCollider newMc = Undo.AddComponent<MeshCollider>(painter.gameObject);
                        MeshFilter mf = painter.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            newMc.sharedMesh = mf.sharedMesh;
                        }
                    }
                    EditorGUILayout.EndVertical();
                }
            }
            else if (rend is SkinnedMeshRenderer)
            {
                EditorGUILayout.HelpBox(
                    "Animated SkinnedMeshRenderer detected. Painting uses GPU Compute Shader Raycasting (MeshCollider is not required).",
                    MessageType.Info);
            }

            // Material Check
            if (rend.sharedMaterial == null)
            {
                EditorGUILayout.HelpBox(
                    "No material assigned to this Renderer. Please assign a material with a valid texture slot (_BaseMap or _MainTex).",
                    MessageType.Warning);
            }

            // Shaders Check
            SerializedProperty brushShaderProp = serializedObject.FindProperty("brushShader");
            SerializedProperty brush3DShaderProp = serializedObject.FindProperty("brush3DShader");
            SerializedProperty floodFillShaderProp = serializedObject.FindProperty("floodFillShader");

            bool missingShaders = (brushShaderProp != null && brushShaderProp.objectReferenceValue == null) ||
                                  (brush3DShaderProp != null && brush3DShaderProp.objectReferenceValue == null) ||
                                  (floodFillShaderProp != null && floodFillShaderProp.objectReferenceValue == null);

            if (missingShaders)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.HelpBox(
                    "One or more painting shaders are not directly linked. In player builds, auto-detection via Shader.Find() may fail if shaders are not in Always Included Shaders.",
                    MessageType.Warning);
                if (GUILayout.Button("Auto-Link Painting Shaders"))
                {
                    serializedObject.Update();
                    if (brushShaderProp.objectReferenceValue == null)
                        brushShaderProp.objectReferenceValue = Shader.Find("Jeevsan/PaintBrush");
                    if (brush3DShaderProp.objectReferenceValue == null)
                        brush3DShaderProp.objectReferenceValue = Shader.Find("Jeevsan/PaintBrush3D");
                    if (floodFillShaderProp.objectReferenceValue == null)
                        floodFillShaderProp.objectReferenceValue = Shader.Find("Jeevsan/FloodFill");
                    serializedObject.ApplyModifiedProperties();
                }
                EditorGUILayout.EndVertical();
            }
        }

        // =========================================================================
        // Mesh & UV Diagnostics
        // =========================================================================

        private void DrawUVDiagnosticsSection(RuntimeMeshPainter painter)
        {
            _showDiagnostics = EditorGUILayout.Foldout(_showDiagnostics, "Mesh & UV Diagnostics", true, EditorStyles.foldoutHeader);
            if (!_showDiagnostics) return;

            Mesh mesh = painter.GetTargetMesh();
            if (mesh == null)
            {
                EditorGUILayout.HelpBox("No target mesh found on Renderer.", MessageType.Warning);
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Mesh Metadata
            EditorGUILayout.LabelField($"Target Mesh: {mesh.name}", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Vertices: {mesh.vertexCount:N0}  |  Triangles: {(mesh.triangles.Length / 3):N0}  |  Submeshes: {mesh.subMeshCount}");

            bool hasUV0 = mesh.uv != null && mesh.uv.Length > 0;
            bool hasUV1 = mesh.uv2 != null && mesh.uv2.Length > 0;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("UV0 (Primary):", GUILayout.Width(110));
            EditorGUILayout.LabelField(hasUV0 ? "✅ Present" : "❌ Missing", hasUV0 ? EditorStyles.boldLabel : EditorStyles.label);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("UV1 (Lightmap):", GUILayout.Width(110));
            EditorGUILayout.LabelField(hasUV1 ? "✅ Present" : "⚪ None", EditorStyles.label);
            EditorGUILayout.EndHorizontal();

            if (!hasUV0)
            {
                EditorGUILayout.HelpBox("This mesh does not have UV channel 0. Painting cannot be applied without UV coordinates.", MessageType.Error);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.Space(4);

            // Run Diagnostics Button
            if (_lastDiagnosedMesh != mesh || _diagnosisResult == UVDiagnosisResult.NotRun)
            {
                if (GUILayout.Button("🔍 Run Mesh UV Diagnostics"))
                {
                    RunUVDiagnosis(mesh);
                }
            }
            else
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Re-run Diagnostics", GUILayout.Width(140)))
                {
                    RunUVDiagnosis(mesh);
                }
                EditorGUILayout.EndHorizontal();
            }

            // Diagnosis Output
            if (_diagnosisResult != UVDiagnosisResult.NotRun && _lastDiagnosedMesh == mesh)
            {
                EditorGUILayout.Space(4);
                switch (_diagnosisResult)
                {
                    case UVDiagnosisResult.ValidUniqueUVs:
                        EditorGUILayout.HelpBox(_diagnosisMessage, MessageType.Info);
                        break;
                    case UVDiagnosisResult.MirroredOrOverlappingUVs:
                        EditorGUILayout.HelpBox(_diagnosisMessage, MessageType.Warning);
                        break;
                    case UVDiagnosisResult.OutOfBoundsUVs:
                        EditorGUILayout.HelpBox(_diagnosisMessage, MessageType.Info);
                        break;
                    case UVDiagnosisResult.MissingUVs:
                        EditorGUILayout.HelpBox(_diagnosisMessage, MessageType.Error);
                        break;
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void RunUVDiagnosis(Mesh mesh)
        {
            _lastDiagnosedMesh = mesh;

            Vector2[] uvs = mesh.uv;
            Vector3[] vertices = mesh.vertices;

            if (uvs == null || uvs.Length == 0)
            {
                _diagnosisResult = UVDiagnosisResult.MissingUVs;
                _diagnosisMessage = "❌ Missing UVs: No UV coordinates found on channel 0.";
                return;
            }

            // Check for out of bounds UVs (tiled textures)
            int outOfBoundsCount = 0;
            int sampleCount = Mathf.Min(uvs.Length, 3000);

            for (int i = 0; i < sampleCount; i++)
            {
                Vector2 uv = uvs[i];
                if (uv.x < -0.05f || uv.x > 1.05f || uv.y < -0.05f || uv.y > 1.05f)
                {
                    outOfBoundsCount++;
                }
            }

            // Fast Mirrored / Overlapping UV Detection
            // Checks whether 3D symmetrical or physically separated vertices share identical UV coordinates.
            bool mirroredDetected = false;
            int mirroredPairs = 0;

            if (vertices != null && vertices.Length == uvs.Length)
            {
                // Spatial binning of UV coordinates to detect distant vertices occupying the same UV point
                Dictionary<int, int> uvMap = new Dictionary<int, int>(sampleCount);

                for (int i = 0; i < sampleCount; i++)
                {
                    Vector2 uv = uvs[i];
                    // Quantize UV to 3 decimal places (approx 1 pixel at 1024x1024)
                    int key = ((int)(uv.x * 500f) * 397) ^ (int)(uv.y * 500f);

                    if (uvMap.TryGetValue(key, out int previousIndex))
                    {
                        float dist3D = Vector3.Distance(vertices[i], vertices[previousIndex]);
                        // If vertices are far apart in 3D (> 0.08m) but have the same UV, it's overlapping/mirrored!
                        if (dist3D > 0.08f)
                        {
                            mirroredPairs++;
                            if (mirroredPairs > 3)
                            {
                                mirroredDetected = true;
                                break;
                            }
                        }
                    }
                    else
                    {
                        uvMap[key] = i;
                    }
                }
            }

            if (mirroredDetected)
            {
                _diagnosisResult = UVDiagnosisResult.MirroredOrOverlappingUVs;
                _diagnosisMessage =
                    "⚠️ Mirrored or Overlapping UVs Detected:\n" +
                    "Symmetrical/separated vertices share identical UV coordinates (common in Mixamo & character models).\n\n" +
                    "• 2D UV Mode: Painting one side will mirror onto the other.\n" +
                    "• 3D Decal Mode: Projects accurately in world space, but shared pixels will reflect.\n\n" +
                    "💡 Recommendation: In the Model Import Settings, check 'Generate Lightmap UVs' or unwrap non-overlapping UVs in 3D software (Blender/Maya).";
            }
            else if (outOfBoundsCount > (sampleCount * 0.1f))
            {
                _diagnosisResult = UVDiagnosisResult.OutOfBoundsUVs;
                _diagnosisMessage =
                    "ℹ️ Tiled/Repeating UVs Detected:\n" +
                    $"Approximately {((float)outOfBoundsCount / sampleCount * 100):F0}% of vertices use UV coordinates outside [0, 1]. Painting will wrap across tiled surface patterns.";
            }
            else
            {
                _diagnosisResult = UVDiagnosisResult.ValidUniqueUVs;
                _diagnosisMessage =
                    "✅ Clean Non-Overlapping UVs:\n" +
                    "All sampled UV coordinates appear unique and within the standard [0, 1] range. Ready for seamless 2D and 3D painting!";
            }
        }

        // =========================================================================
        // Play Mode Live Painting Controls
        // =========================================================================

        private void DrawPlayModeControls(RuntimeMeshPainter painter)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Live Play Mode Controls", EditorStyles.boldLabel);

            // --- Canvas Preview ---
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Preview", GUILayout.Width(120)))
            {
                RefreshPreview(painter);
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
            EditorGUILayout.LabelField("Size (2D)", painter.BrushSize.ToString("F3"));
            EditorGUILayout.LabelField("Radius (3D)", painter.BrushRadius3D.ToString("F3"));
            EditorGUILayout.LabelField("Hardness", painter.BrushHardness.ToString("F2"));
            EditorGUILayout.LabelField("Opacity", painter.BrushOpacity.ToString("F2"));

            if (painter.BrushTexture != null)
                EditorGUILayout.LabelField("Brush Shape", painter.BrushTexture.name);
            else
                EditorGUILayout.LabelField("Brush Shape", "Procedural Falloff");

            double time = EditorApplication.timeSinceStartup;
            if (time - _lastRepaintTime > 0.15)
            {
                _lastRepaintTime = time;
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

        // =========================================================================
        // Context Menus
        // =========================================================================

        [MenuItem("CONTEXT/RuntimeMeshPainter/⚡ 1-Click Setup Paintable Mesh")]
        private static void ContextSetup(MenuCommand command)
        {
            RuntimeMeshPainter painter = (RuntimeMeshPainter)command.context;
            ExecuteOneClickSetup(painter);
        }

        [MenuItem("GameObject/Dynamic Mesh Painter/Convert Selected to Paintable Mesh", false, 10)]
        private static void ConvertSelected()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null) return;

            RuntimeMeshPainter painter = selected.GetComponent<RuntimeMeshPainter>();
            if (painter == null)
            {
                painter = Undo.AddComponent<RuntimeMeshPainter>(selected);
            }
            ExecuteOneClickSetup(painter);
        }
    }
}
