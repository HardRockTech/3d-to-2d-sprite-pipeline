using UnityEngine;
using UnityEditor;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.Editor
{
    /// <summary>
    /// Information extracted from an animation clip's name.
    /// </summary>
    public class ClipInfo
    {
        public string OriginalName;
        public string Stance;       // Extracted stance (Relax, Unarmed, 2Hand-Sword, etc.)
        public string Action;       // Extracted action (Walk, Run, Attack, etc.)
        public string Variation;    // Extracted variation (L1, R2, Forward, etc.)
        public string Direction;    // Extracted direction (Left, Right, Forward, Backward, etc.)
    }

    /// <summary>
    /// Result of matching a clip to an animation entry.
    /// </summary>
    public class MatchResult
    {
        public AnimationClip Clip;
        public ClipInfo ClipInfo;
        public AnimationEntry Entry;
        public float Confidence;    // 0.0 - 1.0
        public string Reason;       // Why this match was suggested
        public bool Selected;       // For UI selection tracking

        public string ConfidenceLevel
        {
            get
            {
                if (Confidence >= 0.8f) return "High";
                if (Confidence >= 0.5f) return "Medium";
                return "Low";
            }
        }
    }

    /// <summary>
    /// Matches animation clips to animation library entries using keyword mapping.
    /// </summary>
    public static class ClipMatcher
    {
        /// <summary>
        /// Mapping from FBX stance prefixes to ActionName stance prefixes.
        /// </summary>
        public static readonly Dictionary<string, string> StanceMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Relaxed/Unarmed
            { "Relax", "Relaxed" },
            { "Unarmed", "Unarmed" },

            // 1-Handed weapons
            { "Sword", "1HSword" },
            { "1Hand-Sword", "1HSword" },
            { "Dagger", "1HDagger" },
            { "1Hand-Dagger", "1HDagger" },
            { "Mace", "1HMace" },
            { "1Hand-Mace", "1HMace" },
            { "Spear", "1HSpear" },
            { "1Hand-Spear", "1HSpear" },
            { "Item", "1HShield" },  // Item animations often work for shield
            { "1Hand-Item", "1HShield" },
            { "Pistol", "1HGun" },
            { "1Hand-Pistol", "1HGun" },

            // 2-Handed weapons
            { "2Hand-Sword", "2HSword" },
            { "2Hand-Axe", "2HAxe" },
            { "2Hand-Spear", "2HPolearm" },
            { "2Hand-Staff", "2HStaff" },
            { "2Hand-Bow", "Bow" },
            { "2Hand-Crossbow", "Crossbow" },
            { "2Hand-Shooting", "2HGun" },

            // Dual wield
            { "Dual", "DualWield" },
            { "Armed-Dual", "DualWield" },

            // Shield
            { "Armed-Shield", "1HShield" },
            { "Shield", "1HShield" },

            // Armed (generic) - map to relaxed or based on context
            { "Armed", "Relaxed" },
        };

        /// <summary>
        /// Mapping from FBX action keywords to ActionName action keywords.
        /// </summary>
        public static readonly Dictionary<string, string> ActionMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Locomotion
            { "Idle", "Idle" },
            { "Walk", "Walk" },
            { "Walk-Slow", "Walk" },
            { "Run", "Run" },
            { "Run-Forward", "Run" },
            { "Sprint", "Sprint" },

            // Jumps
            { "Jump", "Jump" },
            { "Fall", "Fall" },
            { "Land", "Land" },

            // Combat - Attacks
            { "Attack", "Attack_Slash" },
            { "Attack1", "Attack_Slash" },
            { "Attack2", "Attack_Thrust" },
            { "Attack3", "Attack_Overhead" },
            { "Attack-L1", "Attack_Slash" },
            { "Attack-L2", "Attack_Thrust" },
            { "Attack-L3", "Attack_Overhead" },
            { "Attack-R1", "Attack_Backhand" },
            { "Attack-R2", "Attack_Combo1" },
            { "Attack-R3", "Attack_Combo2" },

            // Combat - Defense
            { "Block", "Block_Hold" },
            { "Block-GetHit", "Block_Stagger" },
            { "Block-Break", "Block_End" },
            { "Dodge", "Dodge" },
            { "Roll", "Roll" },
            { "Parry", "Parry_Mid" },

            // Combat - Hit Reactions
            { "GetHit", "Hit_Medium" },
            { "GetHit-F", "Hit_Medium_Front" },
            { "GetHit-B", "Hit_Medium_Back" },
            { "GetHit-L", "Hit_Medium_Left" },
            { "GetHit-R", "Hit_Medium_Right" },
            { "Knockback", "Knockback_Medium" },
            { "Knockdown", "Knockdown_Front" },

            // Death
            { "Death", "Death" },
            { "Death1", "Death1" },
            { "Death2", "Death2" },

            // Sheathe/Unsheathe
            { "Sheath", "Sheathe" },
            { "Unsheath", "Unsheathe" },

            // Movement modifiers
            { "Strafe", "Walk" },
            { "Strafe-Left", "Walk" },
            { "Strafe-Right", "Walk" },
            { "Dash", "Dodge" },
            { "DiveRoll", "Roll" },
            { "Turn", "Idle" },

            // Crouch
            { "Crouch-Idle", "Idle" },
            { "Crouch-Walk", "Walk" },

            // Special
            { "Activate", "Ready_Combat" },
            { "Special", "Attack_Special" },
            { "Boost", "Status_Buffed" },
            { "Cast", "Cast_Medium" },
        };

        /// <summary>
        /// Direction keywords found in clip names.
        /// </summary>
        public static readonly Dictionary<string, string> DirectionMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Forward", "Forward" },
            { "Backward", "Back" },
            { "Back", "Back" },
            { "Left", "Left" },
            { "Right", "Right" },
            { "F1", "Front" },
            { "F2", "Front" },
            { "B1", "Back" },
            { "B2", "Back" },
            { "L1", "Left" },
            { "L2", "Left" },
            { "R1", "Right" },
            { "R2", "Right" },
        };

        /// <summary>
        /// Keywords that cause a clip to be excluded from matching.
        /// These are directional variations that don't map to primary actions.
        /// </summary>
        private static readonly string[] ExcludedKeywords = new[]
        {
            "Backward", "Left", "Right",
            "Strafe", "Turn",
            "Crouch"  // Crouch variants are separate from main locomotion
        };

        /// <summary>
        /// Check if a clip should be excluded based on its name.
        /// </summary>
        public static bool ShouldExcludeClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName))
                return true;

            var upperName = clipName.ToUpperInvariant();
            foreach (var keyword in ExcludedKeywords)
            {
                if (upperName.Contains(keyword.ToUpperInvariant()))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Find all AnimationClip assets in the project.
        /// Excludes clips with directional keywords (Backward, Left, Right, etc.)
        /// </summary>
        public static List<AnimationClip> FindAllClips(string searchFolder = "Assets")
        {
            var clips = new List<AnimationClip>();
            var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { searchFolder });

            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                // Load all clips at this path (FBX files can have multiple)
                var assets = AssetDatabase.LoadAllAssetsAtPath(path);
                foreach (var asset in assets)
                {
                    if (asset is AnimationClip clip &&
                        !clip.name.StartsWith("__preview__") &&
                        !ShouldExcludeClip(clip.name))
                    {
                        clips.Add(clip);
                    }
                }
            }

            return clips;
        }

        /// <summary>
        /// Parse a clip name to extract stance, action, and variation info.
        /// </summary>
        public static ClipInfo ParseClipName(string clipName)
        {
            var info = new ClipInfo { OriginalName = clipName };

            // Remove common prefixes like "RPG-Character@"
            var name = clipName;
            if (name.Contains("@"))
            {
                name = name.Substring(name.IndexOf("@") + 1);
            }

            // Split by common delimiters
            var parts = name.Split(new[] { '-', '_', ' ' }, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
                return info;

            // Try to identify stance from first parts
            for (int i = 0; i < Math.Min(3, parts.Length); i++)
            {
                var testKey = string.Join("-", parts.Take(i + 1));
                if (StanceMap.ContainsKey(testKey))
                {
                    info.Stance = StanceMap[testKey];
                    parts = parts.Skip(i + 1).ToArray();
                    break;
                }

                // Also try single part
                if (StanceMap.ContainsKey(parts[i]))
                {
                    info.Stance = StanceMap[parts[i]];
                    parts = parts.Skip(i + 1).ToArray();
                    break;
                }
            }

            // Remaining parts are action and variation
            if (parts.Length > 0)
            {
                // Try to match action keywords
                foreach (var part in parts)
                {
                    // Check for action match
                    if (ActionMap.ContainsKey(part))
                    {
                        info.Action = ActionMap[part];
                    }
                    // Check for compound action (e.g., "Attack-L1")
                    else
                    {
                        foreach (var actionKey in ActionMap.Keys)
                        {
                            if (part.StartsWith(actionKey, StringComparison.OrdinalIgnoreCase))
                            {
                                info.Action = ActionMap[actionKey];
                                break;
                            }
                        }
                    }

                    // Check for direction
                    if (DirectionMap.ContainsKey(part))
                    {
                        info.Direction = DirectionMap[part];
                    }

                    // Check for variation (L1, R2, etc.)
                    if (Regex.IsMatch(part, @"^[LR]\d+$", RegexOptions.IgnoreCase))
                    {
                        info.Variation = part;
                    }
                    else if (Regex.IsMatch(part, @"^\d+$"))
                    {
                        info.Variation = part;
                    }
                }
            }

            return info;
        }

        /// <summary>
        /// Find the best matching entry for a clip.
        /// </summary>
        public static MatchResult FindBestMatch(AnimationClip clip, List<AnimationEntry> entries)
        {
            var clipInfo = ParseClipName(clip.name);
            MatchResult bestMatch = null;
            float bestScore = 0f;

            foreach (var entry in entries)
            {
                var score = CalculateMatchScore(clipInfo, entry);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestMatch = new MatchResult
                    {
                        Clip = clip,
                        ClipInfo = clipInfo,
                        Entry = entry,
                        Confidence = score,
                        Reason = BuildMatchReason(clipInfo, entry, score)
                    };
                }
            }

            return bestMatch;
        }

        /// <summary>
        /// Calculate how well a clip matches an entry.
        /// </summary>
        private static float CalculateMatchScore(ClipInfo clipInfo, AnimationEntry entry)
        {
            float score = 0f;

            // Parse entry action name
            var entryParts = entry.ActionName.Split('_');
            var entryStance = entryParts.Length > 0 ? entryParts[0] : "";
            var entryAction = entryParts.Length > 1 ? string.Join("_", entryParts.Skip(1)) : entryParts[0];

            // Stance match (0.5 weight)
            if (!string.IsNullOrEmpty(clipInfo.Stance))
            {
                if (clipInfo.Stance.Equals(entryStance, StringComparison.OrdinalIgnoreCase))
                {
                    score += 0.5f;
                }
                else if (entryStance.Contains(clipInfo.Stance) || clipInfo.Stance.Contains(entryStance))
                {
                    score += 0.25f;
                }
            }

            // Action match (0.4 weight)
            if (!string.IsNullOrEmpty(clipInfo.Action))
            {
                if (entryAction.StartsWith(clipInfo.Action, StringComparison.OrdinalIgnoreCase))
                {
                    score += 0.4f;
                }
                else if (entryAction.Contains(clipInfo.Action.Split('_')[0]))
                {
                    score += 0.2f;
                }
            }

            // Direction match bonus (0.1 weight)
            if (!string.IsNullOrEmpty(clipInfo.Direction))
            {
                if (entryAction.Contains(clipInfo.Direction))
                {
                    score += 0.1f;
                }
            }

            // Penalty for entries that already have clips
            if (entry.HasClip)
            {
                score *= 0.5f;
            }

            return Math.Min(score, 1.0f);
        }

        /// <summary>
        /// Build a human-readable reason for the match.
        /// </summary>
        private static string BuildMatchReason(ClipInfo clipInfo, AnimationEntry entry, float score)
        {
            var reasons = new List<string>();

            if (!string.IsNullOrEmpty(clipInfo.Stance))
                reasons.Add($"Stance: {clipInfo.Stance}");

            if (!string.IsNullOrEmpty(clipInfo.Action))
                reasons.Add($"Action: {clipInfo.Action}");

            if (!string.IsNullOrEmpty(clipInfo.Direction))
                reasons.Add($"Dir: {clipInfo.Direction}");

            if (entry.HasClip)
                reasons.Add("(would overwrite)");

            return string.Join(", ", reasons);
        }

        /// <summary>
        /// Match all available clips to library entries.
        /// </summary>
        public static List<MatchResult> MatchAllClips(AnimationLibrary library, float minConfidence = 0.3f, string searchFolder = "Assets")
        {
            var results = new List<MatchResult>();
            var clips = FindAllClips(searchFolder);
            var entries = library.Entries;

            foreach (var clip in clips)
            {
                var match = FindBestMatch(clip, entries);
                if (match != null && match.Confidence >= minConfidence)
                {
                    results.Add(match);
                }
            }

            // Sort by confidence descending
            results.Sort((a, b) => b.Confidence.CompareTo(a.Confidence));

            return results;
        }

        /// <summary>
        /// Get match statistics.
        /// </summary>
        public static (int high, int medium, int low) GetMatchStats(List<MatchResult> results)
        {
            int high = results.Count(r => r.Confidence >= 0.8f);
            int medium = results.Count(r => r.Confidence >= 0.5f && r.Confidence < 0.8f);
            int low = results.Count(r => r.Confidence < 0.5f);
            return (high, medium, low);
        }
    }
}
