using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using SpriteGeneration.Core;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.Utilities
{
    /// <summary>
    /// Validates the scene setup before sprite generation
    /// </summary>
    public class SetupValidator : MonoBehaviour
    {
        /// <summary>
        /// Validation result containing errors and warnings
        /// </summary>
        public class ValidationResult
        {
            public List<string> Errors { get; private set; }
            public List<string> Warnings { get; private set; }
            public bool IsValid => Errors.Count == 0;

            public ValidationResult()
            {
                Errors = new List<string>();
                Warnings = new List<string>();
            }

            public void AddError(string error)
            {
                Errors.Add(error);
                Debug.LogError($"[Validation Error] {error}");
            }

            public void AddWarning(string warning)
            {
                Warnings.Add(warning);
                Debug.LogWarning($"[Validation Warning] {warning}");
            }

            public string GetErrorSummary()
            {
                if (IsValid)
                    return "Validation passed";

                return $"Validation failed with {Errors.Count} errors and {Warnings.Count} warnings:\n" +
                       string.Join("\n", Errors);
            }

            public string GetFullReport()
            {
                System.Text.StringBuilder report = new System.Text.StringBuilder();

                report.AppendLine("=== Validation Report ===");
                report.AppendLine($"Status: {(IsValid ? "PASSED" : "FAILED")}");
                report.AppendLine();

                if (Errors.Count > 0)
                {
                    report.AppendLine($"Errors ({Errors.Count}):");
                    foreach (var error in Errors)
                    {
                        report.AppendLine($"  ❌ {error}");
                    }
                    report.AppendLine();
                }

                if (Warnings.Count > 0)
                {
                    report.AppendLine($"Warnings ({Warnings.Count}):");
                    foreach (var warning in Warnings)
                    {
                        report.AppendLine($"  ⚠️ {warning}");
                    }
                }

                return report.ToString();
            }
        }

        /// <summary>
        /// Validate complete setup (mode-aware)
        /// </summary>
        public ValidationResult ValidateSetup(MaskRenderController maskRenderer,
            AnimationSynchronizer animSync, SpriteGenConfig config)
        {
            ValidationResult result = new ValidationResult();

            // Check config first to determine mode
            if (config == null)
            {
                result.AddError("SpriteGenConfig not assigned");
                Debug.Log(result.GetFullReport());
                return result;
            }

            // Branch validation based on generation mode
            if (config.Mode == GenerationMode.VFX)
            {
                // VFX mode - different validation requirements
                ValidateVFXSetup(config, result);
            }
            else
            {
                // Character mode - full character validation
                ValidateMaskRenderer(maskRenderer, result);
                ValidateAnimationSync(animSync, result);
                ValidateCharacterConfig(config, result);
                ValidateSceneSetup(result);

                if (maskRenderer != null && maskRenderer.MainCharacter != null)
                {
                    maskRenderer.RefreshPartGroups();
                    ValidatePartGroups(maskRenderer, result);
                }
            }

            // Log full report
            Debug.Log(result.GetFullReport());

            return result;
        }

        /// <summary>
        /// Validate VFX mode setup
        /// </summary>
        private void ValidateVFXSetup(SpriteGenConfig config, ValidationResult result)
        {
            // Validate output path
            if (string.IsNullOrEmpty(config.Output.BasePath))
            {
                result.AddError("Output base path not configured");
            }

            // Validate VFX effects list
            if (config.VFXEffects == null || config.VFXEffects.Count == 0)
            {
                result.AddError("No VFX effects configured");
                return;
            }

            var enabledEffects = config.GetEnabledVFXEffects();
            if (enabledEffects.Count == 0)
            {
                result.AddError("No VFX effects are enabled");
                return;
            }

            // Validate each enabled effect
            foreach (var effect in enabledEffects)
            {
                if (string.IsNullOrEmpty(effect.EffectName))
                {
                    result.AddError("VFX effect with empty name found");
                }

                if (effect.BodyId < 6001 || effect.BodyId > 11006)
                {
                    result.AddError($"VFX effect '{effect.EffectName}' has invalid Body ID: {effect.BodyId} (must be 6001-11006)");
                }

                if (effect.VFXPrefab == null)
                {
                    result.AddError($"VFX effect '{effect.EffectName}' has no VFX prefab assigned");
                }

                if (effect.Actions == null || effect.Actions.Count == 0)
                {
                    result.AddError($"VFX effect '{effect.EffectName}' has no actions configured");
                }
                else
                {
                    // Validate actions
                    foreach (var action in effect.Actions)
                    {
                        if (action.Enabled)
                        {
                            if (action.FrameCount <= 0)
                            {
                                result.AddError($"VFX effect '{effect.EffectName}' action '{action.ActionName}' has invalid frame count: {action.FrameCount}");
                            }
                            if (action.EffectDuration <= 0)
                            {
                                result.AddWarning($"VFX effect '{effect.EffectName}' action '{action.ActionName}' has zero or negative duration");
                            }
                        }
                    }
                }
            }

            // Validate rendering settings (shared with character mode)
            if (config.Rendering.Resolution <= 0 && !config.Rendering.UseOrthographic)
            {
                result.AddError($"Invalid render resolution: {config.Rendering.Resolution}");
            }

            if (config.Rendering.UseOrthographic && config.Rendering.OrthographicSize <= 0)
            {
                result.AddError($"Invalid orthographic size: {config.Rendering.OrthographicSize}");
            }

            // Check for camera (informational)
            if (Camera.main == null)
            {
                result.AddWarning("No main camera found. A render camera will be created automatically");
            }

            // No directional light check — sprites are captured with flat ambient only
        }

        /// <summary>
        /// Validate mask renderer setup
        /// </summary>
        private void ValidateMaskRenderer(MaskRenderController maskRenderer, ValidationResult result)
        {
            if (maskRenderer == null)
            {
                result.AddError("MaskRenderController component not found");
                return;
            }

            if (maskRenderer.MainCharacter == null)
            {
                result.AddError("Main character not assigned in MaskRenderController");
            }
            else
            {
                // Check for required components on main character
                if (maskRenderer.MainCharacter.GetComponent<Animator>() == null)
                {
                    result.AddError("Main character missing Animator component");
                }

                var mainRenderers = maskRenderer.MainCharacter.GetComponentsInChildren<SkinnedMeshRenderer>();
                if (mainRenderers.Length == 0)
                {
                    result.AddError("Main character has no SkinnedMeshRenderer components");
                }
            }

            if (maskRenderer.MaskCharacter == null)
            {
                result.AddError("Mask character not created. Use 'Create Mask Character' button");
            }
            else
            {
                // Validate mask character setup
                ValidateMaskCharacter(maskRenderer.MaskCharacter, result);
            }
        }

        /// <summary>
        /// Validate mask character
        /// </summary>
        private void ValidateMaskCharacter(GameObject maskCharacter, ValidationResult result)
        {
            if (maskCharacter.GetComponent<Animator>() == null)
            {
                result.AddError("Mask character missing Animator component");
            }

            var renderers = maskCharacter.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (renderers.Length == 0)
            {
                result.AddError("Mask character has no SkinnedMeshRenderer components");
                return;
            }

            // Check if materials are black
            bool hasNonBlackMaterial = false;
            foreach (var renderer in renderers)
            {
                foreach (var mat in renderer.sharedMaterials)
                {
                    if (mat != null && mat.color != Color.black)
                    {
                        hasNonBlackMaterial = true;
                        break;
                    }
                }
            }

            if (hasNonBlackMaterial)
            {
                result.AddError("Mask character has non-black materials. All materials must be pure black (0,0,0)");
            }

            // Check shadow settings
            foreach (var renderer in renderers)
            {
                if (renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
                {
                    result.AddWarning($"Mask character renderer '{renderer.name}' is casting shadows. Consider disabling shadows for mask");
                }
            }
        }

        /// <summary>
        /// Validate animation synchronizer
        /// </summary>
        private void ValidateAnimationSync(AnimationSynchronizer animSync, ValidationResult result)
        {
            if (animSync == null)
            {
                result.AddError("AnimationSynchronizer component not found");
            }
        }

        /// <summary>
        /// Validate configuration for Character mode
        /// </summary>
        private void ValidateCharacterConfig(SpriteGenConfig config, ValidationResult result)
        {
            // Config null check already done in ValidateSetup

            // Validate output path
            if (string.IsNullOrEmpty(config.Output.BasePath))
            {
                result.AddError("Output base path not configured");
            }

            // Validate animations (from AnimationLibrary)
            var animations = config.GetAnimationsToRender();
            if (animations == null || animations.Count == 0)
            {
                result.AddError("No animations configured - assign an AnimationLibrary with enabled entries");
            }
            else
            {
                foreach (var anim in animations)
                {
                    // Check new ActionName field (primary)
                    if (string.IsNullOrEmpty(anim.ActionName))
                    {
                        result.AddError("Animation with empty action name found");
                    }

                    // Validate action index is within valid range (16-bit: 0-65535)
                    if (anim.ActionIndex < 0 || anim.ActionIndex > 65535)
                    {
                        result.AddError($"Animation '{anim.ActionName}' has invalid action index: {anim.ActionIndex} (must be 0-65535)");
                    }

                    // NumFrames can be 0 (auto-detect) or positive
                    if (anim.NumFrames < 0)
                    {
                        result.AddError($"Animation '{anim.ActionName}' has invalid frame count: {anim.NumFrames}");
                    }
                }
            }

            // Validate part group mappings
            if (config.PartGroupMappings == null || config.PartGroupMappings.Count == 0)
            {
                result.AddError("No part group mappings configured");
            }
            else
            {
                foreach (var mapping in config.PartGroupMappings)
                {
                    if (string.IsNullOrEmpty(mapping.GroupName))
                    {
                        result.AddError("Part group mapping with empty name found");
                    }
                    if (mapping.BodyIDs == null || mapping.BodyIDs.Count == 0)
                    {
                        result.AddError($"Part group '{mapping.GroupName}' has no body IDs configured");
                    }
                }
            }

            // Validate rendering settings
            if (config.Rendering.Resolution <= 0)
            {
                result.AddError($"Invalid render resolution: {config.Rendering.Resolution}");
            }
            if (config.Rendering.PixelSize <= 0)
            {
                result.AddError($"Invalid pixel size: {config.Rendering.PixelSize}");
            }
        }

        /// <summary>
        /// Validate scene setup
        /// </summary>
        private void ValidateSceneSetup(ValidationResult result)
        {
            // Check for camera
            if (Camera.main == null)
            {
                // Camera will be created automatically during generation - this is fine, just informational
                // Don't show as warning since it's expected behavior
            }

            // Check for directional light
            Light[] lights = FindObjectsOfType<Light>();
            bool hasDirectionalLight = lights.Any(l => l.type == LightType.Directional);
            if (!hasDirectionalLight)
            {
                result.AddWarning("No directional light found. Lights will be created automatically");
            }

            // Check for PartGroups parent
            GameObject partGroups = GameObject.Find("PartGroups");
            if (partGroups == null)
            {
                result.AddError("PartGroups GameObject not found. User must create part groups hierarchy");
            }
            else
            {
                if (partGroups.transform.childCount == 0)
                {
                    result.AddError("PartGroups has no children. User must organize parts into groups");
                }
            }
        }

        /// <summary>
        /// Validate part groups organization
        /// </summary>
        private void ValidatePartGroups(MaskRenderController maskRenderer, ValidationResult result)
        {
            var partGroups = maskRenderer.GetPartGroupNames();

            if (partGroups.Count == 0)
            {
                result.AddError("No part groups found. User must organize SK_... parts into groups");
                return;
            }

            // Check for duplicate parts across groups
            Dictionary<Transform, List<string>> partToGroups = new Dictionary<Transform, List<string>>();

            foreach (var groupName in partGroups)
            {
                var parts = maskRenderer.GetPartsInGroup(groupName);
                foreach (var part in parts)
                {
                    if (!partToGroups.ContainsKey(part))
                    {
                        partToGroups[part] = new List<string>();
                    }
                    partToGroups[part].Add(groupName);
                }
            }

            // Find duplicates
            foreach (var kvp in partToGroups)
            {
                if (kvp.Value.Count > 1)
                {
                    result.AddError($"Part '{kvp.Key.name}' is assigned to multiple groups: {string.Join(", ", kvp.Value)}");
                }
            }

            // Check for unassigned SK parts
            var allSKParts = maskRenderer.MainCharacter.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("SK_"));

            var assignedParts = new HashSet<Transform>();
            foreach (var groupName in partGroups)
            {
                foreach (var part in maskRenderer.GetPartsInGroup(groupName))
                {
                    assignedParts.Add(part);
                }
            }

            foreach (var skPart in allSKParts)
            {
                if (!assignedParts.Contains(skPart))
                {
                    result.AddWarning($"SK part '{skPart.name}' is not assigned to any group");
                }
            }

            // Validate expected groups exist
            string[] expectedGroups = { "Head", "Chest", "Gloves", "Legs", "Boots" };
            foreach (var expected in expectedGroups)
            {
                if (!partGroups.Contains(expected))
                {
                    result.AddWarning($"Expected part group '{expected}' not found");
                }
            }
        }

        /// <summary>
        /// Quick validation check (mode-aware)
        /// </summary>
        public bool QuickValidate(SpriteGenConfig config = null)
        {
            // If we have a config and it's VFX mode, use VFX validation
            if (config != null && config.Mode == GenerationMode.VFX)
            {
                return QuickValidateVFX(config);
            }

            // Character mode - Quick checks for most critical components
            MaskRenderController maskRenderer = FindObjectOfType<MaskRenderController>();
            if (maskRenderer == null || maskRenderer.MainCharacter == null || maskRenderer.MaskCharacter == null)
                return false;

            GameObject partGroups = GameObject.Find("PartGroups");
            if (partGroups == null || partGroups.transform.childCount == 0)
                return false;

            return true;
        }

        /// <summary>
        /// Quick validation check for VFX mode
        /// </summary>
        private bool QuickValidateVFX(SpriteGenConfig config)
        {
            if (config == null)
                return false;

            // Check for enabled effects with prefabs
            var enabledEffects = config.GetEnabledVFXEffects();
            if (enabledEffects.Count == 0)
                return false;

            // Check that at least one effect has a prefab assigned
            foreach (var effect in enabledEffects)
            {
                if (effect.VFXPrefab != null && effect.Actions.Count > 0)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Auto-fix common issues
        /// </summary>
        public void AutoFix()
        {
            Debug.Log("Attempting to auto-fix common issues...");

            // Create PartGroups if missing
            GameObject partGroups = GameObject.Find("PartGroups");
            if (partGroups == null)
            {
                partGroups = new GameObject("PartGroups");
                Debug.Log("Created PartGroups GameObject");
            }

            // Create default part group structure
            string[] defaultGroups = { "Head_Parts", "Chest_Parts", "Gloves_Parts",
                                     "Legs_Parts", "Boots_Parts", "Shoulders_Parts" };

            foreach (var groupName in defaultGroups)
            {
                Transform existing = partGroups.transform.Find(groupName);
                if (existing == null)
                {
                    GameObject group = new GameObject(groupName);
                    group.transform.SetParent(partGroups.transform);
                    Debug.Log($"Created part group: {groupName}");
                }
            }

            // Try to create mask character if missing
            MaskRenderController maskRenderer = FindObjectOfType<MaskRenderController>();
            if (maskRenderer != null && maskRenderer.MainCharacter != null && maskRenderer.MaskCharacter == null)
            {
                maskRenderer.CreateMaskCharacter();
                Debug.Log("Created mask character");
            }
        }
    }
}