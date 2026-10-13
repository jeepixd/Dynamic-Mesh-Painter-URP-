// Jeevsan — Dynamic Mesh Painter
// NGOPaintNetworkAdapter.cs
// Synchronizes paint strokes between Host and Clients using Unity Netcode for GameObjects.

#if DMP_NETCODE_SUPPORT
using System;
using Unity.Netcode;
using UnityEngine;

namespace Jeevsan.DynamicMeshPainter.Networking
{
    /// <summary>
    /// Synchronizes paint strokes between Host and Clients using Unity Netcode for GameObjects.
    /// Handles ServerRpc stroke submission, ClientRpc broadcasting, input validation, and local prediction.
    /// </summary>
    [AddComponentMenu("Jeevsan/Dynamic Mesh Painter/NGO Paint Network Adapter")]
    [RequireComponent(typeof(NetworkObject))]
    public class NGOPaintNetworkAdapter : NetworkBehaviour, IPaintNetworkAdapter
    {
        [Header("Target Painter")]
        [Tooltip("Target RuntimeMeshPainter instance. If null, resolves via GetComponent in Awake.")]
        [SerializeField] private RuntimeMeshPainter targetPainter;

        [Header("Prediction & Anti-Griefing")]
        [Tooltip("If true, locally triggered strokes are rendered immediately without waiting for server RPC confirmation.")]
        [SerializeField] private bool predictLocally = true;

        [Tooltip("Upper bound for allowed brush radius to prevent canvas overflow.")]
        [SerializeField] private float maxAllowedBrushSize = 0.5f;

        public RuntimeMeshPainter TargetPainter
        {
            get => targetPainter;
            set => targetPainter = value;
        }

        public bool PredictLocally
        {
            get => predictLocally;
            set => predictLocally = value;
        }

        public float MaxAllowedBrushSize
        {
            get => maxAllowedBrushSize;
            set => maxAllowedBrushSize = value;
        }

        // ============================== IPaintNetworkAdapter ==============================

        public bool IsConnected
        {
            get
            {
                var nm = NetworkManager != null ? NetworkManager : NetworkManager.Singleton;
                if (nm == null || !nm.IsListening)
                    return false;

                return IsSpawned && (IsServer || IsClient);
            }
        }

        public new NetworkManager NetworkManager
        {
            get
            {
                if (NetworkObject != null && NetworkObject.NetworkManager != null)
                    return NetworkObject.NetworkManager;
                return base.NetworkManager;
            }
        }

        public new bool IsServer => NetworkManager != null && NetworkManager.IsServer;
        public new bool IsClient => NetworkManager != null && NetworkManager.IsClient;

        bool IPaintNetworkAdapter.IsServer => IsServer;
        bool IPaintNetworkAdapter.IsClient => IsClient;

        public event Action<Vector2, Color, float, float, BrushMode> OnRemoteStrokeReceived;

        // ============================== Unity Lifecycle ==============================

        private void Awake()
        {
            if (targetPainter == null)
            {
                targetPainter = GetComponent<RuntimeMeshPainter>();
            }
        }

        // ============================== Public API ===================================

        public void SendStroke(Vector2 uv, Color color, float size, float hardness, BrushMode mode)
        {
            var stroke = new PaintStrokeData(uv, color, size, hardness, mode);
            SendStroke(stroke);
        }

        public void SendStroke(PaintStrokeData stroke)
        {
            // Clamp finite stroke parameters upfront so client prediction matches server clamping
            if (!float.IsNaN(stroke.Size) && !float.IsInfinity(stroke.Size) && stroke.Size > 0f)
            {
                stroke.Size = Mathf.Clamp(stroke.Size, 0.005f, maxAllowedBrushSize);
            }

            if (!float.IsNaN(stroke.Hardness) && !float.IsInfinity(stroke.Hardness))
            {
                stroke.Hardness = Mathf.Clamp01(stroke.Hardness);
            }

            if (!stroke.IsValid())
            {
                Debug.LogWarning("[NGOPaintNetworkAdapter] Discarded invalid stroke data.");
                return;
            }

            // Offline fallback: if not networked, apply locally
            if (!IsConnected)
            {
                ApplyStrokeLocally(stroke);
                return;
            }

            // Local application: Host authoritatively applies immediately, or client applies predictive stroke
            if (IsServer || predictLocally)
            {
                ApplyStrokeLocally(stroke);
            }

            var nm = NetworkManager != null ? NetworkManager : NetworkManager.Singleton;
            ulong localClientId = nm != null ? nm.LocalClientId : 0;

            if (IsServer)
            {
                // Host broadcast to all clients
                BroadcastStrokeClientRpc(stroke, localClientId);
            }
            else if (IsClient)
            {
                // Client submission to server
                SubmitStrokeServerRpc(stroke);
            }
        }

        // ============================== RPC Implementation ===========================

#pragma warning disable CS0618
        [ServerRpc(RequireOwnership = false)]
#pragma warning restore CS0618
        private void SubmitStrokeServerRpc(PaintStrokeData stroke, ServerRpcParams rpcParams = default)
        {
            // 1. Sanitize & Validate
            if (!ValidateStrokeOnServer(ref stroke))
            {
                Debug.LogWarning($"[NGOPaintNetworkAdapter] Server rejected invalid stroke from client {rpcParams.Receive.SenderClientId}.");
                return;
            }

            // 2. Server executes locally on host canvas
            ApplyStrokeLocally(stroke);
            OnRemoteStrokeReceived?.Invoke(stroke.UV, stroke.Color, stroke.Size, stroke.Hardness, stroke.BrushMode);

            // 3. Broadcast to all clients (passing original sender id)
            ulong senderClientId = rpcParams.Receive.SenderClientId;
            BroadcastStrokeClientRpc(stroke, senderClientId);
        }

        [ClientRpc]
        private void BroadcastStrokeClientRpc(PaintStrokeData stroke, ulong senderClientId)
        {
            // 1. The Server/Host already applied this stroke in SubmitStrokeServerRpc or SendStroke
            if (IsServer)
            {
                return;
            }

            // 2. If this client originated the stroke and predicted locally, skip to avoid double-painting
            var nm = NetworkManager != null ? NetworkManager : NetworkManager.Singleton;
            if (nm != null && nm.LocalClientId == senderClientId && predictLocally)
            {
                return;
            }

            // 3. Apply remote stroke to client canvas
            ApplyStrokeLocally(stroke);
            OnRemoteStrokeReceived?.Invoke(stroke.UV, stroke.Color, stroke.Size, stroke.Hardness, stroke.BrushMode);
        }

        // ============================== Execution Helpers ============================

        private void ApplyStrokeLocally(PaintStrokeData stroke)
        {
            if (targetPainter == null) return;

            targetPainter.PaintAtUV(stroke.UV, stroke.Color, stroke.Size, stroke.Hardness, stroke.BrushMode);
        }

        private bool ValidateStrokeOnServer(ref PaintStrokeData stroke)
        {
            // Clamp brush size and hardness within authoritative boundaries upfront
            if (!float.IsNaN(stroke.Size) && !float.IsInfinity(stroke.Size) && stroke.Size > 0f)
            {
                stroke.Size = Mathf.Clamp(stroke.Size, 0.005f, maxAllowedBrushSize);
            }

            if (!float.IsNaN(stroke.Hardness) && !float.IsInfinity(stroke.Hardness))
            {
                stroke.Hardness = Mathf.Clamp01(stroke.Hardness);
            }

            if (!stroke.IsValid()) return false;
            return true;
        }
    }
}
#endif
