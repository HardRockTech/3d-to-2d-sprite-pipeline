using UnityEngine;
using System.Collections.Generic;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Static utility for inline shadow mask capture in Editor scripts.
    /// Captures only ShadowMaskMesh-tagged children, producing a binary mask
    /// (white = casts shadow, transparent = no shadow).
    ///
    /// Usage pattern:
    ///   1. Render diffuse frame as usual
    ///   2. ShadowMaskCaptureHelper.CaptureFromShadowMeshes(camera, rt, resolution, diffuse)
    ///      → returns processed shadow mask texture, or null if no shadow meshes exist
    ///   3. Save as *_shadow.png
    /// </summary>
    public static class ShadowMaskCaptureHelper
    {
        private static Material _shadowMaskMaterial;

        /// <summary>
        /// Initialize the helper by finding the ShadowMask shader.
        /// Returns true if shader was found and material created.
        /// </summary>
        public static bool Initialize()
        {
            if (_shadowMaskMaterial != null)
                return true;

            var shader = Shader.Find("Hidden/SpriteGen/ShadowMask");
            if (shader == null)
            {
                Debug.LogWarning("ShadowMaskCaptureHelper: Could not find Hidden/SpriteGen/ShadowMask shader. " +
                                 "Shadow mask capture disabled.");
                return false;
            }

            _shadowMaskMaterial = new Material(shader);
            return true;
        }

        /// <summary>
        /// Whether the helper has been initialized successfully.
        /// </summary>
        public static bool IsInitialized => _shadowMaskMaterial != null;

        /// <summary>
        /// Check if the target object has any active ShadowMaskMesh children.
        /// </summary>
        public static bool HasShadowMasks(GameObject target)
        {
            if (target == null) return false;
            var masks = target.GetComponentsInChildren<ShadowMaskMesh>();
            foreach (var m in masks)
            {
                if (m.isActive && m.gameObject.activeInHierarchy)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Capture shadow mask by rendering only ShadowMaskMesh children.
        /// Uses layer-based culling: hides all non-shadow objects, shows only shadow meshes.
        /// Returns the raw rendered shadow mask texture, or null if no shadow meshes exist.
        /// </summary>
        public static Texture2D CaptureShadowMask(GameObject target, Camera renderCamera,
            RenderTexture renderTexture, int resolution)
        {
            if (!IsInitialized || target == null || renderCamera == null)
                return null;

            // Find active shadow mask meshes
            var shadowMeshes = target.GetComponentsInChildren<ShadowMaskMesh>();
            var activeMeshes = new List<ShadowMaskMesh>();
            foreach (var m in shadowMeshes)
            {
                if (m.isActive && m.gameObject.activeInHierarchy)
                    activeMeshes.Add(m);
            }

            if (activeMeshes.Count == 0)
                return null;

            // Save state: cache visibility of all renderers and shadow mesh renderers
            var allRenderers = target.GetComponentsInChildren<Renderer>();
            var savedEnabled = new Dictionary<Renderer, bool>();

            foreach (var r in allRenderers)
            {
                savedEnabled[r] = r.enabled;
                r.enabled = false; // Hide everything
            }

            // Enable only shadow mask renderers with the shadow material
            var savedMaterials = new Dictionary<Renderer, Material[]>();
            foreach (var mask in activeMeshes)
            {
                var r = mask.GetComponent<Renderer>();
                if (r == null) continue;

                savedMaterials[r] = r.sharedMaterials;
                r.enabled = true;

                // Replace materials with shadow mask material
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = new Material(_shadowMaskMaterial);
                r.sharedMaterials = mats;
            }

            // Render
            Color savedClearColor = renderCamera.backgroundColor;
            renderCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            renderCamera.targetTexture = renderTexture;
            renderCamera.Render();

            // Read pixels
            RenderTexture.active = renderTexture;
            var shadowTex = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
            shadowTex.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            shadowTex.Apply();
            RenderTexture.active = null;
            renderCamera.targetTexture = null;

            // Restore state
            renderCamera.backgroundColor = savedClearColor;

            foreach (var kvp in savedMaterials)
            {
                if (kvp.Key != null)
                {
                    var currentMats = kvp.Key.sharedMaterials;
                    foreach (var mat in currentMats)
                    {
                        if (mat != null && mat != _shadowMaskMaterial)
                            Object.DestroyImmediate(mat);
                    }
                    kvp.Key.sharedMaterials = kvp.Value;
                }
            }

            foreach (var kvp in savedEnabled)
            {
                if (kvp.Key != null)
                    kvp.Key.enabled = kvp.Value;
            }

            return shadowTex;
        }

        /// <summary>
        /// Transfer alpha channel from a diffuse texture to a shadow mask texture.
        /// Shadow mask pixels where diffuse is transparent become transparent.
        /// Returns a new texture with shadow mask RGB and diffuse alpha.
        /// </summary>
        public static Texture2D TransferAlpha(Texture2D shadowTex, Texture2D diffuseTex)
        {
            if (shadowTex == null || diffuseTex == null)
                return null;

            int width = shadowTex.width;
            int height = shadowTex.height;

            Color[] shadowPixels = shadowTex.GetPixels();
            Color[] diffusePixels = diffuseTex.GetPixels();

            int count = Mathf.Min(shadowPixels.Length, diffusePixels.Length);
            for (int i = 0; i < count; i++)
            {
                shadowPixels[i].a = diffusePixels[i].a;
            }

            var result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.SetPixels(shadowPixels);
            result.Apply();
            return result;
        }

        /// <summary>
        /// Clean up the static material when no longer needed.
        /// </summary>
        public static void Cleanup()
        {
            if (_shadowMaskMaterial != null)
            {
                Object.DestroyImmediate(_shadowMaskMaterial);
                _shadowMaskMaterial = null;
            }
        }
    }
}
