using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Jeevsan.DynamicMeshPainter;

namespace Jeevsan.DynamicMeshPainter.Tests
{
    [TestFixture]
    public class FloodFillTests
    {
        private GameObject _painterPrefab;
        private RuntimeMeshPainter _painter;

        [SetUp]
        public void SetUp()
        {
            _painterPrefab = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var mr = _painterPrefab.GetComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Texture");
            mr.sharedMaterial = new Material(shader);

            _painter = _painterPrefab.AddComponent<RuntimeMeshPainter>();
            // Force initialization of canvas
            typeof(RuntimeMeshPainter).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(_painter, null); 
        }

        [TearDown]
        public void TearDown()
        {
            if (_painterPrefab != null)
                Object.DestroyImmediate(_painterPrefab);
        }

        [Test]
        public void TestFloodFill_BugCheck_DoesNotFillEverything()
        {
            // Clear canvas to white
            _painter.ClearCanvas(Color.white);

            // Paint a red line in the middle to act as a barrier
            // A simple line from top to bottom
            _painter.BrushColor = Color.red;
            _painter.BrushHardness = 1f;
            _painter.BrushSize = 0.05f;
            _painter.CurrentBrushMode = BrushMode.Paint;

            for (float y = 0; y <= 1.0f; y += 0.05f)
            {
                _painter.PaintAtUV(new Vector2(0.5f, y));
            }

            // Fill left side with blue
            _painter.FloodFillAtUV(new Vector2(0.2f, 0.5f), Color.blue);

            // Check if left side is blue
            var canvas = _painter.ReadbackCanvas();
            Color leftPixel = canvas.GetPixel(canvas.width / 4, canvas.height / 2);
            Color rightPixel = canvas.GetPixel((int)(canvas.width * 0.75f), canvas.height / 2);

            Assert.AreEqual(Color.blue.b, leftPixel.b, 0.1f, "Left side should be blue");
            // The bug causes the right side to be blue too because _MainTex_TexelSize is zero,
            // making length(diff) <= 1.0 true everywhere!
            Assert.AreNotEqual(Color.blue.r, rightPixel.r, "Right side should NOT be blue. Bug: filled everything!");
        }
    }
}
