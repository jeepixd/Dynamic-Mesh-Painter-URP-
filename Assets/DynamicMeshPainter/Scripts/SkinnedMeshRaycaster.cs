// Jeevsan — Dynamic Mesh Painter
// SkinnedMeshRaycaster.cs
// C# Dispatcher for the high-performance GPU Raycaster.

using System.Collections.Generic;
using UnityEngine;

namespace Jeevsan.DynamicMeshPainter
{
    public struct SkinnedRaycastHit
    {
        public bool isValid;
        public float distance;
        public Vector2 textureCoord;
        public uint triangleIndex;
        public Vector3 point;
    }

    /// <summary>
    /// Utility class to route Unity's SkinnedMeshRenderer deformed buffers into the Compute Shader.
    /// Completely zero-allocation during gameplay.
    /// </summary>
    public static class SkinnedMeshRaycaster
    {
        private struct GPUHitResult
        {
            public float distance;
            public float u;
            public float v;
            public uint triangleIndex;
        }

        private static ComputeBuffer _hitBuffer;
        private static ComputeBuffer _countBuffer;
        private static int _kernelIndex = -1;
        private static GPUHitResult[] _readbackArray = new GPUHitResult[16];

        private class MeshTopologyCache
        {
            public int[] triangles;
            public Vector2[] uvs;
        }

        private static readonly Dictionary<Mesh, MeshTopologyCache> _topologyCache = new Dictionary<Mesh, MeshTopologyCache>();

        private static void Initialize()
        {
            if (_hitBuffer == null)
            {
                // Append buffer to catch up to 16 overlapping triangle hits
                _hitBuffer = new ComputeBuffer(16, 16, ComputeBufferType.Append);
                _countBuffer = new ComputeBuffer(1, sizeof(uint), ComputeBufferType.IndirectArguments);

                Application.quitting -= Cleanup;
                Application.quitting += Cleanup;

#if UNITY_EDITOR
                UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
                UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
#endif
            }
        }

#if UNITY_EDITOR
        private static void OnPlayModeStateChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
            {
                Cleanup();
            }
        }
#endif

        /// <summary>
        /// Frees native memory and clears topology cache. Automatically called on application quit or exiting PlayMode.
        /// </summary>
        public static void Cleanup()
        {
            _hitBuffer?.Release();
            _hitBuffer = null;
            _countBuffer?.Release();
            _countBuffer = null;
            _topologyCache.Clear();
        }

        public static SkinnedRaycastHit Raycast(SkinnedMeshRenderer smr, Ray ray, ComputeShader computeShader)
        {
            SkinnedRaycastHit result = new SkinnedRaycastHit { isValid = false, distance = float.MaxValue };
            
            if (smr == null || computeShader == null || smr.sharedMesh == null) return result;

            // Flag the buffer so the Compute Shader can read raw bytes.
            smr.vertexBufferTarget |= GraphicsBuffer.Target.Raw;
            
            GraphicsBuffer vb = smr.GetVertexBuffer();
            GraphicsBuffer ib = smr.sharedMesh.GetIndexBuffer();

            try
            {
                if (vb == null || ib == null) return result;

                Initialize();
                
                if (_kernelIndex == -1)
                    _kernelIndex = computeShader.FindKernel("RaycastMesh");

                _hitBuffer.SetCounterValue(0);

                Mesh mesh = smr.sharedMesh;
                uint triCount = (uint)(mesh.triangles.Length / 3);

                Ray localRay = new Ray(
                    smr.transform.InverseTransformPoint(ray.origin),
                    smr.transform.InverseTransformDirection(ray.direction).normalized
                );

                computeShader.SetVector("_RayOrigin", localRay.origin);
                computeShader.SetVector("_RayDirection", localRay.direction);
                computeShader.SetInt("_TriangleCount", (int)triCount);
                computeShader.SetInt("_VertexStride", vb.stride);
                computeShader.SetInt("_IndexFormat", mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 0 : 1);

                computeShader.SetBuffer(_kernelIndex, "_VertexBuffer", vb);
                computeShader.SetBuffer(_kernelIndex, "_IndexBuffer", ib);
                computeShader.SetBuffer(_kernelIndex, "_HitBuffer", _hitBuffer);

                int threadGroups = Mathf.CeilToInt(triCount / 64f);
                computeShader.Dispatch(_kernelIndex, threadGroups, 1, 1);

                ComputeBuffer.CopyCount(_hitBuffer, _countBuffer, 0);
                uint[] countData = new uint[1];
                _countBuffer.GetData(countData);
                uint hitCount = countData[0];

                if (hitCount > 0)
                {
                    uint readCount = (uint)Mathf.Min(hitCount, 16);
                    _hitBuffer.GetData(_readbackArray, 0, 0, (int)readCount);

                    GPUHitResult closestHit = _readbackArray[0];
                    for (int i = 1; i < readCount; i++)
                    {
                        if (_readbackArray[i].distance < closestHit.distance)
                        {
                            closestHit = _readbackArray[i];
                        }
                    }

                    result.isValid = true;
                    
                    Vector3 localHitPoint = localRay.origin + localRay.direction * closestHit.distance;
                    result.point = smr.transform.TransformPoint(localHitPoint);
                    result.distance = Vector3.Distance(ray.origin, result.point);
                    result.triangleIndex = closestHit.triangleIndex;

                    if (!_topologyCache.TryGetValue(mesh, out var cache))
                    {
                        cache = new MeshTopologyCache
                        {
                            triangles = mesh.triangles,
                            uvs = mesh.uv
                        };
                        _topologyCache[mesh] = cache;
                    }

                    if (cache.uvs != null && cache.uvs.Length > 0 && cache.triangles != null)
                    {
                        int triBase = (int)closestHit.triangleIndex * 3;
                        if (triBase + 2 < cache.triangles.Length)
                        {
                            int i0 = cache.triangles[triBase + 0];
                            int i1 = cache.triangles[triBase + 1];
                            int i2 = cache.triangles[triBase + 2];

                            if (i0 < cache.uvs.Length && i1 < cache.uvs.Length && i2 < cache.uvs.Length)
                            {
                                Vector2 uv0 = cache.uvs[i0];
                                Vector2 uv1 = cache.uvs[i1];
                                Vector2 uv2 = cache.uvs[i2];
                                
                                float u = closestHit.u;
                                float v = closestHit.v;
                                float w = 1.0f - u - v;

                                // Barycentric interpolation
                                result.textureCoord = (uv0 * w) + (uv1 * u) + (uv2 * v);
                            }
                        }
                    }
                }
            }
            finally
            {
                // Must dispose GraphicsBuffers to prevent memory leaks even if exceptions occur
                if (vb != null) vb.Dispose();
                if (ib != null) ib.Dispose();
            }

            return result;
        }
    }
}
