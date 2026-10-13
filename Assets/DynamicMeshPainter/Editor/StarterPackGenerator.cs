// Jeevsan — Dynamic Mesh Painter
// StarterPackGenerator.cs
// Generates high-quality procedural brush masks and sticker decals directly inside Unity.
// Configures TextureImporter properties (AlphaIsTransparency, Read/Write, Clamp).

using System.IO;
using UnityEngine;
using UnityEditor;

namespace Jeevsan.DynamicMeshPainter.Editor
{
    [InitializeOnLoad]
    public static class StarterPackGenerator
    {
        private const string BrushesPath = "Assets/DynamicMeshPainter/Textures/Brushes";
        private const string StickersPath = "Assets/DynamicMeshPainter/Textures/Stickers";

        static StarterPackGenerator()
        {
            EditorApplication.delayCall += EnsureStarterPackExists;
        }

        private static void EnsureStarterPackExists()
        {
            string sampleBrush = Path.Combine(BrushesPath, "Brush_SoftAirbrush.png");
            if (!File.Exists(sampleBrush))
            {
                GenerateAllAssets(silent: true);
            }
        }

        [MenuItem("Dynamic Mesh Painter/🎨 Generate Starter Asset Pack", false, 20)]
        public static void GenerateFromMenu()
        {
            GenerateAllAssets(silent: false);
        }

        public static void GenerateAllAssets(bool silent = false)
        {
            if (!Directory.Exists(BrushesPath)) Directory.CreateDirectory(BrushesPath);
            if (!Directory.Exists(StickersPath)) Directory.CreateDirectory(StickersPath);

            // 1. Generate 5 Brush Masks
            SaveAndImportTexture(GenerateSoftAirbrush(), Path.Combine(BrushesPath, "Brush_SoftAirbrush.png"), true);
            SaveAndImportTexture(GeneratePaintSplatter(), Path.Combine(BrushesPath, "Brush_PaintSplatter.png"), true);
            SaveAndImportTexture(GenerateGrunge(), Path.Combine(BrushesPath, "Brush_Grunge.png"), true);
            SaveAndImportTexture(GenerateChalkRough(), Path.Combine(BrushesPath, "Brush_ChalkRough.png"), true);
            SaveAndImportTexture(GenerateScratches(), Path.Combine(BrushesPath, "Brush_Scratches.png"), true);

            // 2. Generate 5 Sticker Decals
            SaveAndImportTexture(GenerateSmileySticker(), Path.Combine(StickersPath, "Sticker_Smiley.png"), false);
            SaveAndImportTexture(GenerateStarSticker(), Path.Combine(StickersPath, "Sticker_Star.png"), false);
            SaveAndImportTexture(GenerateHazardSticker(), Path.Combine(StickersPath, "Sticker_Hazard.png"), false);
            SaveAndImportTexture(GenerateTargetCrosshair(), Path.Combine(StickersPath, "Sticker_TargetCrosshair.png"), false);
            SaveAndImportTexture(GenerateInkSplash(), Path.Combine(StickersPath, "Sticker_InkSplash.png"), false);

            AssetDatabase.Refresh();

            if (!silent)
            {
                EditorUtility.DisplayDialog(
                    "Starter Pack Generated",
                    "Successfully generated 5 procedural brush masks and 5 sticker decals in Assets/DynamicMeshPainter/Textures/!",
                    "Awesome");
            }
            Debug.Log("[Dynamic Mesh Painter] Starter Pack generated: 5 brushes and 5 decals ready for 2D & 3D painting.");
        }

        // =========================================================================
        // Procedural Brush Generators (512x512 Alpha Masks)
        // =========================================================================

        private static Texture2D GenerateSoftAirbrush()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];

            float center = size * 0.5f;
            float maxRadius = size * 0.47f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / maxRadius;
                    if (d < 1.0f)
                    {
                        float a = Mathf.Pow(Mathf.Cos(d * Mathf.PI * 0.5f), 1.8f);
                        byte alpha = (byte)(Mathf.Clamp01(a) * 255f);
                        pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(255, 255, 255, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D GeneratePaintSplatter()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 0);

            System.Random rand = new System.Random(1337);

            // Main splash clusters
            for (int i = 0; i < 18; i++)
            {
                float ox = 256f + rand.Next(-50, 50);
                float oy = 256f + rand.Next(-50, 50);
                float rad = rand.Next(25, 75);
                DrawCircle(pixels, size, ox, oy, rad, 1.0f);
            }

            // Radiating droplets
            for (int i = 0; i < 140; i++)
            {
                float angle = (float)(rand.NextDouble() * Mathf.PI * 2.0);
                float dist = 40f + Mathf.Pow((float)rand.NextDouble(), 0.6f) * 195f;
                float dropX = 256f + Mathf.Cos(angle) * dist;
                float dropY = 256f + Mathf.Sin(angle) * dist;
                float dropR = Mathf.Max(3f, (1.0f - (dist / 240f)) * 22f * (float)rand.NextDouble() + 3f);
                DrawCircle(pixels, size, dropX, dropY, dropR, 0.95f);
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateGrunge()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];

            float center = size * 0.5f;
            float maxR = size * 0.46f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / maxR;
                    if (d < 1.0f)
                    {
                        float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.5f +
                                  Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.3f +
                                  Mathf.PerlinNoise(x * 0.25f, y * 0.25f) * 0.2f;

                        float falloff = Mathf.Cos(d * Mathf.PI * 0.5f);
                        float val = n * falloff;

                        if (val > 0.18f)
                        {
                            byte a = (byte)(Mathf.Clamp01(val * 1.3f) * 255f);
                            pixels[y * size + x] = new Color32(255, 255, 255, a);
                        }
                        else
                        {
                            pixels[y * size + x] = new Color32(255, 255, 255, 0);
                        }
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(255, 255, 255, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateChalkRough()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];

            float center = size * 0.5f;
            float maxR = size * 0.44f;
            System.Random rand = new System.Random(42);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / maxR;
                    if (d < 1.0f)
                    {
                        float grain = 0.45f + (float)rand.NextDouble() * 0.55f;
                        float falloff = Mathf.Pow(1.0f - d, 0.45f);
                        float a = grain * falloff;

                        byte alpha = (byte)(Mathf.Clamp01(a) * 255f);
                        pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(255, 255, 255, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateScratches()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 0);

            System.Random rand = new System.Random(999);
            float center = 256f;

            for (int i = 0; i < 55; i++)
            {
                float x1 = center + rand.Next(-170, 170);
                float y1 = center + rand.Next(-170, 170);
                float len = rand.Next(40, 150);
                float angle = -0.55f + ((float)rand.NextDouble() * 0.4f); // Diagonal scratch alignment
                float x2 = x1 + Mathf.Cos(angle) * len;
                float y2 = y1 + Mathf.Sin(angle) * len;

                int width = rand.Next(2, 5);
                byte alpha = (byte)rand.Next(170, 255);
                DrawThickLine(pixels, size, x1, y1, x2, y2, width, new Color32(255, 255, 255, alpha));
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        // =========================================================================
        // Graphic Sticker Decal Generators (512x512 Color with Alpha)
        // =========================================================================

        private static Texture2D GenerateSmileySticker()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);

            Vector2 center = new Vector2(256f, 256f);
            float faceRadius = 220f;
            Color32 yellow = new Color32(255, 215, 0, 255);
            Color32 yellowShade = new Color32(245, 190, 0, 255);
            Color32 black = new Color32(25, 25, 25, 255);
            Color32 white = new Color32(255, 255, 255, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    if (d <= faceRadius)
                    {
                        // Outer black border
                        if (d >= faceRadius - 12f)
                        {
                            pixels[y * size + x] = black;
                        }
                        else
                        {
                            // Yellow face with subtle radial gradient
                            float t = d / faceRadius;
                            pixels[y * size + x] = Color32.Lerp(yellow, yellowShade, t);
                        }
                    }
                }
            }

            // Eyes (two vertical ovals)
            DrawFilledOval(pixels, size, 190f, 310f, 20f, 36f, black);
            DrawFilledOval(pixels, size, 322f, 310f, 20f, 36f, black);

            // Eye specular catchlights
            DrawFilledOval(pixels, size, 185f, 320f, 7f, 10f, white);
            DrawFilledOval(pixels, size, 317f, 320f, 7f, 10f, white);

            // Big curved smile
            for (float angle = -0.85f * Mathf.PI; angle <= -0.15f * Mathf.PI; angle += 0.01f)
            {
                float sx = center.x + Mathf.Cos(angle) * 130f;
                float sy = center.y + 40f + Mathf.Sin(angle) * 110f;
                DrawCircleColor(pixels, size, sx, sy, 12f, black);
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateStarSticker()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);

            Vector2 center = new Vector2(256f, 256f);
            float outerR = 225f;
            float innerR = 95f;

            // Compute 5-point star polygon vertices
            Vector2[] starOuter = new Vector2[10];
            Vector2[] starInner = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = (i * Mathf.PI / 5f) - (Mathf.PI * 0.5f);
                float r = (i % 2 == 0) ? outerR : innerR;
                float rIn = r - 12f;
                starOuter[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                starInner[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rIn;
            }

            Color32 goldOuter = new Color32(25, 25, 25, 255);
            Color32 starYellow = new Color32(255, 205, 10, 255);
            Color32 starOrange = new Color32(255, 140, 0, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 pt = new Vector2(x, y);
                    if (IsPointInPolygon(pt, starOuter))
                    {
                        if (!IsPointInPolygon(pt, starInner))
                        {
                            pixels[y * size + x] = goldOuter;
                        }
                        else
                        {
                            float d = Vector2.Distance(pt, center) / outerR;
                            pixels[y * size + x] = Color32.Lerp(starYellow, starOrange, d);
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateHazardSticker()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);

            Vector2 center = new Vector2(256f, 240f);
            float outerRadius = 220f;
            Color32 yellow = new Color32(255, 200, 0, 255);
            Color32 black = new Color32(20, 20, 20, 255);

            // Circular badge
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    if (d <= outerRadius)
                    {
                        if (d >= outerRadius - 14f)
                            pixels[y * size + x] = black;
                        else
                            pixels[y * size + x] = yellow;
                    }
                }
            }

            // Radiation trefoil / Hazard blades (3 sectors at 60 deg intervals)
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 v = new Vector2(x, y) - center;
                    float d = v.magnitude;
                    if (d >= 45f && d <= 170f)
                    {
                        float angle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                        if (angle < 0) angle += 360f;

                        // 3 blades at 30..90, 150..210, 270..330
                        if ((angle >= 30f && angle <= 90f) ||
                            (angle >= 150f && angle <= 210f) ||
                            (angle >= 270f && angle <= 330f))
                        {
                            pixels[y * size + x] = black;
                        }
                    }
                }
            }

            // Center black dot & inner ring
            DrawCircleColor(pixels, size, center.x, center.y, 35f, black);
            DrawCircleColor(pixels, size, center.x, center.y, 16f, yellow);

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateTargetCrosshair()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);

            Vector2 center = new Vector2(256f, 256f);
            Color32 red = new Color32(230, 40, 40, 255);
            Color32 white = new Color32(255, 255, 255, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);

                    // Outer Ring (r=210..220)
                    if (d >= 208f && d <= 224f) pixels[y * size + x] = red;
                    // Middle Ring (r=130..140)
                    if (d >= 132f && d <= 142f) pixels[y * size + x] = white;
                    // Inner Bullseye (r=45..55)
                    if (d >= 46f && d <= 56f) pixels[y * size + x] = red;
                    // Center dot
                    if (d <= 14f) pixels[y * size + x] = red;
                }
            }

            // Crosshair lines with center cutout
            DrawThickLine(pixels, size, 20f, 256f, 190f, 256f, 6, red);
            DrawThickLine(pixels, size, 322f, 256f, 492f, 256f, 6, red);
            DrawThickLine(pixels, size, 256f, 20f, 256f, 190f, 6, red);
            DrawThickLine(pixels, size, 256f, 322f, 256f, 492f, 6, red);

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateInkSplash()
        {
            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);

            Color32 cyan = new Color32(0, 185, 230, 255);
            Color32 darkCyan = new Color32(0, 130, 180, 255);
            System.Random rand = new System.Random(777);

            // Large irregular center
            for (int i = 0; i < 22; i++)
            {
                float ox = 256f + rand.Next(-65, 65);
                float oy = 256f + rand.Next(-65, 65);
                float rad = rand.Next(35, 95);
                DrawCircleColor(pixels, size, ox, oy, rad, cyan);
            }

            // Splash tendrils & droplets
            for (int i = 0; i < 110; i++)
            {
                float angle = (float)(rand.NextDouble() * Mathf.PI * 2.0);
                float dist = 45f + Mathf.Pow((float)rand.NextDouble(), 0.5f) * 185f;
                float dropX = 256f + Mathf.Cos(angle) * dist;
                float dropY = 256f + Mathf.Sin(angle) * dist;
                float dropR = Mathf.Max(4f, (1.0f - (dist / 240f)) * 26f * (float)rand.NextDouble() + 4f);
                Color32 col = (rand.Next(0, 2) == 0) ? cyan : darkCyan;
                DrawCircleColor(pixels, size, dropX, dropY, dropR, col);
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        // =========================================================================
        // Pixel Drawing Helpers
        // =========================================================================

        private static void DrawCircle(Color32[] pixels, int size, float cx, float cy, float radius, float alphaMultiplier)
        {
            int minX = Mathf.Max(0, (int)(cx - radius - 2));
            int maxX = Mathf.Min(size - 1, (int)(cx + radius + 2));
            int minY = Mathf.Max(0, (int)(cy - radius - 2));
            int maxY = Mathf.Min(size - 1, (int)(cy + radius + 2));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    if (d < radius)
                    {
                        float edge = Mathf.Clamp01((radius - d) * 1.5f);
                        byte a = (byte)(Mathf.Clamp01(edge * alphaMultiplier) * 255f);
                        int idx = y * size + x;
                        if (a > pixels[idx].a)
                        {
                            pixels[idx] = new Color32(255, 255, 255, a);
                        }
                    }
                }
            }
        }

        private static void DrawCircleColor(Color32[] pixels, int size, float cx, float cy, float radius, Color32 color)
        {
            int minX = Mathf.Max(0, (int)(cx - radius));
            int maxX = Mathf.Min(size - 1, (int)(cx + radius));
            int minY = Mathf.Max(0, (int)(cy - radius));
            int maxY = Mathf.Min(size - 1, (int)(cy + radius));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    if (d <= radius)
                    {
                        pixels[y * size + x] = color;
                    }
                }
            }
        }

        private static void DrawFilledOval(Color32[] pixels, int size, float cx, float cy, float rx, float ry, Color32 color)
        {
            int minX = Mathf.Max(0, (int)(cx - rx - 1));
            int maxX = Mathf.Min(size - 1, (int)(cx + rx + 1));
            int minY = Mathf.Max(0, (int)(cy - ry - 1));
            int maxY = Mathf.Min(size - 1, (int)(cy + ry + 1));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    if ((nx * nx + ny * ny) <= 1.0f)
                    {
                        pixels[y * size + x] = color;
                    }
                }
            }
        }

        private static void DrawThickLine(Color32[] pixels, int size, float x1, float y1, float x2, float y2, int thickness, Color32 color)
        {
            int steps = (int)(Vector2.Distance(new Vector2(x1, y1), new Vector2(x2, y2)) * 1.5f);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float px = Mathf.Lerp(x1, x2, t);
                float py = Mathf.Lerp(y1, y2, t);
                DrawCircleColor(pixels, size, px, py, thickness * 0.5f, color);
            }
        }

        private static bool IsPointInPolygon(Vector2 p, Vector2[] poly)
        {
            int n = poly.Length;
            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                    (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        // =========================================================================
        // File Saving & TextureImporter Configuration
        // =========================================================================

        private static void SaveAndImportTexture(Texture2D tex, string assetPath, bool isGrayscaleBrush)
        {
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(assetPath, bytes);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.isReadable = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;

                if (isGrayscaleBrush)
                {
                    importer.sRGBTexture = false; // Linear for alpha falloff
                }
                else
                {
                    importer.sRGBTexture = true;  // Color decals
                }

                importer.SaveAndReimport();
            }
        }
    }
}
