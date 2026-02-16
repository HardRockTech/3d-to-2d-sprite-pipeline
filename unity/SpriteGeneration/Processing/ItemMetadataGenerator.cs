using UnityEngine;
using System.Collections.Generic;
using System.IO;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.Processing
{
    /// <summary>
    /// Generates JSON metadata for equipment items.
    /// Output format matches existing static item JSON structure.
    /// </summary>
    public class ItemMetadataGenerator : MonoBehaviour
    {
        /// <summary>
        /// Generate metadata for an equipment item.
        /// </summary>
        public ItemMetadata GenerateItemMetadata(
            string partGroupName,
            long itemId,
            int bodyId,
            PartGroupItemConfig partConfig,
            int width,
            int height,
            ArmorClass armorClass,
            Race race,
            BodyType bodyType,
            int itemIndex,
            string weaponNameOverride = null)
        {
            // Generate descriptive name
            string itemName = !string.IsNullOrEmpty(weaponNameOverride)
                ? weaponNameOverride
                : GenerateItemName(partGroupName, armorClass, race, bodyType, itemIndex);

            var metadata = new ItemMetadata
            {
                name = itemName,
                itemId = $"0x{itemId:X}",
                offsetX = 0,
                offsetY = 0,
                weight = partConfig.DefaultWeight,
                height = partConfig.DefaultHeight,
                lightIndex = 0,
                animID = bodyId,  // Links to animation body ID
                hue = 0,
                layer = partConfig.Layer,
                count = 1,
                type = "EquipmentItem",
                description = $"{armorClass} {partGroupName} for {race} {bodyType}"
            };

            // Build flags array
            metadata.flags = new List<string> { "ArtUsed" };
            if (partConfig.IsArmor) metadata.flags.Add("Armor");
            if (partConfig.IsWeapon) metadata.flags.Add("Weapon");
            metadata.flags.Add("Wearable");

            // Build properties object with all fields
            metadata.properties = CreateDefaultProperties();
            metadata.properties.artUsed = true;
            metadata.properties.armor = partConfig.IsArmor;
            metadata.properties.weapon = partConfig.IsWeapon;
            metadata.properties.wearable = true;

            return metadata;
        }

        /// <summary>
        /// Generate a descriptive item name.
        /// </summary>
        private string GenerateItemName(string partGroupName, ArmorClass armorClass,
                                         Race race, BodyType bodyType, int itemIndex)
        {
            // Map part group names to more readable item names
            string partName = partGroupName switch
            {
                "Head" => "Helm",
                "Chest" => "Chestplate",
                "Gloves" => "Gauntlets",
                "Legs" => "Leggings",
                "Boots" => "Boots",
                "Shoulders" => "Pauldrons",
                "Belt" => "Belt",
                "Back" => "Cloak",
                "BackUpper" => "Cape",
                "BackLower" => "Pack",
                "Mainhand" => "Weapon",
                "Offhand" => "Shield",
                "TwoHanded" => "Two-Handed Weapon",
                _ => partGroupName
            };

            // Build name based on armor class
            string armorPrefix = armorClass switch
            {
                ArmorClass.Naked => "Base",
                ArmorClass.Peasant => "Cloth",
                ArmorClass.Light => "Leather",
                ArmorClass.Medium => "Chain",
                ArmorClass.Heavy => "Plate",
                ArmorClass.Caster => "Mystic",
                _ => armorClass.ToString()
            };

            // Include variation if not zero
            if (itemIndex > 0)
            {
                return $"{armorPrefix} {partName} {itemIndex + 1}";
            }

            return $"{armorPrefix} {partName}";
        }

        /// <summary>
        /// Create properties object with all default values.
        /// </summary>
        private ItemProperties CreateDefaultProperties()
        {
            return new ItemProperties
            {
                // All false by default, specific ones set by caller
                artUsed = false,
                armor = false,
                weapon = false,
                wearable = false,
                foliage = false,
                noShadow = false,
                surface = false,
                bridge = false,
                wall = false,
                roof = false,
                transparent = false,
                translucent = false,
                damaging = false,
                window = false,
                noShoot = false,
                articleA = false,
                articleAn = false,
                articleThe = false,
                generic = false,
                map = false,
                container = false,
                lightSource = false,
                animation = false,
                noDiagonal = false,
                door = false,
                stairBack = false,
                stairRight = false,
                alphaBlend = false,
                useNewArt = false,
                pixelBleed = false,
                playAnimOnce = false,
                multiMovable = false,
                hoverOver = false,
                partialHue = false,
                background = false,
                noHouse = false,
                wet = false,
                impassable = false,
                unknown1 = false
            };
        }

        /// <summary>
        /// Save item metadata to a JSON file.
        /// </summary>
        public void SaveItemMetadata(ItemMetadata metadata, string outputPath)
        {
            string json = JsonUtility.ToJson(metadata, true);

            // Ensure directory exists
            string directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(outputPath, json);
        }

        /// <summary>
        /// Generate the output directory path for an item.
        /// </summary>
        public string GetItemOutputDirectory(string basePath, long itemId)
        {
            return Path.Combine(basePath, $"item_{itemId}");
        }

        /// <summary>
        /// Generate the full output path for item metadata JSON.
        /// </summary>
        public string GetItemMetadataPath(string basePath, long itemId, string itemName)
        {
            string directory = GetItemOutputDirectory(basePath, itemId);
            string safeName = itemName.Replace(" ", "_");
            return Path.Combine(directory, $"{safeName}.json");
        }

        /// <summary>
        /// Generate the full output path for item TIFF.
        /// </summary>
        public string GetItemTiffPath(string basePath, long itemId, string itemName)
        {
            string directory = GetItemOutputDirectory(basePath, itemId);
            string safeName = itemName.Replace(" ", "_");
            return Path.Combine(directory, $"{safeName}.tiff");
        }

        /// <summary>
        /// Generate the full output path for item PNG.
        /// </summary>
        public string GetItemPngPath(string basePath, long itemId, string itemName)
        {
            string directory = GetItemOutputDirectory(basePath, itemId);
            string safeName = itemName.Replace(" ", "_");
            return Path.Combine(directory, $"{safeName}.png");
        }
    }

    #region Metadata Data Classes

    /// <summary>
    /// Item metadata structure matching existing JSON format.
    /// </summary>
    [System.Serializable]
    public class ItemMetadata
    {
        public List<string> flags;
        public string name;
        public string itemId;
        public int offsetX;
        public int offsetY;
        public int weight;
        public int height;
        public int lightIndex;
        public int animID;
        public int hue;
        public int layer;
        public int count;
        public ItemProperties properties;
        public string type;
        public string description;
    }

    /// <summary>
    /// Item properties matching existing JSON format.
    /// </summary>
    [System.Serializable]
    public class ItemProperties
    {
        // Core properties
        public bool artUsed;
        public bool armor;
        public bool weapon;
        public bool wearable;

        // Terrain/Surface
        public bool foliage;
        public bool noShadow;
        public bool surface;
        public bool bridge;
        public bool wall;
        public bool roof;

        // Visual
        public bool transparent;
        public bool translucent;
        public bool alphaBlend;
        public bool useNewArt;
        public bool pixelBleed;
        public bool partialHue;

        // Interaction
        public bool damaging;
        public bool window;
        public bool noShoot;
        public bool impassable;
        public bool door;
        public bool stairBack;
        public bool stairRight;
        public bool container;
        public bool hoverOver;
        public bool multiMovable;

        // Grammar
        public bool articleA;
        public bool articleAn;
        public bool articleThe;

        // Misc
        public bool generic;
        public bool map;
        public bool lightSource;
        public bool animation;
        public bool noDiagonal;
        public bool playAnimOnce;
        public bool background;
        public bool noHouse;
        public bool wet;
        public bool unknown1;
    }

    #endregion
}
