// Jeevsan — Dynamic Mesh Painter
// RuntimeMeshPainter.cs
// GPU-based UV-space texture painter. Attach to any mesh with a Renderer and MeshCollider.
// Part of the DynamicMeshPainter asset package — no networking dependencies.

using UnityEngine;

namespace Jeevsan.DynamicMeshPainter
{
    [RequireComponent(typeof(Renderer))]
    [RequireComponent(typeof(MeshCollider))]
    public class RuntimeMeshPainter : MonoBehaviour
    {
        // ============================== Inspector ==============================
        [Header("Canvas Settings")]
        [SerializeField] private int canvasWidth = 1024;
        [SerializeField] private int canvasHeight = 1024;
        [SerializeField] private Color canvasBaseColor = Color.white;
        [SerializeField] private Texture2D startingTexture;
        [SerializeField] private int materialIndex = 0;
        [SerializeField] private string texturePropertyName = "_BaseMap";

        [Header("Brush Shader")]
        [SerializeField] private Shader brushShader;

        [Header("Default Brush Settings")]
        [SerializeField] private Color brushColor = Color.red;
        [SerializeField, Range(0.005f, 0.4f)] private float brushSize = 0.04f;
        [SerializeField, Range(0f, 1f)] private float brushHardness = 0.8f;
        [SerializeField, Range(0f, 1f)] private float brushOpacity = 1.0f;

        // ============================== Properties ============================
        public Color BrushColor { get => brushColor; set => brushColor = value; }
        public float BrushSize { get => brushSize; set => brushSize = Mathf.Clamp(value, 0.005f, 0.4f); }
        public float BrushHardness { get => brushHardness; set => brushHardness = Mathf.Clamp01(value); }
        public float BrushOpacity { get => brushOpacity; set => brushOpacity = Mathf.Clamp01(value); }
        public RenderTexture Canvas => _canvas;

        // ============================== Private State =========================
        private RenderTexture _canvas;
        private RenderTexture _scratch;
        private Material _brushMat;
        private Material _chameleonMat;
        private Renderer _rend;
        private Camera _cam;
        private float _aspectRatio;

        // ============================== Lifecycle =============================
        private void Awake()
        {
            _rend = GetComponent<Renderer>();
            _cam = Camera.main;
            _aspectRatio = (float)canvasWidth / canvasHeight;

            InitCanvas();
            InitBrushMaterial();
            BindCanvasToRenderer();
        }

        private void OnDestroy()
        {
            if (_canvas != null) _canvas.Release();
            if (_scratch != null) _scratch.Release();
            if (_brushMat != null) Destroy(_brushMat);
            if (_chameleonMat != null) Destroy(_chameleonMat);
        }

        // ============================== Initialization =======================
        private void InitCanvas()
        {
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
        /// Paints directly at a UV coordinate (0-1 range).
        /// Uses the current BrushColor, BrushSize, BrushHardness, and BrushOpacity.
        /// </summary>
        public void PaintAtUV(Vector2 uv)
        {
            if (_brushMat == null) return;

            // Copy current canvas into scratch before modifying it.
            Graphics.Blit(_canvas, _scratch);

            _brushMat.SetTexture("_MainTex", _scratch);
            _brushMat.SetColor("_BrushColor", brushColor);
            _brushMat.SetVector("_BrushPos", new Vector4(uv.x, uv.y, 0, 0));
            _brushMat.SetFloat("_BrushSize", brushSize);
            _brushMat.SetFloat("_BrushHard", brushHardness);
            _brushMat.SetFloat("_BrushOpa", brushOpacity);
            _brushMat.SetFloat("_AspectRatio", _aspectRatio);

            Graphics.Blit(_scratch, _canvas, _brushMat);
        }

        // ============================== Utility ==============================

        /// <summary>Clears the canvas to the base color.</summary>
        public void Clear() => ClearCanvas(canvasBaseColor);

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
