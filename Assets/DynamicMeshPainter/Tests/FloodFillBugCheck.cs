using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Jeevsan.DynamicMeshPainter;

namespace Jeevsan.DynamicMeshPainter.Tests
{
    [TestFixture]
    public class FloodFillBugCheck
    {
        [Test]
        public void CheckBug()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var mr = go.GetComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Texture");
            mr.sharedMaterial = new Material(shader);

            var painter = go.AddComponent<RuntimeMeshPainter>();
            typeof(RuntimeMeshPainter).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(painter, null);

            painter.ClearCanvas(Color.white);
            
            // Fill an arbitrary location
            painter.FloodFillAtUV(new Vector2(0.5f, 0.5f), Color.blue);

            var canvas = painter.ReadbackCanvas();
            Color cornerPixel = canvas.GetPixel(10, 10);
            
            // If the bug exists, the entire white canvas is filled with blue
            // because _MainTex_TexelSize.zw was 0, meaning length(diff) <= 1.0 was true for all pixels.
            File.WriteAllText("bug_result.txt", cornerPixel.b > 0.5f ? "BUG: Entire canvas filled." : "NO BUG: Corner not filled.");
        }
    }
}
