using UnityEngine;
using System.Collections.Generic;
using SpriteGeneration.Configuration;
using SpriteGeneration.Core;

namespace SpriteGeneration.Processing
{
    /// <summary>
    /// Generates metadata JSON files for sprites
    /// </summary>
    public class MetadataGenerator : MonoBehaviour
    {
        private SpriteGenConfig config;

        /// <summary>
        /// Initialize the metadata generator
        /// </summary>
        public void Initialize(SpriteGenConfig spriteConfig)
        {
            config = spriteConfig;
        }

        /// <summary>
        /// Generate metadata for a single frame
        /// </summary>
        public FrameMetadata GenerateFrameMetadata(Texture2D frame, string bodyID, string groupName,
            Direction direction, int frameIndex, AnimationConfig animConfig, int feetBottomOffset = 0)
        {
            FrameMetadata metadata = new FrameMetadata();

            // Basic info
            metadata.bodyID = bodyID;
            metadata.groupName = groupName;
            metadata.animationName = animConfig.AnimationName;
            metadata.direction = direction.ToString();
            metadata.frameIndex = frameIndex;

            // Calculate center point
            if (frame != null)
            {
                metadata.width = frame.width;
                metadata.height = frame.height;

                // Center point for character sprites:
                // X: horizontal center of sprite
                // Y: negative offset compensates for padding below the feet in the body-wide crop.
                //    The body-wide bounding box includes all poses (lunges, etc.) so the idle feet
                //    may not be at the very bottom. Client does: y -= height + centerY
                //    Negative centerY reduces the subtraction, pushing the sprite down to anchor feet.
                metadata.centerX = frame.width / 2;
                metadata.centerY = -feetBottomOffset;
            }

            // Add tile data for equipment parts
            if (bodyID != "400") // Not complete character
            {
                metadata.tileData = GenerateTileData(bodyID, groupName);
                metadata.graphicIds = GetGraphicIds(bodyID, groupName);
            }

            return metadata;
        }

        /// <summary>
        /// Generate tile data for equipment
        /// </summary>
        private TileData GenerateTileData(string bodyID, string groupName)
        {
            TileData tileData = new TileData();

            // Set equipment slot based on group name
            switch (groupName.ToLower())
            {
                case "head":
                    tileData.slot = "Head";
                    tileData.layer = 10;
                    break;
                case "chest":
                    tileData.slot = "Chest";
                    tileData.layer = 8;
                    break;
                case "gloves":
                    tileData.slot = "Gloves";
                    tileData.layer = 7;
                    break;
                case "legs":
                    tileData.slot = "Legs";
                    tileData.layer = 6;
                    break;
                case "boots":
                    tileData.slot = "Boots";
                    tileData.layer = 5;
                    break;
                case "shoulders":
                    tileData.slot = "Shoulders";
                    tileData.layer = 9;
                    break;
                case "hair":
                    tileData.slot = "Hair";
                    tileData.layer = 11;
                    break;
                case "facialhair":
                    tileData.slot = "FacialHair";
                    tileData.layer = 11;
                    break;
                case "back":
                    tileData.slot = "Back";
                    tileData.layer = 4;
                    break;
                default:
                    tileData.slot = "Unknown";
                    tileData.layer = 0;
                    break;
            }

            // Set properties based on body ID
            tileData.isEquipment = !IsNakedBodyID(bodyID);
            tileData.isDyeable = IsDyeable(bodyID);
            tileData.weight = GetItemWeight(bodyID);
            tileData.durability = GetItemDurability(bodyID);

            return tileData;
        }

        /// <summary>
        /// Get graphic IDs for different animation states
        /// </summary>
        private GraphicIds GetGraphicIds(string bodyID, string groupName)
        {
            GraphicIds ids = new GraphicIds();

            int baseID = int.Parse(bodyID);

            // Generate related graphic IDs
            ids.standing = baseID;
            ids.walking = baseID + 1;
            ids.running = baseID + 2;
            ids.combat = baseID + 3;
            ids.mounted = baseID + 10; // Offset for mounted versions

            return ids;
        }

        /// <summary>
        /// Check if body ID represents naked body part
        /// </summary>
        private bool IsNakedBodyID(string bodyID)
        {
            int id = int.Parse(bodyID);
            return id >= 400 && id <= 409;
        }

        /// <summary>
        /// Check if item is dyeable
        /// </summary>
        private bool IsDyeable(string bodyID)
        {
            // Most cloth and leather items are dyeable
            int id = int.Parse(bodyID);
            return id >= 500 && id <= 600;
        }

        /// <summary>
        /// Get item weight based on type
        /// </summary>
        private int GetItemWeight(string bodyID)
        {
            // Placeholder weight calculation
            int id = int.Parse(bodyID);

            if (id >= 400 && id <= 409)
                return 0; // Naked parts have no weight

            if (id >= 500 && id <= 550)
                return 3; // Light armor

            if (id >= 551 && id <= 600)
                return 5; // Medium armor

            return 7; // Heavy armor
        }

        /// <summary>
        /// Get item durability
        /// </summary>
        private int GetItemDurability(string bodyID)
        {
            // Placeholder durability
            int id = int.Parse(bodyID);

            if (id >= 400 && id <= 409)
                return -1; // Naked parts have no durability

            if (id >= 500 && id <= 550)
                return 30; // Light armor durability

            if (id >= 551 && id <= 600)
                return 50; // Medium armor durability

            return 75; // Heavy armor durability
        }

        /// <summary>
        /// Generate batch metadata for all frames in an animation
        /// </summary>
        public AnimationMetadata GenerateAnimationMetadata(string bodyID, string groupName,
            string animationName, int totalFrames)
        {
            AnimationMetadata animMeta = new AnimationMetadata();

            animMeta.bodyID = bodyID;
            animMeta.groupName = groupName;
            animMeta.animationName = animationName;
            animMeta.totalFrames = totalFrames;
            animMeta.frameRate = 10; // Standard UO frame rate
            animMeta.looping = true;

            // Add direction info
            animMeta.directions = new List<string>();
            foreach (Direction dir in System.Enum.GetValues(typeof(Direction)))
            {
                animMeta.directions.Add(dir.ToString());
            }

            return animMeta;
        }
    }

    /// <summary>
    /// Frame metadata structure
    /// </summary>
    [System.Serializable]
    public class FrameMetadata
    {
        public string bodyID;
        public string groupName;
        public string animationName;
        public string direction;
        public int frameIndex;
        public int width;
        public int height;
        public int centerX;
        public int centerY;
        public TileData tileData;
        public GraphicIds graphicIds;
    }

    /// <summary>
    /// Tile data for UO client
    /// </summary>
    [System.Serializable]
    public class TileData
    {
        public string slot;
        public int layer;
        public bool isEquipment;
        public bool isDyeable;
        public int weight;
        public int durability;
    }

    /// <summary>
    /// Graphic IDs for different animation states
    /// </summary>
    [System.Serializable]
    public class GraphicIds
    {
        public int standing;
        public int walking;
        public int running;
        public int combat;
        public int mounted;
    }

    /// <summary>
    /// Animation metadata structure
    /// </summary>
    [System.Serializable]
    public class AnimationMetadata
    {
        public string bodyID;
        public string groupName;
        public string animationName;
        public int totalFrames;
        public int frameRate;
        public bool looping;
        public List<string> directions;
    }
}