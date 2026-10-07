// Jeevsan — Dynamic Mesh Painter
// IPaintNetworkAdapter.cs
// Decoupled contract for multiplayer paint synchronization adapters.

using System;
using UnityEngine;

namespace Jeevsan.DynamicMeshPainter.Networking
{
    /// <summary>
    /// Contract for multiplayer synchronization adapters in Dynamic Mesh Painter.
    /// Decouples painting logic from any specific networking transport or framework.
    /// </summary>
    public interface IPaintNetworkAdapter
    {
        /// <summary>
        /// True if currently connected to an active network session.
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// True if the local instance has server authority (Server or Host).
        /// </summary>
        bool IsServer { get; }

        /// <summary>
        /// True if the local instance is a client (Client or Host).
        /// </summary>
        bool IsClient { get; }

        /// <summary>
        /// Synchronizes a paint stroke across the network to all connected peers.
        /// </summary>
        /// <param name="uv">UV coordinate on the target canvas (0-1 range).</param>
        /// <param name="color">Stroke color.</param>
        /// <param name="size">Brush radius in UV space.</param>
        /// <param name="hardness">Edge falloff hardness (0 = soft, 1 = hard).</param>
        /// <param name="mode">Brush mode (Paint or Erase).</param>
        void SendStroke(Vector2 uv, Color color, float size, float hardness, BrushMode mode);

        /// <summary>
        /// Event invoked when a stroke sent by a remote node is received and applied to the local painter.
        /// Parameters: uv, color, size, hardness, mode.
        /// </summary>
        event Action<Vector2, Color, float, float, BrushMode> OnRemoteStrokeReceived;
    }
}
