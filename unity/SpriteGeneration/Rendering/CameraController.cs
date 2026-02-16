using UnityEngine;
using System.Collections.Generic;
using SpriteGeneration.Configuration;
using SpriteGeneration.Core;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Controls camera positioning and settings for sprite rendering.
    /// Supports both single-camera (legacy) and multi-group parallel camera modes.
    /// </summary>
    public class CameraController : MonoBehaviour
    {
        [Header("Camera Reference")]
        [SerializeField] private Camera renderCamera;

        [Header("Orthographic Settings")]
        [SerializeField] private bool useOrthographic = true;
        [SerializeField] private float orthographicSize = 20f;
        [SerializeField] private float targetPixelDensity = 25.6f; // pixels per world unit (matches StaticItemRenderer)

        [Header("Camera Position")]
        [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 12f, 7.5f);
        [SerializeField] private Vector3 cameraRotation = new Vector3(60f, 180f, 0f);

        [Header("Legacy Perspective Settings")]
        [SerializeField] private float fieldOfView = 25.4f; // Only used if orthographic is disabled

        [Header("Paperdoll Specific")]
        [SerializeField] private float paperdollHeightOffset = 0f; // Height offset for paperdoll camera
        [SerializeField] private float paperdollDistance = 3f; // Distance for paperdoll camera
        [SerializeField] private bool isPaperdollMode = false; // Track if we're in paperdoll mode

        // Direction-specific rotations (Y-axis rotation for character)
        private readonly float[] directionRotations = new float[]
        {
            0f,    // South
            45f,   // SouthWest
            90f,   // West
            135f,  // NorthWest
            180f,  // North
            225f,  // NorthEast
            270f,  // East
            315f   // SouthEast
        };

        private Transform targetTransform;
        private Transform maskTransform; // Also rotate mask character
        private Vector3 initialTargetRotation;

        #region Parallel Camera Support

        /// <summary>
        /// Array of cameras per group: [groupIdx][dirIdx].
        /// Created by CreateParallelCameras() for parallel capture mode.
        /// </summary>
        private Camera[][] parallelCameras;

        /// <summary>
        /// Create 8 orbiting cameras for each group origin.
        /// Cameras orbit around the group origin, matching the same viewing angle as the
        /// original single-camera approach (which rotates the character instead).
        ///
        /// Original approach: camera at (target - forward * distance), character rotated by Y.
        /// Parallel approach: character at origin (no rotation), camera orbits by Y around origin.
        /// </summary>
        public void CreateParallelCameras(List<Vector3> groupOrigins)
        {
            CleanupParallelCameras();

            parallelCameras = new Camera[groupOrigins.Count][];
            Quaternion baseRotation = Quaternion.Euler(cameraRotation);
            float distance = cameraOffset.magnitude;

            for (int g = 0; g < groupOrigins.Count; g++)
            {
                parallelCameras[g] = new Camera[8];
                Vector3 origin = groupOrigins[g];

                for (int dir = 0; dir < 8; dir++)
                {
                    float angle = -dir * 45f;
                    Quaternion orbit = Quaternion.Euler(0f, angle, 0f);

                    GameObject camObj = new GameObject($"ParallelCam_G{g}_D{dir}");
                    Camera cam = camObj.AddComponent<Camera>();

                    // Copy settings from main camera
                    cam.orthographic = useOrthographic;
                    cam.orthographicSize = orthographicSize;
                    cam.fieldOfView = fieldOfView;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0, 0, 0, 0);
                    cam.nearClipPlane = 0.1f;
                    cam.farClipPlane = 100f;
                    cam.allowHDR = false;
                    cam.allowMSAA = false;
                    cam.enabled = false; // We'll call Render() manually

                    // Position camera using the same math as PositionCameraForTarget:
                    // rotation = orbit * baseRotation, position = origin - forward * distance
                    // This matches the original approach where the character rotates by `angle`
                    // and the camera sits at target - forward * distance.
                    cam.transform.rotation = orbit * baseRotation;
                    cam.transform.position = origin - cam.transform.forward * distance;

                    parallelCameras[g][dir] = cam;
                }

            }

        }

        /// <summary>
        /// Get a specific parallel camera.
        /// </summary>
        public Camera GetParallelCamera(int groupIdx, int dirIdx)
        {
            if (parallelCameras == null || groupIdx >= parallelCameras.Length || dirIdx >= 8)
                return null;
            return parallelCameras[groupIdx][dirIdx];
        }

        /// <summary>
        /// Get total number of parallel camera groups.
        /// </summary>
        public int ParallelGroupCount => parallelCameras?.Length ?? 0;

        /// <summary>
        /// Clean up all parallel cameras.
        /// </summary>
        public void CleanupParallelCameras()
        {
            if (parallelCameras != null)
            {
                for (int g = 0; g < parallelCameras.Length; g++)
                {
                    if (parallelCameras[g] == null) continue;
                    for (int d = 0; d < parallelCameras[g].Length; d++)
                    {
                        if (parallelCameras[g][d] != null)
                        {
                            DestroyImmediate(parallelCameras[g][d].gameObject);
                        }
                    }
                }
                parallelCameras = null;
            }
        }

        #endregion

        /// <summary>
        /// Get the calculated render resolution based on ortho size and pixel density
        /// Matches StaticItemRenderer's approach
        /// </summary>
        public int CalculatedRenderResolution
        {
            get
            {
                if (useOrthographic)
                {
                    // Formula from StaticItemRenderer: orthoSize * 2 * pixelDensity
                    return Mathf.RoundToInt(orthographicSize * 2f * targetPixelDensity);
                }
                else
                {
                    // Return configured resolution for perspective mode
                    return 512; // Default fallback
                }
            }
        }

        /// <summary>
        /// Initialize camera controller with configuration
        /// </summary>
        public void Initialize(RenderingConfig config)
        {
            // Reset paperdoll mode to prevent state bleeding from previous render sessions
            isPaperdollMode = false;

            if (renderCamera == null)
            {
                // Try to find main camera
                renderCamera = Camera.main;
                if (renderCamera == null)
                {
                    // Create a new camera
                    GameObject cameraObj = new GameObject("RenderCamera");
                    renderCamera = cameraObj.AddComponent<Camera>();
                    cameraObj.tag = "MainCamera"; // Tag as MainCamera so validator finds it
                }
            }

            // Apply settings from config
            useOrthographic = config.UseOrthographic;
            orthographicSize = config.OrthographicSize;
            targetPixelDensity = config.PixelDensity;
            fieldOfView = config.CameraFOV;
            cameraOffset = config.CameraPosition;
            cameraRotation = config.CameraRotation;

            SetupCamera();
        }

        /// <summary>
        /// Apply a camera preset for specific rendering modes.
        /// Call this after Initialize() to switch between isometric and paperdoll views.
        /// </summary>
        public void ApplyPreset(CameraPreset preset, RenderingConfig config)
        {
            switch (preset)
            {
                case CameraPreset.Isometric:
                    // Use standard isometric settings (always orthographic)
                    isPaperdollMode = false;
                    useOrthographic = true;
                    cameraOffset = config.CameraPosition;
                    cameraRotation = config.CameraRotation;
                    orthographicSize = config.OrthographicSize;
                    break;

                case CameraPreset.Paperdoll:
                    isPaperdollMode = true;
                    paperdollHeightOffset = config.PaperdollCameraHeight;
                    paperdollDistance = config.PaperdollCameraDistance;
                    cameraRotation = config.PaperdollCameraRotation;

                    if (config.PaperdollUsePerspective)
                    {
                        // Use perspective for more natural 3D look
                        useOrthographic = false;
                        fieldOfView = config.PaperdollFOV;
                    }
                    else
                    {
                        // Use orthographic (classic flat look)
                        useOrthographic = true;
                        orthographicSize = config.PaperdollOrthographicSize;
                    }
                    break;
            }

            SetupCamera();

            // Re-position camera for target if one is set
            if (targetTransform != null)
            {
                PositionCameraForTarget();
            }
        }

        /// <summary>
        /// Setup camera properties
        /// </summary>
        private void SetupCamera()
        {
            // Set orthographic or perspective mode
            renderCamera.orthographic = useOrthographic;

            if (useOrthographic)
            {
                // Orthographic setup (matches StaticItemRenderer)
                renderCamera.orthographicSize = orthographicSize;
            }
            else
            {
                // Perspective setup (legacy mode)
                renderCamera.fieldOfView = fieldOfView;
            }

            // Set camera position and rotation
            renderCamera.transform.position = cameraOffset;
            renderCamera.transform.rotation = Quaternion.Euler(cameraRotation);

            // Configure camera for sprite rendering
            renderCamera.clearFlags = CameraClearFlags.SolidColor;
            renderCamera.backgroundColor = new Color(0, 0, 0, 0); // Transparent background
            renderCamera.nearClipPlane = 0.1f;
            renderCamera.farClipPlane = 100f;

            // Disable HDR and MSAA for clean sprite rendering
            renderCamera.allowHDR = false;
            renderCamera.allowMSAA = false;

            // NOTE: Do NOT set targetTexture = null here!
            // RenderCapture manages the targetTexture and clearing it here would break VFX capture.

            // Ensure AudioListener exists to prevent console spam
            if (renderCamera.GetComponent<AudioListener>() == null)
            {
                renderCamera.gameObject.AddComponent<AudioListener>();
            }
        }

        /// <summary>
        /// Set the target to look at (usually the character)
        /// </summary>
        public void SetTarget(Transform target, Transform mask = null)
        {
            targetTransform = target;
            maskTransform = mask;
            if (target != null)
            {
                initialTargetRotation = target.rotation.eulerAngles;

                // Position camera relative to target
                PositionCameraForTarget();
            }
        }

        /// <summary>
        /// Position camera to look at the target
        /// </summary>
        private void PositionCameraForTarget()
        {
            if (targetTransform == null || renderCamera == null)
                return;

            if (isPaperdollMode)
            {
                // Paperdoll mode: Position camera at height offset, then back by distance
                // Camera looks at character from the front (character faces South/towards camera)
                Vector3 targetPos = targetTransform.position;

                // Start at target position + height offset
                Vector3 cameraPos = targetPos + new Vector3(0f, paperdollHeightOffset, 0f);

                // Move camera back (positive Z since character faces towards camera)
                cameraPos.z += paperdollDistance;

                renderCamera.transform.position = cameraPos;

                // Make camera look at the character (at roughly chest/center height)
                Vector3 lookTarget = targetPos + new Vector3(0f, paperdollHeightOffset * 0.5f, 0f);
                renderCamera.transform.LookAt(lookTarget);

            }
            else
            {
                // Standard isometric mode: Apply rotation first (same as StaticItemRenderer)
                renderCamera.transform.rotation = Quaternion.Euler(cameraRotation);

                // Calculate camera position based on rotated forward vector and distance
                // This matches StaticItemRenderer's approach: position = -forward * distance
                float distance = cameraOffset.magnitude;
                renderCamera.transform.position = targetTransform.position - (renderCamera.transform.forward * distance);

            }
        }

        /// <summary>
        /// Set camera direction for rendering
        /// </summary>
        public void SetDirection(Direction direction)
        {
            if (targetTransform == null)
            {
                Debug.LogWarning("No target set for camera direction!");
                return;
            }

            // Rotate the character to face the correct direction
            float yRotation = directionRotations[(int)direction];
            targetTransform.rotation = Quaternion.Euler(
                initialTargetRotation.x,
                yRotation,
                initialTargetRotation.z
            );

            // Also rotate mask character if it exists
            if (maskTransform != null)
            {
                maskTransform.rotation = Quaternion.Euler(
                    initialTargetRotation.x,
                    yRotation,
                    initialTargetRotation.z
                );
            }

            // Keep camera in same position, just rotate the character
            // This matches the Blender approach
        }

        /// <summary>
        /// Get the current render camera
        /// </summary>
        public Camera GetRenderCamera()
        {
            return renderCamera;
        }

        /// <summary>
        /// Set custom camera position
        /// </summary>
        public void SetCameraPosition(Vector3 position)
        {
            cameraOffset = position;
            if (renderCamera != null)
            {
                renderCamera.transform.position = position;
            }
        }

        /// <summary>
        /// Follow a world position - keeps the camera at a fixed offset from the target position.
        /// Used for motion capture of moving VFX effects.
        /// </summary>
        public void FollowPosition(Vector3 targetPosition)
        {
            if (renderCamera == null) return;

            // Keep camera at the same relative offset from target
            // Camera looks along its forward direction, so position it behind the target
            float distance = cameraOffset.magnitude;
            if (distance == 0) distance = 10f; // Default distance

            renderCamera.transform.position = targetPosition - (renderCamera.transform.forward * distance);
        }

        /// <summary>
        /// Set custom camera rotation
        /// </summary>
        public void SetCameraRotation(Vector3 rotation)
        {
            cameraRotation = rotation;
            if (renderCamera != null)
            {
                renderCamera.transform.rotation = Quaternion.Euler(rotation);
            }
        }

        /// <summary>
        /// Set camera field of view (perspective mode only)
        /// </summary>
        public void SetFieldOfView(float fov)
        {
            fieldOfView = fov;
            if (renderCamera != null && !renderCamera.orthographic)
            {
                renderCamera.fieldOfView = fov;
            }
        }

        /// <summary>
        /// Set orthographic size
        /// </summary>
        public void SetOrthographicSize(float size)
        {
            orthographicSize = size;
            if (renderCamera != null && renderCamera.orthographic)
            {
                renderCamera.orthographicSize = size;
            }
        }

        /// <summary>
        /// Set pixel density for orthographic rendering
        /// </summary>
        public void SetPixelDensity(float density)
        {
            targetPixelDensity = density;
        }

        /// <summary>
        /// Reset camera to default settings
        /// </summary>
        public void ResetToDefaults()
        {
            useOrthographic = true;
            orthographicSize = 20f;
            targetPixelDensity = 25.6f;
            fieldOfView = 25.4f;
            cameraOffset = new Vector3(12f, -12f, 25f);
            cameraRotation = new Vector3(30f, 0f, 45f);
            SetupCamera();
        }

        /// <summary>
        /// Calculate viewport bounds for the character
        /// </summary>
        public Bounds CalculateViewportBounds(GameObject character)
        {
            if (character == null || renderCamera == null)
                return new Bounds();

            // Get all renderers in the character
            Renderer[] renderers = character.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds();

            // Calculate combined bounds
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i].enabled)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            return bounds;
        }

        /// <summary>
        /// Adjust camera to frame character properly (orthographic mode)
        /// </summary>
        public void FrameCharacter(GameObject character, float padding = 1.2f)
        {
            if (character == null || renderCamera == null)
                return;

            Bounds bounds = CalculateViewportBounds(character);
            if (bounds.size == Vector3.zero)
                return;

            if (renderCamera.orthographic)
            {
                // For orthographic, adjust the ortho size to fit the character
                float maxExtent = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                orthographicSize = (maxExtent * padding) / 2f;
                renderCamera.orthographicSize = orthographicSize;

            }
            else
            {
                // For perspective, adjust distance
                float distance = bounds.size.magnitude / (2f * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad));
                distance *= padding;

                Vector3 direction = (renderCamera.transform.position - bounds.center).normalized;
                renderCamera.transform.position = bounds.center + direction * distance;
                renderCamera.transform.LookAt(bounds.center);
            }
        }

        /// <summary>
        /// Get camera render settings for debugging
        /// </summary>
        public string GetCameraInfo()
        {
            if (renderCamera == null)
                return "Camera not initialized";

            if (renderCamera.orthographic)
            {
                return $"Mode: Orthographic\n" +
                       $"Ortho Size: {renderCamera.orthographicSize}\n" +
                       $"Pixel Density: {targetPixelDensity} px/unit\n" +
                       $"Calculated Resolution: {CalculatedRenderResolution}x{CalculatedRenderResolution}\n" +
                       $"Position: {renderCamera.transform.position}\n" +
                       $"Rotation: {renderCamera.transform.rotation.eulerAngles}\n" +
                       $"Background: {renderCamera.backgroundColor}";
            }
            else
            {
                return $"Mode: Perspective\n" +
                       $"FOV: {renderCamera.fieldOfView}\n" +
                       $"Position: {renderCamera.transform.position}\n" +
                       $"Rotation: {renderCamera.transform.rotation.eulerAngles}\n" +
                       $"Background: {renderCamera.backgroundColor}";
            }
        }
    }
}