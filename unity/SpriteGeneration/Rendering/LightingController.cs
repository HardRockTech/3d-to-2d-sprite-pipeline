using UnityEngine;
using UnityEngine.Rendering;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Controls lighting settings for sprite rendering.
    /// Lights are fixed in screen space - shadows always fall on NE (top-right) of screen.
    /// </summary>
    public class LightingController : MonoBehaviour
    {
        // Fixed light rotations for isometric view - DO NOT CHANGE
        // These ensure consistent shadow placement (NE/top-right of screen)
        private static readonly Vector3 MAIN_LIGHT_ROTATION = new Vector3(60f, 225f, 0f);  // X=60, Y=-135 (225)
        private static readonly Vector3 FILL_LIGHT_ROTATION = new Vector3(60f, 135f, 0f);  // X=60, Y=-225 (135)
        private static readonly Vector3 RIM_LIGHT_ROTATION = new Vector3(-30f, 180f, 0f);  // Behind

        // Paperdoll light rotations - front-facing for UI paperdolls (matches classic UO)
        private static readonly Vector3 PAPERDOLL_MAIN_LIGHT_ROTATION = new Vector3(30f, 180f, 0f);   // From front, slightly above
        private static readonly Vector3 PAPERDOLL_FILL_LIGHT_ROTATION = new Vector3(20f, 150f, 0f);   // Slight angle left
        private static readonly Vector3 PAPERDOLL_RIM_LIGHT_ROTATION = new Vector3(0f, 0f, 0f);       // From behind

        // Current lighting preset
        private LightingPreset currentPreset = LightingPreset.Isometric;

        [Header("Light References")]
        [SerializeField] private Light mainLight;
        [SerializeField] private Light fillLight;
        [SerializeField] private Light rimLight;

        [Header("Standard Lighting Settings")]
        [SerializeField] private float standardMainIntensity = 0.8f;
        [SerializeField] private float standardShadowStrength = 0.5f;
        [SerializeField] private float standardAmbientIntensity = 0.2f;

        [Header("Flat Lighting Settings")]
        [SerializeField] private float flatMainIntensity = 0.3f;
        [SerializeField] private float flatAmbientIntensity = 0.7f;

        private LightingConfig config;
        private Color originalAmbientColor;
        private AmbientMode originalAmbientMode;

        /// <summary>
        /// Initialize lighting controller with configuration
        /// </summary>
        public void Initialize(LightingConfig lightingConfig)
        {
            config = lightingConfig;

            // Store original ambient settings
            originalAmbientColor = RenderSettings.ambientLight;
            originalAmbientMode = RenderSettings.ambientMode;

            SetupLights();
            ApplyConfigSettings();
        }

        /// <summary>
        /// Setup lighting — no directional lights are created.
        /// All lighting is handled client-side; sprites are captured with pure ambient.
        /// </summary>
        private void SetupLights()
        {
            // Destroy any existing lights that may have been serialized or left over
            if (mainLight != null) { DestroyImmediate(mainLight.gameObject); mainLight = null; }
            if (fillLight != null) { DestroyImmediate(fillLight.gameObject); fillLight = null; }
            if (rimLight != null) { DestroyImmediate(rimLight.gameObject); rimLight = null; }

        }

        /// <summary>
        /// Apply settings from configuration
        /// </summary>
        private void ApplyConfigSettings()
        {
            if (config == null)
                return;

            standardMainIntensity = config.MainLightIntensity;
            standardShadowStrength = config.MainLightShadowStrength;
            standardAmbientIntensity = config.AmbientLightIntensity;
            flatAmbientIntensity = config.FlatLightingAmbient;
        }

        /// <summary>
        /// Apply a lighting preset. All presets now use flat ambient (no directional lights).
        /// </summary>
        public void ApplyPreset(LightingPreset preset)
        {
            currentPreset = preset;
            ApplyUnlitRendering();
        }

        /// <summary>
        /// Apply paperdoll lighting — now just flat ambient, same as all other modes.
        /// </summary>
        public void ApplyPaperdollLighting()
        {
            ApplyUnlitRendering();
        }

        /// <summary>
        /// Apply standard lighting — now just flat ambient, same as all other modes.
        /// </summary>
        public void ApplyStandardLighting()
        {
            ApplyUnlitRendering();
        }

        /// <summary>
        /// Apply unlit/fullbright rendering — pure flat ambient, no directional lights.
        /// </summary>
        public void ApplyUnlitRendering()
        {
            float unlitIntensity = config?.UnlitAmbientIntensity ?? 1.0f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white * unlitIntensity;
            RenderSettings.ambientIntensity = unlitIntensity;
        }

        /// <summary>
        /// Apply flat lighting (same as ApplyUnlitRendering).
        /// </summary>
        public void ApplyFlatLighting()
        {
            ApplyUnlitRendering();
        }

        /// <summary>
        /// Set ambient lighting intensity.
        /// </summary>
        public void SetLightingIntensity(float mainIntensity, float ambientIntensity)
        {
            RenderSettings.ambientIntensity = ambientIntensity;
        }

        /// <summary>
        /// No-op — no directional lights exist.
        /// </summary>
        public void SetShadowSettings(bool enableShadows, float shadowStrength) { }

        /// <summary>
        /// Set ambient color.
        /// </summary>
        public void SetLightColors(Color mainColor, Color ambientColor)
        {
            RenderSettings.ambientLight = ambientColor;
        }

        /// <summary>
        /// Reset to unlit defaults.
        /// </summary>
        public void ResetToDefaults()
        {
            ApplyUnlitRendering();
        }

        /// <summary>
        /// Restore original scene lighting.
        /// </summary>
        public void RestoreOriginalLighting()
        {
            RenderSettings.ambientLight = originalAmbientColor;
            RenderSettings.ambientMode = originalAmbientMode;
        }

        /// <summary>
        /// Get current lighting information for debugging.
        /// </summary>
        public string GetLightingInfo()
        {
            return $"Lighting Info:\nAmbient: Mode={RenderSettings.ambientMode}, " +
                   $"Color={RenderSettings.ambientLight}, " +
                   $"Intensity={RenderSettings.ambientIntensity}";
        }

        /// <summary>
        /// No-op — no directional lights exist.
        /// </summary>
        public void SetLightsEnabled(bool enabled) { }

        private void OnDestroy()
        {
            RestoreOriginalLighting();
        }
    }
}