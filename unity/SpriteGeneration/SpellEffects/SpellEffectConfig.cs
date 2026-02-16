using UnityEngine;
using System.Collections.Generic;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.SpellEffects
{
    /// <summary>
    /// DEPRECATED: Use SpriteGenConfig with Mode = VFX instead.
    /// Configuration ScriptableObject for spell effect rendering.
    /// Defines the VFX prefab, actions, and rendering parameters for a single spell effect.
    /// </summary>
    [System.Obsolete("Use SpriteGenConfig with GenerationMode.VFX instead. This class will be removed in a future version.")]
    [CreateAssetMenu(fileName = "SpellEffectConfig", menuName = "Sprite Generation/Spell Effect Config (DEPRECATED)", order = 99)]
    public class SpellEffectConfig : ScriptableObject
    {
        [Header("Effect Identity")]
        [Tooltip("Descriptive name for this effect (e.g., 'Fireball', 'Ice Shard')")]
        public string effectName = "New Effect";

        [Tooltip("Body ID for this effect (6001-11006 range for spell effects)")]
        [Range(6001, 11006)]
        public int bodyId = 6001;

        [Tooltip("Category path (e.g., 'fire/projectiles', 'ice/impact')")]
        public string category = "misc";

        [Header("VFX Source")]
        [Tooltip("The 3D VFX prefab to render (ParticleSystem or VFX Graph)")]
        public GameObject vfxPrefab;

        [Header("Actions")]
        [Tooltip("List of actions (animations) for this effect")]
        public List<SpellActionConfig> actions = new List<SpellActionConfig>();

        [Header("Render Settings")]
        [Tooltip("Output resolution in pixels (width and height)")]
        public int resolution = 256;

        [Tooltip("Orthographic camera size (half-height in world units)")]
        public float orthographicSize = 2.0f;

        [Tooltip("Pixel density for consistent scaling")]
        public float pixelDensity = 64f;

        [Tooltip("Render multiple directions (for directional projectiles)")]
        public bool renderDirections = false;

        [Tooltip("Number of directions to render (typically 8)")]
        [Range(1, 16)]
        public int directionCount = 8;

        [Header("Camera Settings")]
        [Tooltip("Camera position relative to effect center")]
        public Vector3 cameraPosition = new Vector3(0, 5, 0);

        [Tooltip("Camera rotation (looking down at effect by default)")]
        public Vector3 cameraRotation = new Vector3(90, 0, 0);

        [Tooltip("Use isometric view (matches character sprites) instead of top-down")]
        public bool useIsometricView = false;

        [Tooltip("Isometric camera position (used when useIsometricView is true)")]
        public Vector3 isometricCameraPosition = new Vector3(0, 12, 7.5f);

        [Tooltip("Isometric camera rotation (used when useIsometricView is true)")]
        public Vector3 isometricCameraRotation = new Vector3(60, 180, 0);

        [Header("Background")]
        [Tooltip("Background color (should be transparent black for proper alpha)")]
        public Color backgroundColor = new Color(0, 0, 0, 0);

        [Header("Output Settings")]
        [Tooltip("Base path for output files (relative to Arena root, or absolute path)")]
        public string outputBasePath = "Art/Source/Effects/Rendered";

        /// <summary>
        /// Get the resolved absolute output path
        /// </summary>
        public string GetResolvedOutputPath()
        {
            return PortablePaths.GetAbsolutePath(outputBasePath);
        }

        [Tooltip("Generate PNG files")]
        public bool generatePNG = false;

        [Tooltip("Generate TIFF files (required for CAA)")]
        public bool generateTIFF = true;

        [Tooltip("Generate animated GIF preview")]
        public bool generateGIF = false;

        /// <summary>
        /// Validate the configuration
        /// </summary>
        public bool Validate(out string errorMessage)
        {
            if (string.IsNullOrEmpty(effectName))
            {
                errorMessage = "Effect name is required";
                return false;
            }

            if (bodyId < 6001 || bodyId > 11006)
            {
                errorMessage = "Body ID must be in range 6001-11006 for spell effects";
                return false;
            }

            if (vfxPrefab == null)
            {
                errorMessage = "VFX prefab is required";
                return false;
            }

            if (actions == null || actions.Count == 0)
            {
                errorMessage = "At least one action is required";
                return false;
            }

            foreach (var action in actions)
            {
                if (action.frameCount <= 0)
                {
                    errorMessage = $"Action '{action.actionName}' must have at least 1 frame";
                    return false;
                }
            }

            if (resolution <= 0)
            {
                errorMessage = "Resolution must be greater than 0";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Get the total number of frames to render
        /// </summary>
        public int GetTotalFrameCount()
        {
            int total = 0;
            int directions = renderDirections ? directionCount : 1;

            foreach (var action in actions)
            {
                if (action.enabled)
                {
                    total += action.frameCount * directions;
                }
            }

            return total;
        }

        /// <summary>
        /// Get output directory for this effect
        /// </summary>
        public string GetOutputDirectory()
        {
            return System.IO.Path.Combine(GetResolvedOutputPath(), $"body_{bodyId}");
        }

        /// <summary>
        /// Load default impact effect configuration
        /// </summary>
        public void LoadImpactDefaults()
        {
            actions.Clear();
            actions.Add(new SpellActionConfig
            {
                actionName = "impact",
                actionId = 0,
                frameCount = 12,
                effectDuration = 0.8f,
                fps = 15,
                looping = false
            });

            renderDirections = false;
            orthographicSize = 3.0f;
        }

        /// <summary>
        /// Load default projectile effect configuration
        /// </summary>
        public void LoadProjectileDefaults()
        {
            actions.Clear();

            // Launch
            actions.Add(new SpellActionConfig
            {
                actionName = "launch",
                actionId = 0,
                frameCount = 4,
                effectDuration = 0.3f,
                fps = 15,
                looping = false
            });

            // Travel
            actions.Add(new SpellActionConfig
            {
                actionName = "travel",
                actionId = 1,
                frameCount = 8,
                effectDuration = 0.5f,
                fps = 15,
                looping = true
            });

            // Impact
            actions.Add(new SpellActionConfig
            {
                actionName = "impact",
                actionId = 2,
                frameCount = 12,
                effectDuration = 0.8f,
                fps = 20,
                looping = false
            });

            renderDirections = true;
            directionCount = 8;
            orthographicSize = 2.0f;
        }

        /// <summary>
        /// Load default sustained effect configuration
        /// </summary>
        public void LoadSustainedDefaults()
        {
            actions.Clear();

            // Spawn
            actions.Add(new SpellActionConfig
            {
                actionName = "spawn",
                actionId = 0,
                frameCount = 5,
                effectDuration = 0.3f,
                fps = 15,
                looping = false
            });

            // Sustain (loop)
            actions.Add(new SpellActionConfig
            {
                actionName = "sustain",
                actionId = 1,
                frameCount = 16,
                effectDuration = 1.0f,
                fps = 15,
                looping = true
            });

            // Despawn
            actions.Add(new SpellActionConfig
            {
                actionName = "despawn",
                actionId = 2,
                frameCount = 5,
                effectDuration = 0.3f,
                fps = 15,
                looping = false
            });

            renderDirections = false;
            orthographicSize = 4.0f;
        }
    }

    /// <summary>
    /// Configuration for a single action/animation within a spell effect
    /// </summary>
    [System.Serializable]
    public class SpellActionConfig
    {
        [Tooltip("Enable this action for rendering")]
        public bool enabled = true;

        [Header("Action Identity")]
        [Tooltip("Descriptive name (e.g., 'launch', 'travel', 'impact')")]
        public string actionName = "action";

        [Tooltip("Action ID (0-255)")]
        [Range(0, 255)]
        public int actionId = 0;

        [Header("Timing")]
        [Tooltip("Number of frames to capture")]
        public int frameCount = 10;

        [Tooltip("Total duration of the effect to capture (in seconds)")]
        public float effectDuration = 1.0f;

        [Tooltip("Target frames per second for playback")]
        public int fps = 15;

        [Tooltip("Should this action loop seamlessly?")]
        public bool looping = false;

        [Header("VFX Control")]
        [Tooltip("Restart VFX at the beginning of this action")]
        public bool restartVFX = true;

        [Tooltip("Delay before starting capture (for VFX warmup)")]
        public float startDelay = 0f;

        [Tooltip("VFX playback speed multiplier")]
        public float playbackSpeed = 1.0f;

        /// <summary>
        /// Calculate the time between frames
        /// </summary>
        public float GetFrameInterval()
        {
            if (frameCount <= 1) return 0;
            return effectDuration / (frameCount - 1);
        }

        /// <summary>
        /// Get the simulation time for a specific frame
        /// </summary>
        public float GetFrameTime(int frameIndex)
        {
            if (frameCount <= 1) return startDelay;
            float normalizedTime = (float)frameIndex / (frameCount - 1);
            return startDelay + (normalizedTime * effectDuration);
        }
    }
}
