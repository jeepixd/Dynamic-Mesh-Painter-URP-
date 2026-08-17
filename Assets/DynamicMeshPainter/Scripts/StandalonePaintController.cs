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

        [Header("Raycasting")]
        [Tooltip("Only meshes on these layers can be painted. Defaults to Everything.")]
        [SerializeField] private LayerMask paintableLayers = ~0;
        [SerializeField] private float maxRayDistance = Mathf.Infinity;

        [Header("Hover Indicator")]
        [Tooltip("Draw a visual circular brush cursor while hovering in painting mode.")]
        [SerializeField] private bool showHoverCursor = true;

        [Header("Stroke Interpolation")]
        [Tooltip("Number of samples per pixel of movement. Higher = smoother strokes, more CPU cost.")]
        [SerializeField, Range(1, 20)] private int samplesPerPixel = 4;

        // ============================== Runtime State ========================
        private int _colorIndex = 0;
        private int _sizeIndex = 0;

        // Track the previous frame's input position for stroke interpolation.
        private Vector2 _prevPointerPos;
        private bool _wasPainting = false;

        // The painter hit on pointer-down (held for the entire stroke).
        private RuntimeMeshPainter _activePainter;

        // Current hover information
        private PaintHitResult _hoverHit;
        private Texture2D _cursorTex;

        // ============================== Properties ===========================

        /// <summary>Currently active brush color.</summary>
        public Color ActiveColor { get; private set; }

        /// <summary>Currently active brush size (UV scale).</summary>
        public float ActiveSize { get; private set; }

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
            Vector2 mousePos = Input.mousePosition;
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
                if (!_wasPainting)
                {
                    // Stroke just started — find which painter we're hitting via robust RaycastAll
                    PaintHitResult hit = RaycastPaintSurface(pointerPos);
                    _activePainter = hit.isValid ? hit.painter : null;

                    if (_activePainter != null)
                    {
                        ApplyBrushSettingsToPainter(_activePainter);
                        _activePainter.PaintAtUV(hit.textureCoord);
                    }

                    _prevPointerPos = pointerPos;
                    _wasPainting = true;
                }
                else if (_activePainter != null)
                {
                    // Continue stroke — interpolate between last and current position
                    float dist = Vector2.Distance(_prevPointerPos, pointerPos);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(dist / samplesPerPixel));
                    
                    for (int i = 1; i <= steps; i++)
                    {
                        Vector2 sampleScreen = Vector2.Lerp(_prevPointerPos, pointerPos, i / (float)steps);
                        PaintHitResult sampleHit = RaycastPaintSurface(sampleScreen);
                        if (sampleHit.isValid && sampleHit.painter == _activePainter)
                        {
                            _activePainter.PaintAtUV(sampleHit.textureCoord);
                        }
                    }

                    _prevPointerPos = pointerPos;
                }
            }
            else
            {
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
            RaycastHit[] hits = Physics.RaycastAll(ray, maxRayDistance, paintableLayers);

            if (hits == null || hits.Length == 0) return result;

            // Sort hits from closest to furthest
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var hit in hits)
            {
                if (hit.collider.isTrigger) continue;

                // Look for RuntimeMeshPainter on the hit object or its hierarchy
                var painter = hit.collider.GetComponent<RuntimeMeshPainter>() ??
                              hit.collider.GetComponentInParent<RuntimeMeshPainter>() ??
                              hit.collider.GetComponentInChildren<RuntimeMeshPainter>();

                if (painter != null)
                {
                    result.isValid = true;
                    result.painter = painter;
                    result.textureCoord = hit.textureCoord;
                    result.worldPoint = hit.point;
                    result.worldNormal = hit.normal;
                    return result;
                }
            }

            return result;
        }

        private void ApplyBrushSettingsToPainter(RuntimeMeshPainter painter)
        {
            painter.BrushColor = ActiveColor;
            painter.BrushSize = ActiveSize;
            painter.BrushHardness = brushSettings != null ? brushSettings.DefaultHardness : fallbackHardness;
            painter.BrushOpacity = brushSettings != null ? brushSettings.DefaultOpacity : fallbackOpacity;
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
            }
            else
            {
                ActiveColor = fallbackColor;
                ActiveSize = fallbackBrushSize;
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
            float pixelRadius = Mathf.Clamp(ActiveSize * 300f, 8f, 100f);

            // Draw brush color indicator ring at mouse cursor
            Color ringColor = _hoverHit.isValid ? ActiveColor : new Color(ActiveColor.r, ActiveColor.g, ActiveColor.b, 0.5f);
            DrawCircleGUI(mousePos, pixelRadius, ringColor);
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
            Gizmos.DrawWireSphere(_hoverHit.worldPoint, 0.05f);
            Gizmos.DrawRay(_hoverHit.worldPoint, _hoverHit.worldNormal * 0.1f);
        }
#endif
    }
}
