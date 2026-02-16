using UnityEngine;

namespace SpriteGeneration.Configuration
{
    /// <summary>
    /// Static utility class for calculating equipment item IDs.
    /// Mirrors the BodyIdAllocator structure for equipment items.
    ///
    /// ID Allocation Scheme:
    /// - Terrain Tiles:    0 - 99,999
    /// - Static Items:     100,000 - 199,999
    /// - Gumps:            300,000 - 399,999
    /// - Equipment Items:  1,000,000 - 1,054,527 (54,528 slots)
    /// </summary>
    public static class ItemIdAllocator
    {
        #region Range Constants

        /// <summary>Terrain tiles: 0 - 99,999</summary>
        public const long TERRAIN_START = 0;
        public const long TERRAIN_END = 99_999;

        /// <summary>Static items: 100,000 - 199,999</summary>
        public const long STATIC_ITEM_START = 100_000;
        public const long STATIC_ITEM_END = 199_999;

        /// <summary>Gumps (UI graphics): 300,000 - 399,999</summary>
        public const long GUMP_START = 300_000;
        public const long GUMP_END = 399_999;

        /// <summary>Equipment items: 1,000,000 - 1,054,527</summary>
        public const long EQUIPMENT_START = 1_000_000;
        public const long EQUIPMENT_END = 1_054_527;

        /// <summary>Body ID range (for reference)</summary>
        public const int BODY_ID_PLAYER_START = 11007;

        #endregion

        #region Equipment Allocation Constants

        // Equipment allocation mirrors BodyIdAllocator structure
        private const int PER_RACE = 13632;
        private const int PER_BODY_TYPE = 2272;
        private const int VARIANTS_PER_ARMOR_CLASS = 10;

        // Part offsets (same as BodyIdAllocator)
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

        // Slot counts per part
        private static readonly int[] PartSlots =
        {
            100, 60, 100, 100, 12, 100, 120, 60, 100, 80,
            50, 40, 40, 60, 40, 400, 350, 400, 30, 30
        };

        #endregion

        #region Equipment ID Calculation

        /// <summary>
        /// Get equipment item ID for a specific race, body type, part, and variant.
        /// </summary>
        public static long GetEquipmentItemId(Race race, BodyType bodyType, BodyPart part, int variant)
        {
            int maxVariant = PartSlots[(int)part];
            if (variant < 0 || variant >= maxVariant)
            {
                Debug.LogError($"Variant {variant} out of range for {part} (max: {maxVariant - 1})");
                variant = Mathf.Clamp(variant, 0, maxVariant - 1);
            }

            return EQUIPMENT_START
                 + ((int)race * PER_RACE)
                 + ((int)bodyType * PER_BODY_TYPE)
                 + PartOffsets[(int)part]
                 + variant;
        }

        /// <summary>
        /// Get equipment item ID for an armor class configuration.
        /// </summary>
        public static long GetArmorClassEquipmentId(ArmorClass armorClass, Race race, BodyType bodyType,
                                                     BodyPart part, int itemIndex = 0)
        {
            int variant = BodyIdAllocator.GetArmorClassVariant(armorClass, itemIndex);
            return GetEquipmentItemId(race, bodyType, part, variant);
        }

        /// <summary>
        /// Convert a Body ID to its corresponding Equipment Item ID.
        /// </summary>
        public static long BodyIdToEquipmentId(int bodyId)
        {
            if (bodyId < BODY_ID_PLAYER_START)
            {
                Debug.LogWarning($"Body ID {bodyId} is below player range ({BODY_ID_PLAYER_START})");
                return EQUIPMENT_START;
            }

            return (bodyId - BODY_ID_PLAYER_START) + EQUIPMENT_START;
        }

        /// <summary>
        /// Convert an Equipment Item ID to its corresponding Body ID.
        /// </summary>
        public static int EquipmentIdToBodyId(long equipmentId)
        {
            if (equipmentId < EQUIPMENT_START || equipmentId > EQUIPMENT_END)
            {
                Debug.LogWarning($"Equipment ID {equipmentId} is outside valid range ({EQUIPMENT_START}-{EQUIPMENT_END})");
                return BODY_ID_PLAYER_START;
            }

            return (int)(equipmentId - EQUIPMENT_START + BODY_ID_PLAYER_START);
        }

        #endregion

        #region Validation

        /// <summary>
        /// Check if an ID is in the terrain range.
        /// </summary>
        public static bool IsTerrainId(long id) => id >= TERRAIN_START && id <= TERRAIN_END;

        /// <summary>
        /// Check if an ID is in the static item range.
        /// </summary>
        public static bool IsStaticItemId(long id) => id >= STATIC_ITEM_START && id <= STATIC_ITEM_END;

        /// <summary>
        /// Check if an ID is in the gump range.
        /// </summary>
        public static bool IsGumpId(long id) => id >= GUMP_START && id <= GUMP_END;

        /// <summary>
        /// Check if an ID is in the equipment range.
        /// </summary>
        public static bool IsEquipmentId(long id) => id >= EQUIPMENT_START && id <= EQUIPMENT_END;

        /// <summary>
        /// Get the maximum variants available for a body part.
        /// </summary>
        public static int GetMaxVariants(BodyPart part) => PartSlots[(int)part];

        /// <summary>
        /// Get the part offset for a body part.
        /// </summary>
        public static int GetPartOffset(BodyPart part) => PartOffsets[(int)part];

        #endregion

        #region Utility Methods

        /// <summary>
        /// Get a formatted hex string for an equipment ID.
        /// </summary>
        public static string ToHexString(long equipmentId) => $"0x{equipmentId:X}";

        /// <summary>
        /// Parse body part from Unity part group name.
        /// </summary>
        public static BodyPart? GroupNameToBodyPart(string groupName)
        {
            return BodyIdAllocator.GroupNameToBodyPart(groupName);
        }

        /// <summary>
        /// Get a summary of the equipment ID that will be generated for current settings.
        /// </summary>
        public static string GetEquipmentIdSummary(ArmorClass armorClass, Race race, BodyType bodyType, int itemIndex)
        {
            var summary = new System.Text.StringBuilder();
            summary.AppendLine($"Equipment IDs for {armorClass} {race} {bodyType} (item {itemIndex}):");
            summary.AppendLine("---");

            BodyPart[] mainParts = {
                BodyPart.Head, BodyPart.Shoulders, BodyPart.Torso,
                BodyPart.Hands, BodyPart.Legs, BodyPart.Boots
            };

            foreach (var part in mainParts)
            {
                if (BodyIdAllocator.ArmorClassHasPart(armorClass, part))
                {
                    long equipId = GetArmorClassEquipmentId(armorClass, race, bodyType, part, itemIndex);
                    int bodyId = EquipmentIdToBodyId(equipId);
                    summary.AppendLine($"{part}: {equipId} (0x{equipId:X}) -> Body {bodyId}");
                }
                else
                {
                    summary.AppendLine($"{part}: (not applicable for {armorClass})");
                }
            }

            return summary.ToString();
        }

        #endregion
    }
}
