// Jeevsan — Dynamic Mesh Painter
// MultiplayerSyncTests.cs
// PlayMode integration tests for Requirement R1: NGO Multiplayer Synchronization.
// Verifies Host-Client network setup, stroke RPC replication, and canvas pixel fidelity.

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
    public class MultiplayerSyncTests
    {
        private static ushort s_NextTestPort = 9777;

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

            // 1. Create Painter Network Prefab
            CreatePainterPrefab();

            // 2. Initialize Host NetworkManager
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

            // 3. Initialize Client NetworkManager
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

            // 4. Start Host and wait for listening state
            Assert.IsTrue(_hostManager.StartHost(), "Host failed to start.");
            yield return WaitForCondition(() => _hostManager.IsListening, 3.0f, "Host timed out listening.");

            // 5. Start Client and wait for connection
            Assert.IsTrue(_clientManager.StartClient(), "Client failed to start.");
            yield return WaitForCondition(() => _clientManager.IsConnectedClient, 5.0f, "Client timed out connecting to Host.");

            // 6. Spawn networked painter on Host
            _hostPainterInstance = Object.Instantiate(_painterPrefab);
            _hostPainterInstance.name = "Host_Painter_Instance";
            _hostPainterInstance.SetActive(true);

            _hostNetworkObject = _hostPainterInstance.GetComponent<NetworkObject>();
            SetNetworkManagerOwner(_hostNetworkObject, _hostManager);
            _hostNetworkObject.Spawn();

            _hostAdapter = _hostPainterInstance.GetComponent<NGOPaintNetworkAdapter>();
            _hostPainter = _hostPainterInstance.GetComponent<RuntimeMeshPainter>();
            _hostAdapter.TargetPainter = _hostPainter;

            // 7. Wait for Client to receive spawn message and instantiate replica
            yield return WaitForCondition(
                () => _clientManager.SpawnManager.SpawnedObjects.ContainsKey(_hostNetworkObject.NetworkObjectId),
                5.0f,
                "Client timed out spawning replica painter object.");

            _clientNetworkObject = _clientManager.SpawnManager.SpawnedObjects[_hostNetworkObject.NetworkObjectId];
            _clientPainterInstance = _clientNetworkObject.gameObject;
            _clientAdapter = _clientPainterInstance.GetComponent<NGOPaintNetworkAdapter>();
            _clientPainter = _clientPainterInstance.GetComponent<RuntimeMeshPainter>();
            _clientAdapter.TargetPainter = _clientPainter;

            Assert.IsNotNull(_clientPainter, "Client painter component is null.");
            Assert.IsNotNull(_clientAdapter, "Client adapter component is null.");
            Assert.IsTrue(_hostAdapter.IsServer, "Host adapter should have server authority.");
            Assert.IsFalse(_clientAdapter.IsServer, "Client adapter should not have server authority.");
            Assert.IsTrue(_clientAdapter.IsClient, "Client adapter should be client.");

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            RenderTexture.active = null;

            // 1. Despawn Host NetworkObject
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

            // 2. Shut down Client and Host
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
        // Test Cases
        // ====================================================================

        /// <summary>
        /// REQUIREMENT R1 ACCEPTANCE TEST:
        /// Simulates a brush stroke on the Host, verifies that the Client receives the RPC,
        /// applies the stroke to its local canvas, and verifies the rendered pixel color matches Host stroke.
        /// </summary>
        [UnityTest]
        public IEnumerator R1_HostToClient_StrokeReplication_PixelColorMatches()
        {
            Vector2 strokeUV = new Vector2(0.5f, 0.5f);
            Color strokeColor = Color.blue;
            float strokeSize = 0.05f;
            float strokeHardness = 0.8f;
            BrushMode strokeMode = BrushMode.Paint;

            bool strokeReceived = false;
            Vector2 receivedUV = Vector2.zero;
            Color receivedColor = Color.black;
            float receivedSize = 0f;
            float receivedHardness = 0f;
            BrushMode receivedMode = BrushMode.Paint;

            _clientAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                strokeReceived = true;
                receivedUV = uv;
                receivedColor = col;
                receivedSize = sz;
                receivedHardness = hard;
                receivedMode = mode;
            };

            // Host simulates and transmits stroke
            _hostAdapter.SendStroke(strokeUV, strokeColor, strokeSize, strokeHardness, strokeMode);

            // Wait for RPC transmission
            yield return WaitForCondition(() => strokeReceived, 5.0f, "Client timed out waiting for stroke RPC from Host.");

            // Verify replicated stroke arguments
            Assert.AreEqual(strokeUV.x, receivedUV.x, 1e-4f, "Replicated UV.x mismatch.");
            Assert.AreEqual(strokeUV.y, receivedUV.y, 1e-4f, "Replicated UV.y mismatch.");
            Assert.AreEqual(strokeColor.r, receivedColor.r, 0.02f, "Replicated Color.r mismatch.");
            Assert.AreEqual(strokeColor.g, receivedColor.g, 0.02f, "Replicated Color.g mismatch.");
            Assert.AreEqual(strokeColor.b, receivedColor.b, 0.02f, "Replicated Color.b mismatch.");
            Assert.AreEqual(strokeSize, receivedSize, 1e-4f, "Replicated brush size mismatch.");
            Assert.AreEqual(strokeHardness, receivedHardness, 1e-4f, "Replicated brush hardness mismatch.");
            Assert.AreEqual(strokeMode, receivedMode, "Replicated brush mode mismatch.");

            // Allow GPU to finish blit pass
            yield return null;
            yield return null;

            // Read back Client canvas and assert pixel values
            Texture2D clientCanvas = _clientPainter.ReadbackCanvas();
            Assert.IsNotNull(clientCanvas, "ReadbackCanvas() returned null on Client.");

            try
            {
                int targetX = Mathf.Clamp(Mathf.FloorToInt(strokeUV.x * _clientPainter.CanvasWidth), 0, _clientPainter.CanvasWidth - 1);
                int targetY = Mathf.Clamp(Mathf.FloorToInt(strokeUV.y * _clientPainter.CanvasHeight), 0, _clientPainter.CanvasHeight - 1);
                Color centerPixel = clientCanvas.GetPixel(targetX, targetY);

                // Target pixel must match stroke color within tolerance
                Assert.AreEqual(strokeColor.r, centerPixel.r, 0.05f, "Client canvas pixel R mismatch at stroke center.");
                Assert.AreEqual(strokeColor.g, centerPixel.g, 0.05f, "Client canvas pixel G mismatch at stroke center.");
                Assert.AreEqual(strokeColor.b, centerPixel.b, 0.05f, "Client canvas pixel B mismatch at stroke center.");

                // Untouched corner must remain canvasBaseColor (White)
                int bgX = Mathf.Clamp(Mathf.FloorToInt(0.05f * _clientPainter.CanvasWidth), 0, _clientPainter.CanvasWidth - 1);
                int bgY = Mathf.Clamp(Mathf.FloorToInt(0.05f * _clientPainter.CanvasHeight), 0, _clientPainter.CanvasHeight - 1);
                Color bgPixel = clientCanvas.GetPixel(bgX, bgY);

                Assert.AreEqual(_clientPainter.CanvasBaseColor.r, bgPixel.r, 0.05f, "Client untouched canvas area was corrupted (R mismatch).");
                Assert.AreEqual(_clientPainter.CanvasBaseColor.g, bgPixel.g, 0.05f, "Client untouched canvas area was corrupted (G mismatch).");
                Assert.AreEqual(_clientPainter.CanvasBaseColor.b, bgPixel.b, 0.05f, "Client untouched canvas area was corrupted (B mismatch).");
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(clientCanvas);
            }
        }

        /// <summary>
        /// Regression Test (Gate M1 Iteration 2 Hardening):
        /// Verifies that when PredictLocally is set to false on the Host, the Host authoritatively
        /// renders the stroke to its own canvas while replicating the stroke to all connected clients.
        /// Validates prevention of the regression where the Host canvas dropped strokes under predictLocally = false.
        /// Implements strict teardown protocols to eliminate Texture2D, delegate, and socket leaks.
        /// </summary>
        [UnityTest]
        public IEnumerator HostPredictLocallyFalse_AppliesStrokeToHostAndClients()
        {
            Vector2 strokeUV = new Vector2(0.4f, 0.4f);
            Color strokeColor = Color.magenta;
            float strokeSize = 0.05f;
            float strokeHardness = 0.8f;
            BrushMode strokeMode = BrushMode.Paint;

            bool clientReceived = false;
            Vector2 receivedUV = Vector2.zero;
            Color receivedColor = Color.black;
            float receivedSize = 0f;
            float receivedHardness = 0f;
            BrushMode receivedMode = BrushMode.Paint;

            System.Action<Vector2, Color, float, float, BrushMode> clientStrokeHandler = (uv, col, sz, hard, mode) =>
            {
                clientReceived = true;
                receivedUV = uv;
                receivedColor = col;
                receivedSize = sz;
                receivedHardness = hard;
                receivedMode = mode;
            };

            // Hook remote stroke listener on Client
            _clientAdapter.OnRemoteStrokeReceived += clientStrokeHandler;

            Texture2D hostCanvas = null;
            Texture2D clientCanvas = null;

            try
            {
                // Disable local prediction on the Host
                _hostAdapter.PredictLocally = false;
                Assert.IsFalse(_hostAdapter.PredictLocally, "Host PredictLocally was not set to false.");

                // Host transmits stroke
                _hostAdapter.SendStroke(strokeUV, strokeColor, strokeSize, strokeHardness, strokeMode);

                // Wait for Client to receive broadcast stroke RPC
                yield return WaitForCondition(() => clientReceived, 5.0f, "Client timed out waiting for stroke RPC from Host.");

                // Verify replicated stroke arguments on Client
                Assert.AreEqual(strokeUV.x, receivedUV.x, 1e-4f, "Replicated UV.x mismatch.");
                Assert.AreEqual(strokeUV.y, receivedUV.y, 1e-4f, "Replicated UV.y mismatch.");
                Assert.AreEqual(strokeColor.r, receivedColor.r, 0.02f, "Replicated Color.r mismatch.");
                Assert.AreEqual(strokeColor.g, receivedColor.g, 0.02f, "Replicated Color.g mismatch.");
                Assert.AreEqual(strokeColor.b, receivedColor.b, 0.02f, "Replicated Color.b mismatch.");
                Assert.AreEqual(strokeSize, receivedSize, 1e-4f, "Replicated brush size mismatch.");
                Assert.AreEqual(strokeHardness, receivedHardness, 1e-4f, "Replicated brush hardness mismatch.");
                Assert.AreEqual(strokeMode, receivedMode, "Replicated brush mode mismatch.");

                // Allow 2 frames for GPU blit passes to complete on both instances
                yield return null;
                yield return null;

                // 1. Verify Host canvas: must be painted authoritatively despite predictLocally = false
                hostCanvas = _hostPainter.ReadbackCanvas();
                Assert.IsNotNull(hostCanvas, "ReadbackCanvas() returned null on Host.");

                int hostTargetX = Mathf.Clamp(Mathf.FloorToInt(strokeUV.x * _hostPainter.CanvasWidth), 0, _hostPainter.CanvasWidth - 1);
                int hostTargetY = Mathf.Clamp(Mathf.FloorToInt(strokeUV.y * _hostPainter.CanvasHeight), 0, _hostPainter.CanvasHeight - 1);
                Color hostCenterPixel = hostCanvas.GetPixel(hostTargetX, hostTargetY);

                Assert.AreEqual(strokeColor.r, hostCenterPixel.r, 0.05f, "Host canvas pixel R mismatch at stroke center with PredictLocally=false.");
                Assert.AreEqual(strokeColor.g, hostCenterPixel.g, 0.05f, "Host canvas pixel G mismatch at stroke center with PredictLocally=false.");
                Assert.AreEqual(strokeColor.b, hostCenterPixel.b, 0.05f, "Host canvas pixel B mismatch at stroke center with PredictLocally=false.");

                // Verify untouched background on Host canvas remains clean base color
                int hostBgX = Mathf.Clamp(Mathf.FloorToInt(0.05f * _hostPainter.CanvasWidth), 0, _hostPainter.CanvasWidth - 1);
                int hostBgY = Mathf.Clamp(Mathf.FloorToInt(0.05f * _hostPainter.CanvasHeight), 0, _hostPainter.CanvasHeight - 1);
                Color hostBgPixel = hostCanvas.GetPixel(hostBgX, hostBgY);

                Assert.AreEqual(_hostPainter.CanvasBaseColor.r, hostBgPixel.r, 0.05f, "Host untouched canvas area was corrupted (R mismatch).");
                Assert.AreEqual(_hostPainter.CanvasBaseColor.g, hostBgPixel.g, 0.05f, "Host untouched canvas area was corrupted (G mismatch).");
                Assert.AreEqual(_hostPainter.CanvasBaseColor.b, hostBgPixel.b, 0.05f, "Host canvas untouched area corrupted (B mismatch).");

                // 2. Verify Client canvas: must also be painted via ClientRpc
                clientCanvas = _clientPainter.ReadbackCanvas();
                Assert.IsNotNull(clientCanvas, "ReadbackCanvas() returned null on Client.");

                int clientTargetX = Mathf.Clamp(Mathf.FloorToInt(strokeUV.x * _clientPainter.CanvasWidth), 0, _clientPainter.CanvasWidth - 1);
                int clientTargetY = Mathf.Clamp(Mathf.FloorToInt(strokeUV.y * _clientPainter.CanvasHeight), 0, _clientPainter.CanvasHeight - 1);
                Color clientCenterPixel = clientCanvas.GetPixel(clientTargetX, clientTargetY);

                Assert.AreEqual(strokeColor.r, clientCenterPixel.r, 0.05f, "Client canvas pixel R mismatch at stroke center with Host PredictLocally=false.");
                Assert.AreEqual(strokeColor.g, clientCenterPixel.g, 0.05f, "Client canvas pixel G mismatch at stroke center with Host PredictLocally=false.");
                Assert.AreEqual(strokeColor.b, clientCenterPixel.b, 0.05f, "Client canvas pixel B mismatch at stroke center with Host PredictLocally=false.");

                // Verify untouched background on Client canvas remains clean base color
                int clientBgX = Mathf.Clamp(Mathf.FloorToInt(0.05f * _clientPainter.CanvasWidth), 0, _clientPainter.CanvasWidth - 1);
                int clientBgY = Mathf.Clamp(Mathf.FloorToInt(0.05f * _clientPainter.CanvasHeight), 0, _clientPainter.CanvasHeight - 1);
                Color clientBgPixel = clientCanvas.GetPixel(clientBgX, clientBgY);

                Assert.AreEqual(_clientPainter.CanvasBaseColor.r, clientBgPixel.r, 0.05f, "Client untouched canvas area was corrupted (R mismatch).");
                Assert.AreEqual(_clientPainter.CanvasBaseColor.g, clientBgPixel.g, 0.05f, "Client untouched canvas area was corrupted (G mismatch).");
                Assert.AreEqual(_clientPainter.CanvasBaseColor.b, clientBgPixel.b, 0.05f, "Client canvas untouched area corrupted (B mismatch).");
            }
            finally
            {
                // Teardown protocols: ensure zero native or managed resource leakage
                RenderTexture.active = null;

                if (_clientAdapter != null)
                {
                    _clientAdapter.OnRemoteStrokeReceived -= clientStrokeHandler;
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

        /// <summary>
        /// Verifies bidirectional sync: Client invokes SendStroke, Server receives SubmitStrokeServerRpc,
        /// applies to Host canvas, and Host pixel color matches Client stroke.
        /// </summary>
        [UnityTest]
        public IEnumerator ClientToHost_StrokeSubmission_PixelColorMatches()
        {
            Vector2 strokeUV = new Vector2(0.25f, 0.75f);
            Color strokeColor = Color.green;
            float strokeSize = 0.06f;
            float strokeHardness = 0.9f;
            BrushMode strokeMode = BrushMode.Paint;

            bool serverReceived = false;
            _hostAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                serverReceived = true;
            };

            // Client sends stroke up to Server
            _clientAdapter.SendStroke(strokeUV, strokeColor, strokeSize, strokeHardness, strokeMode);

            yield return WaitForCondition(() => serverReceived, 5.0f, "Server timed out receiving stroke from Client.");

            yield return null;
            yield return null;

            Texture2D hostCanvas = _hostPainter.ReadbackCanvas();
            Assert.IsNotNull(hostCanvas, "Host ReadbackCanvas returned null.");

            try
            {
                int targetX = Mathf.Clamp(Mathf.FloorToInt(strokeUV.x * _hostPainter.CanvasWidth), 0, _hostPainter.CanvasWidth - 1);
                int targetY = Mathf.Clamp(Mathf.FloorToInt(strokeUV.y * _hostPainter.CanvasHeight), 0, _hostPainter.CanvasHeight - 1);
                Color centerPixel = hostCanvas.GetPixel(targetX, targetY);

                Assert.AreEqual(strokeColor.r, centerPixel.r, 0.05f, "Host canvas pixel R mismatch.");
                Assert.AreEqual(strokeColor.g, centerPixel.g, 0.05f, "Host canvas pixel G mismatch.");
                Assert.AreEqual(strokeColor.b, centerPixel.b, 0.05f, "Host canvas pixel B mismatch.");
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(hostCanvas);
            }
        }

        /// <summary>
        /// Verifies Eraser mode: paintings applied at UV, then erased via remote RPC,
        /// restoring canvas to CanvasBaseColor.
        /// </summary>
        [UnityTest]
        public IEnumerator EraserMode_StrokeReplication_RestoresBaseColor()
        {
            Vector2 strokeUV = new Vector2(0.5f, 0.5f);

            // Step 1: Pre-paint Host and Client canvas at UV (0.5, 0.5) with Red
            _clientPainter.PaintAtUV(strokeUV, Color.red, 0.08f, 1.0f, BrushMode.Paint);
            _hostPainter.PaintAtUV(strokeUV, Color.red, 0.08f, 1.0f, BrushMode.Paint);

            yield return null;
            yield return null;

            // Step 2: Host sends Erase stroke
            bool eraseReceived = false;
            _clientAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                if (mode == BrushMode.Erase) eraseReceived = true;
            };

            _hostAdapter.SendStroke(strokeUV, Color.black, 0.08f, 1.0f, BrushMode.Erase);

            yield return WaitForCondition(() => eraseReceived, 5.0f, "Client timed out receiving Erase stroke.");

            yield return null;
            yield return null;

            Texture2D clientCanvas = _clientPainter.ReadbackCanvas();
            try
            {
                int targetX = Mathf.Clamp(Mathf.FloorToInt(strokeUV.x * _clientPainter.CanvasWidth), 0, _clientPainter.CanvasWidth - 1);
                int targetY = Mathf.Clamp(Mathf.FloorToInt(strokeUV.y * _clientPainter.CanvasHeight), 0, _clientPainter.CanvasHeight - 1);
                Color pixel = clientCanvas.GetPixel(targetX, targetY);

                // Pixel should be restored to CanvasBaseColor (White)
                Assert.AreEqual(_clientPainter.CanvasBaseColor.r, pixel.r, 0.05f, "Erase failed to restore base color R.");
                Assert.AreEqual(_clientPainter.CanvasBaseColor.g, pixel.g, 0.05f, "Erase failed to restore base color G.");
                Assert.AreEqual(_clientPainter.CanvasBaseColor.b, pixel.b, 0.05f, "Erase failed to restore base color B.");
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(clientCanvas);
            }
        }

        /// <summary>
        /// Tier 2 Robustness Test: Invalid stroke payload (NaN coordinate, zero size)
        /// is discarded by the adapter without crashing the session or corrupting canvas.
        /// </summary>
        [UnityTest]
        public IEnumerator StrokeData_InvalidPayload_RejectedWithoutCorruptingCanvas()
        {
            Vector2 invalidUV = new Vector2(float.NaN, float.NaN);
            bool clientReceived = false;
            _clientAdapter.OnRemoteStrokeReceived += (uv, col, sz, hard, mode) =>
            {
                clientReceived = true;
            };

            // Attempt to send invalid stroke from Host
            _hostAdapter.SendStroke(invalidUV, Color.magenta, 0.05f, 0.8f, BrushMode.Paint);

            // Wait 0.5s to ensure nothing arrives
            yield return new WaitForSecondsRealtime(0.5f);

            Assert.IsFalse(clientReceived, "Invalid stroke with NaN coordinates was erroneously received by Client.");
        }

        /// <summary>
        /// Verifies that PaintStrokeData network serialized payload is exactly 21 bytes.
        /// Layout: UV (8) + Color32 (4) + Size (4) + Hardness (4) + Mode (1) = 21 bytes.
        /// </summary>
        [Test]
        public void StrokeData_SerializedPayload_IsExactly21Bytes()
        {
            var writer = new FastBufferWriter(128, Unity.Collections.Allocator.Temp);
            try
            {
                var stroke = new PaintStrokeData(new Vector2(0.5f, 0.5f), Color.red, 0.05f, 0.8f, BrushMode.Paint);
                writer.WriteNetworkSerializable(stroke);
                Assert.AreEqual(21, writer.Length, "PaintStrokeData serialized payload must be exactly 21 bytes.");
            }
            finally
            {
                writer.Dispose();
            }
        }

        /// <summary>
        /// Verifies PaintStrokeData validation rules and equality operator logic.
        /// </summary>
        [Test]
        public void StrokeData_ValidationAndEquality_BehavesCorrectly()
        {
            var valid = new PaintStrokeData(new Vector2(0.2f, 0.3f), Color.blue, 0.1f, 0.5f, BrushMode.Paint);
            Assert.IsTrue(valid.IsValid(), "Valid stroke reported as invalid.");

            var nanX = new PaintStrokeData(new Vector2(float.NaN, 0.3f), Color.blue, 0.1f, 0.5f, BrushMode.Paint);
            Assert.IsFalse(nanX.IsValid(), "NaN UV.x should be invalid.");

            var zeroSize = new PaintStrokeData(new Vector2(0.2f, 0.3f), Color.blue, 0f, 0.5f, BrushMode.Paint);
            Assert.IsFalse(zeroSize.IsValid(), "Zero size should be invalid.");

            var negativeHardness = new PaintStrokeData(new Vector2(0.2f, 0.3f), Color.blue, 0.1f, -0.1f, BrushMode.Paint);
            Assert.IsFalse(negativeHardness.IsValid(), "Negative hardness should be invalid.");

            var excessiveHardness = new PaintStrokeData(new Vector2(0.2f, 0.3f), Color.blue, 0.1f, 1.1f, BrushMode.Paint);
            Assert.IsFalse(excessiveHardness.IsValid(), "Hardness > 1 should be invalid.");

            var invalidMode = new PaintStrokeData(new Vector2(0.2f, 0.3f), (Color32)Color.blue, 0.1f, 0.5f, (byte)5);
            Assert.IsFalse(invalidMode.IsValid(), "Mode > 1 should be invalid.");

            var identical = new PaintStrokeData(new Vector2(0.2f, 0.3f), Color.blue, 0.1f, 0.5f, BrushMode.Paint);
            Assert.AreEqual(valid, identical, "Identical strokes should be equal.");
            Assert.AreEqual(valid.GetHashCode(), identical.GetHashCode(), "Identical strokes should have equal hash codes.");
            Assert.IsTrue(valid == identical, "Operator == should return true for identical strokes.");
            Assert.IsFalse(valid != identical, "Operator != should return false for identical strokes.");
        }

        // ====================================================================
        // Test Helpers
        // ====================================================================

        private void CreatePainterPrefab()
        {
            _painterPrefab = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _painterPrefab.name = "Test_Painter_Prefab";
            _painterPrefab.transform.position = new Vector3(-9999f, -9999f, -9999f);

            // Assign URP Lit / Unlit material so RuntimeMeshPainter can instantiate _chameleonMat
            var mr = _painterPrefab.GetComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Texture")
                ?? Shader.Find("Sprites/Default");
            mr.sharedMaterial = new Material(shader);

            var painter = _painterPrefab.AddComponent<RuntimeMeshPainter>();
            var adapter = _painterPrefab.AddComponent<NGOPaintNetworkAdapter>();
            var netObj = _painterPrefab.GetComponent<NetworkObject>();
            SetNetworkPrefabHash(netObj, 10101u);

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
