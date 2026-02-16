using UnityEngine;
using System.Collections.Generic;
using System.IO;

namespace SpriteGeneration.Configuration
{
    #region Enums

    /// <summary>
    /// Character race types
    /// </summary>
    public enum Race
    {
        Human = 0,
        Elf = 1,
        Orc = 2,
        Undead = 3
    }

    /// <summary>
    /// Character body types
    /// </summary>
    public enum BodyType
    {
        Male = 0,
        Female = 1,
        MaleSkinny = 2,
        FemaleSkinny = 3,
        MaleFat = 4,
        FemaleFat = 5
    }

    /// <summary>
    /// Equipment body parts
    /// </summary>
    public enum BodyPart
    {
        Head = 0,
        FaceCovering = 1,
        Hair = 2,
        FacialHair = 3,
        Ears = 4,
        Shoulders = 5,
        Torso = 6,
        Hands = 7,
        Legs = 8,
        Boots = 9,
        Belt = 10,
        HipLeft = 11,
        HipRight = 12,
        BackUpper = 13,
        BackLower = 14,
        Mainhand = 15,
        Offhand = 16,
        TwoHanded = 17,
        Placeholder1 = 18,
        Placeholder2 = 19
    }

    /// <summary>
    /// Armor class types
    /// </summary>
    public enum ArmorClass
    {
        Naked = 0,
        Peasant = 1,
        Light = 2,
        Medium = 3,
        Heavy = 4,
        Caster = 5
    }

    /// <summary>
    /// Generation mode for the pipeline
    /// </summary>
    public enum GenerationMode
    {
        Character = 0,
        VFX = 1
    }

    /// <summary>
    /// Camera preset modes for different rendering scenarios
    /// </summary>
    public enum CameraPreset
    {
        /// <summary>Current isometric view: 60° down angle for world sprites</summary>
        Isometric = 0,
        /// <summary>Front-facing view for UI paperdolls (matches classic UO)</summary>
        Paperdoll = 1
    }

    /// <summary>
    /// Lighting preset modes for different rendering scenarios
    /// </summary>
    public enum LightingPreset
    {
        /// <summary>Current isometric lighting: shadows to NE for world sprites</summary>
        Isometric = 0,
        /// <summary>Front-lit for UI paperdolls</summary>
        Paperdoll = 1
    }

    /// <summary>
    /// Weapon slot for weapon-only generation
    /// </summary>
    public enum WeaponSlot
    {
        Mainhand,
        Offhand,
        TwoHanded
    }

    /// <summary>
    /// Configuration for weapon-only generation mode
    /// </summary>
    [System.Serializable]
    public class WeaponConfig
    {
        [Tooltip("Display name for the weapon (e.g. Broadsword, Longsword)")]
        public string WeaponName = "Weapon";

        [Tooltip("Body ID for this weapon (manually set)")]
        public int BodyId = 12069;

        [Tooltip("Which weapon slot to generate")]
        public WeaponSlot Slot = WeaponSlot.Mainhand;
    }

    /// <summary>
    /// Controls how weapon part groups are rendered per-animation.
    /// Auto mode resolves based on animation name/category.
    /// </summary>
    public enum WeaponRenderMode
    {
        /// <summary>Auto-detect from animation stance/category (default)</summary>
        Auto = 0,
        /// <summary>Weapon in hand + empty scabbard visible</summary>
        Drawn = 1,
        /// <summary>Weapon in scabbard + hands empty</summary>
        Sheathed = 2,
        /// <summary>No weapon meshes (unarmed animations)</summary>
        None = 3
    }

    /// <summary>
    /// Weapon stance types for paperdoll rendering
    /// </summary>
    public enum WeaponStance
    {
        Unarmed = 0,
        OneHand = 1,
        TwoHand = 2,
        Bow = 3,
        Spellbook = 4,
        Shield = 5
    }

    #endregion

    /// <summary>
    /// Helper class for resolving portable paths relative to the Arena root
    /// </summary>
    public static class PortablePaths
    {
        private static string _arenaRoot = null;

        /// <summary>
        /// Reset the cached arena root (call this if paths seem wrong)
        /// </summary>
        public static void ResetCache()
        {
            _arenaRoot = null;
        }

        /// <summary>
        /// Get the Arena root directory (parent of "Art/Sprite Generation" project)
        /// </summary>
        public static string ArenaRoot
        {
            get
            {
                if (_arenaRoot == null)
                {
                    // Unity project is at Arena/Art/Sprite Generation
                    // Go up 2 levels to get Arena root
                    string projectPath = Application.dataPath; // Returns .../Assets
                    string projectRoot = Path.GetDirectoryName(projectPath); // .../Sprite Generation
                    string artFolder = Path.GetDirectoryName(projectRoot); // .../Art
                    string computedRoot = Path.GetDirectoryName(artFolder); // .../Arena

                    // Validate that the path actually exists - if not, try to fix the drive letter
                    if (!Directory.Exists(computedRoot))
                    {
                        Debug.LogWarning($"PortablePaths: Computed Arena root '{computedRoot}' does not exist! Attempting to find correct drive...");

                        // Try common drive letters to find where Arena actually is
                        string[] driveLetters = { "C:", "D:", "E:", "F:", "G:" };
                        string pathWithoutDrive = computedRoot.Substring(2); // Remove drive letter (e.g., "E:")

                        foreach (string drive in driveLetters)
                        {
                            string testPath = drive + pathWithoutDrive;
                            if (Directory.Exists(testPath))
                            {
                                computedRoot = testPath;
                                break;
                            }
                        }

                        // Final validation
                        if (!Directory.Exists(computedRoot))
                        {
                            Debug.LogError($"PortablePaths: Could not find Arena root on any drive! Computed path: {computedRoot}");
                        }
                    }
                    else
                    {
                    }

                    _arenaRoot = computedRoot;
                }
                return _arenaRoot;
            }
        }

        /// <summary>
        /// Convert a relative path (from Arena root) to absolute path
        /// </summary>
        public static string GetAbsolutePath(string relativePath)
        {
            if (Path.IsPathRooted(relativePath))
                return relativePath; // Already absolute

            return Path.Combine(ArenaRoot, relativePath).Replace("\\", "/");
        }

        /// <summary>
        /// Default output path for mobile sprites
        /// </summary>
        public static string DefaultMobileOutput => Path.Combine(ArenaRoot, "Art/Source/Mobiles/Character").Replace("\\", "/");

        /// <summary>
        /// Default output path for effects
        /// </summary>
        public static string DefaultEffectsOutput => Path.Combine(ArenaRoot, "Art/Source/Effects/Rendered").Replace("\\", "/");

        /// <summary>
        /// Default output path for items
        /// </summary>
        public static string DefaultItemsOutput => Path.Combine(ArenaRoot, "Art/Source/Items").Replace("\\", "/");

        /// <summary>
        /// Default output path for paperdoll sprites
        /// </summary>
        public static string DefaultPaperdollOutput => Path.Combine(ArenaRoot, "Art/Source/Paperdoll").Replace("\\", "/");
    }

    /// <summary>
    /// Main configuration ScriptableObject for sprite generation
    /// </summary>
    [CreateAssetMenu(fileName = "SpriteGenConfig", menuName = "Sprite Generation/Configuration", order = 1)]
    public class SpriteGenConfig : ScriptableObject
    {
        [Header("Version")]
        public string Version = "5.0";

        [Header("Body Configuration")]
        [Tooltip("Body ID for character type (e.g., 1500 = Human_Male_Base) - animations.caa range 1500-2999")]
        public int BodyID = 1500;

        [Tooltip("Body name/description")]
        public string BodyName = "Human_Male_Base";

        [Tooltip("Generate complete body (Body ID 1500) - only needed for naked base character, not equipment")]
        public bool GenerateCompleteBody = true;

        [Header("Rendering Settings")]
        public RenderingConfig Rendering = new RenderingConfig();

        [Header("Lighting Settings")]
        public LightingConfig Lighting = new LightingConfig();

        [Header("Character References")]
        public CharacterConfig Characters = new CharacterConfig();

        [Header("Part Group Mappings")]
        public List<PartGroupMapping> PartGroupMappings = new List<PartGroupMapping>();

        [Header("Output Settings")]
        public OutputConfig Output = new OutputConfig();

        [Header("Generation Mode")]
        [Tooltip("Generation mode: Character sprites or VFX effects")]
        public GenerationMode Mode = GenerationMode.Character;

        [Header("Character Selection")]
        [Tooltip("Selected armor class for rendering")]
        public ArmorClass SelectedArmorClass = ArmorClass.Naked;

        [Tooltip("Selected race for rendering")]
        public Race SelectedRace = Race.Human;

        [Tooltip("Selected body type for rendering")]
        public BodyType SelectedBodyType = BodyType.Male;

        [Tooltip("Armor item variation index (0 = first variant)")]
        public int ArmorItemIndex = 0;

        [Tooltip("Weapon item variation index (0 = first variant, applies to Mainhand/Offhand/TwoHanded)")]
        public int WeaponItemIndex = 0;

        [Header("Weapon-Only Generation")]
        [Tooltip("When enabled, only the selected weapon slot is generated (skips armor parts)")]
        public bool WeaponsOnly = false;

        [Tooltip("Configuration for weapon-only generation mode")]
        public WeaponConfig CurrentWeapon = new WeaponConfig();

        [Header("Item Generation")]
        [Tooltip("Configuration for equipment item generation")]
        public ItemGenerationConfig ItemGeneration;

        [Header("Equipment Paperdoll")]
        [Tooltip("Configuration for equipment paperdoll sprite generation")]
        public EquipmentPaperdollConfig EquipmentPaperdoll;

        [Header("Paperdoll Body Parts")]
        [Tooltip("Configuration for paperdoll body part rendering (separate sprites per part)")]
        public PaperdollConfig PaperdollBodyParts;

        [Header("VFX Configuration")]
        [Tooltip("VFX effects to render (used when Mode = VFX)")]
        public List<VFXEffectConfig> VFXEffects = new List<VFXEffectConfig>();

        [Header("VFX Render Settings")]
        [Tooltip("Settings for VFX rendering including pixelation")]
        public VFXRenderSettings VFXRendering = new VFXRenderSettings();

        [Header("Animation Library (Protected)")]
        [Tooltip("Separate ScriptableObject for animation clips - NOT affected by LoadDefaults")]
        public AnimationLibrary AnimationLibrary;

        /// <summary>
        /// Get list of enabled VFX effects
        /// </summary>
        public List<VFXEffectConfig> GetEnabledVFXEffects()
        {
            var enabled = new List<VFXEffectConfig>();
            if (VFXEffects != null)
            {
                foreach (var effect in VFXEffects)
                {
                    if (effect != null && effect.Enabled)
                    {
                        enabled.Add(effect);
                    }
                }
            }
            return enabled;
        }

        /// <summary>
        /// Get animations to render from AnimationLibrary.
        /// </summary>
        public List<AnimationConfig> GetAnimationsToRender()
        {
            if (AnimationLibrary == null)
            {
                Debug.LogWarning("AnimationLibrary is not assigned! Create one via the Sprite Generator window.");
                return new List<AnimationConfig>();
            }
            return AnimationLibrary.ToAnimationConfigs();
        }

        /// <summary>
        /// Get enabled animations to render.
        /// </summary>
        public List<AnimationConfig> GetEnabledAnimations()
        {
            var all = GetAnimationsToRender();
            var enabled = new List<AnimationConfig>();
            foreach (var anim in all)
            {
                if (anim.Enabled && anim.SourceClip != null)
                {
                    enabled.Add(anim);
                }
            }
            return enabled;
        }

        /// <summary>
        /// Validate configuration
        /// </summary>
        public bool Validate()
        {
            if (Rendering == null || Lighting == null || Output == null)
                return false;

            var animations = GetAnimationsToRender();
            if (animations == null || animations.Count == 0)
            {
                Debug.LogError("No animations configured");
                return false;
            }

            if (PartGroupMappings == null || PartGroupMappings.Count == 0)
            {
                Debug.LogError("No part group mappings configured");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Get body ID configuration for a group
        /// </summary>
        public BodyIDConfig GetBodyIDForGroup(string groupName, int variation = 0)
        {
            foreach (var mapping in PartGroupMappings)
            {
                if (mapping.GroupName == groupName)
                {
                    if (variation < mapping.BodyIDs.Count)
                    {
                        return mapping.BodyIDs[variation];
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Get a summary of the current body ID configuration
        /// </summary>
        public string GetBodyIdSummary()
        {
            return $"{SelectedRace} {SelectedBodyType} - {SelectedArmorClass} (Body ID: {BodyID})";
        }

        /// <summary>
        /// Apply an armor class preset to the configuration using current SelectedArmorClass and ArmorItemIndex
        /// </summary>
        public void ApplyArmorClassPreset()
        {
            // Update body name based on current armor class selection
            BodyName = $"{SelectedRace}_{SelectedBodyType}_{SelectedArmorClass}";

            // Clear and rebuild part mappings for the selected armor class only
            PartGroupMappings.Clear();

            // Get the variant offset for the selected armor class
            // Naked=0, Peasant=10, Light=20, Medium=30, Heavy=40, Caster=50
            int variantOffset = GetArmorClassVariantOffset(SelectedArmorClass);
            string variation = variantOffset.ToString("D2");
            bool isNaked = SelectedArmorClass == ArmorClass.Naked;

            // Head (offset +0) - No Peasant variant for head
            if (SelectedArmorClass != ArmorClass.Peasant)
            {
                var headMapping = new PartGroupMapping { GroupName = "Head", IsNaked = isNaked };
                int headId = BodyIdAllocator.GetBodyIdForArmorClass(SelectedRace, SelectedBodyType, BodyPart.Head, SelectedArmorClass, ArmorItemIndex);
                headMapping.BodyIDs.Add(new BodyIDConfig { ID = headId.ToString(), Variation = variation, IsNaked = isNaked });
                PartGroupMappings.Add(headMapping);
            }

            // Shoulders (offset +372) - No Naked or Peasant variant (pauldrons only exist for armor)
            if (SelectedArmorClass != ArmorClass.Naked && SelectedArmorClass != ArmorClass.Peasant)
            {
                var shouldersMapping = new PartGroupMapping { GroupName = "Shoulders", IsNaked = false };
                int shouldersId = BodyIdAllocator.GetBodyIdForArmorClass(SelectedRace, SelectedBodyType, BodyPart.Shoulders, SelectedArmorClass, ArmorItemIndex);
                shouldersMapping.BodyIDs.Add(new BodyIDConfig { ID = shouldersId.ToString(), Variation = variation, IsNaked = false });
                PartGroupMappings.Add(shouldersMapping);
            }

            // Chest/Torso (offset +472)
            var chestMapping = new PartGroupMapping { GroupName = "Chest", IsNaked = isNaked };
            int chestId = BodyIdAllocator.GetBodyIdForArmorClass(SelectedRace, SelectedBodyType, BodyPart.Torso, SelectedArmorClass, ArmorItemIndex);
            chestMapping.BodyIDs.Add(new BodyIDConfig { ID = chestId.ToString(), Variation = variation, IsNaked = isNaked });
            PartGroupMappings.Add(chestMapping);

            // Gloves/Hands (offset +592)
            var glovesMapping = new PartGroupMapping { GroupName = "Gloves", IsNaked = isNaked };
            int glovesId = BodyIdAllocator.GetBodyIdForArmorClass(SelectedRace, SelectedBodyType, BodyPart.Hands, SelectedArmorClass, ArmorItemIndex);
            glovesMapping.BodyIDs.Add(new BodyIDConfig { ID = glovesId.ToString(), Variation = variation, IsNaked = isNaked });
            PartGroupMappings.Add(glovesMapping);

            // Legs (offset +652)
            var legsMapping = new PartGroupMapping { GroupName = "Legs", IsNaked = isNaked };
            int legsId = BodyIdAllocator.GetBodyIdForArmorClass(SelectedRace, SelectedBodyType, BodyPart.Legs, SelectedArmorClass, ArmorItemIndex);
            legsMapping.BodyIDs.Add(new BodyIDConfig { ID = legsId.ToString(), Variation = variation, IsNaked = isNaked });
            PartGroupMappings.Add(legsMapping);

            // Boots (offset +752)
            var bootsMapping = new PartGroupMapping { GroupName = "Boots", IsNaked = isNaked };
            int bootsId = BodyIdAllocator.GetBodyIdForArmorClass(SelectedRace, SelectedBodyType, BodyPart.Boots, SelectedArmorClass, ArmorItemIndex);
            bootsMapping.BodyIDs.Add(new BodyIDConfig { ID = bootsId.ToString(), Variation = variation, IsNaked = isNaked });
            PartGroupMappings.Add(bootsMapping);

            // Mainhand (offset +1062, 400 slots)
            var mainhandMapping = new PartGroupMapping { GroupName = "Mainhand", IsNaked = false };
            int mainhandId = BodyIdAllocator.GetPlayerPartBodyId(SelectedRace, SelectedBodyType, BodyPart.Mainhand, WeaponItemIndex);
            mainhandMapping.BodyIDs.Add(new BodyIDConfig { ID = mainhandId.ToString(), Variation = WeaponItemIndex.ToString("D2"), IsNaked = false });
            PartGroupMappings.Add(mainhandMapping);

            // Offhand (offset +1462, 350 slots)
            var offhandMapping = new PartGroupMapping { GroupName = "Offhand", IsNaked = false };
            int offhandId = BodyIdAllocator.GetPlayerPartBodyId(SelectedRace, SelectedBodyType, BodyPart.Offhand, WeaponItemIndex);
            offhandMapping.BodyIDs.Add(new BodyIDConfig { ID = offhandId.ToString(), Variation = WeaponItemIndex.ToString("D2"), IsNaked = false });
            PartGroupMappings.Add(offhandMapping);

            // TwoHanded (offset +1812, 400 slots)
            var twoHandedMapping = new PartGroupMapping { GroupName = "TwoHanded", IsNaked = false };
            int twoHandedId = BodyIdAllocator.GetPlayerPartBodyId(SelectedRace, SelectedBodyType, BodyPart.TwoHanded, WeaponItemIndex);
            twoHandedMapping.BodyIDs.Add(new BodyIDConfig { ID = twoHandedId.ToString(), Variation = WeaponItemIndex.ToString("D2"), IsNaked = false });
            PartGroupMappings.Add(twoHandedMapping);

            // SheathedHip shares body ID with Mainhand (same weapon, different mount point)
            var sheathedHipMapping = new PartGroupMapping { GroupName = "SheathedHip", IsNaked = false };
            sheathedHipMapping.BodyIDs.Add(new BodyIDConfig { ID = mainhandId.ToString(), Variation = WeaponItemIndex.ToString("D2"), IsNaked = false });
            PartGroupMappings.Add(sheathedHipMapping);

            // SheathedBack shares body ID with TwoHanded (same weapon, different mount point)
            var sheathedBackMapping = new PartGroupMapping { GroupName = "SheathedBack", IsNaked = false };
            sheathedBackMapping.BodyIDs.Add(new BodyIDConfig { ID = twoHandedId.ToString(), Variation = WeaponItemIndex.ToString("D2"), IsNaked = false });
            PartGroupMappings.Add(sheathedBackMapping);

            // Override weapon body ID when in weapons-only mode
            if (WeaponsOnly && CurrentWeapon != null)
            {
                string targetGroup = CurrentWeapon.Slot.ToString();
                // Determine which sheathed group shares this weapon's body ID
                string linkedSheathGroup = targetGroup == "Mainhand" ? "SheathedHip"
                    : targetGroup == "TwoHanded" ? "SheathedBack"
                    : null;

                foreach (var mapping in PartGroupMappings)
                {
                    if ((mapping.GroupName == targetGroup || mapping.GroupName == linkedSheathGroup)
                        && mapping.BodyIDs.Count > 0)
                    {
                        mapping.BodyIDs[0].ID = CurrentWeapon.BodyId.ToString();
                    }
                }
            }

        }

        /// <summary>
        /// Get the variant offset for an armor class.
        /// </summary>
        private int GetArmorClassVariantOffset(ArmorClass armorClass)
        {
            switch (armorClass)
            {
                case ArmorClass.Naked: return 0;
                case ArmorClass.Peasant: return 10;
                case ArmorClass.Light: return 20;
                case ArmorClass.Medium: return 30;
                case ArmorClass.Heavy: return 40;
                case ArmorClass.Caster: return 50;
                default: return 0;
            }
        }

        /// <summary>
        /// Get the computed body ID for a specific part using current race/body type selection.
        /// Uses the BodyIdAllocator formula instead of stored values.
        /// </summary>
        public int GetComputedBodyId(BodyPart part, ArmorClass armorClass, int itemIndex = 0)
        {
            return BodyIdAllocator.GetBodyIdForArmorClass(SelectedRace, SelectedBodyType, part, armorClass, itemIndex);
        }

        /// <summary>
        /// Get the computed body ID for a part group name.
        /// </summary>
        public int GetComputedBodyIdForGroup(string groupName, ArmorClass armorClass, int itemIndex = 0)
        {
            var part = BodyIdAllocator.GroupNameToBodyPart(groupName);
            if (part.HasValue)
            {
                return GetComputedBodyId(part.Value, armorClass, itemIndex);
            }
            Debug.LogWarning($"Unknown part group name: {groupName}");
            return 0;
        }

        /// <summary>
        /// Load default configuration.
        /// NOTE: This preserves AnimationLibrary - only clears legacy Animations list.
        /// </summary>
        public void LoadDefaults()
        {
            // Rendering defaults - matching StaticItemRenderer settings
            Rendering.UseOrthographic = true;
            Rendering.OrthographicSize = 6f; // Orthographic camera size
            Rendering.PixelDensity = 44f; // Pixels per world unit
            Rendering.TargetChunkSize = 2; // Pixelation factor
            Rendering.Resolution = 512; // This will be overridden by calculated resolution when using orthographic
            Rendering.PixelSize = 2; // Legacy, replaced by TargetChunkSize
            Rendering.CameraFOV = 25.4f; // Only used in perspective mode
            Rendering.CameraPosition = new Vector3(0, 12, 7.5f); // Position camera above and in front
            Rendering.CameraRotation = new Vector3(60, 180, 0); // Match static renderer angles
            Rendering.NumFrames = 15; // Default frames for animations (will be overridden by per-animation settings)

            // Lighting defaults — unlit for dynamic client-side lighting
            Lighting.MainLightIntensity = 0f;
            Lighting.MainLightShadowStrength = 0.5f;
            Lighting.AmbientLightIntensity = 0.2f;
            Lighting.FlatLightingAmbient = 0.7f;
            Lighting.UnlitAmbientIntensity = 1.0f;

            // Note: Animations are now managed via AnimationLibrary (separate ScriptableObject)
            // Use AnimationLibrary.LoadDefaultEntries() to populate animation entries

            // Default to Naked armor class
            SelectedArmorClass = ArmorClass.Naked;
            ArmorItemIndex = 0;

            // Apply armor class preset to build part mappings for selected armor class only
            ApplyArmorClassPreset();

            // Output defaults - use relative path from Arena root
            Output.BasePath = "Art/Source/Mobiles/Character";
            Output.GeneratePNG = true;
            Output.GenerateTIFF = true;
            Output.GenerateGIF = false;
            Output.GifDuration = 100;
        }

        /// <summary>
        /// Load only the default part mappings without touching animations.
        /// Use this to reset body IDs based on the currently selected armor class.
        /// </summary>
        public void LoadDefaultPartMappings()
        {
            // Rebuild part mappings based on currently selected armor class
            ApplyArmorClassPreset();
        }

        /// <summary>
        /// Load only render/lighting settings without touching animations or part mappings.
        /// </summary>
        public void LoadDefaultRenderSettings()
        {
            // Rendering defaults - matching StaticItemRenderer settings
            Rendering.UseOrthographic = true;
            Rendering.OrthographicSize = 6f;
            Rendering.PixelDensity = 44f;
            Rendering.TargetChunkSize = 2;
            Rendering.Resolution = 512;
            Rendering.PixelSize = 2;
            Rendering.CameraFOV = 25.4f;
            Rendering.CameraPosition = new Vector3(0, 12, 7.5f);
            Rendering.CameraRotation = new Vector3(60, 180, 0);
            Rendering.NumFrames = 15;

            // Lighting defaults — unlit for dynamic client-side lighting
            Lighting.MainLightIntensity = 0f;
            Lighting.MainLightShadowStrength = 0.5f;
            Lighting.AmbientLightIntensity = 0.2f;
            Lighting.FlatLightingAmbient = 0.7f;
            Lighting.UnlitAmbientIntensity = 1.0f;

            // Output defaults
            Output.BasePath = "Art/Source/Mobiles/Character";
            Output.GeneratePNG = true;
            Output.GenerateTIFF = true;
            Output.GenerateGIF = false;
            Output.GifDuration = 100;

        }

        /// <summary>
        /// Safe version of LoadDefaults that NEVER clears animations.
        /// Only resets render settings and part mappings.
        /// Use this when you want to reset config without losing animation clip assignments.
        /// </summary>
        public void LoadSafeDefaults()
        {
            // Preserve animation library reference
            var savedAnimLib = AnimationLibrary;

            // Reset only non-animation settings
            LoadDefaultRenderSettings();
            LoadDefaultPartMappings();

            // Ensure animation library is preserved
            AnimationLibrary = savedAnimLib;

        }
    }

    /// <summary>
    /// Rendering configuration with orthographic and pixel density settings
    /// </summary>
    [System.Serializable]
    public class RenderingConfig
    {
        [Header("Camera Mode")]
        [Tooltip("Use orthographic projection instead of perspective")]
        public bool UseOrthographic = true;

        [Header("Orthographic Settings")]
        [Tooltip("Orthographic camera size (half-height in world units)")]
        public float OrthographicSize = 20f;

        [Tooltip("Pixel density - pixels per world unit (e.g., 25.6 means 25.6 pixels per world unit)")]
        public float PixelDensity = 25.6f;

        [Header("Pixelation Settings")]
        [Tooltip("Target chunk size for pixelation (1 = no chunking, 2-8 = chunky pixels). Matches StaticItemRenderer")]
        [Range(1, 8)]
        public int TargetChunkSize = 1;

        [Header("Resolution")]
        [Tooltip("Resolution of captured frames (automatically calculated if using orthographic)")]
        public int Resolution = 512;

        [Tooltip("Legacy: Pixel size for pixelation effect (replaced by TargetChunkSize)")]
        [System.Obsolete("Use TargetChunkSize instead")]
        public int PixelSize = 2;

        [Header("Legacy Perspective Settings")]
        [Tooltip("Camera field of view (only used in perspective mode)")]
        public float CameraFOV = 25.4f;

        [Header("Camera Transform")]
        [Tooltip("Camera position relative to character")]
        public Vector3 CameraPosition = new Vector3(0, 12, 7.5f);

        [Tooltip("Camera rotation (Pitch, Yaw, Roll)")]
        public Vector3 CameraRotation = new Vector3(60, 180, 0);

        [Header("Camera Presets")]
        [Tooltip("Camera preset mode for current rendering")]
        public CameraPreset CameraPresetMode = CameraPreset.Isometric;

        [Header("Paperdoll Camera Settings")]
        [Tooltip("Use perspective projection for paperdoll (more natural 3D look)")]
        public bool PaperdollUsePerspective = true;

        [Tooltip("Field of view for paperdoll perspective rendering")]
        [Range(15f, 60f)]
        public float PaperdollFOV = 30f;

        [Tooltip("Camera distance from character for paperdoll")]
        public float PaperdollCameraDistance = 3f;

        [Tooltip("Camera height offset for paperdoll (Y position relative to character center)")]
        public float PaperdollCameraHeight = 1f;

        [Tooltip("Render resolution for paperdoll sprites")]
        public int PaperdollResolution = 512;

        [Tooltip("Camera position for paperdoll rendering (used if not using perspective auto-framing)")]
        public Vector3 PaperdollCameraPosition = new Vector3(0, 5, 10);

        [Tooltip("Camera rotation for paperdoll (nearly flat with slight tilt to match classic UO)")]
        public Vector3 PaperdollCameraRotation = new Vector3(5, 180, 0);

        [Tooltip("Orthographic size for paperdoll (used if PaperdollUsePerspective is false)")]
        public float PaperdollOrthographicSize = 4f;

        [Tooltip("Pixel density for paperdoll rendering (used if PaperdollUsePerspective is false)")]
        public float PaperdollPixelDensity = 64f;

        [Tooltip("Target chunk size for paperdoll pixelation (1 = no chunking, crisper image)")]
        [Range(1, 8)]
        public int PaperdollTargetChunkSize = 1;

        [Tooltip("Scale the cropped character to fill the target resolution")]
        public bool PaperdollScaleToFit = true;

        [Tooltip("Padding around character when scaling to fit (in pixels)")]
        [Range(0, 64)]
        public int PaperdollPadding = 16;

        [Header("Animation")]
        [Tooltip("Number of frames per animation")]
        public int NumFrames = 10;

        [Header("Parallel Animation")]
        [Tooltip("Number of animations to process simultaneously. Each slot gets its own character instances. Higher values use more memory but reduce total generation time.")]
        [Range(1, 4)]
        public int ParallelAnimationSlots = 4;

        /// <summary>
        /// Get the calculated resolution based on orthographic settings
        /// </summary>
        public int GetCalculatedResolution()
        {
            if (UseOrthographic)
            {
                // Formula from StaticItemRenderer: orthoSize * 2 * pixelDensity
                return Mathf.RoundToInt(OrthographicSize * 2f * PixelDensity);
            }
            else
            {
                return Resolution;
            }
        }
    }

    /// <summary>
    /// Lighting configuration
    /// Note: Light rotations are hardcoded in LightingController for consistent shadow placement
    /// </summary>
    [System.Serializable]
    public class LightingConfig
    {
        [Header("Main Directional Light")]
        [Tooltip("Main light intensity")]
        [Range(0, 2)]
        public float MainLightIntensity = 0f;

        [Tooltip("Shadow strength")]
        [Range(0, 1)]
        public float MainLightShadowStrength = 0.5f;

        [Header("Ambient Lighting")]
        [Tooltip("Ambient light intensity")]
        [Range(0, 1)]
        public float AmbientLightIntensity = 0.2f;

        [Tooltip("Flat lighting ambient component (deprecated)")]
        [Range(0, 1)]
        public float FlatLightingAmbient = 0.7f;

        [Tooltip("Unlit/Fullbright ambient intensity (when MainLightIntensity = 0)")]
        [Range(0, 2)]
        public float UnlitAmbientIntensity = 1.0f;

        [Header("Lighting Presets")]
        [Tooltip("Lighting preset mode for current rendering")]
        public LightingPreset LightingPresetMode = LightingPreset.Isometric;

        [Header("Paperdoll Lighting Settings")]
        [Tooltip("Main light intensity for paperdoll mode")]
        [Range(0, 2)]
        public float PaperdollMainIntensity = 0.7f;

        [Tooltip("Fill light intensity for paperdoll mode")]
        [Range(0, 1)]
        public float PaperdollFillIntensity = 0.4f;

        [Tooltip("Ambient intensity for paperdoll mode")]
        [Range(0, 1)]
        public float PaperdollAmbientIntensity = 0.3f;

        [Tooltip("Shadow strength for paperdoll mode (softer shadows)")]
        [Range(0, 1)]
        public float PaperdollShadowStrength = 0.3f;
    }

    /// <summary>
    /// Animation configuration - Enhanced for Arena animation system
    /// </summary>
    [System.Serializable]
    public class AnimationConfig
    {
        [Tooltip("Enable this animation for rendering")]
        public bool Enabled = true;

        [Header("Action Definition")]
        [Tooltip("Descriptive action name (e.g., 'Walk_Forward', 'Idle_Standing')")]
        public string ActionName = "Walk_Forward";

        [Tooltip("Numeric action index for runtime lookup (e.g., 0 for Walk, 50 for Idle)")]
        public int ActionIndex = 0;

        [Tooltip("Category: Locomotion, Combat, Idle, Emote, Special")]
        public string Category = "Locomotion";

        [Header("Source Animation")]
        [Tooltip("Unity AnimationClip asset (drag from project)")]
        public AnimationClip SourceClip;

        [Tooltip("Source animation name (e.g., 'A_MOD_BL_Walk_F_Masc')")]
        public string SourceClipName = "";

        [Header("Animation Settings")]
        [Tooltip("Number of frames to capture (0 = use clip length)")]
        public int NumFrames = 0;

        [Tooltip("Frames per second for playback")]
        public float FramesPerSecond = 15f;

        [Tooltip("Should this animation loop?")]
        public bool Looping = true;

        [Header("Static Pose Settings")]
        [Tooltip("Use static pose mode - captures a single frame repeated. Perfect for idle stances where the character should stand still.")]
        public bool IsStaticPose = false;

        [Tooltip("Normalized time (0-1) in the animation clip to capture for static pose. 0 = start, 0.5 = middle, 1 = end.")]
        [Range(0f, 1f)]
        public float StaticPoseTime = 0f;

        [Header("Render Settings")]
        [Tooltip("Number of directions to render (always 8 for Arena)")]
        public int Directions = 8;

        [Tooltip("GIF frame duration in milliseconds (for animated GIF export)")]
        public int GIFFrameDuration = 66; // ~15fps default

        [Header("Phased Animation (for casting)")]
        [Tooltip("Enable phased animation export (start/loop/end phases)")]
        public bool HasPhases = false;

        [Tooltip("Loop mode for cast animations")]
        public PhaseLoopMode LoopMode = PhaseLoopMode.None;

        [Header("Phase Clips (used when HasPhases is enabled)")]
        [Tooltip("Start phase animation clip")]
        public AnimationClip StartClip;

        [Tooltip("Loop phase animation clip")]
        public AnimationClip LoopClip;

        [Tooltip("End phase animation clip")]
        public AnimationClip EndClip;

        [Header("Phase Frame Counts (auto-calculated from clips, or override)")]
        [Tooltip("Number of frames in start phase (0 = auto)")]
        public int StartFrameCount = 0;

        [Tooltip("Number of frames in loop phase (0 = auto)")]
        public int LoopFrameCount = 0;

        [Tooltip("Number of frames in end phase (0 = auto)")]
        public int EndFrameCount = 0;

        [Header("Weapon Visibility")]
        [Tooltip("Controls weapon part group visibility during this animation")]
        public WeaponRenderMode WeaponMode = WeaponRenderMode.Auto;

        [Header("Legacy Compatibility")]
        [Tooltip("DEPRECATED: Old animation name format (for backwards compatibility)")]
        public string AnimationName = "";
    }

    /// <summary>
    /// Character configuration
    /// </summary>
    [System.Serializable]
    public class CharacterConfig
    {
        public string MainCharacterName = "MainCharacter";
        public string MaskCharacterName = "MaskCharacter";
        public string PartGroupsParentName = "PartGroups";
    }

    /// <summary>
    /// Part group mapping configuration
    /// </summary>
    [System.Serializable]
    public class PartGroupMapping
    {
        [Tooltip("Name of the part group (e.g., Head, Chest, Gloves)")]
        public string GroupName;

        [Tooltip("Is this a naked body part?")]
        public bool IsNaked = false;

        [Tooltip("Body ID variations for this part")]
        public List<BodyIDConfig> BodyIDs = new List<BodyIDConfig>();
    }

    /// <summary>
    /// Body ID configuration
    /// </summary>
    [System.Serializable]
    public class BodyIDConfig
    {
        [Tooltip("Body ID number (e.g., 404, 542)")]
        public string ID;

        [Tooltip("Variation code (e.g., 00, 01)")]
        public string Variation;

        [Tooltip("Is this a naked variation?")]
        public bool IsNaked;
    }

    /// <summary>
    /// Output configuration
    /// </summary>
    [System.Serializable]
    public class OutputConfig
    {
        [Tooltip("Base path for output files (relative to Arena root, or absolute path)")]
        public string BasePath = "Art/Source/Mobiles/Character";

        [Tooltip("Base path for VFX output files")]
        public string VFXBasePath = "Art/Source/Effects/Rendered";

        [Tooltip("Base path for paperdoll output files")]
        public string PaperdollBasePath = "Art/Source/Paperdoll";

        /// <summary>
        /// Get the resolved absolute path
        /// </summary>
        public string GetResolvedPath()
        {
            return PortablePaths.GetAbsolutePath(BasePath);
        }

        /// <summary>
        /// Get the resolved VFX output path
        /// </summary>
        public string GetResolvedVFXPath()
        {
            return PortablePaths.GetAbsolutePath(VFXBasePath);
        }

        /// <summary>
        /// Get the resolved paperdoll output path
        /// </summary>
        public string GetResolvedPaperdollPath()
        {
            return PortablePaths.GetAbsolutePath(PaperdollBasePath);
        }

        [Tooltip("Generate PNG files")]
        public bool GeneratePNG = true;

        [Tooltip("Generate TIFF files")]
        public bool GenerateTIFF = true;

        [Tooltip("Generate animated GIF")]
        public bool GenerateGIF = false;

        [Tooltip("Duration per frame in GIF (milliseconds)")]
        public int GifDuration = 100;

        [Header("Paperdoll Settings")]
        [Tooltip("Enable paperdoll sprite generation")]
        public bool GeneratePaperdoll = false;
    }

    /// <summary>
    /// Configuration for generating equipment paperdoll sprites.
    /// Each equipment item gets 24 variants (one per body type).
    /// </summary>
    [System.Serializable]
    public class EquipmentPaperdollConfig
    {
        [Header("Enable/Disable")]
        [Tooltip("Enable equipment paperdoll generation")]
        public bool Enabled = false;

        [Header("Output Settings")]
        [Tooltip("Base output path for equipment paperdoll sprites")]
        public string OutputBasePath = "Art/Source/Equipment";

        [Header("Current Equipment")]
        [Tooltip("Unique identifier for current equipment item")]
        public string EquipmentId = "leather_chest";

        [Tooltip("Display name for the equipment")]
        public string DisplayName = "Leather Chest";

        [Tooltip("Equipment layer (chest, head, legs, etc.)")]
        public string Layer = "chest";

        [Header("Part Group")]
        [Tooltip("The part group to render for this equipment")]
        public string PartGroupName = "Chest";

        /// <summary>
        /// Get the resolved output path for this equipment's paperdoll sprites.
        /// </summary>
        public string GetResolvedOutputPath()
        {
            return Path.Combine(
                PortablePaths.GetAbsolutePath(OutputBasePath),
                EquipmentId,
                "paperdoll"
            ).Replace("\\", "/");
        }

        /// <summary>
        /// Get the equipment directory (parent of paperdoll folder).
        /// </summary>
        public string GetEquipmentDirectory()
        {
            return Path.Combine(
                PortablePaths.GetAbsolutePath(OutputBasePath),
                EquipmentId
            ).Replace("\\", "/");
        }
    }

    #region Paperdoll Body Parts Configuration

    /// <summary>
    /// Configuration for a single paperdoll body part
    /// </summary>
    [System.Serializable]
    public class PaperdollPartConfig
    {
        [Tooltip("Part group name (Head, Chest, Gloves, Legs, Boots, Shoulders)")]
        public string GroupName;

        [Tooltip("Enable rendering this part")]
        public bool Enabled = true;

        [Tooltip("Output filename suffix (defaults to lowercase group name)")]
        public string FilenameSuffix;

        [Tooltip("Layer order for composite rendering (0 = back, higher = front)")]
        public int LayerOrder = 0;

        public PaperdollPartConfig() { }

        public PaperdollPartConfig(string groupName, int layerOrder)
        {
            GroupName = groupName;
            FilenameSuffix = groupName.ToLower();
            LayerOrder = layerOrder;
            Enabled = true;
        }
    }

    /// <summary>
    /// Configuration for a character stance/pose used in paperdoll rendering
    /// </summary>
    [System.Serializable]
    public class StanceConfig
    {
        [Tooltip("Unique identifier for this stance")]
        public string StanceId = "idle";

        [Tooltip("Display name for the stance")]
        public string DisplayName = "Idle";

        [Tooltip("Enable this stance for rendering")]
        public bool Enabled = true;

        [Header("Animation")]
        [Tooltip("Animation clip for this stance")]
        public AnimationClip AnimationClip;

        [Tooltip("Animation clip name (fallback if clip not set)")]
        public string AnimationClipName = "A_MOD_BL_Idle_Standing_Masc";

        [Tooltip("Frame number to sample from the animation clip (0 = first frame)")]
        public int PoseFrame = 0;

        [Tooltip("Normalized time in animation to sample (0-1). Computed from PoseFrame if clip is available.")]
        [Range(0f, 1f)]
        public float PoseTime = 0f;

        /// <summary>
        /// Get the normalized pose time, computing from PoseFrame if a clip is available.
        /// </summary>
        public float GetPoseTime(AnimationClip clip)
        {
            if (clip == null || clip.frameRate <= 0)
                return PoseTime;

            int totalFrames = Mathf.Max(1, Mathf.RoundToInt(clip.length * clip.frameRate));
            int clampedFrame = Mathf.Clamp(PoseFrame, 0, totalFrames - 1);
            return totalFrames <= 1 ? 0f : (float)clampedFrame / (totalFrames - 1);
        }

        [Header("Weapon Configuration")]
        [Tooltip("Type of weapon stance")]
        public WeaponStance WeaponType = WeaponStance.Unarmed;

        [Header("Output")]
        [Tooltip("Suffix for output filenames (empty = default stance)")]
        public string FileSuffix = "";

        public StanceConfig() { }

        public StanceConfig(string id, string name, WeaponStance weapon, string clipName)
        {
            StanceId = id;
            DisplayName = name;
            WeaponType = weapon;
            AnimationClipName = clipName;
            Enabled = weapon == WeaponStance.Unarmed; // Only idle enabled by default
            PoseTime = 0f;
            FileSuffix = weapon == WeaponStance.Unarmed ? "" : $"_{id}";
        }
    }

    /// <summary>
    /// Collection of stance configurations
    /// </summary>
    [System.Serializable]
    public class StanceCollection
    {
        public List<StanceConfig> Stances = new List<StanceConfig>();

        /// <summary>
        /// Load default stances
        /// </summary>
        public void LoadDefaults()
        {
            Stances.Clear();

            // Idle stance (default, no weapons)
            Stances.Add(new StanceConfig("idle", "Idle (Unarmed)", WeaponStance.Unarmed,
                "A_MOD_BL_Idle_Standing_Masc"));

            // One-handed weapon stance
            Stances.Add(new StanceConfig("1h", "One-Hand Weapon", WeaponStance.OneHand,
                "A_MOD_BL_Idle_1H_Masc"));

            // Two-handed weapon stance
            Stances.Add(new StanceConfig("2h", "Two-Hand Weapon", WeaponStance.TwoHand,
                "A_MOD_BL_Idle_2H_Masc"));

            // Bow stance
            Stances.Add(new StanceConfig("bow", "Bow", WeaponStance.Bow,
                "A_MOD_BL_Idle_Bow_Masc"));

            // Spellbook stance
            Stances.Add(new StanceConfig("cast", "Spellbook", WeaponStance.Spellbook,
                "A_MOD_BL_Idle_Spellbook_Masc"));
        }

        public StanceConfig GetStance(string stanceId)
        {
            return Stances.Find(s => s.StanceId == stanceId);
        }

        public List<StanceConfig> GetEnabledStances()
        {
            return Stances.FindAll(s => s.Enabled);
        }
    }

    /// <summary>
    /// Main configuration for paperdoll body part rendering.
    /// Supports rendering each body part separately for equipment clipping management.
    /// </summary>
    [System.Serializable]
    public class PaperdollConfig
    {
        [Header("Enable/Disable")]
        [Tooltip("Enable paperdoll body part generation")]
        public bool Enabled = false;

        [Header("Output Settings")]
        [Tooltip("Base output path for paperdoll sprites")]
        public string OutputBasePath = "Art/Source/Paperdoll";

        [Header("Render Settings")]
        [Tooltip("Render each body part as a separate sprite")]
        public bool RenderSeparateParts = true;

        [Tooltip("Also render complete body composite")]
        public bool RenderCompletedBody = true;

        [Header("Body Parts")]
        [Tooltip("Configuration for each body part")]
        public List<PaperdollPartConfig> BodyParts = new List<PaperdollPartConfig>();

        [Header("Stances")]
        [Tooltip("Different poses/stances for paperdoll rendering")]
        public StanceCollection Stances = new StanceCollection();

        [Header("Post-Processing")]
        [Tooltip("Enable post-processing effects")]
        public bool EnablePostProcessing = false;

        [Tooltip("Brightness adjustment (1.0 = no change)")]
        [Range(0.5f, 2.0f)]
        public float Brightness = 1.0f;

        [Tooltip("Contrast adjustment (1.0 = no change)")]
        [Range(0.5f, 2.0f)]
        public float Contrast = 1.0f;

        [Tooltip("Saturation adjustment (0 = grayscale, 1 = normal, 2 = oversaturated)")]
        [Range(0f, 2.0f)]
        public float Saturation = 1.0f;

        [Tooltip("Black crush - push dark values darker (0 = off)")]
        [Range(0f, 0.2f)]
        public float BlackCrush = 0f;

        [Tooltip("Color levels for posterization (0 = off, 8-32 for pixel art look)")]
        [Range(0, 64)]
        public int ColorLevels = 0;

        [Tooltip("Enable dithering (requires ColorLevels > 0)")]
        public bool EnableDithering = false;

        [Tooltip("Dithering intensity")]
        [Range(0f, 1f)]
        public float DitherIntensity = 0.5f;

        [Tooltip("Add outline around character")]
        public bool EnableOutline = false;

        [Tooltip("Outline color")]
        public Color OutlineColor = Color.black;

        [Tooltip("Outline thickness in pixels")]
        [Range(1, 4)]
        public int OutlineThickness = 1;

        /// <summary>
        /// Initialize default body parts for paperdoll rendering
        /// </summary>
        public void LoadDefaultParts()
        {
            BodyParts.Clear();
            // Layer order: 0 = back, higher = front
            BodyParts.Add(new PaperdollPartConfig("Boots", 0));
            BodyParts.Add(new PaperdollPartConfig("Legs", 1));
            BodyParts.Add(new PaperdollPartConfig("Chest", 2));
            BodyParts.Add(new PaperdollPartConfig("Gloves", 3));
            BodyParts.Add(new PaperdollPartConfig("Shoulders", 4));
            BodyParts.Add(new PaperdollPartConfig("Head", 5));
        }

        /// <summary>
        /// Load all defaults (parts and stances)
        /// </summary>
        public void LoadDefaults()
        {
            LoadDefaultParts();
            Stances.LoadDefaults();
        }

        /// <summary>
        /// Get the resolved absolute output path
        /// </summary>
        public string GetResolvedPath()
        {
            return PortablePaths.GetAbsolutePath(OutputBasePath);
        }
    }

    #endregion

    #region VFX Configuration Classes

    /// <summary>
    /// VFX rendering settings for pixelation and post-processing
    /// </summary>
    [System.Serializable]
    public class VFXRenderSettings
    {
        [Header("Pixelation")]
        [Tooltip("Enable real-time pixelation effect during VFX rendering")]
        public bool EnablePixelation = true;

        [Tooltip("Size of pixel blocks (e.g., 4 = 4x4 pixel blocks)")]
        [Range(1f, 16f)]
        public float PixelBlockSize = 4f;

        [Header("Color Quantization")]
        [Tooltip("Number of color levels per channel (0 = no quantization, 8-16 = retro look)")]
        [Range(0f, 64f)]
        public float ColorLevels = 0f;

        [Header("Dithering")]
        [Tooltip("Enable ordered dithering for smoother color gradients")]
        public bool EnableDithering = false;

        [Tooltip("Dithering intensity (0 = subtle, 1 = strong)")]
        [Range(0f, 1f)]
        public float DitheringIntensity = 0.5f;

        [Tooltip("Dithering matrix size (2 = 2x2, 4 = 4x4, 8 = 8x8)")]
        public DitheringMatrixSize DitheringSize = DitheringMatrixSize.Bayer4x4;

        [Header("Preview")]
        [Tooltip("Enable pixelation preview in the Scene/Game view during development")]
        public bool EnablePreviewInEditor = true;
    }

    /// <summary>
    /// Dithering matrix size options
    /// </summary>
    public enum DitheringMatrixSize
    {
        Bayer2x2 = 2,
        Bayer4x4 = 4,
        Bayer8x8 = 8
    }

    /// <summary>
    /// Configuration for a VFX effect
    /// </summary>
    [System.Serializable]
    public class VFXEffectConfig
    {
        [Tooltip("Enable this effect for rendering")]
        public bool Enabled = true;

        [Header("Effect Identity")]
        [Tooltip("Descriptive name for this effect")]
        public string EffectName = "New Effect";

        [Tooltip("Body ID for this effect (6001-11006 range for spell effects)")]
        public int BodyId = 6001;

        [Tooltip("Category path (e.g., 'fire/projectiles', 'ice/impact')")]
        public string Category = "misc";

        [Header("VFX Source")]
        [Tooltip("The VFX prefab to render")]
        public GameObject VFXPrefab;

        [Header("Actions")]
        [Tooltip("List of actions for this effect")]
        public List<VFXActionConfig> Actions = new List<VFXActionConfig>();

        [Header("Render Settings")]
        [Tooltip("Render multiple directions")]
        public bool RenderDirections = false;

        [Tooltip("Number of directions to render")]
        [Range(1, 16)]
        public int DirectionCount = 8;

        [Header("Output Transform")]
        [Tooltip("Rotate the output sprite by this many degrees (0, 90, 180, 270)")]
        [Range(0, 270)]
        public int OutputRotation = 0;

        /// <summary>
        /// Get total frame count for all enabled actions
        /// </summary>
        public int GetTotalFrameCount()
        {
            int total = 0;
            int directions = RenderDirections ? DirectionCount : 1;
            foreach (var action in Actions)
            {
                if (action.Enabled)
                {
                    total += action.FrameCount * directions;
                }
            }
            return total;
        }

        /// <summary>
        /// Get output directory for this effect
        /// </summary>
        public string GetOutputDirectory(string basePath)
        {
            return Path.Combine(PortablePaths.GetAbsolutePath(basePath), $"body_{BodyId}");
        }

        /// <summary>
        /// Validate this effect configuration
        /// </summary>
        public bool Validate(out string errorMessage)
        {
            if (string.IsNullOrEmpty(EffectName))
            {
                errorMessage = "Effect name is required";
                return false;
            }
            if (VFXPrefab == null)
            {
                errorMessage = "VFX prefab is required";
                return false;
            }
            if (Actions == null || Actions.Count == 0)
            {
                errorMessage = "At least one action is required";
                return false;
            }
            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Load default projectile effect configuration
        /// </summary>
        public void LoadProjectileDefaults()
        {
            Actions.Clear();
            Actions.Add(new VFXActionConfig
            {
                ActionName = "launch",
                ActionId = 0,
                FrameCount = 4,
                EffectDuration = 0.3f,
                FPS = 15,
                Looping = false
            });
            Actions.Add(new VFXActionConfig
            {
                ActionName = "travel",
                ActionId = 1,
                FrameCount = 8,
                EffectDuration = 0.5f,
                FPS = 15,
                Looping = true,
                IsMovingEffect = true
            });
            Actions.Add(new VFXActionConfig
            {
                ActionName = "impact",
                ActionId = 2,
                FrameCount = 12,
                EffectDuration = 0.8f,
                FPS = 20,
                Looping = false
            });
            RenderDirections = true;
            DirectionCount = 8;
        }

        /// <summary>
        /// Load default impact effect configuration
        /// </summary>
        public void LoadImpactDefaults()
        {
            Actions.Clear();
            Actions.Add(new VFXActionConfig
            {
                ActionName = "impact",
                ActionId = 0,
                FrameCount = 12,
                EffectDuration = 0.8f,
                FPS = 15,
                Looping = false
            });
            RenderDirections = false;
        }

        /// <summary>
        /// Load default sustained effect configuration
        /// </summary>
        public void LoadSustainedDefaults()
        {
            Actions.Clear();
            Actions.Add(new VFXActionConfig
            {
                ActionName = "spawn",
                ActionId = 0,
                FrameCount = 5,
                EffectDuration = 0.3f,
                FPS = 15,
                Looping = false
            });
            Actions.Add(new VFXActionConfig
            {
                ActionName = "sustain",
                ActionId = 1,
                FrameCount = 16,
                EffectDuration = 1.0f,
                FPS = 15,
                Looping = true
            });
            Actions.Add(new VFXActionConfig
            {
                ActionName = "despawn",
                ActionId = 2,
                FrameCount = 5,
                EffectDuration = 0.3f,
                FPS = 15,
                Looping = false
            });
            RenderDirections = false;
        }
    }

    /// <summary>
    /// Configuration for a single VFX action/phase
    /// </summary>
    [System.Serializable]
    public class VFXActionConfig
    {
        [Tooltip("Enable this action for rendering")]
        public bool Enabled = true;

        [Header("Action Identity")]
        [Tooltip("Descriptive name (e.g., 'launch', 'travel', 'impact')")]
        public string ActionName = "action";

        [Tooltip("Action ID (0-255)")]
        [Range(0, 255)]
        public int ActionId = 0;

        [Header("Timing")]
        [Tooltip("Number of frames to capture")]
        public int FrameCount = 10;

        [Tooltip("Total duration of the effect to capture (in seconds)")]
        public float EffectDuration = 1.0f;

        [Tooltip("Target frames per second for playback")]
        public int FPS = 15;

        [Tooltip("Should this action loop seamlessly?")]
        public bool Looping = false;

        [Header("VFX Control")]
        [Tooltip("Restart VFX at the beginning of this action")]
        public bool RestartVFX = true;

        [Header("Motion Settings")]
        [Tooltip("Is this a moving effect (projectile)?")]
        public bool IsMovingEffect = false;

        [Tooltip("Camera follows the moving effect")]
        public bool CameraFollowsEffect = false;

        [Tooltip("Travel speed for moving effects (units per second)")]
        public float TravelSpeed = 10f;

        [Tooltip("Start position for moving effects")]
        public Vector3 StartPosition = Vector3.zero;

        [Tooltip("End position for moving effects")]
        public Vector3 EndPosition = new Vector3(0, 0, 10);

        /// <summary>
        /// Get the interval between frames
        /// </summary>
        public float GetFrameInterval()
        {
            if (FrameCount <= 1) return 0;
            return EffectDuration / (FrameCount - 1);
        }

        /// <summary>
        /// Get the simulation time for a specific frame
        /// </summary>
        public float GetFrameTime(int frameIndex)
        {
            if (FrameCount <= 1) return 0;
            float normalizedTime = (float)frameIndex / (FrameCount - 1);
            return normalizedTime * EffectDuration;
        }

        /// <summary>
        /// Get the position for a specific frame (for moving effects)
        /// </summary>
        public Vector3 GetFramePosition(int frameIndex)
        {
            if (!IsMovingEffect || FrameCount <= 1) return StartPosition;
            float t = (float)frameIndex / (FrameCount - 1);
            return Vector3.Lerp(StartPosition, EndPosition, t);
        }

        /// <summary>
        /// Get the total travel distance for moving effects
        /// </summary>
        public float GetTotalTravelDistance()
        {
            if (!IsMovingEffect) return 0f;
            return Vector3.Distance(StartPosition, EndPosition);
        }
    }

    #endregion

    #region BodyIdAllocator

    /// <summary>
    /// Static utility class for calculating body IDs based on race, body type, and armor class.
    /// Uses the formula from BodyIdAllocationPlan.md:
    /// BodyId = PLAYER_START + (Race × PER_RACE) + (BodyType × PER_BODY_TYPE) + PartOffset + Variant
    /// </summary>
    public static class BodyIdAllocator
    {
        // Range constants from BodyIdAllocationPlan.md
        public const int INVALID = 0;
        public const int MONSTER_START = 1;
        public const int MONSTER_END = 6000;
        public const int SPELL_START = 6001;
        public const int SPELL_END = 11006;
        public const int PLAYER_START = 11007;
        public const int PLAYER_END = 65534;
        public const int RESERVED = 65535;

        // Constants for ID calculation
        private const int PER_RACE = 13632;
        private const int PER_BODY_TYPE = 2272;
        private const int VARIANTS_PER_ARMOR_CLASS = 10;

        // Part offsets (slots per part type)
        private static readonly int[] PartOffsets =
        {
            0,      // 0: Head (100 slots)
            100,    // 1: FaceCovering (60 slots)
            160,    // 2: Hair (100 slots)
            260,    // 3: FacialHair (100 slots)
            360,    // 4: Ears (12 slots)
            372,    // 5: Shoulders (100 slots)
            472,    // 6: Torso (120 slots)
            592,    // 7: Hands (60 slots)
            652,    // 8: Legs (100 slots)
            752,    // 9: Boots (80 slots)
            832,    // 10: Belt (50 slots)
            882,    // 11: HipLeft (40 slots)
            922,    // 12: HipRight (40 slots)
            962,    // 13: BackUpper (60 slots)
            1022,   // 14: BackLower (40 slots)
            1062,   // 15: Mainhand (400 slots)
            1462,   // 16: Offhand (350 slots)
            1812,   // 17: TwoHanded (400 slots)
            2212,   // 18: Placeholder1 (30 slots)
            2242    // 19: Placeholder2 (30 slots)
        };

        private static readonly int[] PartSlots =
        {
            100, 60, 100, 100, 12, 100, 120, 60, 100, 80,
            50, 40, 40, 60, 40, 400, 350, 400, 30, 30
        };

        // Armor class variant offsets
        private static readonly int[] ArmorClassOffsets =
        {
            0,   // Naked
            10,  // Peasant
            20,  // Light
            30,  // Medium
            40,  // Heavy
            50   // Caster
        };

        /// <summary>
        /// Get the full body ID for a player part using the allocation formula.
        /// BodyId = PLAYER_START + (Race × PER_RACE) + (BodyType × PER_BODY_TYPE) + PartOffset + Variant
        /// </summary>
        public static int GetPlayerPartBodyId(Race race, BodyType bodyType, BodyPart part, int variant)
        {
            int maxVariant = PartSlots[(int)part];
            if (variant < 0 || variant >= maxVariant)
            {
                Debug.LogWarning($"Variant {variant} out of range for {part} (max: {maxVariant - 1}). Clamping.");
                variant = Mathf.Clamp(variant, 0, maxVariant - 1);
            }

            return PLAYER_START
                 + ((int)race * PER_RACE)
                 + ((int)bodyType * PER_BODY_TYPE)
                 + PartOffsets[(int)part]
                 + variant;
        }

        /// <summary>
        /// Get the body ID for a specific armor class and body part.
        /// </summary>
        public static int GetBodyIdForArmorClass(Race race, BodyType bodyType, BodyPart part, ArmorClass armorClass, int itemIndex = 0)
        {
            int variant = GetArmorClassVariant(armorClass, itemIndex);
            return GetPlayerPartBodyId(race, bodyType, part, variant);
        }

        /// <summary>
        /// Get the part offset for a body part.
        /// </summary>
        public static int GetPartOffset(BodyPart part)
        {
            return PartOffsets[(int)part];
        }

        /// <summary>
        /// Get the maximum variants for a body part.
        /// </summary>
        public static int GetMaxVariants(BodyPart part)
        {
            return PartSlots[(int)part];
        }

        /// <summary>
        /// Get the variant offset for an armor class and item index.
        /// </summary>
        public static int GetArmorClassVariant(ArmorClass armorClass, int itemIndex = 0)
        {
            return ArmorClassOffsets[(int)armorClass] + Mathf.Clamp(itemIndex, 0, VARIANTS_PER_ARMOR_CLASS - 1);
        }

        /// <summary>
        /// Check if an armor class has a specific part
        /// </summary>
        public static bool ArmorClassHasPart(ArmorClass armorClass, BodyPart part)
        {
            // Naked only has base body parts
            if (armorClass == ArmorClass.Naked)
            {
                return part == BodyPart.Head || part == BodyPart.Torso ||
                       part == BodyPart.Hands || part == BodyPart.Legs || part == BodyPart.Boots;
            }

            // All other armor classes have standard armor pieces
            return part == BodyPart.Head || part == BodyPart.Shoulders ||
                   part == BodyPart.Torso || part == BodyPart.Hands ||
                   part == BodyPart.Legs || part == BodyPart.Boots;
        }

        /// <summary>
        /// Parse body part from Unity part group name
        /// </summary>
        public static BodyPart? GroupNameToBodyPart(string groupName)
        {
            if (string.IsNullOrEmpty(groupName)) return null;

            string lower = groupName.ToLowerInvariant();

            if (lower.Contains("head") || lower.Contains("helm")) return BodyPart.Head;
            if (lower.Contains("face") && lower.Contains("cover")) return BodyPart.FaceCovering;
            if (lower.Contains("hair") && !lower.Contains("facial")) return BodyPart.Hair;
            if (lower.Contains("facial") || lower.Contains("beard")) return BodyPart.FacialHair;
            if (lower.Contains("ear")) return BodyPart.Ears;
            if (lower.Contains("shoulder") || lower.Contains("pauldron")) return BodyPart.Shoulders;
            if (lower.Contains("torso") || lower.Contains("chest")) return BodyPart.Torso;
            if (lower.Contains("hand") || lower.Contains("glove")) return BodyPart.Hands;
            if (lower.Contains("leg") || lower.Contains("pant")) return BodyPart.Legs;
            if (lower.Contains("boot") || lower.Contains("foot") || lower.Contains("feet")) return BodyPart.Boots;
            if (lower.Contains("belt") || lower.Contains("waist")) return BodyPart.Belt;
            if (lower.Contains("hipleft") || lower.Contains("hip_left")) return BodyPart.HipLeft;
            if (lower.Contains("hipright") || lower.Contains("hip_right")) return BodyPart.HipRight;
            if (lower.Contains("backupper") || lower.Contains("cape")) return BodyPart.BackUpper;
            if (lower.Contains("backlower") || lower.Contains("pack")) return BodyPart.BackLower;
            if (lower.Contains("mainhand") || lower.Contains("weapon") && !lower.Contains("two")) return BodyPart.Mainhand;
            if (lower.Contains("offhand") || lower.Contains("shield")) return BodyPart.Offhand;
            if (lower.Contains("twohanded") || lower.Contains("two_handed")) return BodyPart.TwoHanded;

            return null;
        }
    }

    #endregion
}