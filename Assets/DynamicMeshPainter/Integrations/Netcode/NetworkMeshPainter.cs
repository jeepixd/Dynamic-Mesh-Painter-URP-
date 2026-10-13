// Jeevsan — Dynamic Mesh Painter
// NetworkMeshPainter.cs
// High-performance Unity Netcode for GameObjects (NGO) component for runtime mesh painting.
// Supports both live delta-stroke replication (ultra-low bandwidth) and late-join full canvas syncing (chunked PNG transfer).
#if DMP_NETCODE_SUPPORT
using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

namespace Jeevsan.DynamicMeshPainter
{
    /// <summary>
    /// Synchronizes a RuntimeMeshPainter across multiplayer networks using Unity Netcode for GameObjects.
    /// Handles lightweight real-time stroke streaming and robust late-join canvas reconstruction.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RuntimeMeshPainter))]
    public class NetworkMeshPainter : NetworkBehaviour
    {
        // ============================== Inspector ==============================
        [Header("Sync Settings")]
        [Tooltip("If true, automatically hooks into local RuntimeMeshPainter events and broadcasts them over the network.")]
        [SerializeField] private bool autoSyncLocalEvents = true;

        [Tooltip("Maximum byte size for each PNG chunk during late-join transfer (default: 16 KB for MTU safety).")]
        [SerializeField] private int chunkSizeBytes = 16384;

        [Header("Debug")]
        [SerializeField] private bool verboseLogging = false;

        // ============================== Events =================================
        /// <summary>Fired on client when late-join canvas reconstruction finishes successfully.</summary>
        public event Action<NetworkMeshPainter> OnLateJoinSyncCompleted;

        // ============================== Private State =========================
        private RuntimeMeshPainter _painter;
        private bool _isApplyingRemoteStroke = false;

        // Late-join assembly state on client
        private readonly Dictionary<int, byte[]> _incomingChunks = new Dictionary<int, byte[]>();
        private int _expectedTotalChunks = -1;

        // ============================== Lifecycle =============================
        private void Awake()
        {
            _painter = GetComponent<RuntimeMeshPainter>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (autoSyncLocalEvents)
            {
                HookLocalEvents();
            }

            // If we are a client connecting late to an active server, request the canvas state
            if (IsClient && !IsServer)
            {
                if (verboseLogging) Debug.Log($"[NetworkMeshPainter] Client {NetworkManager.Singleton.LocalClientId} requesting late-join canvas sync from Server.");
                RequestCanvasSyncServerRpc(NetworkManager.Singleton.LocalClientId);
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            UnhookLocalEvents();
            _incomingChunks.Clear();
        }

        private void HookLocalEvents()
        {
            if (_painter == null) return;
            _painter.OnPaintStamp += HandleLocalPaintStamp2D;
            _painter.OnPaintStamp3D += HandleLocalPaintStamp3D;
            _painter.OnCanvasCleared += HandleLocalCanvasCleared;
            _painter.OnUndo += HandleLocalUndo;
            _painter.OnRedo += HandleLocalRedo;
        }

        private void UnhookLocalEvents()
        {
            if (_painter == null) return;
            _painter.OnPaintStamp -= HandleLocalPaintStamp2D;
            _painter.OnPaintStamp3D -= HandleLocalPaintStamp3D;
            _painter.OnCanvasCleared -= HandleLocalCanvasCleared;
            _painter.OnUndo -= HandleLocalUndo;
            _painter.OnRedo -= HandleLocalRedo;
        }

        // ============================== Local Event Handlers ==================
        private void HandleLocalPaintStamp2D(RuntimeMeshPainter painter, Vector2 uv)
        {
            if (_isApplyingRemoteStroke || !IsSpawned) return;

            // Only broadcast 2D stamp if in UV2D projection mode
            SendPaint2D(uv, painter.BrushColor, painter.BrushSize, painter.BrushHardness, painter.CurrentBrushMode);
        }

        private void HandleLocalPaintStamp3D(RuntimeMeshPainter painter, Vector3 worldPoint, Vector3 worldNormal)
        {
            if (_isApplyingRemoteStroke || !IsSpawned) return;

            // Compute local coordinates for transform-invariance
            Vector3 localPos = transform.InverseTransformPoint(worldPoint);
            Vector3 localNormal = transform.InverseTransformDirection(worldNormal);

            SendPaint3D(localPos, localNormal, painter.BrushColor, painter.BrushRadius3D, painter.BrushHardness, painter.CurrentBrushMode);
        }

        private void HandleLocalCanvasCleared(RuntimeMeshPainter painter)
        {
            if (_isApplyingRemoteStroke || !IsSpawned) return;
            SendClear();
        }

        private void HandleLocalUndo(RuntimeMeshPainter painter)
        {
            if (_isApplyingRemoteStroke || !IsSpawned) return;
            SendUndo();
        }

        private void HandleLocalRedo(RuntimeMeshPainter painter)
        {
            if (_isApplyingRemoteStroke || !IsSpawned) return;
            SendRedo();
        }

        // ============================== Public Outgoing API ===================

        /// <summary>Broadcasts a 2D UV paint stamp to all connected multiplayer peers.</summary>
        public void SendPaint2D(Vector2 uv, Color color, float size, float hardness, BrushMode mode)
        {
            if (!IsSpawned) return;
            Paint2DServerRpc(uv, color, size, hardness, (int)mode);
        }

        /// <summary>Broadcasts a 3D decal paint stamp to all connected multiplayer peers using local coordinates.</summary>
        public void SendPaint3D(Vector3 localPos, Vector3 localNormal, Color color, float radius, float hardness, BrushMode mode)
        {
            if (!IsSpawned) return;
            Paint3DServerRpc(localPos, localNormal, color, radius, hardness, (int)mode);
        }

        /// <summary>Broadcasts a clear canvas action to all connected multiplayer peers.</summary>
        public void SendClear()
        {
            if (!IsSpawned) return;
            ClearCanvasServerRpc();
        }

        /// <summary>Broadcasts an undo action to all connected multiplayer peers.</summary>
        public void SendUndo()
        {
            if (!IsSpawned) return;
            UndoServerRpc();
        }

        /// <summary>Broadcasts a redo action to all connected multiplayer peers.</summary>
        public void SendRedo()
        {
            if (!IsSpawned) return;
            RedoServerRpc();
        }

        // ============================== Server RPCs ===========================

        [ServerRpc(RequireOwnership = false)]
        private void Paint2DServerRpc(Vector2 uv, Color color, float size, float hardness, int mode, ServerRpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            // Replicate to all clients
            Paint2DClientRpc(uv, color, size, hardness, mode, senderId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void Paint3DServerRpc(Vector3 localPos, Vector3 localNormal, Color color, float radius, float hardness, int mode, ServerRpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            // Replicate to all clients
            Paint3DClientRpc(localPos, localNormal, color, radius, hardness, mode, senderId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void ClearCanvasServerRpc(ServerRpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            ClearCanvasClientRpc(senderId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void UndoServerRpc(ServerRpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            UndoClientRpc(senderId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RedoServerRpc(ServerRpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            RedoClientRpc(senderId);
        }

        // ============================== Client RPCs (Live Strokes) ============

        [ClientRpc]
        private void Paint2DClientRpc(Vector2 uv, Color color, float size, float hardness, int mode, ulong senderClientId)
        {
            // Do not re-apply to the player who originated the stroke locally
            if (IsClient && NetworkManager.Singleton.LocalClientId == senderClientId)
                return;

            _isApplyingRemoteStroke = true;
            try
            {
                _painter.PaintAtUV(uv, color, size, hardness, (BrushMode)mode);
            }
            finally
            {
                _isApplyingRemoteStroke = false;
            }
        }

        [ClientRpc]
        private void Paint3DClientRpc(Vector3 localPos, Vector3 localNormal, Color color, float radius, float hardness, int mode, ulong senderClientId)
        {
            if (IsClient && NetworkManager.Singleton.LocalClientId == senderClientId)
                return;

            _isApplyingRemoteStroke = true;
            try
            {
                Vector3 worldPos = transform.TransformPoint(localPos);
                Vector3 worldNormal = transform.TransformDirection(localNormal);
                _painter.PaintAt3D(worldPos, worldNormal, color, radius, hardness, (BrushMode)mode);
            }
            finally
            {
                _isApplyingRemoteStroke = false;
            }
        }

        [ClientRpc]
        private void ClearCanvasClientRpc(ulong senderClientId)
        {
            if (IsClient && NetworkManager.Singleton.LocalClientId == senderClientId)
                return;

            _isApplyingRemoteStroke = true;
            try
            {
                _painter.Clear();
            }
            finally
            {
                _isApplyingRemoteStroke = false;
            }
        }

        [ClientRpc]
        private void UndoClientRpc(ulong senderClientId)
        {
            if (IsClient && NetworkManager.Singleton.LocalClientId == senderClientId)
                return;

            _isApplyingRemoteStroke = true;
            try
            {
                _painter.Undo();
            }
            finally
            {
                _isApplyingRemoteStroke = false;
            }
        }

        [ClientRpc]
        private void RedoClientRpc(ulong senderClientId)
        {
            if (IsClient && NetworkManager.Singleton.LocalClientId == senderClientId)
                return;

            _isApplyingRemoteStroke = true;
            try
            {
                _painter.Redo();
            }
            finally
            {
                _isApplyingRemoteStroke = false;
            }
        }

        // ============================== Late-Join Sync Engine =================

        [ServerRpc(RequireOwnership = false)]
        private void RequestCanvasSyncServerRpc(ulong requestingClientId)
        {
            if (!IsServer) return;

            // Capture the current server canvas state as a compressed PNG
            Texture2D snapshot = _painter.ReadbackCanvas();
            if (snapshot == null) return;

            byte[] pngData = snapshot.EncodeToPNG();
            Destroy(snapshot);

            if (pngData == null || pngData.Length == 0) return;

            int chunkSize = Mathf.Max(1024, chunkSizeBytes);
            int totalChunks = Mathf.CeilToInt((float)pngData.Length / chunkSize);

            if (verboseLogging)
            {
                Debug.Log($"[NetworkMeshPainter] Server dispatching canvas snapshot ({pngData.Length} bytes in {totalChunks} chunks) to Client {requestingClientId}.");
            }

            // Target RPC specifically to the joining client to avoid bandwidth waste on existing players
            var clientRpcParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new ulong[] { requestingClientId }
                }
            };

            for (int i = 0; i < totalChunks; i++)
            {
                int offset = i * chunkSize;
                int count = Mathf.Min(chunkSize, pngData.Length - offset);
                byte[] chunk = new byte[count];
                Buffer.BlockCopy(pngData, offset, chunk, 0, count);

                ReceiveCanvasChunkClientRpc(i, totalChunks, chunk, clientRpcParams);
            }
        }

        [ClientRpc]
        private void ReceiveCanvasChunkClientRpc(int chunkIndex, int totalChunks, byte[] chunkData, ClientRpcParams rpcParams = default)
        {
            _expectedTotalChunks = totalChunks;
            _incomingChunks[chunkIndex] = chunkData;

            if (verboseLogging)
            {
                Debug.Log($"[NetworkMeshPainter] Client received chunk {chunkIndex + 1}/{totalChunks} ({chunkData.Length} bytes).");
            }

            // Check if all chunks have arrived
            if (_incomingChunks.Count == _expectedTotalChunks)
            {
                ReassembleAndApplyCanvas();
            }
        }

        private void ReassembleAndApplyCanvas()
        {
            try
            {
                // Calculate total byte length
                int totalBytes = 0;
                for (int i = 0; i < _expectedTotalChunks; i++)
                {
                    if (_incomingChunks.TryGetValue(i, out var chunk))
                    {
                        totalBytes += chunk.Length;
                    }
                    else
                    {
                        Debug.LogError($"[NetworkMeshPainter] Missing chunk {i} during reassembly!");
                        return;
                    }
                }

                // Merge into single byte array
                byte[] fullPngData = new byte[totalBytes];
                int writeOffset = 0;
                for (int i = 0; i < _expectedTotalChunks; i++)
                {
                    byte[] chunk = _incomingChunks[i];
                    Buffer.BlockCopy(chunk, 0, fullPngData, writeOffset, chunk.Length);
                    writeOffset += chunk.Length;
                }

                _incomingChunks.Clear();
                _expectedTotalChunks = -1;

                // Load PNG into temporary Texture2D and blit onto GPU canvas
                Texture2D reconstructed = new Texture2D(2, 2);
                if (reconstructed.LoadImage(fullPngData))
                {
                    _isApplyingRemoteStroke = true;
                    try
                    {
                        Graphics.Blit(reconstructed, _painter.Canvas);

                        // Reset undo history base layer to match this synced snapshot
                        _painter.ResetHistoryToBase();
                    }
                    finally
                    {
                        _isApplyingRemoteStroke = false;
                    }

                    Destroy(reconstructed);

                    if (verboseLogging)
                    {
                        Debug.Log("[NetworkMeshPainter] Late-join canvas successfully reconstructed and applied to GPU canvas!");
                    }

                    OnLateJoinSyncCompleted?.Invoke(this);
                }
                else
                {
                    Debug.LogError("[NetworkMeshPainter] Failed to decode PNG data during late-join reassembly.");
                    Destroy(reconstructed);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NetworkMeshPainter] Exception during late-join canvas reassembly: {ex.Message}");
            }
        }
    }
}
#endif
