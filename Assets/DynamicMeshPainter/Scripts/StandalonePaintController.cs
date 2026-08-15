// Jeevsan — Dynamic Mesh Painter
// StandalonePaintController.cs
// Single-player input controller for DynamicMeshPainter.
// Handles mouse and touch input, raycasts into the scene, and paints any
// RuntimeMeshPainter it hits. Uses legacy Input API for maximum compatibility
// (no New Input System required) while still supporting multi-touch.
//
// Keyboard shortcuts (demo-friendly):
//   X         — Clear canvas
//   Tab       — Cycle to next color in PaintBrushSettings palette
//   Shift+Tab — Cycle to previous color
//   ]         — Increase brush size preset
//   [         — Decrease brush size preset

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

        // ============================== Properties ===========================

        /// <summary>Currently active brush color.</summary>
        public Color ActiveColor { get; private set; }

        /// <summary>Currently active brush size (UV scale).</summary>
        public float ActiveSize { get; private set; }

        // ============================== Lifecycle ============================
        private void Awake()
        {
            if (paintCamera == null)
                paintCamera = Camera.main;

            ApplySettingsToController();
        }

        private void Update()
        {
            HandleKeyboardShortcuts();
            HandlePaintInput();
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
                // Only paint during active touch phases.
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
                    // Stroke just started — find which painter we're hitting.
                    _activePainter = TryGetPainterAtScreen(pointerPos);

                    if (_activePainter != null)
                    {
                        ApplyBrushSettingsToPainter(_activePainter);
                        PaintAtScreen(_activePainter, pointerPos);
                    }

                    _prevPointerPos = pointerPos;
                    _wasPainting = true;
                }
                else if (_activePainter != null)
                {
                    // Continue stroke — interpolate between last and current position.
                    float dist = Vector2.Distance(_prevPointerPos, pointerPos);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(dist / samplesPerPixel));
                    _activePainter.PaintLineScreen(_prevPointerPos, pointerPos, steps);
                    _prevPointerPos = pointerPos;
                }
            }
            else
            {
                // Pointer released — stroke ended.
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

        // ============================== Painter Interaction ==================

        private RuntimeMeshPainter TryGetPainterAtScreen(Vector2 screenPos)
        {
            if (paintCamera == null) return null;

            Ray ray = paintCamera.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, paintableLayers))
                return hit.collider.GetComponentInParent<RuntimeMeshPainter>();

            return null;
        }

        private void PaintAtScreen(RuntimeMeshPainter painter, Vector2 screenPos)
        {
            if (paintCamera == null) return;

            Ray ray = paintCamera.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, paintableLayers))
            {
                var hitPainter = hit.collider.GetComponentInParent<RuntimeMeshPainter>();
                if (hitPainter == painter)
                    painter.PaintAtUV(hit.textureCoord);
            }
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
                // Seed defaults from the ScriptableObject.
                ActiveColor = brushSettings.GetColorByIndex(0);
                ActiveSize = brushSettings.GetSizeByIndex(0);
            }
            else
            {
                // No asset assigned — use inspector fallback values.
                ActiveColor = fallbackColor;
                ActiveSize = fallbackBrushSize;
            }
        }

        // ============================== Editor Gizmos =======================
#if UNITY_EDITOR
        private void OnValidate()
        {
            // Keep controller in sync when settings are tweaked in the Inspector at edit-time.
            ApplySettingsToController();
        }
#endif
    }
}
