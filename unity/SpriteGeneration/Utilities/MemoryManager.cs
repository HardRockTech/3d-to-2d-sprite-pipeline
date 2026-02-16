using UnityEngine;
using System;
using System.Collections.Generic;

namespace SpriteGeneration.Utilities
{
    /// <summary>
    /// Manages memory usage and cleanup during sprite generation
    /// </summary>
    public class MemoryManager : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private long maxMemoryUsageGB = 8;
        [SerializeField] private int cleanupInterval = 50; // Cleanup every N frames
        [SerializeField] private bool autoCleanup = true;

        [Header("Runtime Info")]
        [SerializeField] private long currentMemoryUsageMB;
        [SerializeField] private int framesSinceCleanup;
        [SerializeField] private int totalCleanupsPerformed;

        private List<UnityEngine.Object> trackedObjects;
        private System.Diagnostics.Stopwatch cleanupTimer;

        private void Awake()
        {
            trackedObjects = new List<UnityEngine.Object>();
            cleanupTimer = new System.Diagnostics.Stopwatch();
        }

        /// <summary>
        /// Track an object for cleanup
        /// </summary>
        public void TrackObject(UnityEngine.Object obj)
        {
            if (obj != null && !trackedObjects.Contains(obj))
            {
                trackedObjects.Add(obj);
            }
        }

        /// <summary>
        /// Untrack an object
        /// </summary>
        public void UntrackObject(UnityEngine.Object obj)
        {
            trackedObjects.Remove(obj);
        }

        /// <summary>
        /// Perform memory cleanup
        /// </summary>
        public void Cleanup()
        {
            // Initialize if not already done (in case component was added at runtime)
            if (cleanupTimer == null)
            {
                cleanupTimer = new System.Diagnostics.Stopwatch();
            }
            if (trackedObjects == null)
            {
                trackedObjects = new List<UnityEngine.Object>();
            }

            cleanupTimer.Restart();

            // Clean up tracked objects
            CleanupTrackedObjects();

            // Force garbage collection
            ForceGarbageCollection();

            // Unload unused assets
            Resources.UnloadUnusedAssets();

            framesSinceCleanup = 0;
            totalCleanupsPerformed++;

            cleanupTimer.Stop();

            // Update memory usage
            UpdateMemoryUsage();
        }

        /// <summary>
        /// Clean up tracked objects that are no longer needed
        /// </summary>
        private void CleanupTrackedObjects()
        {
            List<UnityEngine.Object> toRemove = new List<UnityEngine.Object>();

            foreach (var obj in trackedObjects)
            {
                if (obj == null)
                {
                    toRemove.Add(obj);
                }
                else if (obj is Texture2D)
                {
                    // Don't destroy textures that are still in use
                    Texture2D tex = obj as Texture2D;
                    if (tex != null && !IsTextureInUse(tex))
                    {
                        Destroy(tex);
                        toRemove.Add(obj);
                    }
                }
                else if (obj is RenderTexture)
                {
                    RenderTexture rt = obj as RenderTexture;
                    if (rt != null && !rt.IsCreated())
                    {
                        rt.Release();
                        toRemove.Add(obj);
                    }
                }
            }

            // Remove cleaned up objects from tracking
            foreach (var obj in toRemove)
            {
                trackedObjects.Remove(obj);
            }

        }

        /// <summary>
        /// Check if a texture is currently in use
        /// </summary>
        private bool IsTextureInUse(Texture2D texture)
        {
            // Check if texture is assigned to any renderer
            Renderer[] renderers = FindObjectsOfType<Renderer>();
            foreach (var renderer in renderers)
            {
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.mainTexture == texture)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Force garbage collection
        /// </summary>
        private void ForceGarbageCollection()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        /// <summary>
        /// Update current memory usage
        /// </summary>
        private void UpdateMemoryUsage()
        {
            currentMemoryUsageMB = GC.GetTotalMemory(false) / (1024 * 1024);
        }

        /// <summary>
        /// Check if memory usage is within limits
        /// </summary>
        public bool IsMemoryWithinLimits()
        {
            UpdateMemoryUsage();
            long maxMemoryMB = maxMemoryUsageGB * 1024;
            return currentMemoryUsageMB < maxMemoryMB;
        }

        /// <summary>
        /// Get current memory usage in MB
        /// </summary>
        public long GetMemoryUsageMB()
        {
            UpdateMemoryUsage();
            return currentMemoryUsageMB;
        }

        /// <summary>
        /// Should perform cleanup based on interval
        /// </summary>
        public bool ShouldCleanup()
        {
            if (!autoCleanup)
                return false;

            framesSinceCleanup++;

            if (framesSinceCleanup >= cleanupInterval)
                return true;

            // Also cleanup if memory usage is high
            if (!IsMemoryWithinLimits())
                return true;

            return false;
        }

        /// <summary>
        /// Perform conditional cleanup
        /// </summary>
        public void ConditionalCleanup()
        {
            if (ShouldCleanup())
            {
                Cleanup();
            }
        }

        /// <summary>
        /// Clear all tracked objects
        /// </summary>
        public void ClearAllTracked()
        {
            foreach (var obj in trackedObjects)
            {
                if (obj != null)
                {
                    Destroy(obj);
                }
            }
            trackedObjects.Clear();
        }

        /// <summary>
        /// Get memory statistics
        /// </summary>
        public MemoryStats GetMemoryStats()
        {
            UpdateMemoryUsage();

            return new MemoryStats
            {
                CurrentUsageMB = currentMemoryUsageMB,
                MaxUsageGB = maxMemoryUsageGB,
                TrackedObjectCount = trackedObjects.Count,
                TotalCleanupsPerformed = totalCleanupsPerformed,
                FramesSinceCleanup = framesSinceCleanup
            };
        }

        /// <summary>
        /// Optimize texture memory usage
        /// </summary>
        public void OptimizeTextureMemory(Texture2D texture)
        {
            if (texture == null)
                return;

            // Compress texture if possible
            texture.Compress(true);

            // Apply texture compression
            if (texture.format != TextureFormat.DXT5 && texture.format != TextureFormat.DXT1)
            {
                // Note: Actual compression requires reimporting the texture
            }
        }

        private void OnDestroy()
        {
            ClearAllTracked();
        }
    }

    /// <summary>
    /// Memory statistics structure
    /// </summary>
    [System.Serializable]
    public struct MemoryStats
    {
        public long CurrentUsageMB;
        public long MaxUsageGB;
        public int TrackedObjectCount;
        public int TotalCleanupsPerformed;
        public int FramesSinceCleanup;

        public override string ToString()
        {
            return $"Memory: {CurrentUsageMB}MB / {MaxUsageGB}GB, " +
                   $"Tracked: {TrackedObjectCount}, " +
                   $"Cleanups: {TotalCleanupsPerformed}";
        }
    }
}