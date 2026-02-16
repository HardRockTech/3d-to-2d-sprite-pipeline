using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;

namespace SpriteGeneration.Editor
{
    /// <summary>
    /// Utility class for automatically allocating IDs for static items, terrain tiles, etc.
    /// Scans output directories to find used IDs and allocates the next available.
    ///
    /// ID Allocation Scheme:
    /// - Terrain Tiles:    0 - 99,999
    /// - Static Items:     100,000 - 199,999
    /// - Gumps:            300,000 - 399,999
    /// - Equipment Items:  1,000,000 - 1,054,527
    /// </summary>
    public static class IdAutoAllocator
    {
        #region Range Constants

        public const int TERRAIN_START = 0;
        public const int TERRAIN_END = 99999;

        public const int STATIC_ITEM_START = 100000;
        public const int STATIC_ITEM_END = 199999;

        public const int GUMP_START = 300000;
        public const int GUMP_END = 399999;

        public const int EQUIPMENT_START = 1000000;
        public const int EQUIPMENT_END = 1054527;

        #endregion

        #region Path Resolution

        /// <summary>
        /// Get the Art/Source path relative to the project.
        /// Works regardless of where the project is located.
        /// </summary>
        public static string GetArtSourcePath()
        {
            // Navigate from Assets folder (E:\Arena\Art\Sprite Generation\Assets) up to Arena root
            // Then down to Art/Source
            string assetsPath = Application.dataPath; // Returns .../Art/Sprite Generation/Assets
            string projectRoot = Path.GetFullPath(Path.Combine(assetsPath, "../../..")); // Go up 3 levels to Arena
            return Path.Combine(projectRoot, "Art", "Source");
        }

        /// <summary>
        /// Get the Items output path.
        /// </summary>
        public static string GetItemsPath()
        {
            return Path.Combine(GetArtSourcePath(), "Items");
        }

        /// <summary>
        /// Get the BuildingPieces output path.
        /// </summary>
        public static string GetBuildingPiecesPath()
        {
            return Path.Combine(GetArtSourcePath(), "BuildingPieces");
        }

        /// <summary>
        /// Get the Terrain output path.
        /// </summary>
        public static string GetTerrainPath()
        {
            return Path.Combine(GetArtSourcePath(), "Terrain");
        }

        #endregion

        #region Public API - Static Items

        /// <summary>
        /// Get the next available static item ID by scanning the Items and BuildingPieces folders.
        /// Handles both regular item_X folders and animated_item_X folders with nested items.
        /// </summary>
        /// <param name="reserveCount">Number of consecutive IDs to reserve (for sliced items)</param>
        /// <param name="startFrom">Optional custom start position (for test mode)</param>
        /// <returns>The next available ID in the static item range, or -1 if exhausted</returns>
        public static int GetNextStaticItemId(int reserveCount = 1, int startFrom = -1)
        {
            var usedIds = GetAllUsedStaticItemIds();
            int start = (startFrom >= STATIC_ITEM_START && startFrom <= STATIC_ITEM_END) ? startFrom : STATIC_ITEM_START;
            return FindNextAvailableId(usedIds, start, STATIC_ITEM_END, reserveCount);
        }

        // Test mode constant
        public const int TEST_MODE_START = 170000;

        /// <summary>
        /// Get all used static item IDs from Items and BuildingPieces folders.
        /// </summary>
        public static HashSet<int> GetAllUsedStaticItemIds()
        {
            var usedIds = new HashSet<int>();

            // Scan Items folder (includes animated_item_X)
            string itemsPath = GetItemsPath();
            if (Directory.Exists(itemsPath))
            {
                ScanItemsFolder(itemsPath, usedIds);
            }

            // Scan BuildingPieces folder (each material subfolder)
            string buildingsPath = GetBuildingPiecesPath();
            if (Directory.Exists(buildingsPath))
            {
                foreach (var materialDir in Directory.GetDirectories(buildingsPath))
                {
                    ScanForItemFolders(materialDir, usedIds);
                }
            }

            return usedIds;
        }

        /// <summary>
        /// Check if a static item ID is already in use.
        /// </summary>
        public static bool IsStaticItemIdUsed(int id)
        {
            return GetAllUsedStaticItemIds().Contains(id);
        }

        /// <summary>
        /// Check if a static item ID is within the valid range.
        /// </summary>
        public static bool IsValidStaticItemId(int id)
        {
            return id >= STATIC_ITEM_START && id <= STATIC_ITEM_END;
        }

        /// <summary>
        /// Validate a static item ID and return any warnings.
        /// </summary>
        public static (bool isValid, string warning) ValidateStaticItemId(int id, int reserveCount = 1)
        {
            if (id < STATIC_ITEM_START || id > STATIC_ITEM_END)
            {
                return (false, $"ID {id} is outside the valid static item range ({STATIC_ITEM_START:N0} - {STATIC_ITEM_END:N0})");
            }

            var usedIds = GetAllUsedStaticItemIds();

            // Check if any of the IDs we need are already used
            for (int i = 0; i < reserveCount; i++)
            {
                if (usedIds.Contains(id + i))
                {
                    if (reserveCount == 1)
                    {
                        return (false, $"ID {id} is already in use");
                    }
                    else
                    {
                        return (false, $"ID {id + i} (in range {id}-{id + reserveCount - 1}) is already in use");
                    }
                }
            }

            return (true, null);
        }

        #endregion

        #region Public API - Terrain Tiles

        // Test mode constant for terrain
        public const int TERRAIN_TEST_MODE_START = 70000;

        /// <summary>
        /// Get the next available terrain tile ID.
        /// </summary>
        /// <param name="reserveCount">Number of consecutive IDs to reserve</param>
        /// <param name="startFrom">Optional custom start position (for test mode)</param>
        public static int GetNextTerrainTileId(int reserveCount = 1, int startFrom = -1)
        {
            var usedIds = GetAllUsedTerrainTileIds();
            int start = (startFrom >= TERRAIN_START && startFrom <= TERRAIN_END) ? startFrom : TERRAIN_START;
            return FindNextAvailableId(usedIds, start, TERRAIN_END, reserveCount);
        }

        /// <summary>
        /// Get all used terrain tile IDs.
        /// </summary>
        public static HashSet<int> GetAllUsedTerrainTileIds()
        {
            var usedIds = new HashSet<int>();
            string terrainPath = GetTerrainPath();

            if (Directory.Exists(terrainPath))
            {
                ScanForTileFolders(terrainPath, usedIds);
            }

            return usedIds;
        }

        /// <summary>
        /// Validate a terrain tile ID and return any warnings.
        /// </summary>
        public static (bool isValid, string warning) ValidateTerrainTileId(int id, int reserveCount = 1)
        {
            if (id < TERRAIN_START || id > TERRAIN_END)
            {
                return (false, $"ID {id} is outside the valid terrain tile range ({TERRAIN_START:N0} - {TERRAIN_END:N0})");
            }

            var usedIds = GetAllUsedTerrainTileIds();

            for (int i = 0; i < reserveCount; i++)
            {
                if (usedIds.Contains(id + i))
                {
                    if (reserveCount == 1)
                    {
                        return (false, $"Tile ID {id} is already in use");
                    }
                    else
                    {
                        return (false, $"Tile ID {id + i} (in range {id}-{id + reserveCount - 1}) is already in use");
                    }
                }
            }

            return (true, null);
        }

        #endregion

        #region Scanning Methods

        /// <summary>
        /// Scan the Items folder, handling both item_X and animated_item_X structures.
        /// </summary>
        private static void ScanItemsFolder(string itemsPath, HashSet<int> usedIds)
        {
            var itemPattern = new Regex(@"^item_(\d+)$", RegexOptions.IgnoreCase);
            var animatedPattern = new Regex(@"^animated_item_(\d+)$", RegexOptions.IgnoreCase);

            foreach (var dir in Directory.GetDirectories(itemsPath))
            {
                var dirName = Path.GetFileName(dir);

                // Check for regular item_X folders
                var itemMatch = itemPattern.Match(dirName);
                if (itemMatch.Success && int.TryParse(itemMatch.Groups[1].Value, out int itemId))
                {
                    usedIds.Add(itemId);
                    continue;
                }

                // Check for animated_item_X folders
                var animatedMatch = animatedPattern.Match(dirName);
                if (animatedMatch.Success)
                {
                    // Scan inside animated_item folder for nested item_X folders
                    foreach (var nestedDir in Directory.GetDirectories(dir))
                    {
                        var nestedName = Path.GetFileName(nestedDir);
                        var nestedMatch = itemPattern.Match(nestedName);
                        if (nestedMatch.Success && int.TryParse(nestedMatch.Groups[1].Value, out int nestedId))
                        {
                            usedIds.Add(nestedId);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Scan a directory for item_X folders (used for BuildingPieces subdirectories).
        /// </summary>
        private static void ScanForItemFolders(string path, HashSet<int> usedIds)
        {
            var pattern = new Regex(@"^item_(\d+)$", RegexOptions.IgnoreCase);

            foreach (var dir in Directory.GetDirectories(path))
            {
                var dirName = Path.GetFileName(dir);
                var match = pattern.Match(dirName);
                if (match.Success && int.TryParse(match.Groups[1].Value, out int id))
                {
                    usedIds.Add(id);
                }
            }
        }

        /// <summary>
        /// Scan a directory for tile_X folders.
        /// </summary>
        private static void ScanForTileFolders(string path, HashSet<int> usedIds)
        {
            var pattern = new Regex(@"^tile_(\d+)$", RegexOptions.IgnoreCase);

            foreach (var dir in Directory.GetDirectories(path))
            {
                var dirName = Path.GetFileName(dir);
                var match = pattern.Match(dirName);
                if (match.Success && int.TryParse(match.Groups[1].Value, out int id))
                {
                    usedIds.Add(id);
                }
            }
        }

        /// <summary>
        /// Find the next available ID in a range that can fit reserveCount consecutive IDs.
        /// </summary>
        private static int FindNextAvailableId(HashSet<int> usedIds, int rangeStart, int rangeEnd, int reserveCount)
        {
            for (int id = rangeStart; id <= rangeEnd - reserveCount + 1; id++)
            {
                bool available = true;
                for (int offset = 0; offset < reserveCount; offset++)
                {
                    if (usedIds.Contains(id + offset))
                    {
                        available = false;
                        // Skip ahead to avoid checking IDs we know are blocked
                        id = id + offset;
                        break;
                    }
                }

                if (available)
                {
                    return id;
                }
            }

            return -1; // No available space found
        }

        #endregion

        #region Statistics

        /// <summary>
        /// Get statistics about static item ID usage.
        /// </summary>
        public static IdUsageStats GetStaticItemStats()
        {
            var usedIds = GetAllUsedStaticItemIds();
            var inRangeIds = usedIds.Where(id => id >= STATIC_ITEM_START && id <= STATIC_ITEM_END).ToList();

            return new IdUsageStats
            {
                RangeStart = STATIC_ITEM_START,
                RangeEnd = STATIC_ITEM_END,
                TotalCapacity = STATIC_ITEM_END - STATIC_ITEM_START + 1,
                UsedCount = inRangeIds.Count,
                AvailableCount = (STATIC_ITEM_END - STATIC_ITEM_START + 1) - inRangeIds.Count,
                LowestUsed = inRangeIds.Count > 0 ? inRangeIds.Min() : -1,
                HighestUsed = inRangeIds.Count > 0 ? inRangeIds.Max() : -1,
                NextAvailable = FindNextAvailableId(new HashSet<int>(inRangeIds), STATIC_ITEM_START, STATIC_ITEM_END, 1)
            };
        }

        /// <summary>
        /// Get statistics about terrain tile ID usage.
        /// </summary>
        public static IdUsageStats GetTerrainTileStats()
        {
            var usedIds = GetAllUsedTerrainTileIds();

            return new IdUsageStats
            {
                RangeStart = TERRAIN_START,
                RangeEnd = TERRAIN_END,
                TotalCapacity = TERRAIN_END - TERRAIN_START + 1,
                UsedCount = usedIds.Count,
                AvailableCount = (TERRAIN_END - TERRAIN_START + 1) - usedIds.Count,
                LowestUsed = usedIds.Count > 0 ? usedIds.Min() : -1,
                HighestUsed = usedIds.Count > 0 ? usedIds.Max() : -1,
                NextAvailable = FindNextAvailableId(usedIds, TERRAIN_START, TERRAIN_END, 1)
            };
        }

        #endregion

        #region Editor Menu Items

        [MenuItem("Tools/ID Allocation/Show Static Item Stats")]
        public static void ShowStaticItemStatsMenu()
        {
            var stats = GetStaticItemStats();
            var usedIds = GetAllUsedStaticItemIds();

            // Also show legacy items outside range
            var legacyIds = usedIds.Where(id => id < STATIC_ITEM_START).ToList();

            string message = $"Static Items ID Usage\n" +
                           $"=====================\n" +
                           $"Valid Range: {stats.RangeStart:N0} - {stats.RangeEnd:N0}\n" +
                           $"Total Capacity: {stats.TotalCapacity:N0}\n" +
                           $"Used (in range): {stats.UsedCount:N0}\n" +
                           $"Available: {stats.AvailableCount:N0}\n" +
                           $"\n" +
                           $"Lowest Used: {(stats.LowestUsed >= 0 ? stats.LowestUsed.ToString("N0") : "N/A")}\n" +
                           $"Highest Used: {(stats.HighestUsed >= 0 ? stats.HighestUsed.ToString("N0") : "N/A")}\n" +
                           $"Next Available: {(stats.NextAvailable >= 0 ? stats.NextAvailable.ToString("N0") : "EXHAUSTED")}\n" +
                           $"\n" +
                           $"Legacy Items (below range): {legacyIds.Count}";

            EditorUtility.DisplayDialog("Static Item ID Stats", message, "OK");
        }

        [MenuItem("Tools/ID Allocation/Show Terrain Tile Stats")]
        public static void ShowTerrainTileStatsMenu()
        {
            var stats = GetTerrainTileStats();

            string message = $"Terrain Tiles ID Usage\n" +
                           $"======================\n" +
                           $"Valid Range: {stats.RangeStart:N0} - {stats.RangeEnd:N0}\n" +
                           $"Total Capacity: {stats.TotalCapacity:N0}\n" +
                           $"Used: {stats.UsedCount:N0}\n" +
                           $"Available: {stats.AvailableCount:N0}\n" +
                           $"\n" +
                           $"Lowest Used: {(stats.LowestUsed >= 0 ? stats.LowestUsed.ToString("N0") : "N/A")}\n" +
                           $"Highest Used: {(stats.HighestUsed >= 0 ? stats.HighestUsed.ToString("N0") : "N/A")}\n" +
                           $"Next Available: {(stats.NextAvailable >= 0 ? stats.NextAvailable.ToString("N0") : "EXHAUSTED")}";

            EditorUtility.DisplayDialog("Terrain Tile ID Stats", message, "OK");
        }

        [MenuItem("Tools/ID Allocation/List All Used IDs")]
        public static void ListAllUsedIdsMenu()
        {
            var staticIds = GetAllUsedStaticItemIds().OrderBy(x => x).ToList();
            var terrainIds = GetAllUsedTerrainTileIds().OrderBy(x => x).ToList();

            Debug.Log("=== ALL USED IDs ===");
            Debug.Log($"\n--- Static Items ({staticIds.Count} total) ---");
            Debug.Log(string.Join(", ", staticIds.Take(100)) + (staticIds.Count > 100 ? $"... and {staticIds.Count - 100} more" : ""));

            Debug.Log($"\n--- Terrain Tiles ({terrainIds.Count} total) ---");
            Debug.Log(string.Join(", ", terrainIds.Take(100)) + (terrainIds.Count > 100 ? $"... and {terrainIds.Count - 100} more" : ""));

            EditorUtility.DisplayDialog("Used IDs", $"Logged {staticIds.Count} static item IDs and {terrainIds.Count} terrain tile IDs to console.", "OK");
        }

        #endregion
    }

    /// <summary>
    /// Statistics about ID usage in a range.
    /// </summary>
    public struct IdUsageStats
    {
        public int RangeStart;
        public int RangeEnd;
        public int TotalCapacity;
        public int UsedCount;
        public int AvailableCount;
        public int LowestUsed;
        public int HighestUsed;
        public int NextAvailable;
    }
}
