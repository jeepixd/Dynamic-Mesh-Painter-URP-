// Jeevsan — Dynamic Mesh Painter
// PaintCanvasSaver.cs
// Static utility class for saving and loading painted canvas textures.
// Supports PNG, JPG file export and PlayerPrefs-based persistence.

using System;
using System.IO;
using UnityEngine;

namespace Jeevsan.DynamicMeshPainter
{
    /// <summary>
    /// Provides static methods to save and load RuntimeMeshPainter canvases.
    /// Handles PNG/JPG file export and PlayerPrefs-based persistence for simple use cases.
    /// </summary>
    public static class PaintCanvasSaver
    {
        // ============================== File I/O ================================

        /// <summary>
        /// Saves the painter's canvas as a PNG file to the specified path.
        /// </summary>
        /// <param name="painter">The RuntimeMeshPainter whose canvas to save.</param>
        /// <param name="filePath">Absolute file path including .png extension.</param>
        /// <returns>True if the file was saved successfully.</returns>
        public static bool SaveToPNG(RuntimeMeshPainter painter, string filePath)
        {
            if (painter == null || painter.Canvas == null)
            {
                Debug.LogError("[PaintCanvasSaver] Cannot save — painter or canvas is null.");
                return false;
            }

            try
            {
                Texture2D tex = painter.ReadbackCanvas();
                byte[] pngData = tex.EncodeToPNG();

                // Ensure directory exists
                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                File.WriteAllBytes(filePath, pngData);

                // Clean up the temporary CPU texture
                UnityEngine.Object.Destroy(tex);

                Debug.Log($"[PaintCanvasSaver] Canvas saved to: {filePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[PaintCanvasSaver] Failed to save PNG: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Saves the painter's canvas as a JPG file to the specified path.
        /// </summary>
        /// <param name="painter">The RuntimeMeshPainter whose canvas to save.</param>
        /// <param name="filePath">Absolute file path including .jpg extension.</param>
        /// <param name="quality">JPG quality (1-100). Default is 75.</param>
        /// <returns>True if the file was saved successfully.</returns>
        public static bool SaveToJPG(RuntimeMeshPainter painter, string filePath, int quality = 75)
        {
            if (painter == null || painter.Canvas == null)
            {
                Debug.LogError("[PaintCanvasSaver] Cannot save — painter or canvas is null.");
                return false;
            }

            try
            {
                Texture2D tex = painter.ReadbackCanvas();
                byte[] jpgData = tex.EncodeToJPG(Mathf.Clamp(quality, 1, 100));

                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                File.WriteAllBytes(filePath, jpgData);

                UnityEngine.Object.Destroy(tex);

                Debug.Log($"[PaintCanvasSaver] Canvas saved to: {filePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[PaintCanvasSaver] Failed to save JPG: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Loads a texture from a file and blits it onto the painter's canvas.
        /// Supports any format that Texture2D.LoadImage handles (PNG, JPG).
        /// </summary>
        /// <param name="painter">The RuntimeMeshPainter whose canvas to overwrite.</param>
        /// <param name="filePath">Absolute file path to the image.</param>
        /// <returns>True if the file was loaded and applied successfully.</returns>
        public static bool LoadFromFile(RuntimeMeshPainter painter, string filePath)
        {
            if (painter == null || painter.Canvas == null)
            {
                Debug.LogError("[PaintCanvasSaver] Cannot load — painter or canvas is null.");
                return false;
            }

            if (!File.Exists(filePath))
            {
                Debug.LogError($"[PaintCanvasSaver] File not found: {filePath}");
                return false;
            }

            try
            {
                byte[] fileData = File.ReadAllBytes(filePath);
                Texture2D loadedTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);

                if (!loadedTex.LoadImage(fileData))
                {
                    Debug.LogError("[PaintCanvasSaver] Failed to decode image data.");
                    UnityEngine.Object.Destroy(loadedTex);
                    return false;
                }

                // Blit the loaded texture onto the canvas
                Graphics.Blit(loadedTex, painter.Canvas);
                UnityEngine.Object.Destroy(loadedTex);

                Debug.Log($"[PaintCanvasSaver] Canvas loaded from: {filePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[PaintCanvasSaver] Failed to load file: {e.Message}");
                return false;
            }
        }

        // ============================== PlayerPrefs =============================

        /// <summary>
        /// Saves the painter's canvas to PlayerPrefs as a Base64-encoded PNG string.
        /// Useful for simple persistence without file system access (e.g. WebGL).
        /// </summary>
        /// <param name="painter">The RuntimeMeshPainter whose canvas to save.</param>
        /// <param name="key">PlayerPrefs key to store the data under.</param>
        /// <returns>True if saved successfully.</returns>
        public static bool SaveToPlayerPrefs(RuntimeMeshPainter painter, string key)
        {
            if (painter == null || painter.Canvas == null)
            {
                Debug.LogError("[PaintCanvasSaver] Cannot save — painter or canvas is null.");
                return false;
            }

            if (string.IsNullOrEmpty(key))
            {
                Debug.LogError("[PaintCanvasSaver] PlayerPrefs key cannot be null or empty.");
                return false;
            }

            try
            {
                Texture2D tex = painter.ReadbackCanvas();
                byte[] pngData = tex.EncodeToPNG();
                string base64 = Convert.ToBase64String(pngData);

                PlayerPrefs.SetString(key, base64);
                PlayerPrefs.Save();

                UnityEngine.Object.Destroy(tex);

                Debug.Log($"[PaintCanvasSaver] Canvas saved to PlayerPrefs key: {key} ({base64.Length} chars)");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[PaintCanvasSaver] Failed to save to PlayerPrefs: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Loads a canvas from PlayerPrefs and blits it onto the painter's canvas.
        /// </summary>
        /// <param name="painter">The RuntimeMeshPainter whose canvas to overwrite.</param>
        /// <param name="key">PlayerPrefs key to load data from.</param>
        /// <returns>True if loaded and applied successfully.</returns>
        public static bool LoadFromPlayerPrefs(RuntimeMeshPainter painter, string key)
        {
            if (painter == null || painter.Canvas == null)
            {
                Debug.LogError("[PaintCanvasSaver] Cannot load — painter or canvas is null.");
                return false;
            }

            if (string.IsNullOrEmpty(key) || !PlayerPrefs.HasKey(key))
            {
                Debug.LogWarning($"[PaintCanvasSaver] No saved data found for key: {key}");
                return false;
            }

            try
            {
                string base64 = PlayerPrefs.GetString(key);
                byte[] pngData = Convert.FromBase64String(base64);

                Texture2D loadedTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!loadedTex.LoadImage(pngData))
                {
                    Debug.LogError("[PaintCanvasSaver] Failed to decode stored image data.");
                    UnityEngine.Object.Destroy(loadedTex);
                    return false;
                }

                Graphics.Blit(loadedTex, painter.Canvas);
                UnityEngine.Object.Destroy(loadedTex);

                Debug.Log($"[PaintCanvasSaver] Canvas loaded from PlayerPrefs key: {key}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[PaintCanvasSaver] Failed to load from PlayerPrefs: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Checks whether a saved canvas exists in PlayerPrefs for the given key.
        /// </summary>
        public static bool HasSavedData(string key)
        {
            return !string.IsNullOrEmpty(key) && PlayerPrefs.HasKey(key);
        }

        /// <summary>
        /// Deletes saved canvas data from PlayerPrefs.
        /// </summary>
        public static void DeleteSavedData(string key)
        {
            if (!string.IsNullOrEmpty(key) && PlayerPrefs.HasKey(key))
            {
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        // ============================== Helpers =================================

        /// <summary>
        /// Returns a default file path for saving canvases.
        /// Uses Application.persistentDataPath to ensure cross-platform compatibility.
        /// </summary>
        /// <param name="fileName">File name without extension (e.g. "my_painting").</param>
        /// <param name="extension">File extension (e.g. "png" or "jpg").</param>
        public static string GetDefaultSavePath(string fileName, string extension = "png")
        {
            return Path.Combine(Application.persistentDataPath, $"{fileName}.{extension}");
        }
    }
}
