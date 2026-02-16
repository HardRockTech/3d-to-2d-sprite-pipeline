using UnityEngine;
using SpriteGeneration.Core;
using SpriteGeneration.Rendering;
using System.Collections.Generic;

namespace SpriteGeneration.Utilities
{
    /// <summary>
    /// Debug visualization tools for sprite generation
    /// </summary>
    public class DebugVisualizer : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private bool enableDebugMode = false;
        [SerializeField] private bool showMaskPreview = false;
        [SerializeField] private bool showPartBounds = false;
        [SerializeField] private bool showCameraFrustum = false;

        [Header("Preview Settings")]
        [SerializeField] private int previewSize = 256;
        [SerializeField] private Vector2 previewOffset = new Vector2(10, 10);

        [Header("References")]
        [SerializeField] private MaskRenderController maskRenderer;
        [SerializeField] private Camera renderCamera;

        private Texture2D mainPreview;
        private Texture2D maskPreview;
        private Texture2D compositePreview;

        private void OnEnable()
        {
            if (maskRenderer == null)
                maskRenderer = GetComponent<MaskRenderController>();

            if (renderCamera == null)
            {
                var cameraController = GetComponent<CameraController>();
                if (cameraController != null)
                    renderCamera = cameraController.GetRenderCamera();
            }
        }

        /// <summary>
        /// Enable or disable debug mode
        /// </summary>
        public void SetDebugMode(bool enabled)
        {
            enableDebugMode = enabled;
        }

        /// <summary>
        /// Capture preview textures for debugging
        /// </summary>
        public void CapturePreviewTextures()
        {
            if (!enableDebugMode || maskRenderer == null || renderCamera == null)
                return;

            // Create render texture
            RenderTexture rt = new RenderTexture(previewSize, previewSize, 24);
            RenderTexture previousRT = renderCamera.targetTexture;
            renderCamera.targetTexture = rt;

            // Capture main character only
            maskRenderer.MaskCharacter.SetActive(false);
            renderCamera.Render();
            mainPreview = CaptureRenderTexture(rt);

            // Capture mask character only
            maskRenderer.MainCharacter.SetActive(false);
            maskRenderer.MaskCharacter.SetActive(true);
            renderCamera.Render();
            maskPreview = CaptureRenderTexture(rt);

            // Capture composite
            maskRenderer.MainCharacter.SetActive(true);
            renderCamera.Render();
            compositePreview = CaptureRenderTexture(rt);

            // Restore camera
            renderCamera.targetTexture = previousRT;
            rt.Release();
        }

        /// <summary>
        /// Capture render texture to Texture2D
        /// </summary>
        private Texture2D CaptureRenderTexture(RenderTexture rt)
        {
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D texture = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            texture.Apply();

            RenderTexture.active = previousActive;
            return texture;
        }

        /// <summary>
        /// Draw debug information in scene view
        /// </summary>
        private void OnDrawGizmos()
        {
            if (!enableDebugMode)
                return;

            // Draw part bounds
            if (showPartBounds && maskRenderer != null && maskRenderer.MainCharacter != null)
            {
                DrawPartBounds();
            }

            // Draw camera frustum
            if (showCameraFrustum && renderCamera != null)
            {
                DrawCameraFrustum();
            }
        }

        /// <summary>
        /// Draw bounds for each part group
        /// </summary>
        private void DrawPartBounds()
        {
            var partGroups = maskRenderer.GetPartGroupNames();
            Color[] colors = { Color.red, Color.green, Color.blue, Color.yellow, Color.cyan, Color.magenta };
            int colorIndex = 0;

            foreach (var groupName in partGroups)
            {
                var parts = maskRenderer.GetPartsInGroup(groupName);
                Gizmos.color = colors[colorIndex % colors.Length];

                foreach (var part in parts)
                {
                    var renderer = part.GetComponent<SkinnedMeshRenderer>();
                    if (renderer != null && renderer.enabled)
                    {
                        Gizmos.DrawWireCube(renderer.bounds.center, renderer.bounds.size);
                    }
                }

                colorIndex++;
            }
        }

        /// <summary>
        /// Draw camera frustum
        /// </summary>
        private void DrawCameraFrustum()
        {
            if (renderCamera == null)
                return;

            Gizmos.color = Color.yellow;
            Gizmos.matrix = Matrix4x4.TRS(
                renderCamera.transform.position,
                renderCamera.transform.rotation,
                Vector3.one
            );

            Gizmos.DrawFrustum(
                Vector3.zero,
                renderCamera.fieldOfView,
                renderCamera.farClipPlane,
                renderCamera.nearClipPlane,
                renderCamera.aspect
            );

            Gizmos.matrix = Matrix4x4.identity;
        }

        /// <summary>
        /// Draw debug GUI
        /// </summary>
        private void OnGUI()
        {
            if (!enableDebugMode || !showMaskPreview)
                return;

            // Draw preview windows
            if (mainPreview != null)
            {
                GUI.DrawTexture(
                    new Rect(previewOffset.x, previewOffset.y, previewSize, previewSize),
                    mainPreview
                );
                GUI.Label(
                    new Rect(previewOffset.x, previewOffset.y + previewSize, previewSize, 20),
                    "Main Character"
                );
            }

            if (maskPreview != null)
            {
                GUI.DrawTexture(
                    new Rect(previewOffset.x + previewSize + 10, previewOffset.y, previewSize, previewSize),
                    maskPreview
                );
                GUI.Label(
                    new Rect(previewOffset.x + previewSize + 10, previewOffset.y + previewSize, previewSize, 20),
                    "Mask Character"
                );
            }

            if (compositePreview != null)
            {
                GUI.DrawTexture(
                    new Rect(previewOffset.x + (previewSize + 10) * 2, previewOffset.y, previewSize, previewSize),
                    compositePreview
                );
                GUI.Label(
                    new Rect(previewOffset.x + (previewSize + 10) * 2, previewOffset.y + previewSize, previewSize, 20),
                    "Composite"
                );
            }

            // Draw debug info
            DrawDebugInfo();
        }

        /// <summary>
        /// Draw debug information overlay
        /// </summary>
        private void DrawDebugInfo()
        {
            float yPos = previewOffset.y + previewSize + 40;

            GUI.Label(new Rect(previewOffset.x, yPos, 500, 20),
                $"Debug Mode: {enableDebugMode}");
            yPos += 20;

            if (maskRenderer != null)
            {
                GUI.Label(new Rect(previewOffset.x, yPos, 500, 20),
                    $"Part Groups: {maskRenderer.GetPartGroupNames().Count}");
                yPos += 20;
            }

            if (renderCamera != null)
            {
                GUI.Label(new Rect(previewOffset.x, yPos, 500, 20),
                    $"Camera FOV: {renderCamera.fieldOfView:F1}°");
                yPos += 20;

                GUI.Label(new Rect(previewOffset.x, yPos, 500, 20),
                    $"Camera Position: {renderCamera.transform.position}");
                yPos += 20;
            }

            // Memory info
            long memoryMB = System.GC.GetTotalMemory(false) / (1024 * 1024);
            GUI.Label(new Rect(previewOffset.x, yPos, 500, 20),
                $"Memory Usage: {memoryMB} MB");
        }

        /// <summary>
        /// Log current setup information
        /// </summary>
        public void LogSetupInfo()
        {
            Debug.Log("=== Sprite Generation Setup Info ===");

            if (maskRenderer != null)
            {
                Debug.Log($"Main Character: {maskRenderer.MainCharacter?.name ?? "Not Set"}");
                Debug.Log($"Mask Character: {maskRenderer.MaskCharacter?.name ?? "Not Set"}");

                var groups = maskRenderer.GetPartGroupNames();
                Debug.Log($"Part Groups ({groups.Count}):");
                foreach (var group in groups)
                {
                    var parts = maskRenderer.GetPartsInGroup(group);
                    Debug.Log($"  - {group}: {parts.Count} parts");
                }
            }

            if (renderCamera != null)
            {
                Debug.Log($"Render Camera: {renderCamera.name}");
                Debug.Log($"  FOV: {renderCamera.fieldOfView}");
                Debug.Log($"  Position: {renderCamera.transform.position}");
                Debug.Log($"  Rotation: {renderCamera.transform.rotation.eulerAngles}");
            }

            Debug.Log($"Memory Usage: {System.GC.GetTotalMemory(false) / (1024 * 1024)} MB");
        }

        /// <summary>
        /// Validate rendering setup
        /// </summary>
        public bool ValidateRenderingSetup()
        {
            List<string> errors = new List<string>();

            if (maskRenderer == null)
                errors.Add("MaskRenderController not found");

            if (maskRenderer != null && maskRenderer.MainCharacter == null)
                errors.Add("Main character not assigned");

            if (maskRenderer != null && maskRenderer.MaskCharacter == null)
                errors.Add("Mask character not created");

            if (renderCamera == null)
                errors.Add("Render camera not found");

            if (errors.Count > 0)
            {
                Debug.LogError("Rendering setup validation failed:");
                foreach (var error in errors)
                {
                    Debug.LogError($"  - {error}");
                }
                return false;
            }

            Debug.Log("Rendering setup validation passed!");
            return true;
        }

        /// <summary>
        /// Compare two textures for testing
        /// </summary>
        public float CompareTextures(Texture2D tex1, Texture2D tex2)
        {
            if (tex1 == null || tex2 == null)
                return 0f;

            if (tex1.width != tex2.width || tex1.height != tex2.height)
                return 0f;

            Color[] pixels1 = tex1.GetPixels();
            Color[] pixels2 = tex2.GetPixels();

            float totalDiff = 0f;
            for (int i = 0; i < pixels1.Length; i++)
            {
                Color diff = pixels1[i] - pixels2[i];
                totalDiff += Mathf.Abs(diff.r) + Mathf.Abs(diff.g) + Mathf.Abs(diff.b);
            }

            float avgDiff = totalDiff / (pixels1.Length * 3f);
            return 1f - avgDiff; // Return similarity percentage
        }

        /// <summary>
        /// Cleanup debug textures
        /// </summary>
        private void OnDestroy()
        {
            if (mainPreview != null) Destroy(mainPreview);
            if (maskPreview != null) Destroy(maskPreview);
            if (compositePreview != null) Destroy(compositePreview);
        }
    }
}