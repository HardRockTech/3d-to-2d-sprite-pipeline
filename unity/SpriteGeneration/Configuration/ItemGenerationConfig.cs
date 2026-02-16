using UnityEngine;
using System.Collections.Generic;
using System.IO;

namespace SpriteGeneration.Configuration
{
    /// <summary>
    /// Configuration for generating equipment item sprites alongside animations.
    /// Each PartGroup gets one item rendered in isolation (T-Pose).
    /// </summary>
    [System.Serializable]
    public class ItemGenerationConfig
    {
        [Header("Enable/Disable")]
        [Tooltip("Generate equipment item sprites alongside animations")]
        public bool GenerateItems = true;

        [Header("Output Settings")]
        [Tooltip("Output path for item files (relative to Arena root, e.g., Art/Source/Items)")]
        public string ItemOutputPath = "Art/Source/Items";

        /// <summary>
        /// Get the resolved absolute path for item output.
        /// </summary>
        public string GetResolvedItemOutputPath()
        {
            // If already absolute, return as-is
            if (Path.IsPathRooted(ItemOutputPath))
            {
                return ItemOutputPath;
            }
            // Otherwise resolve relative to Arena root
            return PortablePaths.GetAbsolutePath(ItemOutputPath);
        }

        [Header("Render Settings")]
        [Tooltip("Animation clip to use for item rendering (T-Pose recommended)")]
        public AnimationClip ItemPoseClip;

        [Tooltip("Fallback pose clip name if ItemPoseClip is not assigned")]
        public string ItemPoseClipName = "T-Pose";

        [Tooltip("Normalized time in clip for item pose (0 = start)")]
        [Range(0f, 1f)]
        public float ItemPoseTime = 0f;

        [Tooltip("Direction to render item (0 = South, typically best for inventory icons)")]
        [Range(0, 7)]
        public int ItemRenderDirection = 0;

        [Header("Part Group Configurations")]
        [Tooltip("Configuration for each part group's item generation")]
        public List<PartGroupItemConfig> PartConfigs = new List<PartGroupItemConfig>();

        /// <summary>
        /// Load default configurations for standard equipment parts.
        /// </summary>
        public void LoadDefaults()
        {
            PartConfigs = new List<PartGroupItemConfig>
            {
                // Main armor pieces
                new PartGroupItemConfig { GroupName = "Head", Layer = 6, IsArmor = true, DefaultWeight = 5 },
                new PartGroupItemConfig { GroupName = "Shoulders", Layer = 8, IsArmor = true, DefaultWeight = 5 },
                new PartGroupItemConfig { GroupName = "Chest", Layer = 5, IsArmor = true, DefaultWeight = 10 },
                new PartGroupItemConfig { GroupName = "Gloves", Layer = 7, IsArmor = true, DefaultWeight = 2 },
                new PartGroupItemConfig { GroupName = "Legs", Layer = 4, IsArmor = true, DefaultWeight = 6 },
                new PartGroupItemConfig { GroupName = "Boots", Layer = 3, IsArmor = true, DefaultWeight = 3 },

                // Accessories
                new PartGroupItemConfig { GroupName = "Belt", Layer = 10, IsArmor = false, DefaultWeight = 1 },
                new PartGroupItemConfig { GroupName = "Back", Layer = 20, IsArmor = false, DefaultWeight = 1 },

                // Cosmetic
                new PartGroupItemConfig { GroupName = "Hair", Layer = 11, IsArmor = false, DefaultWeight = 0 },
                new PartGroupItemConfig { GroupName = "FacialHair", Layer = 16, IsArmor = false, DefaultWeight = 0 },
                new PartGroupItemConfig { GroupName = "FaceCovering", Layer = 6, IsArmor = false, DefaultWeight = 1 },
                new PartGroupItemConfig { GroupName = "Ears", Layer = 17, IsArmor = false, DefaultWeight = 0 },

                // Hip attachments
                new PartGroupItemConfig { GroupName = "HipLeft", Layer = 21, IsArmor = false, DefaultWeight = 1 },
                new PartGroupItemConfig { GroupName = "HipRight", Layer = 22, IsArmor = false, DefaultWeight = 1 },

                // Back slots
                new PartGroupItemConfig { GroupName = "BackUpper", Layer = 20, IsArmor = false, DefaultWeight = 2 },
                new PartGroupItemConfig { GroupName = "BackLower", Layer = 23, IsArmor = false, DefaultWeight = 2 },

                // Weapons
                new PartGroupItemConfig { GroupName = "Mainhand", Layer = 1, IsWeapon = true, DefaultWeight = 4 },
                new PartGroupItemConfig { GroupName = "Offhand", Layer = 2, IsWeapon = false, DefaultWeight = 3 },
                new PartGroupItemConfig { GroupName = "TwoHanded", Layer = 1, IsWeapon = true, DefaultWeight = 8 },
            };
        }

        /// <summary>
        /// Get configuration for a specific part group.
        /// </summary>
        public PartGroupItemConfig GetConfigForGroup(string groupName)
        {
            foreach (var config in PartConfigs)
            {
                if (config.GroupName.Equals(groupName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return config;
                }
            }
            return null;
        }

        /// <summary>
        /// Validate the configuration.
        /// </summary>
        public bool Validate(out string errorMessage)
        {
            if (GenerateItems && string.IsNullOrEmpty(ItemOutputPath))
            {
                errorMessage = "Item output path is required when GenerateItems is enabled.";
                return false;
            }

            if (GenerateItems && PartConfigs.Count == 0)
            {
                errorMessage = "No part group configurations defined. Click 'Load Defaults' to initialize.";
                return false;
            }

            errorMessage = null;
            return true;
        }
    }

    /// <summary>
    /// Configuration for a single part group's item generation.
    /// </summary>
    [System.Serializable]
    public class PartGroupItemConfig
    {
        [Tooltip("Name of the part group (must match Unity hierarchy)")]
        public string GroupName;

        [Tooltip("Equipment layer for this item (determines wear slot)")]
        [Range(0, 30)]
        public int Layer;

        [Tooltip("Is this an armor piece?")]
        public bool IsArmor = false;

        [Tooltip("Is this a weapon?")]
        public bool IsWeapon = false;

        [Tooltip("Default weight in stones")]
        [Range(0, 255)]
        public int DefaultWeight = 1;

        [Tooltip("Visual height for Z-ordering")]
        [Range(0, 255)]
        public int DefaultHeight = 0;

        [Tooltip("Enable item generation for this part")]
        public bool Enabled = true;

        /// <summary>
        /// Get the flags array for this item type.
        /// </summary>
        public string[] GetFlags()
        {
            var flags = new List<string> { "ArtUsed", "Wearable" };

            if (IsArmor) flags.Add("Armor");
            if (IsWeapon) flags.Add("Weapon");

            return flags.ToArray();
        }
    }

    /// <summary>
    /// Equipment layer constants (UO-style).
    /// </summary>
    public static class EquipmentLayer
    {
        public const int Invalid = 0;
        public const int OneHanded = 1;
        public const int TwoHanded = 2;
        public const int Shoes = 3;
        public const int Pants = 4;
        public const int Shirt = 5;
        public const int Helm = 6;
        public const int Gloves = 7;
        public const int Ring = 8;
        public const int Talisman = 9;
        public const int Neck = 10;
        public const int Hair = 11;
        public const int Waist = 12;
        public const int InnerTorso = 13;
        public const int Bracelet = 14;
        public const int FacialHair = 16;
        public const int MiddleTorso = 17;
        public const int Earrings = 18;
        public const int Arms = 19;
        public const int Cloak = 20;
        public const int Backpack = 21;
        public const int OuterTorso = 22;
        public const int OuterLegs = 23;
        public const int InnerLegs = 24;
        public const int Mount = 25;
        public const int ShopBuy = 26;
        public const int ShopResale = 27;
        public const int ShopSell = 28;
        public const int Bank = 29;
    }
}
