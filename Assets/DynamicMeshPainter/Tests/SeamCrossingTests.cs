// Jeevsan — Dynamic Mesh Painter
// SeamCrossingTests.cs
// Automated PlayMode test suite verifying True 3D Decal & Brush Projection across UV seams.
// Requirement R1 — Milestone M1.

using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Jeevsan.DynamicMeshPainter;

namespace Jeevsan.DynamicMeshPainter.Tests
{
    [TestFixture]
    public class SeamCrossingTests
    {
        private GameObject _testMeshGo;
        private Mesh _seamMesh;
        private RuntimeMeshPainter _painter;
        private StandalonePaintController _controller;
        private Camera _testCam;
        private GameObject _cameraGo;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // 1. Create Test Camera
            _cameraGo = new GameObject("Test_Camera");
            _cameraGo.tag = "MainCamera";
            _testCam = _cameraGo.AddComponent<Camera>();
            _cameraGo.transform.position = new Vector3(0f, 0f, -5f);
            _cameraGo.transform.rotation = Quaternion.identity;
            _testCam.orthographic = true;
            _testCam.orthographicSize = 2f;
            _testCam.nearClipPlane = 0.1f;
            _testCam.farClipPlane = 20f;

            // 2. Build Procedural Seam Mesh
            _seamMesh = CreateSeamMesh();

            // 3. Create Target GameObject with required components
            _testMeshGo = new GameObject("Test_SeamMesh_Target");
            _testMeshGo.transform.position = Vector3.zero;
            _testMeshGo.transform.rotation = Quaternion.identity;

            var mf = _testMeshGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _seamMesh;

            var mr = _testMeshGo.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit") 
                      ?? Shader.Find("Universal Render Pipeline/Unlit")
                      ?? Shader.Find("Unlit/Texture");
            mr.sharedMaterial = new Material(shader);

            var col = _testMeshGo.AddComponent<MeshCollider>();
            col.sharedMesh = _seamMesh;

            _painter = _testMeshGo.AddComponent<RuntimeMeshPainter>();

            // Force Awake initialization if running without scene load
            typeof(RuntimeMeshPainter)
                .GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(_painter, null);

            // 4. Create Controller
            var controllerGo = new GameObject("Test_Controller");
            controllerGo.transform.parent = _testMeshGo.transform;
            _controller = controllerGo.AddComponent<StandalonePaintController>();
            _controller.PaintCamera = _testCam;

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            RenderTexture.active = null;

            if (_testMeshGo != null)
                Object.DestroyImmediate(_testMeshGo);

            if (_cameraGo != null)
                Object.DestroyImmediate(_cameraGo);

            if (_seamMesh != null)
                Object.DestroyImmediate(_seamMesh);

            yield return null;
        }

        // ====================================================================
        // Test 1: True 3D Seam Crossing
        // ====================================================================
        [UnityTest]
        public IEnumerator Test1_SeamCrossing_3DMode_PaintsBothSidesOfSeamWithoutGutterBleed()
        {
            _painter.ClearCanvas(Color.white);
            _painter.ProjectionMode = PaintProjectionMode.Project3D;

            // Paint in 3D at the geometric center of the seam (X=0, Y=0, Z=0)
            Vector3 seamCenter = Vector3.zero;
            Vector3 surfaceNormal = new Vector3(0f, 0f, -1f);
            float brushRadius = 0.25f;

            _painter.PaintAt3D(seamCenter, surfaceNormal, Color.red, brushRadius, 1.0f, BrushMode.Paint);
            yield return null;

            Texture2D canvas = _painter.ReadbackCanvas();
            Assert.IsNotNull(canvas, "ReadbackCanvas returned null.");

            try
            {
                // Probe Left (Quad A: UV (0.35, 0.5), 3D dist = 0.125m < 0.25m)
                Color leftPixel = canvas.GetPixelBilinear(0.35f, 0.5f);

                // Probe Right (Quad B: UV (0.65, 0.5), 3D dist = 0.125m < 0.25m)
                Color rightPixel = canvas.GetPixelBilinear(0.65f, 0.5f);

                // Probe UV Gap (Gutter: UV (0.50, 0.5), unmapped)
                Color gapPixel = canvas.GetPixelBilinear(0.50f, 0.5f);

                // Probe Far points outside brush radius (3D dist = 0.8m > 0.25m)
                Color farLeftPixel = canvas.GetPixelBilinear(0.08f, 0.5f);
                Color farRightPixel = canvas.GetPixelBilinear(0.92f, 0.5f);

                // Assert Quad A received red paint
                Assert.AreEqual(Color.red.r, leftPixel.r, 0.15f, "Left Quad (Island A) must receive red paint.");
                Assert.Less(leftPixel.g, 0.15f, "Left Quad green channel must be low (painted red).");

                // Assert Quad B across the seam received red paint
                Assert.AreEqual(Color.red.r, rightPixel.r, 0.15f, "Right Quad (Island B) across seam must receive red paint.");
                Assert.Less(rightPixel.g, 0.15f, "Right Quad green channel must be low (painted red).");

                // Assert seamless continuity across seam
                Assert.AreEqual(leftPixel.g, rightPixel.g, 0.15f, "Both seam sides must exhibit equal paint intensity.");

                // Assert unmapped UV gutter was never touched
                Assert.Greater(gapPixel.g, 0.85f, "UV gutter [0.4, 0.6] must remain clean white (zero bleed / atlas crosstalk).");

                // Assert spatial boundaries
                Assert.Greater(farLeftPixel.g, 0.85f, "Far Left beyond 3D radius must remain unpainted white.");
                Assert.Greater(farRightPixel.g, 0.85f, "Far Right beyond 3D radius must remain unpainted white.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        // ====================================================================
        // Test 2: 2D Mode Baseline Seam Clipping
        // ====================================================================
        [UnityTest]
        public IEnumerator Test2_SeamCrossing_2DMode_BaselineClipsAtSeamBoundary()
        {
            _painter.ClearCanvas(Color.white);
            _painter.ProjectionMode = PaintProjectionMode.UV2D;

            // In 2D mode, paint at the seam boundary on Quad A (UV = (0.4, 0.5)) with UV radius = 0.08
            // Reach in UV: [0.32, 0.48]. Cannot reach Quad B (starts at 0.60)!
            _painter.PaintAtUV(new Vector2(0.4f, 0.5f), Color.red, 0.08f, 1.0f, BrushMode.Paint);
            yield return null;

            Texture2D canvas = _painter.ReadbackCanvas();
            Assert.IsNotNull(canvas, "ReadbackCanvas returned null.");

            try
            {
                Color leftPixel = canvas.GetPixelBilinear(0.35f, 0.5f);
                Color rightPixel = canvas.GetPixelBilinear(0.65f, 0.5f);

                // Quad A receives paint
                Assert.Less(leftPixel.g, 0.15f, "2D mode: Quad A receives paint at clicked UV.");

                // Quad B across seam MUST NOT receive paint
                Assert.Greater(rightPixel.g, 0.85f, "2D mode: Quad B across seam MUST NOT receive paint (proves seam boundary limitation).");

                // Confirms asymmetry between islands
                Assert.AreNotEqual(leftPixel.g, rightPixel.g, "2D mode must exhibit seam clipping asymmetry.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        // ====================================================================
        // Test 3: API Toggling & Backward Compatibility
        // ====================================================================
        [UnityTest]
        public IEnumerator Test3_APIToggling_Preserves2DModeFunctionalityAndControllerRouting()
        {
            // 1. Default Mode is UV2D for backward compatibility
            Assert.AreEqual(PaintProjectionMode.UV2D, _painter.ProjectionMode, "Painter.ProjectionMode must default to UV2D.");
            Assert.AreEqual(PaintProjectionMode.UV2D, _controller.ProjectionMode, "Controller.ProjectionMode must default to UV2D.");

            // 2. Mode Toggling on Painter
            _painter.ProjectionMode = PaintProjectionMode.Project3D;
            Assert.AreEqual(PaintProjectionMode.Project3D, _painter.ProjectionMode, "Painter failed to switch to Project3D.");
            _painter.ProjectionMode = PaintProjectionMode.UV2D;
            Assert.AreEqual(PaintProjectionMode.UV2D, _painter.ProjectionMode, "Painter failed to switch back to UV2D.");

            // 3. Mode Toggling on Controller
            _controller.SetProjectionMode(PaintProjectionMode.Project3D);
            Assert.AreEqual(PaintProjectionMode.Project3D, _controller.ProjectionMode, "Controller failed to switch to Project3D.");
            _controller.SetProjectionMode(PaintProjectionMode.UV2D);
            Assert.AreEqual(PaintProjectionMode.UV2D, _controller.ProjectionMode, "Controller failed to switch back to UV2D.");

            // 4. Backward Compatibility: 2D Painting Operations
            _painter.ClearCanvas(Color.white);
            _painter.PaintAtUV(new Vector2(0.2f, 0.5f), Color.blue, 0.05f, 1.0f, BrushMode.Paint);
            yield return null;

            Texture2D canvas = _painter.ReadbackCanvas();
            try
            {
                Color bluePixel = canvas.GetPixelBilinear(0.2f, 0.5f);
                Assert.AreEqual(Color.blue.b, bluePixel.b, 0.15f, "2D PaintAtUV with blue color failed.");
                Assert.Less(bluePixel.r, 0.15f, "Blue pixel red channel must be low.");

                // 5. 2D Erase Operation
                _painter.EraseAtUV(new Vector2(0.2f, 0.5f));
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }

            yield return null;
            canvas = _painter.ReadbackCanvas();
            try
            {
                Color erasedPixel = canvas.GetPixelBilinear(0.2f, 0.5f);
                Assert.Greater(erasedPixel.r, 0.85f, "2D EraseAtUV must restore base color white.");
                Assert.Greater(erasedPixel.g, 0.85f, "2D EraseAtUV must restore base color white.");

                // 6. 2D Clear Operation
                _painter.Clear();
                Color clearedPixel = canvas.GetPixelBilinear(0.5f, 0.5f);
                Assert.Greater(clearedPixel.r, 0.85f, "Clear() must restore full canvas.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        // ====================================================================
        // Test 4: Decal 3D Stamp Across Seam
        // ====================================================================
        [UnityTest]
        public IEnumerator Test4_Decal3DStamp_ProjectsSeamlesslyAcrossUVSeam()
        {
            _painter.ClearCanvas(Color.white);
            _painter.ProjectionMode = PaintProjectionMode.Project3D;

            // Generate 32x32 green decal texture
            Texture2D decal = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            Color[] colors = new Color[32 * 32];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.green;
            decal.SetPixels(colors);
            decal.Apply();

            try
            {
                Vector3 seamCenter = Vector3.zero;
                Vector3 surfaceNormal = new Vector3(0f, 0f, -1f);
                Vector3 decalUp = Vector3.up;
                Vector3 decalSize = new Vector3(0.5f, 0.5f, 0.5f);

                _painter.StampSticker3D(decal, seamCenter, surfaceNormal, decalUp, decalSize, null, 1.0f);
                yield return null;

                Texture2D canvas = _painter.ReadbackCanvas();
                Assert.IsNotNull(canvas, "ReadbackCanvas returned null.");

                try
                {
                    Color leftPixel = canvas.GetPixelBilinear(0.35f, 0.5f);
                    Color rightPixel = canvas.GetPixelBilinear(0.65f, 0.5f);
                    Color gapPixel = canvas.GetPixelBilinear(0.50f, 0.5f);
                    Color farLeftPixel = canvas.GetPixelBilinear(0.08f, 0.5f);
                    Color farRightPixel = canvas.GetPixelBilinear(0.92f, 0.5f);

                    // Assert Green decal received on Left Quad (Quad A)
                    Assert.AreEqual(Color.green.g, leftPixel.g, 0.15f, "Left Quad must receive green decal.");
                    Assert.Less(leftPixel.r, 0.15f, "Left Quad red channel must be low.");

                    // Assert Green decal received across seam on Right Quad (Quad B)
                    Assert.AreEqual(Color.green.g, rightPixel.g, 0.15f, "Right Quad across seam must receive green decal.");
                    Assert.Less(rightPixel.r, 0.15f, "Right Quad red channel must be low.");

                    // Assert Gutter between islands is untouched
                    Assert.Greater(gapPixel.r, 0.85f, "UV gutter must remain unpainted white.");

                    // Assert Outside Decal Bounds
                    Assert.Greater(farLeftPixel.r, 0.85f, "Outside decal bounds on left must remain white.");
                    Assert.Greater(farRightPixel.r, 0.85f, "Outside decal bounds on right must remain white.");
                }
                finally
                {
                    Object.DestroyImmediate(canvas);
                }
            }
            finally
            {
                Object.DestroyImmediate(decal);
            }
        }

        // ====================================================================
        // Test 5: Backface Normal Angle Rejection
        // ====================================================================
        [UnityTest]
        public IEnumerator Test5_NormalAngleCutoff_RejectsBackfacingProjection()
        {
            _painter.ClearCanvas(Color.white);
            _painter.ProjectionMode = PaintProjectionMode.Project3D;

            // Mesh normal is (0, 0, -1). Project with opposing normal (0, 0, 1).
            Vector3 seamCenter = Vector3.zero;
            Vector3 opposingNormal = new Vector3(0f, 0f, 1f);

            _painter.PaintAt3D(seamCenter, opposingNormal, Color.red, 0.25f, 1.0f, BrushMode.Paint);
            yield return null;

            Texture2D canvas = _painter.ReadbackCanvas();
            try
            {
                Color leftPixel = canvas.GetPixelBilinear(0.35f, 0.5f);
                Color rightPixel = canvas.GetPixelBilinear(0.65f, 0.5f);

                // Both sides must remain white (backfacing projection rejected)
                Assert.Greater(leftPixel.g, 0.85f, "Backfacing projection must be rejected on Quad A.");
                Assert.Greater(rightPixel.g, 0.85f, "Backfacing projection must be rejected on Quad B.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        // ====================================================================
        // Test 6: 3D Erase Mode Across Seam
        // ====================================================================
        [UnityTest]
        public IEnumerator Test6_EraseMode_3DMode_ErasesAcrossSeam()
        {
            _painter.ClearCanvas(Color.white);
            _painter.ProjectionMode = PaintProjectionMode.Project3D;

            Vector3 seamCenter = Vector3.zero;
            Vector3 surfaceNormal = new Vector3(0f, 0f, -1f);

            // Paint red across seam
            _painter.PaintAt3D(seamCenter, surfaceNormal, Color.red, 0.25f, 1.0f, BrushMode.Paint);
            yield return null;

            // Erase across seam
            _painter.PaintAt3D(seamCenter, surfaceNormal, Color.white, 0.25f, 1.0f, BrushMode.Erase);
            yield return null;

            Texture2D canvas = _painter.ReadbackCanvas();
            try
            {
                Color leftPixel = canvas.GetPixelBilinear(0.35f, 0.5f);
                Color rightPixel = canvas.GetPixelBilinear(0.65f, 0.5f);

                Assert.Greater(leftPixel.g, 0.85f, "Quad A must be restored to white by 3D Erase.");
                Assert.Greater(rightPixel.g, 0.85f, "Quad B must be restored to white by 3D Erase.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        // ====================================================================
        // Test 7: Undo / Redo Snapshot Preservation
        // ====================================================================
        [UnityTest]
        public IEnumerator Test7_UndoRedo_3DStrokeAcrossSeam_RestoresCanvasState()
        {
            _painter.ClearCanvas(Color.white);
            _painter.ProjectionMode = PaintProjectionMode.Project3D;

            _painter.BeginStroke();
            _painter.PaintAt3D(Vector3.zero, new Vector3(0f, 0f, -1f), Color.red, 0.25f, 1.0f, BrushMode.Paint);
            _painter.EndStroke();
            yield return null;

            Texture2D canvas = _painter.ReadbackCanvas();
            try
            {
                Color leftPainted = canvas.GetPixelBilinear(0.35f, 0.5f);
                Assert.Less(leftPainted.g, 0.15f, "Initial stroke painted red.");
            }
            finally { Object.DestroyImmediate(canvas); }

            // Undo
            Assert.IsTrue(_painter.Undo(), "Undo failed to execute.");
            yield return null;

            canvas = _painter.ReadbackCanvas();
            try
            {
                Color leftUndone = canvas.GetPixelBilinear(0.35f, 0.5f);
                Color rightUndone = canvas.GetPixelBilinear(0.65f, 0.5f);
                Assert.Greater(leftUndone.g, 0.85f, "Undo restored Quad A to white.");
                Assert.Greater(rightUndone.g, 0.85f, "Undo restored Quad B to white.");
            }
            finally { Object.DestroyImmediate(canvas); }

            // Redo
            Assert.IsTrue(_painter.Redo(), "Redo failed to execute.");
            yield return null;

            canvas = _painter.ReadbackCanvas();
            try
            {
                Color leftRedone = canvas.GetPixelBilinear(0.35f, 0.5f);
                Color rightRedone = canvas.GetPixelBilinear(0.65f, 0.5f);
                Assert.Less(leftRedone.g, 0.15f, "Redo restored red paint on Quad A.");
                Assert.Less(rightRedone.g, 0.15f, "Redo restored red paint on Quad B.");
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        // ====================================================================
        // Helper: Procedural Seam Mesh Generator
        // ====================================================================
        private static Mesh CreateSeamMesh()
        {
            Mesh mesh = new Mesh { name = "Procedural_UV_Seam_Mesh" };

            Vector3[] vertices = new Vector3[8]
            {
                // Quad A (Left: X in [-1, 0])
                new Vector3(-1f, -1f, 0f),
                new Vector3( 0f, -1f, 0f),
                new Vector3( 0f,  1f, 0f),
                new Vector3(-1f,  1f, 0f),

                // Quad B (Right: X in [0, 1])
                new Vector3( 0f, -1f, 0f),
                new Vector3( 1f, -1f, 0f),
                new Vector3( 1f,  1f, 0f),
                new Vector3( 0f,  1f, 0f)
            };

            Vector3[] normals = new Vector3[8]
            {
                new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, -1f),
                new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, -1f),
                new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, -1f),
                new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, -1f)
            };

            Vector2[] uvs = new Vector2[8]
            {
                // Quad A UV: [0.0, 0.4]
                new Vector2(0.0f, 0.0f), new Vector2(0.4f, 0.0f),
                new Vector2(0.4f, 1.0f), new Vector2(0.0f, 1.0f),

                // Quad B UV: [0.6, 1.0] (Gap in [0.4, 0.6])
                new Vector2(0.6f, 0.0f), new Vector2(1.0f, 0.0f),
                new Vector2(1.0f, 1.0f), new Vector2(0.6f, 1.0f)
            };

            int[] triangles = new int[12]
            {
                0, 3, 2,  0, 2, 1,
                4, 7, 6,  4, 6, 5
            };

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
