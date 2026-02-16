using UnityEngine;
using System.Collections.Generic;

#if UNITY_VISUAL_EFFECT_GRAPH
using UnityEngine.VFX;
#endif

namespace SpriteGeneration.Core
{
    /// <summary>
    /// Controls playback of VFX prefabs for frame-accurate capture.
    /// Supports both legacy ParticleSystem and VFX Graph effects.
    /// </summary>
    public class VFXPlaybackController : MonoBehaviour
    {
        [Header("Current Effect")]
        [SerializeField] private GameObject currentVFX;

        [Header("Debug")]
        [SerializeField] private bool debugLogging = true; // Enable for VFX troubleshooting

        // Cached components
        private List<ParticleSystem> particleSystems = new List<ParticleSystem>();
        private bool hasVFXGraph = false;

#if UNITY_VISUAL_EFFECT_GRAPH
        private List<VisualEffect> vfxGraphs = new List<VisualEffect>();
#endif

        /// <summary>
        /// Current spawned VFX instance
        /// </summary>
        public GameObject CurrentEffect => currentVFX;

        /// <summary>
        /// Whether an effect is currently spawned
        /// </summary>
        public bool HasEffect => currentVFX != null;

        /// <summary>
        /// Spawn and initialize a VFX prefab for rendering
        /// </summary>
        public GameObject SpawnEffect(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
            {
                Debug.LogError("VFXPlaybackController: Cannot spawn null prefab");
                return null;
            }

            // Clean up any existing effect
            DestroyEffect();

            // Instantiate the prefab
            currentVFX = Instantiate(prefab, position, rotation);
            currentVFX.name = $"VFX_{prefab.name}_Instance";

            // Collect all particle systems
            particleSystems.Clear();
            particleSystems.AddRange(currentVFX.GetComponentsInChildren<ParticleSystem>(true));

            // Collect VFX Graph components if available
#if UNITY_VISUAL_EFFECT_GRAPH
            vfxGraphs.Clear();
            vfxGraphs.AddRange(currentVFX.GetComponentsInChildren<VisualEffect>(true));
            hasVFXGraph = vfxGraphs.Count > 0;
#else
            hasVFXGraph = false;
#endif

            // Stop all effects initially (we'll control playback manually)
            StopAll();

            if (debugLogging)
            {
            }

            return currentVFX;
        }

        /// <summary>
        /// Start/restart all VFX playback from the beginning
        /// </summary>
        public void PlayEffect()
        {
            if (currentVFX == null) return;

            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    ps.Clear(true);
                    ps.Play(true);
                }
            }

#if UNITY_VISUAL_EFFECT_GRAPH
            foreach (var vfx in vfxGraphs)
            {
                if (vfx != null)
                {
                    vfx.Reinit();
                    vfx.Play();
                }
            }
#endif

            if (debugLogging)
            {
            }
        }

        /// <summary>
        /// Play in real-time mode for preview/debugging.
        /// This enables normal Unity playback (not simulation-based).
        /// Call this to verify the VFX renders correctly before using simulation.
        /// </summary>
        public void PlayRealtimePreview()
        {
            if (currentVFX == null) return;


            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    // Log particle system configuration
                    var main = ps.main;
                    var emission = ps.emission;
                    var renderer = ps.GetComponent<ParticleSystemRenderer>();


                    if (renderer != null)
                    {
                    }

                    // Enable and play
                    ps.Clear(true);
                    var emissionModule = ps.emission;
                    emissionModule.enabled = true;
                    ps.Play(true);
                }
            }

        }

        /// <summary>
        /// Get detailed diagnostic info about the current VFX state
        /// </summary>
        public string GetDiagnosticInfo()
        {
            if (currentVFX == null) return "No VFX spawned";

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine($"VFX: {currentVFX.name} at {currentVFX.transform.position}");
            sb.AppendLine($"Active: {currentVFX.activeInHierarchy}");

            int totalParticles = 0;
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    totalParticles += ps.particleCount;
                    sb.AppendLine($"  {ps.name}: {ps.particleCount} particles, isPlaying={ps.isPlaying}, isPaused={ps.isPaused}, isStopped={ps.isStopped}");
                }
            }
            sb.AppendLine($"Total particles: {totalParticles}");

            return sb.ToString();
        }

        /// <summary>
        /// Stop all VFX playback
        /// </summary>
        public void StopAll()
        {
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

#if UNITY_VISUAL_EFFECT_GRAPH
            foreach (var vfx in vfxGraphs)
            {
                if (vfx != null)
                {
                    vfx.Stop();
                    vfx.Reinit();
                }
            }
#endif
        }

        /// <summary>
        /// Pause all VFX playback
        /// </summary>
        public void PauseAll()
        {
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    ps.Pause(true);
                }
            }

#if UNITY_VISUAL_EFFECT_GRAPH
            foreach (var vfx in vfxGraphs)
            {
                if (vfx != null)
                {
                    vfx.pause = true;
                }
            }
#endif
        }

        /// <summary>
        /// Resume paused VFX playback
        /// </summary>
        public void ResumeAll()
        {
            foreach (var ps in particleSystems)
            {
                if (ps != null && ps.isPaused)
                {
                    ps.Play(true);
                }
            }

#if UNITY_VISUAL_EFFECT_GRAPH
            foreach (var vfx in vfxGraphs)
            {
                if (vfx != null)
                {
                    vfx.pause = false;
                }
            }
#endif
        }

        /// <summary>
        /// Simulate the VFX to a specific time point (from start).
        /// This resets and simulates forward to achieve frame-accurate capture.
        /// </summary>
        public void SimulateToTime(float time)
        {
            if (currentVFX == null) return;

            if (debugLogging)
            {
            }

            // For particle systems, simulate to target time
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    // Ensure emission is enabled
                    var emission = ps.emission;
                    if (!emission.enabled)
                    {
                        Debug.LogWarning($"ParticleSystem {ps.name} has emission disabled!");
                    }

                    // Stop and clear first
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.Clear(true);

                    // Use useAutoRandomSeed = false for deterministic results
                    ps.useAutoRandomSeed = false;
                    ps.randomSeed = 12345;

                    // Simulate from start to target time
                    // Parameters: time, withChildren, restart, fixedTimeStep
                    // fixedTimeStep=false is important for editor/non-playmode
                    ps.Simulate(time, true, true, false);

                    if (debugLogging)
                    {
                    }
                }
            }

#if UNITY_VISUAL_EFFECT_GRAPH
            // For VFX Graph, reinit and simulate
            foreach (var vfx in vfxGraphs)
            {
                if (vfx != null)
                {
                    vfx.Reinit();
                    // VFX Graph Simulate advances by delta, so we need to step through
                    // Use a reasonable step size for accuracy
                    float stepSize = 1f / 60f; // 60fps simulation steps
                    float simulated = 0f;
                    while (simulated < time)
                    {
                        float step = Mathf.Min(stepSize, time - simulated);
                        vfx.Simulate(step);
                        simulated += step;
                    }
                }
            }
#endif

            // CRITICAL: After Simulate(), put particle systems in "playing" state
            // This ensures the ParticleSystemRenderer properly renders to RenderTexture
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    ps.Play(true);  // Start playing so renderer is active
                    ps.Pause(true); // Immediately pause to freeze particles in current state
                }
            }
        }

        /// <summary>
        /// Advance VFX simulation by a delta time step
        /// </summary>
        public void SimulateStep(float deltaTime)
        {
            if (currentVFX == null) return;

            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    ps.Simulate(deltaTime, true, false);
                }
            }

#if UNITY_VISUAL_EFFECT_GRAPH
            foreach (var vfx in vfxGraphs)
            {
                if (vfx != null)
                {
                    vfx.Simulate(deltaTime);
                }
            }
#endif

            // CRITICAL: After Simulate(), put particle systems in "playing" state
            // This ensures the ParticleSystemRenderer properly renders to RenderTexture
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    ps.Play(true);  // Start playing so renderer is active
                    ps.Pause(true); // Immediately pause to freeze particles in current state
                }
            }
        }

        // Storage for original emission settings to restore later
        private Dictionary<ParticleSystem, float> originalRateOverTime = new Dictionary<ParticleSystem, float>();
        private Dictionary<ParticleSystem, float> originalRateOverDistance = new Dictionary<ParticleSystem, float>();

        /// <summary>
        /// Simulate VFX while moving along a path from start to end position.
        /// This is essential for trail-based effects that emit particles based on velocity.
        /// The effect will be at endPosition when simulation completes.
        /// </summary>
        /// <param name="startPosition">Starting position for motion</param>
        /// <param name="endPosition">Ending position (where effect will be when done)</param>
        /// <param name="totalTime">Total simulation time</param>
        /// <param name="simulationStepsPerSecond">How many position updates per second (higher = smoother trails)</param>
        public void SimulateWithMotion(Vector3 startPosition, Vector3 endPosition, float totalTime, int simulationStepsPerSecond = 60)
        {
            if (currentVFX == null) return;

            float totalDistance = Vector3.Distance(startPosition, endPosition);
            float speed = totalDistance / Mathf.Max(totalTime, 0.001f);

            if (debugLogging)
            {
            }

            // Reset all particle systems and convert rateOverDistance to rateOverTime
            originalRateOverTime.Clear();
            originalRateOverDistance.Clear();

            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.Clear(true);
                    ps.useAutoRandomSeed = false;
                    ps.randomSeed = 12345;

                    // Convert rateOverDistance to rateOverTime for simulation
                    // rateOverDistance emits X particles per unit distance traveled
                    // rateOverTime emits Y particles per second
                    // If we're moving at 'speed' units/sec, then: rateOverTime = rateOverDistance * speed
                    var emission = ps.emission;
                    float rod = emission.rateOverDistance.constant;
                    float rot = emission.rateOverTime.constant;

                    originalRateOverDistance[ps] = rod;
                    originalRateOverTime[ps] = rot;

                    if (rod > 0 && speed > 0)
                    {
                        // Convert distance-based emission to time-based
                        float convertedRate = rod * speed;
                        var newEmission = ps.emission;
                        newEmission.rateOverTime = rot + convertedRate;
                        newEmission.rateOverDistance = 0f;

                        if (debugLogging)
                        {
                        }
                    }
                }
            }

#if UNITY_VISUAL_EFFECT_GRAPH
            foreach (var vfx in vfxGraphs)
            {
                if (vfx != null)
                {
                    vfx.Reinit();
                }
            }
#endif

            // Start at the beginning position
            currentVFX.transform.position = startPosition;

            // Calculate step parameters
            float stepTime = 1f / simulationStepsPerSecond;
            int totalSteps = Mathf.CeilToInt(totalTime * simulationStepsPerSecond);

            if (totalSteps <= 0)
            {
                totalSteps = 1;
                stepTime = totalTime;
            }

            // Simulate while moving
            for (int step = 0; step < totalSteps; step++)
            {
                // Calculate interpolation factor (0 to 1)
                float t = (float)(step + 1) / totalSteps;

                // Move the effect along the path
                Vector3 newPosition = Vector3.Lerp(startPosition, endPosition, t);
                currentVFX.transform.position = newPosition;

                // Determine time delta for this step
                float deltaTime = (step == totalSteps - 1)
                    ? totalTime - (step * stepTime)  // Last step gets remainder
                    : stepTime;

                // First step needs restart=true to actually start the particle system
                // Subsequent steps use restart=false to continue from current state
                bool isFirstStep = (step == 0);

                // Simulate particle systems
                foreach (var ps in particleSystems)
                {
                    if (ps != null)
                    {
                        // restart=true on first step starts the system; restart=false continues it
                        ps.Simulate(deltaTime, true, isFirstStep, false);
                    }
                }

#if UNITY_VISUAL_EFFECT_GRAPH
                foreach (var vfx in vfxGraphs)
                {
                    if (vfx != null)
                    {
                        if (isFirstStep)
                        {
                            vfx.Play(); // Start VFX Graph on first step
                        }
                        vfx.Simulate(deltaTime);
                    }
                }
#endif
            }

            // CRITICAL: After Simulate(), put particle systems in "playing" state
            // This ensures the ParticleSystemRenderer properly renders to RenderTexture
            // Without this, manual Camera.Render() calls may not capture the particles
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    ps.Play(true);  // Start playing so renderer is active
                    ps.Pause(true); // Immediately pause to freeze particles in current state
                }
            }

            if (debugLogging)
            {
                int totalParticles = 0;
                System.Text.StringBuilder psInfo = new System.Text.StringBuilder();
                foreach (var ps in particleSystems)
                {
                    if (ps != null)
                    {
                        totalParticles += ps.particleCount;
                        psInfo.AppendLine($"    {ps.name}: {ps.particleCount} particles, isPlaying={ps.isPlaying}, isEmitting={ps.isEmitting}");
                    }
                }
                if (totalParticles == 0)
                {
                    Debug.LogWarning("WARNING: No particles after simulation! Check if emission is enabled and particle lifetimes are adequate.");
                }
            }
        }

        /// <summary>
        /// Restore original emission settings that were modified by SimulateWithMotion.
        /// Call this when done rendering a moving effect.
        /// </summary>
        public void RestoreEmissionSettings()
        {
            foreach (var ps in particleSystems)
            {
                if (ps != null && originalRateOverDistance.ContainsKey(ps))
                {
                    var emission = ps.emission;
                    emission.rateOverTime = originalRateOverTime[ps];
                    emission.rateOverDistance = originalRateOverDistance[ps];
                }
            }
            originalRateOverTime.Clear();
            originalRateOverDistance.Clear();
        }

        /// <summary>
        /// Simulate VFX with motion, continuing from current state (for incremental frame rendering).
        /// Use this when rendering subsequent frames to maintain trail continuity.
        /// Note: Emission settings should already be converted from the initial SimulateWithMotion call.
        /// </summary>
        /// <param name="targetPosition">Position to move to</param>
        /// <param name="deltaTime">Time to simulate</param>
        /// <param name="simulationStepsPerSecond">Steps per second for smooth motion</param>
        public void SimulateStepWithMotion(Vector3 targetPosition, float deltaTime, int simulationStepsPerSecond = 60)
        {
            if (currentVFX == null) return;

            Vector3 startPosition = currentVFX.transform.position;

            // Calculate step parameters
            float stepTime = 1f / simulationStepsPerSecond;
            int totalSteps = Mathf.Max(1, Mathf.CeilToInt(deltaTime * simulationStepsPerSecond));

            for (int step = 0; step < totalSteps; step++)
            {
                float t = (float)(step + 1) / totalSteps;
                Vector3 newPosition = Vector3.Lerp(startPosition, targetPosition, t);
                currentVFX.transform.position = newPosition;

                float dt = (step == totalSteps - 1)
                    ? deltaTime - (step * stepTime)
                    : stepTime;

                foreach (var ps in particleSystems)
                {
                    if (ps != null)
                    {
                        ps.Simulate(dt, true, false, false);
                    }
                }

#if UNITY_VISUAL_EFFECT_GRAPH
                foreach (var vfx in vfxGraphs)
                {
                    if (vfx != null)
                    {
                        vfx.Simulate(dt);
                    }
                }
#endif
            }

            // CRITICAL: After Simulate(), put particle systems in "playing" state
            // This ensures the ParticleSystemRenderer properly renders to RenderTexture
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    ps.Play(true);  // Start playing so renderer is active
                    ps.Pause(true); // Immediately pause to freeze particles in current state
                }
            }
        }

        /// <summary>
        /// Set playback speed for all effects
        /// </summary>
        public void SetPlaybackSpeed(float speed)
        {
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    var main = ps.main;
                    main.simulationSpeed = speed;
                }
            }

#if UNITY_VISUAL_EFFECT_GRAPH
            foreach (var vfx in vfxGraphs)
            {
                if (vfx != null)
                {
                    vfx.playRate = speed;
                }
            }
#endif
        }

        /// <summary>
        /// Rotate the effect around Y axis (for directional rendering)
        /// </summary>
        public void SetRotation(float yRotation)
        {
            if (currentVFX != null)
            {
                currentVFX.transform.rotation = Quaternion.Euler(0, yRotation, 0);
            }
        }

        /// <summary>
        /// Set the world position of the effect
        /// </summary>
        public void SetPosition(Vector3 position)
        {
            if (currentVFX != null)
            {
                currentVFX.transform.position = position;
            }
        }

        /// <summary>
        /// Set the scale of the effect
        /// </summary>
        public void SetScale(float scale)
        {
            if (currentVFX != null)
            {
                currentVFX.transform.localScale = Vector3.one * scale;
            }
        }

        /// <summary>
        /// Get the approximate bounds of the current effect
        /// </summary>
        public Bounds GetEffectBounds()
        {
            if (currentVFX == null)
            {
                return new Bounds(Vector3.zero, Vector3.one);
            }

            Bounds bounds = new Bounds(currentVFX.transform.position, Vector3.zero);
            bool hasRenderer = false;

            // Include particle system renderers
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    var renderer = ps.GetComponent<ParticleSystemRenderer>();
                    if (renderer != null && renderer.enabled)
                    {
                        if (!hasRenderer)
                        {
                            bounds = renderer.bounds;
                            hasRenderer = true;
                        }
                        else
                        {
                            bounds.Encapsulate(renderer.bounds);
                        }
                    }
                }
            }

            // Include any other renderers
            var renderers = currentVFX.GetComponentsInChildren<Renderer>();
            foreach (var renderer in renderers)
            {
                if (renderer != null && renderer.enabled)
                {
                    if (!hasRenderer)
                    {
                        bounds = renderer.bounds;
                        hasRenderer = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }
            }

            // If no renderers found, return a default size
            if (!hasRenderer)
            {
                bounds = new Bounds(currentVFX.transform.position, Vector3.one * 2f);
            }

            return bounds;
        }

        /// <summary>
        /// Clean up and destroy the current effect
        /// </summary>
        public void DestroyEffect()
        {
            if (currentVFX != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(currentVFX);
                }
                else
                {
                    DestroyImmediate(currentVFX);
                }
                currentVFX = null;
            }

            particleSystems.Clear();
#if UNITY_VISUAL_EFFECT_GRAPH
            vfxGraphs.Clear();
#endif
            hasVFXGraph = false;
        }

        /// <summary>
        /// Check if the effect has finished playing (all particles dead)
        /// </summary>
        public bool IsEffectComplete()
        {
            if (currentVFX == null) return true;

            foreach (var ps in particleSystems)
            {
                if (ps != null && ps.IsAlive(true))
                {
                    return false;
                }
            }

#if UNITY_VISUAL_EFFECT_GRAPH
            foreach (var vfx in vfxGraphs)
            {
                if (vfx != null && vfx.aliveParticleCount > 0)
                {
                    return false;
                }
            }
#endif

            return true;
        }

        private void OnDestroy()
        {
            DestroyEffect();
        }
    }
}
