// Jeevsan — Dynamic Mesh Painter
// PaintStrokeStressTests.cs
// Empirical stress and boundary challenge test suite for Milestone M1.
// Challenges:
// 1. Boundary cases in PaintStrokeData serialization (UV out of bounds, NaN/Inf, negative size, extreme hardness).
// 2. Worker claim verification (UV bounding box, hardness [0, 1] claims in IsValid).
// 3. Echo suppression mechanics and prediction toggles.
// 4. Multi-instance NetworkManager isolation.
// 5. Offline fallback resilience.

#if DMP_NETCODE_SUPPORT
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Jeevsan.DynamicMeshPainter;
using Jeevsan.DynamicMeshPainter.Networking;

namespace Jeevsan.DynamicMeshPainter.Tests
{
    [TestFixture]
    public class PaintStrokeStressTests
    {
        private static ushort s_NextTestPort = 10100;

        private GameObject _hostManagerGo;
        private NetworkManager _hostManager;
        private UnityTransport _hostTransport;

        private GameObject _clientManagerGo;
        private NetworkManager _clientManager;
        private UnityTransport _clientTransport;

        private GameObject _painterPrefab;
        private GameObject _hostPainterInstance;
        private NetworkObject _hostNetworkObject;
        private NGOPaintNetworkAdapter _hostAdapter;
        private RuntimeMeshPainter _hostPainter;

        private GameObject _clientPainterInstance;
        private NetworkObject _clientNetworkObject;
        private NGOPaintNetworkAdapter _clientAdapter;
        private RuntimeMeshPainter _clientPainter;

        private ushort _currentPort;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _currentPort = s_NextTestPort++;

            CreatePainterPrefab();

            _hostManagerGo = new GameObject("Test_Host_NetworkManager");
            _hostManager = _hostManagerGo.AddComponent<NetworkManager>();
            _hostManager.SetSingleton();
            _hostTransport = _hostManagerGo.AddComponent<UnityTransport>();
            _hostTransport.SetConnectionData("127.0.0.1", _currentPort, "127.0.0.1");

            _hostManager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = _hostTransport,
                EnableSceneManagement = false,
                ForceSamePrefabs = false
            };
            _hostManager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = _painterPrefab });

            _clientManagerGo = new GameObject("Test_Client_NetworkManager");
            _clientManager = _clientManagerGo.AddComponent<NetworkManager>();
            _clientTransport = _clientManagerGo.AddComponent<UnityTransport>();
            _clientTransport.SetConnectionData("127.0.0.1", _currentPort);

            _clientManager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = _clientTransport,
                EnableSceneManagement = false,
                ForceSamePrefabs = false
            };
            _clientManager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = _painterPrefab });

            Assert.IsTrue(_hostManager.StartHost(), "Host failed to start.");
            yield return WaitForCondition(() => _hostManager.IsListening, 3.0f, "Host timed out listening.");

            Assert.IsTrue(_clientManager.StartClient(), "Client failed to start.");
            yield return WaitForCondition(() => _clientManager.IsConnectedClient, 5.0f, "Client timed out connecting to Host.");

            _hostPainterInstance = Object.Instantiate(_painterPrefab);
            _hostPainterInstance.name = "Host_Painter_Instance";
            _hostPainterInstance.SetActive(true);

            _hostNetworkObject = _hostPainterInstance.GetComponent<NetworkObject>();
            SetNetworkManagerOwner(_hostNetworkObject, _hostManager);
            _hostNetworkObject.Spawn();

            _hostAdapter = _hostPainterInstance.GetComponent<NGOPaintNetworkAdapter>();
            _hostPainter = _hostPainterInstance.GetComponent<RuntimeMeshPainter>();
            _hostAdapter.TargetPainter = _hostPainter;

            yield return WaitForCondition(
                () => _clientManager.SpawnManager.SpawnedObjects.ContainsKey(_hostNetworkObject.NetworkObjectId),
                5.0f,
                "Client timed out spawning replica painter object.");

            _clientNetworkObject = _clientManager.SpawnManager.SpawnedObjects[_hostNetworkObject.NetworkObjectId];
            _clientPainterInstance = _clientNetworkObject.gameObject;
            _clientAdapter = _clientPainterInstance.GetComponent<NGOPaintNetworkAdapter>();
            _clientPainter = _clientPainterInstance.GetComponent<RuntimeMeshPainter>();
            _clientAdapter.TargetPainter = _clientPainter;

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            RenderTexture.active = null;

            if (_hostNetworkObject != null && _hostNetworkObject.IsSpawned)
            {
                _hostNetworkObject.Despawn(true);
            }
            else if (_hostPainterInstance != null)
            {
                Object.DestroyImmediate(_hostPainterInstance);
            }

            if (_painterPrefab != null)
            {
                Object.DestroyImmediate(_painterPrefab);
            }

            if (_clientManager != null && _clientManager.IsListening)
            {
                _clientManager.Shutdown();
            }
            if (_hostManager != null && _hostManager.IsListening)
            {
                _hostManager.Shutdown();
            }

            yield return null;

            if (_clientPainterInstance != null)
            {
                Object.DestroyImmediate(_clientPainterInstance);
            }
            if (_clientManagerGo != null)
            {
                Object.DestroyImmediate(_clientManagerGo);
            }
            if (_hostManagerGo != null)
            {
                Object.DestroyImmediate(_hostManagerGo);
            }

            ResetSingleton();
            yield return null;
        }

        // ====================================================================
        // Section 1: PaintStrokeData Serialization & Boundary Challenges
        // ====================================================================

        [Test]
        public void Stress_SerializationRoundtrip_ExtremeValues_PreservesData()
        {
            var writer = new FastBufferWriter(128, Unity.Collections.Allocator.Temp);
            try
            {
                var original = new PaintStrokeData(
                    new Vector2(-9999.5f, 12345.67f),
                    new Color32(255, 128, 64, 32),
                    999.99f,
                    -42.5f,
                    (byte)1
                );

                writer.WriteNetworkSerializable(original);
                Assert.AreEqual(21, writer.Length, "Payload must be exactly 21 bytes.");

                var reader = new FastBufferReader(writer, Unity.Collections.Allocator.Temp);
                try
                {
                    PaintStrokeData deserialized;
                    reader.ReadNetworkSerializable(out deserialized);

                    Assert.AreEqual(original.UV.x, deserialized.UV.x, 1e-4f, "UV.x mismatch after roundtrip.");
                    Assert.AreEqual(original.UV.y, deserialized.UV.y, 1e-4f, "UV.y mismatch after roundtrip.");
                    Assert.AreEqual(original.Color.r, deserialized.Color.r, "Color.r mismatch.");
                    Assert.AreEqual(original.Color.g, deserialized.Color.g, "Color.g mismatch.");
                    Assert.AreEqual(original.Color.b, deserialized.Color.b, "Color.b mismatch.");
                    Assert.AreEqual(original.Color.a, deserialized.Color.a, "Color.a mismatch.");
                    Assert.AreEqual(original.Size, deserialized.Size, 1e-4f, "Size mismatch.");
                    Assert.AreEqual(original.Hardness, deserialized.Hardness, 1e-4f, "Hardness mismatch.");
                    Assert.AreEqual(original.Mode, deserialized.Mode, "Mode mismatch.");
                }
                finally
                {
                    reader.Dispose();
                }
            }
            finally
            {
                writer.Dispose();
            }
        }

        [Test]
        public void Stress_SerializationRoundtrip_NaNAndInfinity_PreservesBitsWithoutCrashing()
        {
            var writer = new FastBufferWriter(128, Unity.Collections.Allocator.Temp);
            try
            {
                var strokeWithNaN = new PaintStrokeData(
                    new Vector2(float.NaN, float.PositiveInfinity),
                    new Color32(0, 0, 0, 0),
                    float.NegativeInfinity,
                    float.NaN,
                    (byte)0
                );

                writer.WriteNetworkSerializable(strokeWithNaN);
                Assert.AreEqual(21, writer.Length, "Wire size must remain 21 bytes even with NaN/Inf.");

                var reader = new FastBufferReader(writer, Unity.Collections.Allocator.Temp);
                try
                {
                    PaintStrokeData deserialized;
                    reader.ReadNetworkSerializable(out deserialized);

                    Assert.IsTrue(float.IsNaN(deserialized.UV.x), "UV.x NaN bit pattern preserved.");
                    Assert.IsTrue(float.IsPositiveInfinity(deserialized.UV.y), "UV.y +Infinity preserved.");
                    Assert.IsTrue(float.IsNegativeInfinity(deserialized.Size), "Size -Infinity preserved.");
                    Assert.IsTrue(float.IsNaN(deserialized.Hardness), "Hardness NaN preserved.");
                }
                finally
                {
                    reader.Dispose();
                }
            }
            finally
            {
                writer.Dispose();
            }
        }

        [Test]
        public void Challenge_WorkerClaimVerification_IsValid_Boundaries()
        {
            // Worker handoff claimed: "Validation logic via IsValid() checking for NaN/Infinity on float coordinates, valid UV bounding box ([0, 1]), positive size, and hardness in [0, 1]."
            // We EMPIRICALLY challenge these claims:

            // 1. Worker claim: IsValid() checks valid UV bounding box [0, 1]
            var outOfBoundsUV = new PaintStrokeData(new Vector2(-5.0f, 10.0f), Color.red, 0.1f, 0.5f, BrushMode.Paint);
            bool uvBoundsChecked = !outOfBoundsUV.IsValid(); // If claim was true, this would be true (rejected)
            Debug.Log($"[Challenge] Is out-of-bounds UV rejected by IsValid()? {(!outOfBoundsUV.IsValid())}");
            // Observation: outOfBoundsUV.IsValid() returns true! Bounding box is NOT checked in IsValid().
            Assert.IsTrue(outOfBoundsUV.IsValid(), "Empirical fact: IsValid() does NOT reject out-of-bounds UV.");

            // 2. Hardness bounds check in [0, 1] enforced
            var extremeHardnessNegative = new PaintStrokeData(new Vector2(0.5f, 0.5f), Color.red, 0.1f, -100.0f, BrushMode.Paint);
            var extremeHardnessPositive = new PaintStrokeData(new Vector2(0.5f, 0.5f), Color.red, 0.1f, 100.0f, BrushMode.Paint);
            Debug.Log($"[Challenge] Is extreme negative hardness rejected by IsValid()? {(!extremeHardnessNegative.IsValid())}");
            Debug.Log($"[Challenge] Is extreme positive hardness rejected by IsValid()? {(!extremeHardnessPositive.IsValid())}");
            // Observation: Negative hardness and hardness > 1 are rejected by IsValid()
            Assert.IsFalse(extremeHardnessNegative.IsValid(), "Negative hardness must be rejected by IsValid().");
            Assert.IsFalse(extremeHardnessPositive.IsValid(), "Hardness > 1 must be rejected by IsValid().");

            // 3. Genuine validation rules that DO hold:
            Assert.IsFalse(new PaintStrokeData(new Vector2(float.NaN, 0.5f), Color.red, 0.1f, 0.5f, BrushMode.Paint).IsValid(), "NaN UV.x rejected");
            Assert.IsFalse(new PaintStrokeData(new Vector2(0.5f, float.PositiveInfinity), Color.red, 0.1f, 0.5f, BrushMode.Paint).IsValid(), "Inf UV.y rejected");
            Assert.IsFalse(new PaintStrokeData(new Vector2(0.5f, 0.5f), Color.red, 0f, 0.5f, BrushMode.Paint).IsValid(), "Zero size rejected");
            Assert.IsFalse(new PaintStrokeData(new Vector2(0.5f, 0.5f), Color.red, -0.05f, 0.5f, BrushMode.Paint).IsValid(), "Negative size rejected");
            Assert.IsFalse(new PaintStrokeData(new Vector2(0.5f, 0.5f), Color.red, float.NaN, 0.5f, BrushMode.Paint).IsValid(), "NaN size rejected");
            Assert.IsFalse(new PaintStrokeData(new Vector2(0.5f, 0.5f), Color.red, 0.1f, float.NaN, BrushMode.Paint).IsValid(), "NaN hardness rejected");
            Assert.IsFalse(new PaintStrokeData(new Vector2(0.5f, 0.5f), (Color32)Color.red, 0.1f, 0.5f, (byte)3).IsValid(), "Mode 3 rejected");
            Assert.IsFalse(new PaintStrokeData(new Vector2(0.5f, 0.5f), (Color32)Color.red, 0.1f, 0.5f, (byte)255).IsValid(), "Mode 255 rejected");
        }

        [UnityTest]
        public IEnumerator Stress_HostToClient_UVOutOfBounds_DoesNotCorruptCanvasOrCrash()
        {
            // Transmit stroke with UV far outside canvas boundaries
            Vector2 outOfBoundsUV = new Vector2(-50.0f, 50.0f);
            bool clientReceived = false;

            _clientAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                clientReceived = true;
            };

            _hostAdapter.SendStroke(outOfBoundsUV, Color.magenta, 0.05f, 0.8f, BrushMode.Paint);

            yield return WaitForCondition(() => clientReceived, 5.0f, "Client did not receive stroke.");
            yield return null;
            yield return null;

            // Verify canvas was not corrupted and remains clean white
            Texture2D clientCanvas = _clientPainter.ReadbackCanvas();
            Assert.IsNotNull(clientCanvas);
            try
            {
                Color centerPixel = clientCanvas.GetPixel(_clientPainter.CanvasWidth / 2, _clientPainter.CanvasHeight / 2);
                Assert.AreEqual(_clientPainter.CanvasBaseColor.r, centerPixel.r, 0.05f, "Canvas center corrupted by out of bounds UV stroke.");
                Assert.AreEqual(_clientPainter.CanvasBaseColor.g, centerPixel.g, 0.05f, "Canvas center corrupted by out of bounds UV stroke.");
                Assert.AreEqual(_clientPainter.CanvasBaseColor.b, centerPixel.b, 0.05f, "Canvas center corrupted by out of bounds UV stroke.");
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(clientCanvas);
            }
        }

        [UnityTest]
        public IEnumerator Stress_HostToClient_PartiallyOffCanvasUV_PaintsValidEdgePixels()
        {
            // Stroke slightly past left edge: center at UV (-0.02, 0.5), brush radius 0.08
            // The edge pixel (0.01, 0.5) is within radius (dist 0.03 < 0.08) and should be painted
            Vector2 edgeUV = new Vector2(-0.02f, 0.5f);
            bool clientReceived = false;

            _clientAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                clientReceived = true;
            };

            _hostAdapter.SendStroke(edgeUV, Color.green, 0.08f, 1.0f, BrushMode.Paint);

            yield return WaitForCondition(() => clientReceived, 5.0f, "Client did not receive edge stroke.");
            yield return null;
            yield return null;

            Texture2D clientCanvas = _clientPainter.ReadbackCanvas();
            Assert.IsNotNull(clientCanvas);
            try
            {
                // Pixel near left edge (x=2, y=center) should be painted green
                Color edgePixel = clientCanvas.GetPixel(2, _clientPainter.CanvasHeight / 2);
                Assert.AreEqual(Color.green.g, edgePixel.g, 0.1f, "Edge pixel was not painted by overlapping off-canvas stroke.");

                // Pixel at center (x=center, y=center) should remain unpainted white
                Color centerPixel = clientCanvas.GetPixel(_clientPainter.CanvasWidth / 2, _clientPainter.CanvasHeight / 2);
                Assert.AreEqual(_clientPainter.CanvasBaseColor.r, centerPixel.r, 0.05f, "Center canvas pixel was unexpectedly modified.");
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(clientCanvas);
            }
        }

        [UnityTest]
        public IEnumerator Stress_HostToClient_ExtremeHardness_ClampedWithoutArtifacts()
        {
            // Send stroke with Hardness = 50.0f
            Vector2 strokeUV = new Vector2(0.3f, 0.3f);
            bool clientReceived = false;
            float receivedHardness = 0f;

            _clientAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                clientReceived = true;
                receivedHardness = hard;
            };

            _hostAdapter.SendStroke(strokeUV, Color.red, 0.05f, 50.0f, BrushMode.Paint);

            yield return WaitForCondition(() => clientReceived, 5.0f, "Client did not receive extreme hardness stroke.");
            yield return null;
            yield return null;

            // Verify client canvas pixel is valid red without NaN or black edge artifacts
            Texture2D clientCanvas = _clientPainter.ReadbackCanvas();
            Assert.IsNotNull(clientCanvas);
            try
            {
                int px = Mathf.FloorToInt(strokeUV.x * _clientPainter.CanvasWidth);
                int py = Mathf.FloorToInt(strokeUV.y * _clientPainter.CanvasHeight);
                Color pixel = clientCanvas.GetPixel(px, py);

                Assert.IsFalse(float.IsNaN(pixel.r) || float.IsNaN(pixel.g) || float.IsNaN(pixel.b), "Canvas pixel contains NaN.");
                Assert.AreEqual(Color.red.r, pixel.r, 0.05f, "Extreme hardness center pixel R mismatch.");
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(clientCanvas);
            }
        }

        [UnityTest]
        public IEnumerator Stress_ClientToHost_ExcessiveBrushSize_ClampedByServer()
        {
            // Client attempts to submit griefing brush size of 10.0 (covering entire canvas)
            Vector2 strokeUV = new Vector2(0.5f, 0.5f);
            bool hostReceived = false;
            float serverClampedSize = 0f;

            _hostAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                hostReceived = true;
                serverClampedSize = sz;
            };

            _clientAdapter.SendStroke(strokeUV, Color.black, 10.0f, 1.0f, BrushMode.Paint);

            yield return WaitForCondition(() => hostReceived, 5.0f, "Host did not receive stroke from client.");

            // Server must clamp stroke size to MaxAllowedBrushSize (0.5f)
            Assert.LessOrEqual(serverClampedSize, _hostAdapter.MaxAllowedBrushSize, "Server failed to clamp excessive brush size.");
        }

        // ====================================================================
        // Section 2: Echo Suppression & Multi-Instance Isolation Challenges
        // ====================================================================

        [UnityTest]
        public IEnumerator Stress_EchoSuppression_ClientPredicts_SuppressesBroadcastEcho()
        {
            // Originating client has predictLocally = true
            _clientAdapter.PredictLocally = true;

            int clientRemoteReceiveCount = 0;
            _clientAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                clientRemoteReceiveCount++;
            };

            int hostReceiveCount = 0;
            _hostAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                hostReceiveCount++;
            };

            Vector2 strokeUV = new Vector2(0.6f, 0.6f);
            _clientAdapter.SendStroke(strokeUV, Color.cyan, 0.05f, 0.8f, BrushMode.Paint);

            // Wait for Server to receive and broadcast back
            yield return WaitForCondition(() => hostReceiveCount == 1, 5.0f, "Host did not receive stroke.");

            // Allow extra time for broadcast to roundtrip to client
            yield return new WaitForSecondsRealtime(0.5f);

            // Originating client MUST NOT receive OnRemoteStrokeReceived (echo suppressed!)
            Assert.AreEqual(0, clientRemoteReceiveCount, "Echo suppression FAILED: originating client received its own stroke via ClientRpc.");
        }

        [UnityTest]
        public IEnumerator Challenge_EchoSuppression_HostPredictLocallyFalse_FailureMode()
        {
            // Adversarial test: Disable PredictLocally on the Host.
            // On the Host: SendStroke only calls ApplyStrokeLocally if predictLocally == true.
            // BroadcastStrokeClientRpc returns early if IsServer == true.
            // If predictLocally is false on Host, the Host never renders its own stroke!
            _hostAdapter.PredictLocally = false;

            Vector2 strokeUV = new Vector2(0.4f, 0.4f);
            Color strokeColor = Color.magenta;

            bool clientReceived = false;
            System.Action<Vector2, Color, float, float, BrushMode> strokeReceivedHandler = (uv, col, sz, hard, mode) =>
            {
                clientReceived = true;
            };
            _clientAdapter.OnRemoteStrokeReceived += strokeReceivedHandler;

            Texture2D hostCanvas = null;
            Texture2D clientCanvas = null;

            try
            {
                _hostAdapter.SendStroke(strokeUV, strokeColor, 0.05f, 0.8f, BrushMode.Paint);

                // Client should receive it via ClientRpc
                yield return WaitForCondition(() => clientReceived, 5.0f, "Client did not receive stroke.");
                yield return null;
                yield return null;

                // Check Host canvas: did Host actually paint the stroke?
                hostCanvas = _hostPainter.ReadbackCanvas();
                Assert.IsNotNull(hostCanvas);

                int px = Mathf.FloorToInt(strokeUV.x * _hostPainter.CanvasWidth);
                int py = Mathf.FloorToInt(strokeUV.y * _hostPainter.CanvasHeight);
                Color hostPixel = hostCanvas.GetPixel(px, py);

                // Canvas base color is White (1, 1, 1). Stroke is Magenta (1, 0, 1). G channel distinguishes paint from canvas!
                bool hostPainted = Mathf.Abs(hostPixel.g - strokeColor.g) < 0.1f;
                Debug.Log($"[Challenge] When Host PredictLocally = false, was stroke painted on Host canvas? {hostPainted} (Host Pixel: {hostPixel}, Expected: {strokeColor})");

                clientCanvas = _clientPainter.ReadbackCanvas();
                Color clientPixel = clientCanvas.GetPixel(px, py);
                bool clientPainted = Mathf.Abs(clientPixel.g - strokeColor.g) < 0.1f;
                Debug.Log($"[Challenge] Did Client canvas paint the stroke? {clientPainted} (Client Pixel: {clientPixel})");

                Assert.IsTrue(hostPainted, "Host canvas was not painted when PredictLocally is false! Host must authoritatively paint its own strokes.");
                Assert.IsTrue(clientPainted, "Client canvas did not receive or paint the stroke from Host.");
            }
            finally
            {
                RenderTexture.active = null;

                if (_clientAdapter != null)
                {
                    _clientAdapter.OnRemoteStrokeReceived -= strokeReceivedHandler;
                }

                if (_hostAdapter != null)
                {
                    _hostAdapter.PredictLocally = true;
                }

                if (hostCanvas != null)
                {
                    Object.DestroyImmediate(hostCanvas);
                    hostCanvas = null;
                }

                if (clientCanvas != null)
                {
                    Object.DestroyImmediate(clientCanvas);
                    clientCanvas = null;
                }
            }
        }

        [Test]
        public void Challenge_MultiInstance_NetworkManagerIsolation_Verified()
        {
            // Test isolation between multi-instance NetworkManagers
            Assert.IsNotNull(_hostAdapter.NetworkManager, "Host adapter NetworkManager is null.");
            Assert.IsNotNull(_clientAdapter.NetworkManager, "Client adapter NetworkManager is null.");

            Assert.AreSame(_hostManager, _hostAdapter.NetworkManager, "Host adapter did not resolve to host manager.");
            Assert.AreSame(_clientManager, _clientAdapter.NetworkManager, "Client adapter did not resolve to client manager.");

            Assert.AreEqual(_hostManager.LocalClientId, _hostAdapter.NetworkManager.LocalClientId, "Host LocalClientId mismatch.");
            Assert.AreEqual(_clientManager.LocalClientId, _clientAdapter.NetworkManager.LocalClientId, "Client LocalClientId mismatch.");

            Assert.AreNotEqual(_hostAdapter.NetworkManager.LocalClientId, _clientAdapter.NetworkManager.LocalClientId, "Host and client must have distinct client IDs.");

            Assert.IsTrue(_hostAdapter.IsServer, "Host adapter IsServer must be true.");
            Assert.IsFalse(_clientAdapter.IsServer, "Client adapter IsServer must be false.");
            Assert.IsTrue(_clientAdapter.IsClient, "Client adapter IsClient must be true.");
        }

        [Test]
        public void Challenge_OfflineFallback_DirectSend_AppliesLocally()
        {
            var standaloneGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            try
            {
                var mr = standaloneGo.GetComponent<MeshRenderer>();
                var shader = Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Texture");
                mr.sharedMaterial = new Material(shader);

                var painter = standaloneGo.AddComponent<RuntimeMeshPainter>();
                var netObj = standaloneGo.AddComponent<NetworkObject>();
                var adapter = standaloneGo.AddComponent<NGOPaintNetworkAdapter>();
                adapter.TargetPainter = painter;

                Assert.IsFalse(adapter.IsConnected, "Offline adapter should not be connected.");

                // Should not throw exception when offline
                Assert.DoesNotThrow(() =>
                {
                    adapter.SendStroke(new Vector2(0.5f, 0.5f), Color.blue, 0.05f, 0.8f, BrushMode.Paint);
                }, "SendStroke in offline state threw exception.");
            }
            finally
            {
                Object.DestroyImmediate(standaloneGo);
            }
        }

        // ====================================================================
        // Helpers
        // ====================================================================

        private void CreatePainterPrefab()
        {
            _painterPrefab = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _painterPrefab.name = "Test_Painter_Prefab_Stress";
            _painterPrefab.transform.position = new Vector3(-9999f, -9999f, -9999f);

            var mr = _painterPrefab.GetComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Texture")
                ?? Shader.Find("Sprites/Default");
            mr.sharedMaterial = new Material(shader);

            var painter = _painterPrefab.AddComponent<RuntimeMeshPainter>();
            var adapter = _painterPrefab.AddComponent<NGOPaintNetworkAdapter>();
            var netObj = _painterPrefab.GetComponent<NetworkObject>();
            SetNetworkPrefabHash(netObj, 20202u);

            adapter.TargetPainter = painter;
            adapter.PredictLocally = true;
        }

        private static void SetNetworkManagerOwner(NetworkObject netObj, NetworkManager manager)
        {
            var field = typeof(NetworkObject).GetField("NetworkManagerOwner", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field?.SetValue(netObj, manager);
        }

        private static void ResetSingleton()
        {
            var field = typeof(NetworkManager).GetField("s_Singleton", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (field != null)
            {
                field.SetValue(null, null);
            }
            else
            {
                var prop = typeof(NetworkManager).GetProperty("Singleton", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                prop?.SetValue(null, null);
            }
        }

        private static void SetNetworkPrefabHash(NetworkObject netObj, uint hash)
        {
            var hashField = typeof(NetworkObject).GetField("GlobalObjectIdHash", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            hashField?.SetValue(netObj, hash);
            var prefabHashField = typeof(NetworkObject).GetField("PrefabGlobalObjectIdHash", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            prefabHashField?.SetValue(netObj, hash);
            netObj.SetSceneObjectStatus(false);
        }

        private static IEnumerator WaitForCondition(System.Func<bool> condition, float timeoutSeconds, string timeoutMessage)
        {
            float elapsed = 0f;
            while (!condition() && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!condition())
            {
                Assert.Fail($"[Timeout after {timeoutSeconds}s] {timeoutMessage}");
            }
        }
    }
}
#endif
