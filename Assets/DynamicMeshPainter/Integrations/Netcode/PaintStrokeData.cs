// Jeevsan — Dynamic Mesh Painter
// PaintStrokeData.cs
// Compact 21-byte serializable payload for synchronizing a single paint stamp over Unity Netcode.

#if DMP_NETCODE_SUPPORT
using System;
using Unity.Netcode;
using UnityEngine;

namespace Jeevsan.DynamicMeshPainter.Networking
{
    /// <summary>
    /// Compact 21-byte serializable payload for synchronizing a single paint stamp over Unity Netcode.
    /// Memory layout: UV (8 bytes) + Color32 (4 bytes) + Size (4 bytes) + Hardness (4 bytes) + Mode (1 byte) = 21 bytes.
    /// </summary>
    [Serializable]
    public struct PaintStrokeData : INetworkSerializable, IEquatable<PaintStrokeData>
    {
        /// <summary>UV coordinate of the stroke center (8 bytes).</summary>
        public Vector2 UV;

        /// <summary>Color of the stroke in 32-bit RGBA format (4 bytes).</summary>
        public Color32 Color;

        /// <summary>Brush size in UV coordinates (4 bytes).</summary>
        public float Size;

        /// <summary>Brush hardness [0..1] (4 bytes).</summary>
        public float Hardness;

        /// <summary>BrushMode represented as a byte: 0 = Paint, 1 = Erase, 2 = Fill (1 byte).</summary>
        public byte Mode;

        public BrushMode BrushMode => (BrushMode)Mode;

        public PaintStrokeData(Vector2 uv, Color32 color, float size, float hardness, byte mode)
        {
            UV = uv;
            Color = color;
            Size = size;
            Hardness = hardness;
            Mode = mode;
        }

        public PaintStrokeData(Vector2 uv, Color color, float size, float hardness, BrushMode mode)
        {
            UV = uv;
            Color = (Color32)color;
            Size = size;
            Hardness = hardness;
            Mode = (byte)mode;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref UV);
            serializer.SerializeValue(ref Color);
            serializer.SerializeValue(ref Size);
            serializer.SerializeValue(ref Hardness);
            serializer.SerializeValue(ref Mode);
        }

        /// <summary>
        /// Validates payload against NaN, Infinity, non-positive size, hardness outside [0, 1], and invalid mode values.
        /// <para>
        /// Note on UV bounds: UV coordinates are intentionally NOT restricted to [0, 1] in IsValid().
        /// Off-canvas UV coordinates are valid and required when brush stamps partially overlap canvas borders,
        /// and when meshes use tiled/repeating UV texture coordinates outside the unit square.
        /// Unbounded finite UVs safely evaluate to zero alpha in the brush shader without canvas corruption.
        /// </para>
        /// </summary>
        public bool IsValid()
        {
            if (float.IsNaN(UV.x) || float.IsInfinity(UV.x) ||
                float.IsNaN(UV.y) || float.IsInfinity(UV.y))
                return false;

            if (float.IsNaN(Size) || float.IsInfinity(Size) || Size <= 0f)
                return false;

            if (float.IsNaN(Hardness) || float.IsInfinity(Hardness) || Hardness < 0f || Hardness > 1f)
                return false;

            if (Mode > 2)
                return false;

            return true;
        }

        public bool Equals(PaintStrokeData other)
        {
            return UV.Equals(other.UV) &&
                   Color.Equals(other.Color) &&
                   Size == other.Size &&
                   Hardness == other.Hardness &&
                   Mode == other.Mode;
        }

        public override bool Equals(object obj)
        {
            return obj is PaintStrokeData other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = UV.GetHashCode();
                hash = (hash * 397) ^ Color.GetHashCode();
                hash = (hash * 397) ^ Size.GetHashCode();
                hash = (hash * 397) ^ Hardness.GetHashCode();
                hash = (hash * 397) ^ Mode.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(PaintStrokeData left, PaintStrokeData right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PaintStrokeData left, PaintStrokeData right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            return $"PaintStrokeData(UV={UV}, Color={Color}, Size={Size:F3}, Hardness={Hardness:F2}, Mode={(BrushMode)Mode})";
        }
    }
}
#endif
