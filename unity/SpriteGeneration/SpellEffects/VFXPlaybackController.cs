using UnityEngine;
using System.Collections.Generic;

#if UNITY_VISUAL_EFFECT_GRAPH
using UnityEngine.VFX;
#endif

namespace SpriteGeneration.SpellEffects
{
    /// <summary>
    /// DEPRECATED: Use SpriteGeneration.Core.VFXPlaybackController instead.
    /// Controls playback of VFX prefabs for frame-accurate capture.
    /// Supports both legacy ParticleSystem and VFX Graph effects.
    /// </summary>
    [System.Obsolete("Use SpriteGeneration.Core.VFXPlaybackController instead. This class will be removed in a future version.")]
    public class VFXPlaybackController : MonoBehaviour
    {
        [Header("Current Effect")]
        [SerializeField] private GameObject currentVFX;

        [Header("Debug")]
        [SerializeField] private bool debugLogging = false;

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

            // For particle systems, clear and simulate to target time
            foreach (var ps in particleSystems)
            {
                if (ps != null)
                {
                    // Clear existing particles
                    ps.Clear(true);

                    // Simulate from start to target time
                    // The third parameter 'restart' should be true to reset the system
                    ps.Simulate(time, true, true);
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
