// Jeevsan — Dynamic Mesh Painter
// RuntimeMeshPainter.cs
// GPU-based UV-space texture painter. Attach to any mesh with a Renderer and MeshCollider.
// Part of the DynamicMeshPainter asset package — no networking dependencies.
//
// v1.0 Features:
//   - GPU-only painting pipeline (zero CPU pixel manipulation during gameplay)
//   - Configurable brush: color, size, hardness, opacity
//   - Texture-based brush stamps (custom shapes)
//   - Eraser mode (paints with base color)
//   - Undo/Redo via RenderTexture ring buffer
//   - Save/Load canvas to disk
//   - Events API for external integration
//   - Works on any mesh with UVs and a MeshCollider

using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jeevsan.DynamicMeshPainter
{
    /// <summary>
    /// Projection mode for painting operations.
    /// UV2D: Evaluates brush stamps and decals in 2D UV coordinate space via fullscreen blit.
    /// Project3D: Rasterizes the mesh in UV space while calculating 3D Euclidean distances and OBB decal volumes.
    /// Eliminates UV seam bisecting, seam gaps, and texture atlas bleeding.
    /// </summary>
    public enum PaintProjectionMode
    {
        UV2D = 0,
        Project3D = 1
    }

    /// <summary>
    /// The active brush tool mode.
    /// </summary>
    public enum BrushMode
    {
        /// <summary>Normal painting — applies BrushColor to the canvas.</summary>
        Paint = 0,
        /// <summary>Alias for Paint mode for drawing APIs.</summary>
        Draw = 0,
        /// <summary>Eraser — restores canvas to the base color.</summary>
        Erase = 1,
        /// <summary>Bucket Fill — fills contiguous areas of the same color.</summary>
        Fill = 2
    }

    [RequireComponent(typeof(Renderer))]
    public partial class RuntimeMeshPainter : MonoBehaviour
    {
        // ============================== Inspector ==============================
        [Header("Canvas Settings")]
        [Tooltip("Horizontal resolution of the paint canvas RenderTexture.")]
        [SerializeField] private int canvasWidth = 1024;
        [Tooltip("Vertical resolution of the paint canvas RenderTexture.")]
        [SerializeField] private int canvasHeight = 1024;
        [Tooltip("Background color of the canvas before any paint is applied.")]
        [SerializeField] private Color canvasBaseColor = Color.white;
        [Tooltip("Optional starting texture. If assigned, the canvas initializes with this image instead of a flat color.")]
        [SerializeField] private Texture2D startingTexture;
        [Tooltip("Which material slot on the Renderer receives the paint canvas (0 = first material).")]
        [SerializeField] private int materialIndex = 0;
        [Tooltip("The shader texture property that the canvas binds to. Default is _BaseMap for URP Lit.")]
        [SerializeField] private string texturePropertyName = "_BaseMap";

        [Header("Brush Shader")]
        [Tooltip("The PaintBrush shader used for GPU compositing. Auto-detected if left empty.")]
        [SerializeField] private Shader brushShader;

        [Header("3D Brush Shader")]
        [Tooltip("The PaintBrush3D shader used for true 3D decal/brush projection. Auto-detected if left empty.")]
        [SerializeField] private Shader brush3DShader;

        [Header("Flood Fill Shader")]
        [Tooltip("The FloodFill shader used for bucket fill mode. Auto-detected if left empty.")]
        [SerializeField] private Shader floodFillShader;

        [HideInInspector]
        [SerializeField] private PaintProjectionMode projectionMode = PaintProjectionMode.UV2D;
        [HideInInspector]
        [SerializeField] private float brushRadius3D = 0.15f;

        [Header("Default Brush Settings")]
        [SerializeField] private Color brushColor = Color.red;
        [SerializeField, Range(0.005f, 0.4f)] private float brushSize = 0.04f;
        [SerializeField, Range(0f, 1f)] private float brushHardness = 0.8f;
        [SerializeField, Range(0f, 1f)] private float brushOpacity = 1.0f;

        [Header("Brush Texture")]
        [Tooltip("Optional brush shape texture. White alpha = full paint, black alpha = no paint. Leave empty for procedural circle.")]
        [SerializeField] private Texture2D brushTexture;

        [Header("Undo / Redo")]
        [Tooltip("Enable undo/redo history. Disabling saves GPU memory.")]
        [SerializeField] private bool enableHistory = true;
        [Tooltip("Maximum number of undo steps stored. Each step uses one RenderTexture of canvas size.")]
        [SerializeField, Range(5, 50)] private int maxUndoSteps = 20;

        // ============================== Properties ============================

        /// <summary>Active projection mode for painting. Defaults to UV2D to preserve existing fast 2D UV painting mode intact.</summary>
        public PaintProjectionMode ProjectionMode { get => projectionMode; set => projectionMode = value; }

        /// <summary>Brush radius in 3D world units for 3D projection painting mode.</summary>
        public float BrushRadius3D { get => brushRadius3D; set => brushRadius3D = Mathf.Max(0.001f, value); }

        /// <summary>Get/set the active brush color.</summary>
        public Color BrushColor { get => brushColor; set => brushColor = value; }

        /// <summary>Get/set the brush radius in UV space (0.005–0.4).</summary>
        public float BrushSize { get => brushSize; set => brushSize = Mathf.Clamp(value, 0.005f, 0.4f); }

        /// <summary>Get/set brush edge hardness (0 = soft feathered, 1 = hard pixel-perfect).</summary>
        public float BrushHardness { get => brushHardness; set => brushHardness = Mathf.Clamp01(value); }

        /// <summary>Get/set brush stroke opacity (0 = transparent, 1 = fully opaque).</summary>
        public float BrushOpacity { get => brushOpacity; set => brushOpacity = Mathf.Clamp01(value); }

        /// <summary>Get/set the optional brush shape texture. Null = procedural circle.</summary>
        public Texture2D BrushTexture { get => brushTexture; set => brushTexture = value; }

        /// <summary>Get/set the current brush mode (Paint or Erase).</summary>
        public BrushMode CurrentBrushMode { get; set; } = BrushMode.Paint;

        /// <summary>Read-only access to the GPU paint canvas RenderTexture.</summary>
        public RenderTexture Canvas => _canvas;

        /// <summary>Canvas width in pixels.</summary>
        public int CanvasWidth => canvasWidth;

        /// <summary>Canvas height in pixels.</summary>
        public int CanvasHeight => canvasHeight;

        /// <summary>The canvas base/background color.</summary>
        public Color CanvasBaseColor => canvasBaseColor;

        /// <summary>The starting texture, if any.</summary>
        public Texture2D StartingTexture => startingTexture;

        /// <summary>True if undo history is enabled and has steps available.</summary>
        public bool CanUndo => enableHistory && _history != null && _history.CanUndo;

        /// <summary>True if redo history is available.</summary>
        public bool CanRedo => enableHistory && _history != null && _history.CanRedo;

        /// <summary>Number of undo steps currently available.</summary>
        public int UndoStepsAvailable => _history != null ? _history.UndoStepsAvailable : 0;

        /// <summary>Number of redo steps currently available.</summary>
        public int RedoStepsAvailable => _history != null ? _history.RedoStepsAvailable : 0;

        // ============================== Events ==================================

        /// <summary>Fired when a new brush stroke begins (pointer down on this surface).</summary>
        public event Action<RuntimeMeshPainter> OnStrokeBegin;

        /// <summary>Fired when a brush stroke ends (pointer released). Undo snapshot is saved after this.</summary>
        public event Action<RuntimeMeshPainter> OnStrokeEnd;

        /// <summary>Fired each time a brush stamp is applied at a UV coordinate.</summary>
        public event Action<RuntimeMeshPainter, Vector2> OnPaintStamp;

        public event Action<RuntimeMeshPainter, Vector3, Vector3> OnPaintStamp3D;

        /// <summary>Fired when the canvas is cleared.</summary>
        public event Action<RuntimeMeshPainter> OnCanvasCleared;

        /// <summary>Fired when an undo operation is performed.</summary>
        public event Action<RuntimeMeshPainter> OnUndo;

        /// <summary>Fired when a redo operation is performed.</summary>
        public event Action<RuntimeMeshPainter> OnRedo;

        // ============================== Private State =========================
        private RenderTexture _canvas;
        private RenderTexture _scratch;
        private Material _brushMat;
        private Material _brush3DMat;
        private CommandBuffer _cmdBuffer3D;
        private Mesh _bakedSkinnedMesh;
        private int _lastBakedFrame = -1;
        private Material _floodFillMat;
        private Material _chameleonMat;
        private Renderer _rend;
        private Camera _cam;
        private float _aspectRatio;
        private PaintCanvasHistory _history;
        private bool _strokeActive = false;
        private bool _isReplaying = false;

        // ============================== Lifecycle =============================
        private void Awake()
        {
            _rend = GetComponent<Renderer>();
            _cam = Camera.main;
            _aspectRatio = (float)canvasWidth / canvasHeight;

            InitCanvas();
            InitBrushMaterial();
            BindCanvasToRenderer();
            InitHistory();
        }

        private void OnDestroy()
        {
            if (_canvas != null) _canvas.Release();
            if (_scratch != null) _scratch.Release();
            if (_brushMat != null) Destroy(_brushMat);
            if (_brush3DMat != null) Destroy(_brush3DMat);
            if (_cmdBuffer3D != null)
            {
                _cmdBuffer3D.Release();
                _cmdBuffer3D = null;
            }
            if (_floodFillMat != null) Destroy(_floodFillMat);
            if (_chameleonMat != null) Destroy(_chameleonMat);
            if (_bakedSkinnedMesh != null) Destroy(_bakedSkinnedMesh);
            _history?.Dispose();
        }

        // ============================== Initialization =======================
        private void InitCanvas()
        {
            if (_canvas != null) return;

            _canvas = CreateRT(canvasWidth, canvasHeight, "DMP_Canvas");
            _scratch = CreateRT(canvasWidth, canvasHeight, "DMP_Scratch");

            if (startingTexture != null)
                Graphics.Blit(startingTexture, _canvas);
            else
                ClearCanvas(canvasBaseColor);
        }

        private void InitBrushMaterial()
        {
            // Falls back to Shader.Find if no shader is assigned in the Inspector.
            // For shipped builds the shader should always be assigned directly.
            if (brushShader == null)
                brushShader = Shader.Find("Jeevsan/PaintBrush");

            if (brushShader == null)
            {
                Debug.LogError("[RuntimeMeshPainter] Cannot find shader 'Jeevsan/PaintBrush'. " +
                               "Assign the PaintBrush shader in the Inspector or add it to Graphics Settings.");
                return;
            }

            _brushMat = new Material(brushShader) { hideFlags = HideFlags.HideAndDontSave };

            EnsureBrush3DMaterial();

            if (floodFillShader == null)
                floodFillShader = Shader.Find("Jeevsan/FloodFill");
            
            if (floodFillShader != null)
                _floodFillMat = new Material(floodFillShader) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void EnsureBrush3DMaterial()
        {
            if (_brush3DMat != null) return;
            if (brush3DShader == null)
                brush3DShader = Shader.Find("Jeevsan/PaintBrush3D");
            if (brush3DShader != null)
                _brush3DMat = new Material(brush3DShader) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void BindCanvasToRenderer()
        {
            // Creates a material instance so we never modify the shared asset.
            _chameleonMat = new Material(_rend.sharedMaterials[materialIndex]);
            _chameleonMat.SetTexture(texturePropertyName, _canvas);

            Material[] mats = _rend.sharedMaterials;
            mats[materialIndex] = _chameleonMat;
            _rend.materials = mats;
        }

        private void InitHistory()
        {
            if (!enableHistory) return;

            _history = new PaintCanvasHistory(this, canvasWidth, canvasHeight, maxUndoSteps);
        }

        // ============================== Stroke Lifecycle =====================

        /// <summary>
        /// Marks the beginning of a new brush stroke. Call this when the pointer goes down.
        /// </summary>
        public void BeginStroke()
        {
            if (_strokeActive) return;
            _strokeActive = true;
            _history?.BeginStroke();
            OnStrokeBegin?.Invoke(this);
        }

        /// <summary>
        /// Marks the end of a brush stroke. Call this when the pointer is released.
        /// Automatically saves an undo snapshot.
        /// </summary>
        public void EndStroke()
        {
            if (!_strokeActive) return;
            _strokeActive = false;

            // Cap off the stroke in the history buffer
            _history?.EndStroke();

            OnStrokeEnd?.Invoke(this);
        }

        // ============================== Public Painting API ==================

        /// <summary>
        /// Raycasts from the given screen position and paints at the UV hit point.
        /// Returns true if this paintable surface was hit.
        /// </summary>
        public bool PaintAtScreen(Vector2 screenPos)
        {
            if (_brushMat == null) return false;
            if (_cam == null) return false;

            Ray ray = _cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity) &&
                hit.transform == transform)
            {
                PaintAtUV(hit.textureCoord);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Paints a continuous stroke between two screen positions.
        /// Interpolates intermediate points to avoid gaps when dragging fast.
        /// </summary>
        public void PaintLineScreen(Vector2 fromScreen, Vector2 toScreen, int steps = 10)
        {
            float len = Vector2.Distance(fromScreen, toScreen);
            int adaptiveSteps = Mathf.Max(steps, Mathf.CeilToInt(len / 4f));

            for (int i = 0; i <= adaptiveSteps; i++)
            {
                float t = i / (float)adaptiveSteps;
                PaintAtScreen(Vector2.Lerp(fromScreen, toScreen, t));
            }
        }

        /// <summary>
        /// Paints directly at a UV coordinate (0-1 range) with explicit stroke parameters.
        /// Executes an atomic stamp directly on the GPU canvas without modifying or polluting
        /// the painter's active brush state or controller properties (BrushColor, BrushSize, BrushHardness, CurrentBrushMode).
        /// Ideal for remote network stroke replication and scripted painting.
        /// </summary>
        /// <param name="uv">UV coordinate on the canvas (0-1 range).</param>
        /// <param name="color">Color to paint (ignored if mode is Erase).</param>
        /// <param name="size">Brush radius in UV space (clamped between 0.005 and 0.4).</param>
        /// <param name="hardness">Edge hardness (0 = soft feathered, 1 = hard edge).</param>
        /// <param name="mode">Brush mode (Paint applies color; Erase restores canvasBaseColor).</param>
        public void PaintAtUV(Vector2 uv, Color color, float size, float hardness, BrushMode mode)
        {
            if (mode == BrushMode.Fill)
            {
                FloodFillAtUV(uv, color);
                return;
            }

            if (_brushMat == null)
            {
                InitBrushMaterial();
                if (_brushMat == null) return;
            }
            if (_canvas == null || _scratch == null) return;

            // Copy current canvas into scratch before modifying it.
            Graphics.Blit(_canvas, _scratch);

            // Determine actual paint color based on mode
            Color paintColor = mode == BrushMode.Erase ? canvasBaseColor : color;

            float aspect = _aspectRatio > 0f ? _aspectRatio : (canvasHeight > 0 ? (float)canvasWidth / canvasHeight : 1f);

            _brushMat.SetTexture("_MainTex", _scratch);
            _brushMat.SetColor("_BrushColor", paintColor);
            _brushMat.SetVector("_BrushPos", new Vector4(uv.x, uv.y, 0, 0));
            _brushMat.SetFloat("_BrushSize", Mathf.Clamp(size, 0.005f, 0.4f));
            _brushMat.SetFloat("_BrushHard", Mathf.Clamp01(hardness));
            _brushMat.SetFloat("_BrushOpa", brushOpacity);
            _brushMat.SetFloat("_AspectRatio", aspect);

            // Brush texture support
            if (brushTexture != null && mode != BrushMode.Erase)
            {
                _brushMat.SetTexture("_BrushTex", brushTexture);
                _brushMat.SetFloat("_UseBrushTex", 1f);
            }
            else
            {
                _brushMat.SetFloat("_UseBrushTex", 0f);
            }

            _brushMat.SetFloat("_BrushRotation", 0f);
            _brushMat.SetFloat("_IsDecal", 0f);

            Graphics.Blit(_scratch, _canvas, _brushMat);

            if (!_isReplaying && _history != null)
            {
                _history.RecordCommand(new PaintCommand {
                    type = PaintCommandType.Stamp2D,
                    uv = uv,
                    color = color,
                    size = size,
                    hardness = hardness,
                    brushMode = mode,
                    opacity = brushOpacity,
                    brushTexture = brushTexture
                });
            }

            // Fire event
            OnPaintStamp?.Invoke(this, uv);
        }

        /// <summary>
        /// Paints directly at a UV coordinate (0-1 range).
        /// Uses the current BrushColor, BrushSize, BrushHardness, BrushOpacity, and BrushTexture.
        /// Respects CurrentBrushMode (Paint vs Erase).
        /// </summary>
        public void PaintAtUV(Vector2 uv)
        {
            PaintAtUV(uv, brushColor, brushSize, brushHardness, CurrentBrushMode);
        }

        /// <summary>
        /// Executes a GPU-based flood fill starting from a UV coordinate.
        /// Fills contiguous areas of the sampled target color with the new replacement color.
        /// </summary>
        public void FloodFillAtUV(Vector2 uv, Color replacementColor)
        {
            if (_floodFillMat == null)
            {
                InitBrushMaterial();
                if (_floodFillMat == null) return;
            }
            if (_canvas == null) return;

            // 1. Get the target color at the clicked UV
            Color targetColor = PaintColorPicker.PickColorFast(_canvas, uv);
            
            // If the target color is too close to the replacement color, abort to avoid useless work
            if (Vector4.Distance(targetColor, replacementColor) < 0.01f)
                return;

            // Create temporary mask textures
            RenderTexture mask1 = RenderTexture.GetTemporary(canvasWidth, canvasHeight, 0, RenderTextureFormat.R8);
            mask1.filterMode = FilterMode.Point;
            RenderTexture mask2 = RenderTexture.GetTemporary(canvasWidth, canvasHeight, 0, RenderTextureFormat.R8);
            mask2.filterMode = FilterMode.Point;
            
            // Set up shader variables
            _floodFillMat.SetTexture("_CanvasTex", _canvas);
            _floodFillMat.SetColor("_TargetColor", targetColor);
            _floodFillMat.SetColor("_FillColor", replacementColor);
            _floodFillMat.SetFloat("_Tolerance", 0.05f);
            _floodFillMat.SetVector("_SeedUV", new Vector4(uv.x, uv.y, 0, 0));

            // Pass 0: Init Seed
            Graphics.Blit(null, mask1, _floodFillMat, 0);

            // Pass 1: Ping Pong Iterate
            // Capped at 256 passes to prevent GPU timeout (TDR) crashes and UI freezes on mobile/WebGL
            int iterations = Mathf.Clamp(Mathf.Max(canvasWidth, canvasHeight) / 4, 64, 256);
            
            RenderTexture currentMask = mask1;
            RenderTexture nextMask = mask2;
            
            for (int i = 0; i < iterations; i++)
            {
                Graphics.Blit(currentMask, nextMask, _floodFillMat, 1);
                
                // Swap
                var temp = currentMask;
                currentMask = nextMask;
                nextMask = temp;
            }

            // At this point, currentMask holds the final flood fill mask.
            // Copy current canvas to scratch to avoid reading and writing same RT in Pass 2
            if (_scratch == null) return;
            Graphics.Blit(_canvas, _scratch);
            
            // Pass 2: Apply
            _floodFillMat.SetTexture("_MaskTex", currentMask);
            Graphics.Blit(_scratch, _canvas, _floodFillMat, 2);

            // Release temp textures
            RenderTexture.ReleaseTemporary(mask1);
            RenderTexture.ReleaseTemporary(mask2);

            if (!_isReplaying && _history != null)
            {
                _history.RecordCommand(new PaintCommand {
                    type = PaintCommandType.Fill,
                    uv = uv,
                    color = replacementColor
                });
            }

            OnPaintStamp?.Invoke(this, uv);
        }

        /// <summary>
        /// Erases at a UV coordinate — restores the canvas base color at that position.
        /// Convenience wrapper that applies an atomic Erase stamp without mutating CurrentBrushMode.
        /// </summary>
        public void EraseAtUV(Vector2 uv)
        {
            PaintAtUV(uv, canvasBaseColor, brushSize, brushHardness, BrushMode.Erase);
        }

        /// <summary>
        /// Paints a texture decal at a specific UV coordinate with rotation and size.
        /// </summary>
        /// <param name="uv">UV coordinate on the canvas (0-1 range).</param>
        /// <param name="decal">The decal texture to paint.</param>
        /// <param name="rotationDegrees">Rotation angle in degrees.</param>
        /// <param name="size">Scale/size of the decal in UV space.</param>
        /// <param name="opacity">Opacity of the decal (0-1 range).</param>
        public void PaintDecalAtUV(Vector2 uv, Texture2D decal, float rotationDegrees, float size, float opacity)
        {
            if (_brushMat == null)
            {
                InitBrushMaterial();
                if (_brushMat == null) return;
            }
            if (_canvas == null || _scratch == null || decal == null) return;

            // Copy current canvas into scratch before modifying it.
            Graphics.Blit(_canvas, _scratch);

            float aspect = _aspectRatio > 0f ? _aspectRatio : (canvasHeight > 0 ? (float)canvasWidth / canvasHeight : 1f);

            _brushMat.SetTexture("_MainTex", _scratch);
            _brushMat.SetColor("_BrushColor", Color.white);
            _brushMat.SetVector("_BrushPos", new Vector4(uv.x, uv.y, 0, 0));
            _brushMat.SetFloat("_BrushSize", Mathf.Max(0.001f, size));
            _brushMat.SetFloat("_BrushHard", 1f);
            _brushMat.SetFloat("_BrushOpa", Mathf.Clamp01(opacity));
            _brushMat.SetFloat("_AspectRatio", aspect);

            _brushMat.SetTexture("_BrushTex", decal);
            _brushMat.SetFloat("_UseBrushTex", 1f);
            
            _brushMat.SetFloat("_BrushRotation", rotationDegrees);
            _brushMat.SetFloat("_IsDecal", 1f);

            Graphics.Blit(_scratch, _canvas, _brushMat);

            // Fire event
            OnPaintStamp?.Invoke(this, uv);
        }

        // ============================== 3D Projection API ====================

        /// <summary>
        /// Paints directly onto the mesh using 3D Euclidean distance projection.
        /// Rasterizes the mesh into UV space while calculating 3D distance from worldPoint,
        /// seamlessly painting across UV seams and discontinuous UV islands without bleeding.
        /// </summary>
        public void PaintAt3D(
            Vector3 worldPoint,
            Vector3 worldNormal,
            Color color,
            float radius,
            float hardness,
            BrushMode mode = BrushMode.Draw)
        {
            if (mode == BrushMode.Fill) return;

            EnsureBrush3DMaterial();
            if (_brush3DMat == null || _canvas == null) return;

            Mesh meshToDraw = GetTargetMeshForDraw(out Matrix4x4 drawMatrix);
            if (meshToDraw == null) return;

            Color paintColor = (mode == BrushMode.Erase) ? canvasBaseColor : color;

            if (_cmdBuffer3D == null)
            {
                _cmdBuffer3D = new CommandBuffer { name = "DMP_Paint3D" };
            }
            _cmdBuffer3D.Clear();

            Matrix4x4 orthoProj = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f), true);

            _cmdBuffer3D.SetRenderTarget(_canvas);
            _cmdBuffer3D.SetViewport(new Rect(0, 0, _canvas.width, _canvas.height));
            _cmdBuffer3D.SetViewProjectionMatrices(Matrix4x4.identity, orthoProj);

            _brush3DMat.SetMatrix("_UVProjMatrix", orthoProj);
            _brush3DMat.SetVector("_BrushWorldPos", new Vector4(worldPoint.x, worldPoint.y, worldPoint.z, 1.0f));
            _brush3DMat.SetVector("_BrushWorldNormal", new Vector4(worldNormal.x, worldNormal.y, worldNormal.z, 0.0f));
            _brush3DMat.SetFloat("_BrushRadius", Mathf.Max(0.001f, radius));
            _brush3DMat.SetFloat("_BrushHardness", Mathf.Clamp01(hardness));
            _brush3DMat.SetColor("_BrushColor", paintColor);
            _brush3DMat.SetFloat("_BrushOpacity", brushOpacity);
            _brush3DMat.SetFloat("_NormalAngleCutoff", 0.0f);

            int submeshIndex = Mathf.Clamp(materialIndex, 0, meshToDraw.subMeshCount - 1);
            int passIndex = 0; // SphericalBrush3D

            _cmdBuffer3D.DrawMesh(meshToDraw, drawMatrix, _brush3DMat, submeshIndex, passIndex);
            
            Graphics.ExecuteCommandBuffer(_cmdBuffer3D);

            if (!_isReplaying && _history != null)
            {
                _history.RecordCommand(new PaintCommand {
                    type = PaintCommandType.Stamp3D,
                    worldPos = worldPoint,
                    worldNormal = worldNormal,
                    hasLocalTransform = true,
                    localPos = transform.InverseTransformPoint(worldPoint),
                    localNormal = transform.InverseTransformDirection(worldNormal),
                    color = color,
                    size = radius,
                    hardness = hardness,
                    brushMode = mode,
                    opacity = brushOpacity,
                    brushTexture = brushTexture
                });
            }

            OnPaintStamp?.Invoke(this, Vector2.zero);
            OnPaintStamp3D?.Invoke(this, worldPoint, worldNormal);
        }

        /// <summary>
        /// Overload of PaintAt3D using active painter properties.
        /// </summary>
        public void PaintAt3D(Vector3 worldPoint, Vector3 worldNormal)
        {
            PaintAt3D(worldPoint, worldNormal, brushColor, brushRadius3D, brushHardness, CurrentBrushMode);
        }

        /// <summary>
        /// Stamps a texture decal onto the mesh using 3D Oriented Bounding Box (OBB) projection.
        /// Renders the mesh into UV space while projecting the decal texture through the 3D volume,
        /// seamlessly wrapping across UV seams and adjacent UV charts.
        /// </summary>
        public void StampSticker3D(
            Texture2D decal,
            Vector3 worldPoint,
            Vector3 worldNormal,
            Vector3 upDirection,
            Vector3 size,
            Color? tint = null,
            float opacity = 1.0f)
        {
            if (decal == null) return;

            EnsureBrush3DMaterial();
            if (_brush3DMat == null || _canvas == null) return;

            Mesh meshToDraw = GetTargetMeshForDraw(out Matrix4x4 drawMatrix);
            if (meshToDraw == null) return;

            Vector3 normal = worldNormal.sqrMagnitude > 0.0001f ? worldNormal.normalized : Vector3.up;
            Vector3 up = upDirection.sqrMagnitude > 0.0001f ? upDirection.normalized : Vector3.up;

            if (Mathf.Abs(Vector3.Dot(normal, up)) > 0.99f)
            {
                up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            }

            Vector3 right = Vector3.Cross(normal, up).normalized;
            up = Vector3.Cross(right, normal).normalized;

            float boxWidth = Mathf.Max(0.001f, size.x);
            float boxHeight = Mathf.Max(0.001f, size.y);
            float boxDepth = size.z > 0.001f ? size.z : Mathf.Max(boxWidth, boxHeight);

            Matrix4x4 decalToWorld = Matrix4x4.identity;
            decalToWorld.SetColumn(0, new Vector4(right.x * boxWidth, right.y * boxWidth, right.z * boxWidth, 0f));
            decalToWorld.SetColumn(1, new Vector4(up.x * boxHeight, up.y * boxHeight, up.z * boxHeight, 0f));
            decalToWorld.SetColumn(2, new Vector4(normal.x * boxDepth, normal.y * boxDepth, normal.z * boxDepth, 0f));
            decalToWorld.SetColumn(3, new Vector4(worldPoint.x, worldPoint.y, worldPoint.z, 1f));

            Matrix4x4 worldToDecal = decalToWorld.inverse;

            if (_cmdBuffer3D == null)
            {
                _cmdBuffer3D = new CommandBuffer { name = "DMP_Paint3D" };
            }
            _cmdBuffer3D.Clear();

            Matrix4x4 orthoProj = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f), true);

            _cmdBuffer3D.SetRenderTarget(_canvas);
            _cmdBuffer3D.SetViewport(new Rect(0, 0, _canvas.width, _canvas.height));
            _cmdBuffer3D.SetViewProjectionMatrices(Matrix4x4.identity, orthoProj);

            Color decalColor = tint ?? Color.white;

            _brush3DMat.SetMatrix("_UVProjMatrix", orthoProj);
            _brush3DMat.SetMatrix("_WorldToDecalMatrix", worldToDecal);
            _brush3DMat.SetTexture("_DecalTex", decal);
            _brush3DMat.SetColor("_BrushColor", decalColor);
            _brush3DMat.SetFloat("_BrushOpacity", Mathf.Clamp01(opacity));
            _brush3DMat.SetVector("_BrushWorldNormal", new Vector4(normal.x, normal.y, normal.z, 0f));
            _brush3DMat.SetFloat("_NormalAngleCutoff", 0.0f);

            int submeshIndex = Mathf.Clamp(materialIndex, 0, meshToDraw.subMeshCount - 1);
            int passIndex = 1; // DecalStamp3D

            _cmdBuffer3D.DrawMesh(meshToDraw, drawMatrix, _brush3DMat, submeshIndex, passIndex);
            Graphics.ExecuteCommandBuffer(_cmdBuffer3D);

            OnPaintStamp?.Invoke(this, Vector2.zero);
            OnPaintStamp3D?.Invoke(this, worldPoint, worldNormal);
        }

        /// <summary>
        /// Overload of StampSticker3D accepting a uniform float size.
        /// </summary>
        public void StampSticker3D(
            Texture2D decal,
            Vector3 worldPoint,
            Vector3 worldNormal,
            Vector3 upDirection,
            float size,
            Color? tint = null,
            float opacity = 1.0f)
        {
            StampSticker3D(decal, worldPoint, worldNormal, upDirection, new Vector3(size, size, size), tint, opacity);
        }

        /// <summary>
        /// Retrieves the Mesh to be rasterized into UV space (supports MeshFilter and SkinnedMeshRenderer).
        /// </summary>
        public Mesh GetTargetMesh()
        {
            if (_rend == null) _rend = GetComponent<Renderer>();
            if (_rend is MeshRenderer)
            {
                var mf = GetComponent<MeshFilter>();
                return mf != null ? mf.sharedMesh : null;
            }
            else if (_rend is SkinnedMeshRenderer smr)
            {
                return smr.sharedMesh;
            }
            return null;
        }

        /// <summary>
        /// Returns the mesh and local-to-world matrix ready for DrawMesh rendering.
        /// Caches SkinnedMeshRenderer baking per-frame to eliminate CPU stalls during multi-step stroke interpolation.
        /// </summary>
        public Mesh GetTargetMeshForDraw(out Matrix4x4 drawMatrix)
        {
            drawMatrix = transform.localToWorldMatrix;
            Mesh mesh = GetTargetMesh();
            if (mesh == null) return null;

            if (_rend is SkinnedMeshRenderer smr)
            {
                if (_bakedSkinnedMesh == null)
                    _bakedSkinnedMesh = new Mesh();

                // Only bake once per frame even if multiple stroke interpolation steps occur in that frame
                if (_lastBakedFrame != Time.frameCount)
                {
                    smr.BakeMesh(_bakedSkinnedMesh);
                    _lastBakedFrame = Time.frameCount;
                }

                return _bakedSkinnedMesh;
            }

            return mesh;
        }

        /// <summary>
        /// Saves an undo snapshot of the current canvas state.
        /// </summary>
        public void SaveSnapshot()
        {
            // Obsolete with command replay, retained for API compatibility
        }

        // ============================== Undo / Redo ==========================

        /// <summary>
        /// Undoes the last brush stroke. Restores the canvas to its previous state.
        /// </summary>
        /// <returns>True if undo was performed.</returns>
        public bool Undo()
        {
            if (!enableHistory || _history == null) return false;

            bool result = _history.Undo(_canvas);
            if (result)
                OnUndo?.Invoke(this);
            return result;
        }

        /// <summary>
        /// Redoes the last undone stroke. Only available after an undo.
        /// </summary>
        /// <returns>True if redo was performed.</returns>
        public bool Redo()
        {
            if (!enableHistory || _history == null) return false;

            bool result = _history.Redo(_canvas);
            if (result)
                OnRedo?.Invoke(this);
            return result;
        }

        // ============================== Utility ==============================

        /// <summary>
        /// Used by the history system to replay a stroke without triggering recording loops.
        /// </summary>
        public void ReplayStrokeOnTarget(PaintStroke stroke, RenderTexture targetRT)
        {
            if (stroke == null) return;
            _isReplaying = true;
            RenderTexture originalCanvas = _canvas;
            _canvas = targetRT;

            // Save old properties
            float oldOpacity = brushOpacity;
            Texture2D oldTex = brushTexture;

            foreach (var cmd in stroke.commands)
            {
                brushOpacity = cmd.opacity;
                brushTexture = cmd.brushTexture;

                if (cmd.type == PaintCommandType.Stamp2D)
                    PaintAtUV(cmd.uv, cmd.color, cmd.size, cmd.hardness, cmd.brushMode);
                else if (cmd.type == PaintCommandType.Stamp3D)
                {
                    Vector3 replayPos = cmd.hasLocalTransform ? transform.TransformPoint(cmd.localPos) : cmd.worldPos;
                    Vector3 replayNormal = cmd.hasLocalTransform ? transform.TransformDirection(cmd.localNormal) : cmd.worldNormal;
                    PaintAt3D(replayPos, replayNormal, cmd.color, cmd.size, cmd.hardness, cmd.brushMode);
                }
                else if (cmd.type == PaintCommandType.Fill)
                    FloodFillAtUV(cmd.uv, cmd.color);
            }

            // Restore properties
            brushOpacity = oldOpacity;
            brushTexture = oldTex;

            _canvas = originalCanvas;
            _isReplaying = false;
        }

        /// <summary>Clears the canvas to the base color and resets undo history.</summary>
        public void Clear()
        {
            ClearCanvas(canvasBaseColor);
            _history?.Clear();
            OnCanvasCleared?.Invoke(this);
        }

        /// <summary>
        /// Resets the undo/redo history and establishes the current canvas content as the new base layer.
        /// Useful when loading a saved painting or receiving a multiplayer late-join snapshot.
        /// </summary>
        public void ResetHistoryToBase()
        {
            _history?.Clear();
        }

        /// <summary>Clears the canvas to a specific color (does not reset history).</summary>
        public void ClearCanvas(Color col)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = _canvas;
            GL.Clear(true, true, col);
            RenderTexture.active = prev;
        }

        /// <summary>
        /// Reads the GPU canvas back to a CPU-side Texture2D (e.g. to save to disk).
        /// This is slow — do not call every frame.
        /// </summary>
        public Texture2D ReadbackCanvas()
        {
            var prev = RenderTexture.active;
            RenderTexture.active = _canvas;

            var tex = new Texture2D(canvasWidth, canvasHeight, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, canvasWidth, canvasHeight), 0, 0);
            tex.Apply();

            RenderTexture.active = prev;
            return tex;
        }

        // ============================== Helpers ==============================
        private static RenderTexture CreateRT(int w, int h, string rtName)
        {
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32)
            {
                name = rtName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                antiAliasing = 1
            };
            rt.Create();
            return rt;
        }
    }
}
