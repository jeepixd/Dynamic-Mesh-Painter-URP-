// Jeevsan — Dynamic Mesh Painter
// StandalonePaintController.cs
// Single-player input controller for DynamicMeshPainter.
// Handles mouse and touch input, raycasts into the scene, and paints any
// RuntimeMeshPainter it hits.

using UnityEngine;

namespace Jeevsan.DynamicMeshPainter
{
    /// <summary>
    /// Single-player paint controller. Place on any GameObject in your scene.
    /// Assign a PaintBrushSettings asset for palette/preset driven brush control.
    /// </summary>
    public class StandalonePaintController : MonoBehaviour
    {
        // ============================== Inspector ============================
        [Header("Camera")]
        [Tooltip("Camera used for raycasting. Defaults to Camera.main if left empty.")]
        [SerializeField] private Camera paintCamera;

        [Header("Brush Settings Asset")]
        [Tooltip("Assign a PaintBrushSettings ScriptableObject to drive the palette and size presets.")]
        [SerializeField] private PaintBrushSettings brushSettings;

        [Header("Brush Overrides (used if no Settings asset is assigned)")]
        [Tooltip("Active brush color when no PaintBrushSettings is assigned.")]
        [SerializeField] private Color fallbackColor = Color.red;
        [SerializeField, Range(0.005f, 0.4f)] private float fallbackBrushSize = 0.04f;
        [SerializeField, Range(0f, 1f)] private float fallbackHardness = 0.8f;
        [SerializeField, Range(0f, 1f)] private float fallbackOpacity = 1.0f;

        [Header("Brush Mode")]
        [Tooltip("Starting brush mode.")]
        [SerializeField] private BrushMode startingMode = BrushMode.Paint;
        private BrushMode _currentMode;
        private bool _eyedropperActive = false;

        [Header("3D Projection")]
        [Tooltip("Active projection mode: UV2D uses 2D UV blits; Project3D projects based on 3D Euclidean distance and OBB volumes.")]
        [SerializeField] private PaintProjectionMode projectionMode = PaintProjectionMode.UV2D;
        [Tooltip("Active brush radius in 3D world units when in Project3D mode.")]
        [SerializeField] private float activeBrushRadius3D = 0.15f;

        [Header("Raycasting")]
        [Tooltip("Only meshes on these layers can be painted. Defaults to Everything.")]
        [SerializeField] private LayerMask paintableLayers = ~0;
        [SerializeField] private float maxRayDistance = Mathf.Infinity;

        [Header("Compute Shaders")]
        [Tooltip("Compute Shader for Skinned Mesh Raycasting. Required to paint on animated characters.")]
        [SerializeField] private ComputeShader skinnedMeshRaycastShader;

        [Header("Hover Indicator")]
        [Tooltip("Draw a visual circular brush cursor while hovering in painting mode.")]
        [SerializeField] private bool showHoverCursor = true;

        [Header("Brush Shape")]
        [Tooltip("Active brush shape texture. If left empty, adopts the target painter's inspector texture or uses procedural circle.")]
        [SerializeField] private Texture2D activeBrushTexture;

        [Header("Stroke Interpolation")]
        [Tooltip("Number of samples per pixel of movement. Higher = smoother strokes, more CPU cost.")]
        [SerializeField, Range(1, 20)] private int samplesPerPixel = 4;

        // ============================== Runtime State ========================
        private int _colorIndex = 0;
        private int _sizeIndex = 0;
        private int _textureIndex = -1; // -1 = procedural circle, 0..N-1 = brush textures
        private bool _explicitCircleSelected = false;
        private Vector2 _lastHoverPos = new Vector2(-999f, -999f);

        // Track the previous frame's input position for stroke interpolation.
        private Vector2 _prevPointerPos;
        private bool _wasPainting = false;

        // The painter hit on pointer-down (held for the entire stroke).
        private RuntimeMeshPainter _activePainter;
        private RuntimeMeshPainter _lastPaintedPainter; // track for undo

        // Current hover information
        private PaintHitResult _hoverHit;
        private Texture2D _cursorTex;

        private readonly RaycastHit[] _hitBuffer = new RaycastHit[32];

        // ============================== Properties ===========================

        /// <summary>Active camera used for raycasting.</summary>
        public Camera PaintCamera { get => paintCamera; set => paintCamera = value; }

        /// <summary>Active projection mode for raycasting and stroke application.</summary>
        public PaintProjectionMode ProjectionMode
        {
            get => projectionMode;
            set => projectionMode = value;
        }

        /// <summary>Active brush radius in 3D world units when in Project3D mode.</summary>
        public float ActiveBrushRadius3D
        {
            get => activeBrushRadius3D;
            set => activeBrushRadius3D = Mathf.Max(0.001f, value);
        }

        /// <summary>API method to toggle or set the projection mode.</summary>
        public void SetProjectionMode(PaintProjectionMode mode)
        {
            ProjectionMode = mode;
        }

        /// <summary>Currently active brush color.</summary>
        public Color ActiveColor { get; set; }

        /// <summary>Currently active brush size (UV scale).</summary>
        public float ActiveSize { get; set; }

        public BrushMode CurrentMode
        {
            get => _currentMode;
            set => _currentMode = value;
        }

        public float ActiveHardness { get; set; }
        public float ActiveOpacity { get; set; }
        public Texture2D ActiveBrushTexture
        {
            get => activeBrushTexture;
            set
            {
                activeBrushTexture = value;
                _explicitCircleSelected = (value == null);
            }
        }

        /// <summary>The most recently painted object. Useful for hooking up a global Undo UI button.</summary>
        public RuntimeMeshPainter LastPaintedCanvas => _lastPaintedPainter;

        public struct PaintHitResult
        {
            public bool isValid;
            public RuntimeMeshPainter painter;
            public Vector2 textureCoord;
            public Vector3 worldPoint;
            public Vector3 worldNormal;
        }

        // ============================== Lifecycle ============================
        private void Awake()
        {
            if (paintCamera == null)
                paintCamera = Camera.main;

            _currentMode = startingMode;
            ApplySettingsToController();
            CreateCursorTexture();
        }

        private void OnEnable()
        {
            // Ensure mouse hover is immediately visible and unlocked when entering paint mode
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            // Keep mouse hover active and permanently visible while painting mode is active
            if (Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
            }
            if (!Cursor.visible)
            {
                Cursor.visible = true;
            }

            if (paintCamera == null && Camera.main != null)
            {
                paintCamera = Camera.main;
            }

            HandleKeyboardShortcuts();
            UpdateHover();
            HandlePaintInput();
        }

        private void UpdateHover()
        {
            if (_wasPainting) return;

            Vector2 mousePos = Input.mousePosition;
            if (Vector2.Distance(mousePos, _lastHoverPos) < 1.5f) return;

            _lastHoverPos = mousePos;
            _hoverHit = RaycastPaintSurface(mousePos);
        }

        // ============================== Input Handling =======================

        private void HandlePaintInput()
        {
            // Unified pointer position: prefer touch input, fall back to mouse.
            bool isPainting = false;
            Vector2 pointerPos = Vector2.zero;

            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began ||
                    touch.phase == TouchPhase.Moved ||
                    touch.phase == TouchPhase.Stationary)
                {
                    isPainting = true;
                    pointerPos = touch.position;
                }
            }
            else if (Input.GetMouseButton(0))
            {
                isPainting = true;
                pointerPos = Input.mousePosition;
            }

            if (isPainting)
            {
                if (_eyedropperActive)
                {
                    if (Input.GetMouseButtonDown(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began))
                    {
                        PaintHitResult hit = RaycastPaintSurface(pointerPos);
                        if (hit.isValid && hit.painter != null && hit.painter.Canvas != null)
                        {
                            ActiveColor = PaintColorPicker.PickColorFast(hit.painter.Canvas, hit.textureCoord);
                        }
                        _eyedropperActive = false;
                    }
                    return;
                }

                if (!_wasPainting)
                {
                    // Stroke just started — find which painter we're hitting via robust Raycast
                    PaintHitResult hit = RaycastPaintSurface(pointerPos);
                    _activePainter = hit.isValid ? hit.painter : null;

                    if (_activePainter != null)
                    {
                        _activePainter.BeginStroke();
                        _lastPaintedPainter = _activePainter;
                        ApplyBrushSettingsToPainter(_activePainter);

                        if (projectionMode == PaintProjectionMode.Project3D)
                        {
                            if (_activePainter.BrushTexture != null && _currentMode != BrushMode.Erase)
                            {
                                Vector3 up = paintCamera != null ? paintCamera.transform.up : Vector3.up;
                                _activePainter.StampSticker3D(_activePainter.BrushTexture, hit.worldPoint, hit.worldNormal, up, activeBrushRadius3D, ActiveColor, ActiveOpacity);
                            }
                            else
                            {
                                _activePainter.PaintAt3D(hit.worldPoint, hit.worldNormal, ActiveColor, activeBrushRadius3D, ActiveHardness, _currentMode);
                            }
                        }
                        else
                        {
                            _activePainter.PaintAtUV(hit.textureCoord);
                        }
                    }

                    _prevPointerPos = pointerPos;
                    _wasPainting = true;
                }
                else if (_activePainter != null && _currentMode != BrushMode.Fill)
                {
                    // Continue stroke — interpolate between last and current position
                    float dist = Vector2.Distance(_prevPointerPos, pointerPos);
                    int steps = Mathf.Clamp(Mathf.CeilToInt(dist / samplesPerPixel), 1, 10);
                    
                    for (int i = 1; i <= steps; i++)
                    {
                        Vector2 sampleScreen = Vector2.Lerp(_prevPointerPos, pointerPos, i / (float)steps);
                        PaintHitResult sampleHit = RaycastPaintSurface(sampleScreen);
                        if (sampleHit.isValid && sampleHit.painter == _activePainter)
                        {
                            if (projectionMode == PaintProjectionMode.Project3D)
                            {
                                if (_activePainter.BrushTexture != null && _currentMode != BrushMode.Erase)
                                {
                                    Vector3 up = paintCamera != null ? paintCamera.transform.up : Vector3.up;
                                    _activePainter.StampSticker3D(_activePainter.BrushTexture, sampleHit.worldPoint, sampleHit.worldNormal, up, activeBrushRadius3D, ActiveColor, ActiveOpacity);
                                }
                                else
                                {
                                    _activePainter.PaintAt3D(sampleHit.worldPoint, sampleHit.worldNormal, ActiveColor, activeBrushRadius3D, ActiveHardness, _currentMode);
                                }
                            }
                            else
                            {
                                _activePainter.PaintAtUV(sampleHit.textureCoord);
                            }
                        }
                    }

                    _prevPointerPos = pointerPos;
                }
            }
            else
            {
                if (_wasPainting && _activePainter != null)
                {
                    _activePainter.EndStroke();
                }
                // Pointer released — stroke ended
                _activePainter = null;
                _wasPainting = false;
            }
        }

        private void HandleKeyboardShortcuts()
        {
            // Clear: X
            if (Input.GetKeyDown(KeyCode.X))
                ClearActivePainters();

            // Next color: Tab
            if (Input.GetKeyDown(KeyCode.Tab) && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift))
                CycleColor(1);

            // Previous color: Shift+Tab
            if (Input.GetKeyDown(KeyCode.Tab) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
                CycleColor(-1);

            // Increase size: ]
            if (Input.GetKeyDown(KeyCode.RightBracket))
                CycleSize(1);

            // Decrease size: [
            if (Input.GetKeyDown(KeyCode.LeftBracket))
                CycleSize(-1);

            // Undo: U (Changed from Ctrl+Z to prevent Unity Editor conflict)
            if (Input.GetKeyDown(KeyCode.U))
            {
                UndoActivePainter();
            }

            // Redo: R (Changed from Ctrl+Y to prevent Unity Editor conflict)
            if (Input.GetKeyDown(KeyCode.R))
            {
                RedoActivePainter();
            }

            // Erase: E
            if (Input.GetKeyDown(KeyCode.E))
            {
                _currentMode = _currentMode == BrushMode.Erase ? BrushMode.Paint : BrushMode.Erase;
            }

            // Fill: F
            if (Input.GetKeyDown(KeyCode.F))
            {
                _currentMode = _currentMode == BrushMode.Fill ? BrushMode.Paint : BrushMode.Fill;
            }

            // Eyedropper: I
            if (Input.GetKeyDown(KeyCode.I))
            {
                _eyedropperActive = !_eyedropperActive;
            }

            // Cycle brush shape: B
            if (Input.GetKeyDown(KeyCode.B))
            {
                CycleBrushTexture(1);
            }
        }

        private void UndoActivePainter()
        {
            if (_lastPaintedPainter != null)
                _lastPaintedPainter.Undo();
        }

        private void RedoActivePainter()
        {
            if (_lastPaintedPainter != null)
                _lastPaintedPainter.Redo();
        }

        // ============================== Robust Raycasting ====================

        /// <summary>
        /// Raycasts from screen position through all colliders to find the closest MeshCollider with a RuntimeMeshPainter.
        /// Ignores CapsuleColliders, triggers, and other non-mesh blockers.
        /// </summary>
        public PaintHitResult RaycastPaintSurface(Vector2 screenPos)
        {
            PaintHitResult result = default;
            if (paintCamera == null) paintCamera = Camera.main;
            if (paintCamera == null) return result;

            Ray ray = paintCamera.ScreenPointToRay(screenPos);
            int hitCount = Physics.RaycastNonAlloc(ray, _hitBuffer, maxRayDistance, paintableLayers);

            if (hitCount == 0) return result;

            // Sort hits from closest to furthest
            SortHitsByDistance(_hitBuffer, hitCount);

            for (int i = 0; i < hitCount; i++)
            {
                var hit = _hitBuffer[i];
                if (hit.collider.isTrigger) continue;

                // Look for RuntimeMeshPainter on the hit object or its hierarchy
                var painter = hit.collider.GetComponent<RuntimeMeshPainter>() ??
                              hit.collider.GetComponentInParent<RuntimeMeshPainter>();

                // If not found directly or in parent, check children (e.g. primitive collider on root, mesh on children).
                // Mixamo puts tiny Beta_Joints before massive Beta_Surface. We must pick the largest one.
                if (painter == null)
                {
                    var childPainters = hit.collider.GetComponentsInChildren<RuntimeMeshPainter>();
                    float maxBounds = -1f;
                    foreach (var cp in childPainters)
                    {
                        var smrCheck = cp.GetComponent<SkinnedMeshRenderer>();
                        if (smrCheck != null)
                        {
                            float vol = smrCheck.localBounds.size.x * smrCheck.localBounds.size.y * smrCheck.localBounds.size.z;
                            if (vol > maxBounds)
                            {
                                maxBounds = vol;
                                painter = cp;
                            }
                        }
                        else if (painter == null)
                        {
                            painter = cp; // fallback for non-skinned meshes
                        }
                    }
                }

                if (painter != null)
                {
                    // Check if we hit an animated Skinned Mesh
                    var smr = painter.GetComponent<SkinnedMeshRenderer>();
                    if (smr != null && skinnedMeshRaycastShader != null)
                    {
                        // Use the Compute Shader raycaster for exact hit detection on deformed vertices
                        SkinnedRaycastHit smrHit = SkinnedMeshRaycaster.Raycast(smr, ray, skinnedMeshRaycastShader);
                        if (smrHit.isValid)
                        {
                            result.isValid = true;
                            result.painter = painter;
                            result.textureCoord = smrHit.textureCoord;
                            result.worldPoint = smrHit.point;
                            result.worldNormal = -ray.direction; // Project perfectly from the camera view
                            return result;
                        }
                    }
                    else if (hit.collider is MeshCollider)
                    {
                        // Standard static mesh raycast
                        result.isValid = true;
                        result.painter = painter;
                        result.textureCoord = hit.textureCoord;
                        result.worldPoint = hit.point;
                        result.worldNormal = hit.normal; // Mesh colliders have accurate normals
                        return result;
                    }
                }
            }

            return result;
        }

        private static void SortHitsByDistance(RaycastHit[] hits, int count)
        {
            for (int i = 1; i < count; i++)
            {
                var key = hits[i];
                int j = i - 1;
                while (j >= 0 && hits[j].distance > key.distance)
                {
                    hits[j + 1] = hits[j];
                    j--;
                }
                hits[j + 1] = key;
            }
        }

        private void ApplyBrushSettingsToPainter(RuntimeMeshPainter painter)
        {
            painter.ProjectionMode = projectionMode;
            painter.BrushRadius3D = activeBrushRadius3D;
            painter.CurrentBrushMode = _currentMode;
            painter.BrushColor = ActiveColor;
            painter.BrushSize = ActiveSize;
            painter.BrushHardness = ActiveHardness;
            painter.BrushOpacity = ActiveOpacity;

            if (activeBrushTexture != null)
            {
                painter.BrushTexture = activeBrushTexture;
            }
            else if (!_explicitCircleSelected && painter.BrushTexture != null)
            {
                // Preserve & adopt the texture assigned on the painter in the Inspector!
                activeBrushTexture = painter.BrushTexture;
            }
            else
            {
                painter.BrushTexture = null;
            }
        }

        // ============================== Decal Stamping Routing ================

        /// <summary>
        /// Stamps a sticker decal at the given screen position, automatically routing
        /// to StampSticker3D (Project3D mode) or PaintDecalAtUV (UV2D mode).
        /// </summary>
        public bool StampStickerAtScreen(
            Vector2 screenPos,
            Texture2D decal,
            float rotationDegrees = 0f,
            float size = 0.1f,
            float opacity = 1.0f)
        {
            PaintHitResult hit = RaycastPaintSurface(screenPos);
            if (!hit.isValid || hit.painter == null) return false;

            StampSticker(hit, decal, rotationDegrees, size, opacity);
            return true;
        }

        /// <summary>
        /// Stamps a sticker decal at a pre-calculated hit result, automatically routing based on ProjectionMode.
        /// </summary>
        public void StampSticker(
            PaintHitResult hit,
            Texture2D decal,
            float rotationDegrees = 0f,
            float size = 0.1f,
            float opacity = 1.0f)
        {
            if (!hit.isValid || hit.painter == null) return;

            hit.painter.BeginStroke();
            if (projectionMode == PaintProjectionMode.Project3D)
            {
                Vector3 up = paintCamera != null ? paintCamera.transform.up : Vector3.up;
                hit.painter.StampSticker3D(decal, hit.worldPoint, hit.worldNormal, up, new Vector3(size, size, size), ActiveColor, opacity);
            }
            else
            {
                hit.painter.PaintDecalAtUV(hit.textureCoord, decal, rotationDegrees, size, opacity);
            }
            hit.painter.EndStroke();
        }

        // ============================== Palette / Size Cycling ===============

        /// <summary>Cycles the active color by <paramref name="direction"/> steps through the palette.</summary>
        public void CycleColor(int direction)
        {
            if (brushSettings == null || brushSettings.ColorCount == 0) return;

            _colorIndex = (_colorIndex + direction + brushSettings.ColorCount) % brushSettings.ColorCount;
            ActiveColor = brushSettings.GetColorByIndex(_colorIndex);
        }

        /// <summary>Cycles the active brush size by <paramref name="direction"/> steps through the presets.</summary>
        public void CycleSize(int direction)
        {
            if (brushSettings == null || brushSettings.SizePresetCount == 0) return;

            _sizeIndex = (_sizeIndex + direction + brushSettings.SizePresetCount) % brushSettings.SizePresetCount;
            ActiveSize = brushSettings.GetSizeByIndex(_sizeIndex);
        }

        /// <summary>Cycles the active brush texture shape (or procedural circle) through the presets.</summary>
        public void CycleBrushTexture(int direction)
        {
            if (brushSettings == null || brushSettings.BrushTextureCount == 0)
            {
                ActiveBrushTexture = null;
                _textureIndex = -1;
                return;
            }

            int count = brushSettings.BrushTextureCount + 1; // +1 for procedural circle (null)
            _textureIndex = (_textureIndex + 1 + direction + count) % count - 1;
            ActiveBrushTexture = (_textureIndex >= 0) ? brushSettings.GetBrushTextureByIndex(_textureIndex) : null;
        }

        /// <summary>Directly sets the brush color (bypasses palette).</summary>
        public void SetColor(Color color)
        {
            ActiveColor = color;
        }

        /// <summary>Directly sets the brush size in UV space (bypasses presets).</summary>
        public void SetBrushSize(float size)
        {
            ActiveSize = Mathf.Clamp(size, 0.005f, 0.4f);
        }

        /// <summary>Sets the active brush mode.</summary>
        public void SetBrushMode(BrushMode mode)
        {
            _currentMode = mode;
            _eyedropperActive = false;
        }

        /// <summary>Enables the eyedropper for picking colors from the canvas.</summary>
        public void EnableEyedropper()
        {
            _eyedropperActive = true;
        }

        // ============================== Utility ==============================

        /// <summary>Clears all RuntimeMeshPainters found in the scene. Use with care.</summary>
        public void ClearActivePainters()
        {
            var painters = FindObjectsByType<RuntimeMeshPainter>(FindObjectsSortMode.None);
            foreach (var p in painters)
                p.Clear();
        }

        // ============================== Initialization =======================

        private void ApplySettingsToController()
        {
            if (brushSettings != null)
            {
                ActiveColor = brushSettings.GetColorByIndex(0);
                ActiveSize = brushSettings.GetSizeByIndex(0);
                ActiveHardness = brushSettings.DefaultHardness;
                ActiveOpacity = brushSettings.DefaultOpacity;
            }
            else
            {
                ActiveColor = fallbackColor;
                ActiveSize = fallbackBrushSize;
                ActiveHardness = fallbackHardness;
                ActiveOpacity = fallbackOpacity;
            }
        }

        private void CreateCursorTexture()
        {
            _cursorTex = new Texture2D(1, 1);
            _cursorTex.SetPixel(0, 0, Color.white);
            _cursorTex.Apply();
        }

        // ============================== OnGUI Hover Cursor ===================

        private void OnGUI()
        {
            if (!showHoverCursor || !enabled) return;

            Vector2 mousePos = Event.current.mousePosition;
            
            // Draw text
            string modeText = _eyedropperActive ? "Pick" : (_currentMode == BrushMode.Fill ? "Fill" : (_currentMode == BrushMode.Erase ? "Erase" : "Paint"));
            GUI.Label(new Rect(mousePos.x + 15, mousePos.y + 15, 100, 20), modeText);

            if (_eyedropperActive)
            {
                // Crosshair
                Color col = Color.white;
                DrawLineGUI(mousePos - new Vector2(10, 0), mousePos + new Vector2(10, 0), col, 2f);
                DrawLineGUI(mousePos - new Vector2(0, 10), mousePos + new Vector2(0, 10), col, 2f);
            }
            else
            {
                float pixelRadius = Mathf.Clamp(ActiveSize * 300f, 8f, 100f);

                if (_currentMode == BrushMode.Erase)
                {
                    DrawCircleGUI(mousePos, pixelRadius, Color.white);
                    DrawLineGUI(mousePos - new Vector2(4, 4), mousePos + new Vector2(4, 4), Color.white, 2f);
                    DrawLineGUI(mousePos - new Vector2(4, -4), mousePos + new Vector2(4, -4), Color.white, 2f);
                }
                else if (_currentMode == BrushMode.Fill)
                {
                    // Draw a bucket or a small crosshair for fill
                    Color ringColor = _hoverHit.isValid ? ActiveColor : new Color(ActiveColor.r, ActiveColor.g, ActiveColor.b, 0.5f);
                    DrawCircleGUI(mousePos, 12f, ringColor);
                    DrawLineGUI(mousePos - new Vector2(6, 6), mousePos + new Vector2(6, 6), ringColor, 2f);
                }
                else
                {
                    Color ringColor = _hoverHit.isValid ? ActiveColor : new Color(ActiveColor.r, ActiveColor.g, ActiveColor.b, 0.5f);
                    DrawCircleGUI(mousePos, pixelRadius, ringColor);
                }
            }
        }

        private void DrawCircleGUI(Vector2 center, float radius, Color col)
        {
            int segments = 24;
            float step = (2f * Mathf.PI) / segments;

            for (int i = 0; i < segments; i++)
            {
                float a1 = i * step;
                float a2 = (i + 1) * step;

                Vector2 p1 = center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
                Vector2 p2 = center + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * radius;

                DrawLineGUI(p1, p2, col, 2f);
            }
        }

        private void DrawLineGUI(Vector2 p1, Vector2 p2, Color col, float width)
        {
            if (_cursorTex == null) CreateCursorTexture();

            Color savedCol = GUI.color;
            GUI.color = col;

            Vector2 d = p2 - p1;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

            GUIUtility.RotateAroundPivot(angle, p1);
            GUI.DrawTexture(new Rect(p1.x, p1.y - width / 2f, d.magnitude, width), _cursorTex);
            GUIUtility.RotateAroundPivot(-angle, p1);

            GUI.color = savedCol;
        }

        // ============================== Editor Gizmos =======================
#if UNITY_EDITOR
        private void OnValidate()
        {
            ApplySettingsToController();
        }

        private void OnDrawGizmos()
        {
            if (!enabled || !_hoverHit.isValid) return;

            Gizmos.color = ActiveColor;
            float radius = (projectionMode == PaintProjectionMode.Project3D) 
                ? (_hoverHit.painter != null ? _hoverHit.painter.BrushRadius3D : activeBrushRadius3D) 
                : 0.05f;
            Gizmos.DrawWireSphere(_hoverHit.worldPoint, radius);
            Gizmos.DrawRay(_hoverHit.worldPoint, _hoverHit.worldNormal * radius);
        }
#endif
    }
}
