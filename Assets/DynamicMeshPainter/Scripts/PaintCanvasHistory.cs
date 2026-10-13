// Jeevsan — Dynamic Mesh Painter
// PaintCanvasHistory.cs
// Memory-optimized Undo/Redo system using Stroke Replay.
// Replaces 20+ heavy RenderTextures (~80MB) with a single Base layer + Command lists (< 5MB).

using System.Collections.Generic;
using UnityEngine;

namespace Jeevsan.DynamicMeshPainter
{
    public enum PaintCommandType { Stamp2D, Stamp3D, Fill, Clear }

    public struct PaintCommand
    {
        public PaintCommandType type;
        public Vector2 uv;
        public Vector3 worldPos;
        public Vector3 worldNormal;
        public bool hasLocalTransform;
        public Vector3 localPos;
        public Vector3 localNormal;
        public Color color;
        public float size;
        public float hardness;
        public BrushMode brushMode;
        public Texture2D brushTexture;
        public float opacity;
    }

    public class PaintStroke
    {
        public List<PaintCommand> commands = new List<PaintCommand>(64);
    }

    /// <summary>
    /// Manages undo/redo history by recording painting math and replaying it, rather than copying huge textures.
    /// </summary>
    public class PaintCanvasHistory
    {
        private readonly RuntimeMeshPainter _painter;
        private RenderTexture _baseLayer; // The baked state of all strokes older than the max limit
        private List<PaintStroke> _strokes = new List<PaintStroke>();
        
        private int _currentStrokeIndex = -1;
        private PaintStroke _activeStroke = null;
        private readonly int _maxSteps;

        public PaintCanvasHistory(RuntimeMeshPainter painter, int width, int height, int maxSteps = 20)
        {
            _painter = painter;
            _maxSteps = Mathf.Max(2, maxSteps);

            _baseLayer = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "DMP_HistoryBase",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                antiAliasing = 1
            };
            _baseLayer.Create();
            
            // Initialize base layer with whatever the canvas currently looks like
            if (painter.Canvas != null)
            {
                Graphics.Blit(painter.Canvas, _baseLayer);
            }
        }

        public bool CanUndo => _currentStrokeIndex >= 0;
        public bool CanRedo => _currentStrokeIndex < _strokes.Count - 1;
        public int UndoStepsAvailable => _currentStrokeIndex + 1;
        public int RedoStepsAvailable => _strokes.Count - 1 - _currentStrokeIndex;

        public void RecordCommand(PaintCommand cmd)
        {
            if (_activeStroke != null)
            {
                _activeStroke.commands.Add(cmd);
            }
            else
            {
                // Single action (like Fill outside of a drag)
                BeginStroke();
                _activeStroke.commands.Add(cmd);
                EndStroke();
            }
        }

        public void BeginStroke()
        {
            // If we branched (painted after an undo), discard the redo future
            if (_currentStrokeIndex < _strokes.Count - 1 && _currentStrokeIndex >= -1)
            {
                _strokes.RemoveRange(_currentStrokeIndex + 1, _strokes.Count - (_currentStrokeIndex + 1));
            }

            _activeStroke = new PaintStroke();
        }

        public void EndStroke()
        {
            if (_activeStroke == null || _activeStroke.commands.Count == 0)
            {
                _activeStroke = null;
                return;
            }

            _strokes.Add(_activeStroke);
            _currentStrokeIndex++;
            _activeStroke = null;

            // Enforce max step limit by baking the oldest stroke into the base layer permanently
            if (_strokes.Count > _maxSteps)
            {
                PaintStroke oldest = _strokes[0];
                _strokes.RemoveAt(0);
                _currentStrokeIndex--;

                _painter.ReplayStrokeOnTarget(oldest, _baseLayer);
            }
        }

        public bool Undo(RenderTexture canvas)
        {
            if (!CanUndo) return false;
            _currentStrokeIndex--;
            ReplayHistory(canvas);
            return true;
        }

        public bool Redo(RenderTexture canvas)
        {
            if (!CanRedo) return false;
            _currentStrokeIndex++;
            ReplayHistory(canvas);
            return true;
        }

        public void Clear()
        {
            _strokes.Clear();
            _currentStrokeIndex = -1;
            if (_painter.Canvas != null)
            {
                Graphics.Blit(_painter.Canvas, _baseLayer); 
            }
        }

        private void ReplayHistory(RenderTexture canvas)
        {
            // 1. Reset canvas to the baked base layer
            Graphics.Blit(_baseLayer, canvas);

            // 2. Replay all strokes up to the current index
            for (int i = 0; i <= _currentStrokeIndex; i++)
            {
                _painter.ReplayStrokeOnTarget(_strokes[i], canvas);
            }
        }

        public void Dispose()
        {
            if (_baseLayer != null)
            {
                _baseLayer.Release();
                Object.Destroy(_baseLayer);
                _baseLayer = null;
            }
        }
    }
}
