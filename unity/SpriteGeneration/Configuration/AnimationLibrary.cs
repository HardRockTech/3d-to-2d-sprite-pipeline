using UnityEngine;
using System;
using System.Collections.Generic;

namespace SpriteGeneration.Configuration
{
    /// <summary>
    /// Loop mode for phased cast animations.
    /// Controls how the loop phase is played between start and end.
    /// </summary>
    public enum PhaseLoopMode
    {
        /// <summary>Not a phased animation - plays normally</summary>
        None = 0,

        /// <summary>Start -> End (skip loop phase) - for instant casts, self-buffs</summary>
        Skip = 1,

        /// <summary>Start -> Loop(1x) -> End - for summons, deliberate casts</summary>
        PlayOnce = 2,

        /// <summary>Start -> Loop(infinite) -> End on signal - for targeted spells</summary>
        UntilSignal = 3
    }

    /// <summary>
    /// Animation entry storing clip reference and render settings.
    /// This is the protected animation data that survives LoadDefaults.
    /// </summary>
    [Serializable]
    public class AnimationEntry
    {
        [Header("Action Definition")]
        [Tooltip("Descriptive action name (e.g., 'Relaxed_Idle', 'Relaxed_Walk')")]
        public string ActionName = "";

        [Tooltip("Category for organization: Locomotion, Combat, Magic, etc.")]
        public string Category = "Locomotion";

        [Header("Animation Clip")]
        [Tooltip("Unity AnimationClip asset - this is the protected reference")]
        public AnimationClip Clip;

        [Header("Render Settings")]
        [Tooltip("Enable this animation for rendering")]
        public bool Enabled = true;

        [Tooltip("Number of frames to capture (0 = auto from clip length)")]
        public int NumFrames = 15;

        [Tooltip("Frames per second for playback")]
        public float FPS = 15f;

        [Tooltip("Should this animation loop?")]
        public bool Looping = true;

        [Header("Static Pose")]
        [Tooltip("Use static pose mode - captures a single frame")]
        public bool IsStaticPose = false;

        [Tooltip("Normalized time (0-1) in the clip to capture for static pose")]
        [Range(0f, 1f)]
        public float StaticPoseTime = 0f;

        [Header("Output Settings")]
        [Tooltip("Number of directions to render (always 8 for Arena)")]
        public int Directions = 8;

        [Tooltip("GIF frame duration in milliseconds")]
        public int GIFFrameDuration = 66;

        [Header("Phased Animation (for casting)")]
        [Tooltip("Enable phased animation export (start/loop/end phases). When enabled, use the phase clips below instead of the main Clip.")]
        public bool HasPhases = false;

        [Tooltip("Loop mode for cast animations")]
        public PhaseLoopMode LoopMode = PhaseLoopMode.None;

        [Header("Phase Clips (used when HasPhases is enabled)")]
        [Tooltip("Start phase animation clip - plays once at the beginning of cast")]
        public AnimationClip StartClip;

        [Tooltip("Loop phase animation clip - plays based on LoopMode (Skip/PlayOnce/UntilSignal)")]
        public AnimationClip LoopClip;

        [Tooltip("End phase animation clip - plays when cast completes or target is selected")]
        public AnimationClip EndClip;

        [Header("Weapon Visibility")]
        [Tooltip("Controls weapon part group visibility during this animation. Auto resolves from action name.")]
        public WeaponRenderMode WeaponMode = WeaponRenderMode.Auto;

        [Header("Phase Frame Counts (auto-calculated from clips, or override manually)")]
        [Tooltip("Number of frames in start phase (0 = auto from StartClip)")]
        public int StartFrameCount = 0;

        [Tooltip("Number of frames in loop phase (0 = auto from LoopClip)")]
        public int LoopFrameCount = 0;

        [Tooltip("Number of frames in end phase (0 = auto from EndClip)")]
        public int EndFrameCount = 0;

        /// <summary>
        /// Get the computed Action ID for this animation.
        /// </summary>
        public int GetActionId()
        {
            return ActionIdAllocator.GetActionId(ActionName);
        }

        /// <summary>
        /// Check if this entry has a valid clip assigned.
        /// For phased animations, checks if at least StartClip and EndClip are assigned.
        /// </summary>
        public bool HasClip => HasPhases
            ? (StartClip != null && EndClip != null)
            : (Clip != null);

        /// <summary>
        /// Gets the total frame count for this animation.
        /// For phased animations, this is the sum of all phase frame counts.
        /// </summary>
        public int GetTotalFrameCount()
        {
            if (!HasPhases)
                return NumFrames;

            return GetStartFrameCount() + GetLoopFrameCount() + GetEndFrameCount();
        }

        /// <summary>
        /// Gets the frame count for the start phase.
        /// Uses StartFrameCount if set, otherwise auto-calculates from clip.
        /// </summary>
        public int GetStartFrameCount()
        {
            if (StartFrameCount > 0)
                return StartFrameCount;

            if (StartClip != null)
                return Mathf.RoundToInt(StartClip.length * FPS);

            return 0;
        }

        /// <summary>
        /// Gets the frame count for the loop phase.
        /// Uses LoopFrameCount if set, otherwise auto-calculates from clip.
        /// </summary>
        public int GetLoopFrameCount()
        {
            if (LoopFrameCount > 0)
                return LoopFrameCount;

            if (LoopClip != null)
                return Mathf.RoundToInt(LoopClip.length * FPS);

            return 0;
        }

        /// <summary>
        /// Gets the frame count for the end phase.
        /// Uses EndFrameCount if set, otherwise auto-calculates from clip.
        /// </summary>
        public int GetEndFrameCount()
        {
            if (EndFrameCount > 0)
                return EndFrameCount;

            if (EndClip != null)
                return Mathf.RoundToInt(EndClip.length * FPS);

            return 0;
        }

        /// <summary>
        /// Gets the frame index where the loop phase starts (0-indexed).
        /// </summary>
        public int GetLoopStartFrame()
        {
            return GetStartFrameCount();
        }

        /// <summary>
        /// Gets the frame index where the end phase starts (0-indexed).
        /// </summary>
        public int GetEndStartFrame()
        {
            return GetStartFrameCount() + GetLoopFrameCount();
        }

        /// <summary>
        /// Gets all clips for this animation in phase order.
        /// For non-phased animations, returns just the main Clip.
        /// </summary>
        public AnimationClip[] GetAllClips()
        {
            if (!HasPhases)
                return Clip != null ? new[] { Clip } : new AnimationClip[0];

            var clips = new System.Collections.Generic.List<AnimationClip>();
            if (StartClip != null) clips.Add(StartClip);
            if (LoopClip != null) clips.Add(LoopClip);
            if (EndClip != null) clips.Add(EndClip);
            return clips.ToArray();
        }

        /// <summary>
        /// Resolve the effective weapon render mode for an animation.
        /// When mode is Auto, determines the appropriate mode from the action name and category.
        /// </summary>
        public static WeaponRenderMode ResolveWeaponMode(string actionName, string category, WeaponRenderMode mode)
        {
            if (mode != WeaponRenderMode.Auto)
                return mode;

            return ResolveWeaponModeFromName(actionName, category);
        }

        /// <summary>
        /// Auto-detect weapon render mode from animation name and category.
        /// </summary>
        public static WeaponRenderMode ResolveWeaponModeFromName(string actionName, string category)
        {
            if (string.IsNullOrEmpty(actionName))
                return WeaponRenderMode.None;

            // Weapon stance prefixes that indicate weapon is drawn
            string[] drawnStances = {
                "1HSword", "1HDagger", "1HSpear", "1HMace", "1HGun", "1HShield",
                "DualWield", "2HSword", "2HAxe", "2HPolearm", "2HStaff", "Bow", "Crossbow", "2HGun"
            };

            // Check if action name starts with a weapon stance prefix
            foreach (var stance in drawnStances)
            {
                if (actionName.StartsWith(stance + "_", StringComparison.Ordinal))
                    return WeaponRenderMode.Drawn;
            }

            // Combat category actions (attacks, blocks, parries, etc.) = Drawn
            if (string.Equals(category, "Combat", StringComparison.OrdinalIgnoreCase))
            {
                // Sheathe/Unsheathe are combat utility but involve weapon transitions
                if (actionName.StartsWith("Sheathe_") || actionName.StartsWith("Unsheathe_"))
                    return WeaponRenderMode.Drawn;
                // Unarmed combat = None
                if (actionName.StartsWith("Unarmed_"))
                    return WeaponRenderMode.None;
                // Shield actions = Drawn
                if (actionName.StartsWith("Shield_"))
                    return WeaponRenderMode.Drawn;
                // Defensive actions (dodge, roll, parry, block) = Drawn
                return WeaponRenderMode.Drawn;
            }

            // Death/Reaction category = Drawn (die with weapon in hand)
            if (string.Equals(category, "DeathReaction", StringComparison.OrdinalIgnoreCase))
                return WeaponRenderMode.Drawn;

            // Relaxed/Unarmed stance locomotion = Sheathed
            if (actionName.StartsWith("Relaxed_", StringComparison.Ordinal))
                return WeaponRenderMode.Sheathed;
            if (actionName.StartsWith("Unarmed_", StringComparison.Ordinal))
                return WeaponRenderMode.None;

            // Magic, Emote, Interaction categories = Sheathed
            if (string.Equals(category, "Magic", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(category, "Emote", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(category, "Interaction", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(category, "SpellEffect", StringComparison.OrdinalIgnoreCase))
                return WeaponRenderMode.Sheathed;

            // Universal locomotion (swim, climb, mount) = Sheathed
            if (actionName.StartsWith("Swim_") || actionName.StartsWith("Climb_") || actionName.StartsWith("Mount_"))
                return WeaponRenderMode.Sheathed;

            // Monster animations = None (monsters don't use weapon system)
            if (string.Equals(category, "Monster", StringComparison.OrdinalIgnoreCase))
                return WeaponRenderMode.None;

            // Default fallback
            return WeaponRenderMode.Sheathed;
        }

        /// <summary>
        /// Get the resolved weapon render mode for this entry.
        /// </summary>
        public WeaponRenderMode GetResolvedWeaponMode()
        {
            return ResolveWeaponMode(ActionName, Category, WeaponMode);
        }

        /// <summary>
        /// Create an AnimationEntry from an existing AnimationConfig.
        /// Used for migration from old config format.
        /// </summary>
        public static AnimationEntry FromAnimationConfig(AnimationConfig config)
        {
            return new AnimationEntry
            {
                ActionName = config.ActionName,
                Category = config.Category,
                Clip = config.SourceClip,
                Enabled = config.Enabled,
                NumFrames = config.NumFrames,
                FPS = config.FramesPerSecond,
                Looping = config.Looping,
                IsStaticPose = config.IsStaticPose,
                StaticPoseTime = config.StaticPoseTime,
                Directions = config.Directions,
                GIFFrameDuration = config.GIFFrameDuration,
                HasPhases = config.HasPhases,
                LoopMode = config.LoopMode,
                StartClip = config.StartClip,
                LoopClip = config.LoopClip,
                EndClip = config.EndClip,
                StartFrameCount = config.StartFrameCount,
                LoopFrameCount = config.LoopFrameCount,
                EndFrameCount = config.EndFrameCount,
                WeaponMode = config.WeaponMode
            };
        }

        /// <summary>
        /// Convert back to AnimationConfig for pipeline compatibility.
        /// </summary>
        public AnimationConfig ToAnimationConfig()
        {
            return new AnimationConfig
            {
                ActionName = ActionName,
                ActionIndex = GetActionId(),
                Category = Category,
                SourceClip = Clip,
                SourceClipName = Clip != null ? Clip.name : "",
                Enabled = Enabled,
                NumFrames = HasPhases ? GetTotalFrameCount() : NumFrames,
                FramesPerSecond = FPS,
                Looping = Looping,
                IsStaticPose = IsStaticPose,
                StaticPoseTime = StaticPoseTime,
                Directions = Directions,
                GIFFrameDuration = GIFFrameDuration,
                HasPhases = HasPhases,
                LoopMode = LoopMode,
                StartClip = StartClip,
                LoopClip = LoopClip,
                EndClip = EndClip,
                StartFrameCount = GetStartFrameCount(),
                LoopFrameCount = GetLoopFrameCount(),
                EndFrameCount = GetEndFrameCount(),
                WeaponMode = GetResolvedWeaponMode()
            };
        }
    }

    /// <summary>
    /// Protected animation library that stores animation clips separately from main config.
    /// This ScriptableObject is NOT affected by LoadDefaults on SpriteGenConfig.
    /// </summary>
    [CreateAssetMenu(fileName = "AnimationLibrary", menuName = "Sprite Generation/Animation Library", order = 2)]
    public class AnimationLibrary : ScriptableObject
    {
        [Header("Animation Entries")]
        [Tooltip("All animation entries with their clip references")]
        public List<AnimationEntry> Entries = new List<AnimationEntry>();

        /// <summary>
        /// Get an animation entry by action name.
        /// </summary>
        public AnimationEntry GetEntry(string actionName)
        {
            foreach (var entry in Entries)
            {
                if (entry.ActionName == actionName)
                    return entry;
            }
            return null;
        }

        /// <summary>
        /// Get all enabled entries.
        /// </summary>
        public List<AnimationEntry> GetEnabledEntries()
        {
            var enabled = new List<AnimationEntry>();
            foreach (var entry in Entries)
            {
                if (entry.Enabled && entry.HasClip)
                    enabled.Add(entry);
            }
            return enabled;
        }

        /// <summary>
        /// Get all entries in a specific category.
        /// </summary>
        public List<AnimationEntry> GetEntriesByCategory(string category)
        {
            var result = new List<AnimationEntry>();
            foreach (var entry in Entries)
            {
                if (entry.Category == category)
                    result.Add(entry);
            }
            return result;
        }

        /// <summary>
        /// Convert all entries to AnimationConfig list for pipeline compatibility.
        /// </summary>
        public List<AnimationConfig> ToAnimationConfigs()
        {
            var configs = new List<AnimationConfig>();
            foreach (var entry in Entries)
            {
                configs.Add(entry.ToAnimationConfig());
            }
            return configs;
        }

        /// <summary>
        /// Import animations from an existing SpriteGenConfig.
        /// This preserves all clip assignments during migration.
        /// </summary>
        public void ImportFromConfig(List<AnimationConfig> animations)
        {
            foreach (var anim in animations)
            {
                // Check if we already have this action
                var existing = GetEntry(anim.ActionName);
                if (existing != null)
                {
                    // Update clip reference if the new one has a clip
                    if (anim.SourceClip != null)
                    {
                        existing.Clip = anim.SourceClip;
                    }
                    // Update other settings
                    existing.Enabled = anim.Enabled;
                    existing.NumFrames = anim.NumFrames;
                    existing.FPS = anim.FramesPerSecond;
                    existing.Looping = anim.Looping;
                    existing.IsStaticPose = anim.IsStaticPose;
                    existing.StaticPoseTime = anim.StaticPoseTime;
                }
                else
                {
                    // Add new entry
                    Entries.Add(AnimationEntry.FromAnimationConfig(anim));
                }
            }
        }

        /// <summary>
        /// Load default animation entries based on ActionIdAllocationPlan.
        /// Only creates entries - does NOT assign clips.
        /// Generates ~450+ entries across all action categories.
        /// </summary>
        public void LoadDefaultEntries()
        {
            // Preserve existing clip assignments
            var existingClips = new Dictionary<string, AnimationClip>();
            foreach (var entry in Entries)
            {
                if (entry.HasClip)
                {
                    existingClips[entry.ActionName] = entry.Clip;
                }
            }

            Entries.Clear();

            // Generate entries by category
            GenerateLocomotionEntries(existingClips);
            GenerateCombatEntries(existingClips);
            GenerateMagicEntries(existingClips);
            GenerateDeathReactionEntries(existingClips);
            GenerateInteractionEntries(existingClips);
            GenerateEmoteEntries(existingClips);
            GenerateSpellEffectEntries(existingClips);
            GenerateMonsterEntries(existingClips);

        }

        #region Entry Generation Helpers

        private void AddEntry(string actionName, string category, int numFrames, float fps, bool looping, bool isStaticPose, Dictionary<string, AnimationClip> existingClips)
        {
            var entry = new AnimationEntry
            {
                ActionName = actionName,
                Category = category,
                Enabled = false,
                NumFrames = numFrames,
                FPS = fps,
                Looping = looping,
                IsStaticPose = isStaticPose
            };

            if (existingClips.TryGetValue(actionName, out var clip))
            {
                entry.Clip = clip;
                entry.Enabled = true;
            }

            Entries.Add(entry);
        }

        /// <summary>
        /// Generate locomotion entries for all 16 weapon stances.
        /// 12 actions per stance × 16 stances = 192 entries + 28 universal = 220 entries
        /// </summary>
        private void GenerateLocomotionEntries(Dictionary<string, AnimationClip> existingClips)
        {
            string[] stanceNames = {
                "Relaxed", "Unarmed", "1HSword", "1HDagger", "1HSpear", "1HMace",
                "1HGun", "1HShield", "DualWield", "2HSword", "2HAxe", "2HPolearm",
                "2HStaff", "Bow", "Crossbow", "2HGun"
            };

            // Per-stance locomotion (12 actions each)
            foreach (var stance in stanceNames)
            {
                // Idle - static pose
                AddEntry($"{stance}_Idle", "Locomotion", 1, 15f, true, true, existingClips);

                // Idle variants - subtle animations
                for (int i = 1; i <= 3; i++)
                {
                    AddEntry($"{stance}_IdleVariant{i}", "Locomotion", 8, 15f, true, false, existingClips);
                }

                // Walk - 12 frames per ANIMATION_DESIGN_PLAN
                AddEntry($"{stance}_Walk", "Locomotion", 12, 15f, true, false, existingClips);

                // Run - 8 frames per ANIMATION_DESIGN_PLAN
                AddEntry($"{stance}_Run", "Locomotion", 8, 15f, true, false, existingClips);

                // Sprint - 8 frames
                AddEntry($"{stance}_Sprint", "Locomotion", 8, 15f, true, false, existingClips);

                // Jump actions
                AddEntry($"{stance}_Jump", "Locomotion", 10, 15f, false, false, existingClips);
                AddEntry($"{stance}_JumpForward", "Locomotion", 10, 15f, false, false, existingClips);
                AddEntry($"{stance}_Fall", "Locomotion", 6, 15f, true, false, existingClips);
                AddEntry($"{stance}_Land", "Locomotion", 6, 15f, false, false, existingClips);
                AddEntry($"{stance}_LandHard", "Locomotion", 10, 15f, false, false, existingClips);
            }

            // Universal locomotion (no weapon stance)
            string[] universalActions = {
                "Swim_Idle", "Swim_Forward", "Swim_Backward", "Swim_Left", "Swim_Right",
                "Swim_Up", "Swim_Down", "Swim_Surface", "Swim_Dive",
                "Climb_Idle", "Climb_Up", "Climb_Down", "Climb_Left", "Climb_Right",
                "Climb_MountTop", "Climb_DismountTop", "Climb_MountBottom", "Climb_DismountBottom",
                "Mount_Horse_Idle", "Mount_Horse_Walk", "Mount_Horse_Run", "Mount_Horse_Sprint",
                "Mount_Flying_Idle", "Mount_Flying_Fly", "Mount_Flying_Dive", "Mount_Flying_Rise",
                "Mount_Mount", "Mount_Dismount"
            };

            foreach (var action in universalActions)
            {
                bool isIdle = action.Contains("Idle");
                int frames = isIdle ? 8 : (action.Contains("Walk") ? 12 : 8);
                AddEntry(action, "Locomotion", frames, 15f, true, false, existingClips);
            }
        }

        /// <summary>
        /// Generate combat entries for all weapon types.
        /// ~150 entries across unarmed, 1H, 2H, dual, ranged, shield, defensive, utility
        /// </summary>
        private void GenerateCombatEntries(Dictionary<string, AnimationClip> existingClips)
        {
            // Unarmed attacks - 16 frames per ANIMATION_DESIGN_PLAN
            string[] unarmedAttacks = {
                "Unarmed_Punch_Jab", "Unarmed_Punch_Cross", "Unarmed_Punch_Hook", "Unarmed_Punch_Uppercut",
                "Unarmed_Kick_Front", "Unarmed_Kick_Roundhouse", "Unarmed_Kick_Side", "Unarmed_Kick_Low",
                "Unarmed_Combo1", "Unarmed_Combo2", "Unarmed_Combo3",
                "Unarmed_Grapple_Grab", "Unarmed_Grapple_Throw", "Unarmed_Grapple_Hold",
                "Unarmed_Special1", "Unarmed_Special2"
            };
            foreach (var attack in unarmedAttacks)
            {
                AddEntry(attack, "Combat", 16, 15f, false, false, existingClips);
            }

            // 1H weapon attacks - 14 frames per ANIMATION_DESIGN_PLAN
            string[] weaponTypes1H = { "1HSword", "1HDagger", "1HMace", "1HSpear", "1HGun" };
            string[] attacks1H = {
                "Attack_Slash", "Attack_Thrust", "Attack_Overhead", "Attack_Backhand",
                "Attack_Combo1", "Attack_Combo2", "Attack_Combo3",
                "Attack_Power", "Attack_Special"
            };
            foreach (var weapon in weaponTypes1H)
            {
                foreach (var attack in attacks1H)
                {
                    AddEntry($"{weapon}_{attack}", "Combat", 14, 15f, false, false, existingClips);
                }
            }

            // 2H weapon attacks - 18 frames per ANIMATION_DESIGN_PLAN
            string[] weaponTypes2H = { "2HSword", "2HAxe", "2HPolearm", "2HStaff", "2HGun" };
            string[] attacks2H = {
                "Attack_Slash", "Attack_Thrust", "Attack_Overhead", "Attack_Sweep",
                "Attack_Combo1", "Attack_Combo2", "Attack_Combo3",
                "Attack_Power", "Attack_Special"
            };
            foreach (var weapon in weaponTypes2H)
            {
                foreach (var attack in attacks2H)
                {
                    AddEntry($"{weapon}_{attack}", "Combat", 18, 15f, false, false, existingClips);
                }
            }

            // Dual wield attacks - 14 frames
            string[] dualAttacks = {
                "DualWield_Attack_LeftSlash", "DualWield_Attack_RightSlash", "DualWield_Attack_CrossSlash",
                "DualWield_Attack_DoubleThrust", "DualWield_Attack_Flurry",
                "DualWield_Combo1", "DualWield_Combo2", "DualWield_Combo3",
                "DualWield_Attack_Power", "DualWield_Attack_Special"
            };
            foreach (var attack in dualAttacks)
            {
                AddEntry(attack, "Combat", 14, 15f, false, false, existingClips);
            }

            // Ranged attacks - 12 frames
            string[] rangedWeapons = { "Bow", "Crossbow" };
            string[] rangedAttacks = {
                "Draw", "Aim_Start", "Aim_Hold", "Fire", "Fire_Quick",
                "Reload", "Special_MultiShot", "Special_PowerShot"
            };
            foreach (var weapon in rangedWeapons)
            {
                foreach (var attack in rangedAttacks)
                {
                    bool isHold = attack.Contains("Hold");
                    AddEntry($"{weapon}_{attack}", "Combat", isHold ? 8 : 12, 15f, isHold, false, existingClips);
                }
            }

            // Shield actions - 8 frames
            string[] shieldActions = {
                "Shield_Block_High", "Shield_Block_Mid", "Shield_Block_Low",
                "Shield_Block_Impact", "Shield_Bash", "Shield_Slam",
                "Shield_Raise", "Shield_Lower"
            };
            foreach (var action in shieldActions)
            {
                AddEntry(action, "Combat", 8, 15f, false, false, existingClips);
            }

            // Defensive actions
            string[] defensiveActions = {
                "Dodge_Left", "Dodge_Right", "Dodge_Back", "Dodge_Forward",
                "Roll_Left", "Roll_Right", "Roll_Back", "Roll_Forward",
                "Parry_High", "Parry_Mid", "Parry_Low", "Parry_Riposte",
                "Block_Start", "Block_Hold", "Block_End", "Block_Stagger"
            };
            foreach (var action in defensiveActions)
            {
                bool isHold = action.Contains("Hold");
                int frames = action.Contains("Roll") ? 12 : (action.Contains("Dodge") ? 10 : 8);
                AddEntry(action, "Combat", frames, 15f, isHold, false, existingClips);
            }

            // Combat utility actions
            string[] utilityActions = {
                "Sheathe_1H", "Sheathe_2H", "Sheathe_Bow", "Sheathe_Shield",
                "Unsheathe_1H", "Unsheathe_2H", "Unsheathe_Bow", "Unsheathe_Shield",
                "Stance_Change_Offensive", "Stance_Change_Defensive", "Stance_Change_Balanced",
                "Taunt1", "Taunt2", "Taunt3",
                "Victory1", "Victory2", "Victory3",
                "Defeat1", "Defeat2",
                "Ready_Combat", "Ready_Idle"
            };
            foreach (var action in utilityActions)
            {
                AddEntry(action, "Combat", 12, 15f, false, false, existingClips);
            }
        }

        /// <summary>
        /// Generate magic entries for all spell types.
        /// ~80 entries across generic, elemental, school-specific, channeling, utility
        /// </summary>
        private void GenerateMagicEntries(Dictionary<string, AnimationClip> existingClips)
        {
            // Generic casting - frames vary by cast speed
            AddEntry("Cast_Quick", "Magic", 6, 15f, false, false, existingClips);
            AddEntry("Cast_Short", "Magic", 10, 15f, false, false, existingClips);
            AddEntry("Cast_Medium", "Magic", 12, 15f, false, false, existingClips);
            AddEntry("Cast_Long", "Magic", 16, 15f, false, false, existingClips);
            AddEntry("Cast_Ritual", "Magic", 20, 15f, false, false, existingClips);

            // Cast directions
            string[] castDirections = { "Cast_Forward", "Cast_Up", "Cast_Down", "Cast_Area", "Cast_Self", "Cast_Ground" };
            foreach (var cast in castDirections)
            {
                AddEntry(cast, "Magic", 12, 15f, false, false, existingClips);
            }

            // Elemental casting
            string[] elements = { "Fire", "Ice", "Lightning", "Earth", "Wind", "Water", "Light", "Dark" };
            string[] elementalActions = { "Cast", "Channel", "Release" };
            foreach (var element in elements)
            {
                foreach (var action in elementalActions)
                {
                    bool isChannel = action == "Channel";
                    AddEntry($"{element}_{action}", "Magic", isChannel ? 12 : 10, 15f, isChannel, false, existingClips);
                }
            }

            // Magic school casting
            string[] schools = { "Arcane", "Divine", "Nature", "Necromancy", "Illusion", "Enchantment" };
            foreach (var school in schools)
            {
                AddEntry($"{school}_Cast", "Magic", 12, 15f, false, false, existingClips);
                AddEntry($"{school}_Channel", "Magic", 12, 15f, true, false, existingClips);
            }

            // Channeling animations
            string[] channelingActions = {
                "Channel_Start", "Channel_Loop", "Channel_End",
                "Channel_Beam_Start", "Channel_Beam_Hold", "Channel_Beam_End",
                "Channel_Summon", "Channel_Heal", "Channel_Drain"
            };
            foreach (var action in channelingActions)
            {
                bool isLoop = action.Contains("Loop") || action.Contains("Hold");
                AddEntry(action, "Magic", 12, 15f, isLoop, false, existingClips);
            }

            // Magic utility
            string[] magicUtility = {
                "Meditate_Start", "Meditate_Loop", "Meditate_End",
                "Read_Scroll", "Read_Tome", "Use_Wand", "Use_Staff",
                "Summon_Start", "Summon_Loop", "Summon_End",
                "Teleport_Out", "Teleport_In", "Blink"
            };
            foreach (var action in magicUtility)
            {
                bool isLoop = action.Contains("Loop");
                AddEntry(action, "Magic", 12, 15f, isLoop, false, existingClips);
            }
        }

        /// <summary>
        /// Generate death and hit reaction entries.
        /// ~60 entries for deaths, hits, knockback, knockdown, status effects
        /// </summary>
        private void GenerateDeathReactionEntries(Dictionary<string, AnimationClip> existingClips)
        {
            // Death animations - 20 frames per ANIMATION_DESIGN_PLAN
            for (int i = 1; i <= 5; i++)
            {
                AddEntry($"Death{i}", "DeathReaction", 20, 15f, false, false, existingClips);
            }
            string[] deathTypes = {
                "Death_Forward", "Death_Backward", "Death_Left", "Death_Right",
                "Death_Spin", "Death_Collapse", "Death_Dramatic",
                "Death_Drowning", "Death_Burning", "Death_Frozen",
                "Death_Electrocuted", "Death_Poisoned", "Death_Disintegrate"
            };
            foreach (var death in deathTypes)
            {
                AddEntry(death, "DeathReaction", 20, 15f, false, false, existingClips);
            }

            // Hit reactions
            string[] hitTypes = { "Light", "Medium", "Heavy" };
            string[] hitDirections = { "Front", "Back", "Left", "Right" };
            int[] hitFrames = { 8, 10, 12 };
            for (int i = 0; i < hitTypes.Length; i++)
            {
                foreach (var dir in hitDirections)
                {
                    AddEntry($"Hit_{hitTypes[i]}_{dir}", "DeathReaction", hitFrames[i], 15f, false, false, existingClips);
                }
            }

            // Additional hit reactions
            string[] additionalHits = {
                "Hit_Head", "Hit_Torso", "Hit_ArmLeft", "Hit_ArmRight", "Hit_LegLeft", "Hit_LegRight",
                "Hit_Critical", "Hit_Blocked"
            };
            foreach (var hit in additionalHits)
            {
                AddEntry(hit, "DeathReaction", 10, 15f, false, false, existingClips);
            }

            // Knockback and knockdown
            string[] knockActions = {
                "Knockback_Small", "Knockback_Medium", "Knockback_Large",
                "Knockdown_Front", "Knockdown_Back",
                "Knockdown_FlyingFront", "Knockdown_FlyingBack",
                "GetUp_Front", "GetUp_Back", "GetUp_Quick",
                "Stagger_Forward", "Stagger_Back", "Stagger_Left", "Stagger_Right"
            };
            foreach (var action in knockActions)
            {
                int frames = action.Contains("GetUp") ? 12 : (action.Contains("Knockdown") ? 14 : 10);
                AddEntry(action, "DeathReaction", frames, 15f, false, false, existingClips);
            }

            // Status effect reactions
            string[] statusEffects = {
                "Status_Stunned_Start", "Status_Stunned_Loop", "Status_Stunned_End",
                "Status_Poisoned", "Status_Burning", "Status_Frozen",
                "Status_Electrocuted", "Status_Confused", "Status_Feared",
                "Status_Slowed", "Status_Hasted", "Status_Buffed"
            };
            foreach (var status in statusEffects)
            {
                bool isLoop = status.Contains("Loop");
                AddEntry(status, "DeathReaction", 10, 15f, isLoop, false, existingClips);
            }
        }

        /// <summary>
        /// Generate interaction entries.
        /// ~80 entries for world objects, NPCs, items, crafting, etc.
        /// </summary>
        private void GenerateInteractionEntries(Dictionary<string, AnimationClip> existingClips)
        {
            // World object interactions
            string[] worldInteractions = {
                "Interact_Door_Open", "Interact_Door_Close", "Interact_Door_Knock",
                "Interact_Chest_Open", "Interact_Chest_Close", "Interact_Chest_Search",
                "Interact_Lever_Pull", "Interact_Button_Press", "Interact_Wheel_Turn",
                "Interact_PickUp_Low", "Interact_PickUp_Mid", "Interact_PickUp_High",
                "Interact_Place_Low", "Interact_Place_Mid", "Interact_Place_High",
                "Interact_Push", "Interact_Pull", "Interact_Carry"
            };
            foreach (var action in worldInteractions)
            {
                AddEntry(action, "Interaction", 12, 15f, false, false, existingClips);
            }

            // NPC interactions
            string[] npcInteractions = {
                "Talk_Start", "Talk_Loop", "Talk_End",
                "Talk_Gesture1", "Talk_Gesture2", "Talk_Gesture3",
                "Listen", "Agree", "Disagree", "Shrug", "Think",
                "Give_Item", "Receive_Item", "Trade",
                "Greet_Bow", "Greet_Wave", "Greet_Handshake", "Greet_Salute"
            };
            foreach (var action in npcInteractions)
            {
                bool isLoop = action.Contains("Loop");
                AddEntry(action, "Interaction", 12, 15f, isLoop, false, existingClips);
            }

            // Item use
            string[] itemUse = {
                "Use_Potion", "Use_Food", "Use_Drink",
                "Use_Scroll", "Use_Book", "Use_Key",
                "Use_Tool", "Use_Instrument", "Use_Torch",
                "Equip_Helmet", "Equip_Armor", "Equip_Weapon", "Equip_Shield",
                "Unequip_Helmet", "Unequip_Armor", "Unequip_Weapon", "Unequip_Shield"
            };
            foreach (var action in itemUse)
            {
                AddEntry(action, "Interaction", 12, 15f, false, false, existingClips);
            }

            // Crafting
            string[] craftingActions = {
                "Craft_Anvil_Start", "Craft_Anvil_Loop", "Craft_Anvil_End",
                "Craft_Alchemy_Start", "Craft_Alchemy_Loop", "Craft_Alchemy_End",
                "Craft_Cooking_Start", "Craft_Cooking_Loop", "Craft_Cooking_End",
                "Craft_Tailoring_Start", "Craft_Tailoring_Loop", "Craft_Tailoring_End",
                "Craft_Woodworking_Start", "Craft_Woodworking_Loop", "Craft_Woodworking_End"
            };
            foreach (var action in craftingActions)
            {
                bool isLoop = action.Contains("Loop");
                AddEntry(action, "Interaction", 14, 15f, isLoop, false, existingClips);
            }

            // Gathering
            string[] gatheringActions = {
                "Gather_Mine", "Gather_Chop", "Gather_Harvest", "Gather_Fish",
                "Gather_Dig", "Gather_Forage", "Gather_Skin", "Gather_Collect"
            };
            foreach (var action in gatheringActions)
            {
                AddEntry(action, "Interaction", 16, 15f, false, false, existingClips);
            }
        }

        /// <summary>
        /// Generate emote entries.
        /// ~100 entries for social expressions, dances, gestures, poses
        /// </summary>
        private void GenerateEmoteEntries(Dictionary<string, AnimationClip> existingClips)
        {
            // Social emotes
            string[] socialEmotes = {
                "Emote_Wave", "Emote_Bow", "Emote_Salute", "Emote_Curtsy",
                "Emote_Clap", "Emote_Cheer", "Emote_Laugh", "Emote_Cry",
                "Emote_Angry", "Emote_Sad", "Emote_Happy", "Emote_Scared",
                "Emote_Confused", "Emote_Surprised", "Emote_Disgusted", "Emote_Bored",
                "Emote_Yes", "Emote_No", "Emote_Maybe", "Emote_ThumbsUp", "Emote_ThumbsDown",
                "Emote_Point", "Emote_Beckon", "Emote_Shoo", "Emote_Stop"
            };
            foreach (var emote in socialEmotes)
            {
                AddEntry(emote, "Emote", 12, 15f, false, false, existingClips);
            }

            // Dance emotes - looping
            string[] danceEmotes = {
                "Dance1", "Dance2", "Dance3", "Dance4", "Dance5",
                "Dance_Slow", "Dance_Fast", "Dance_Silly", "Dance_Formal", "Dance_Victory"
            };
            foreach (var dance in danceEmotes)
            {
                AddEntry(dance, "Emote", 16, 15f, true, false, existingClips);
            }

            // Action emotes
            string[] actionEmotes = {
                "Emote_Sit_Ground_Start", "Emote_Sit_Ground_Loop", "Emote_Sit_Ground_End",
                "Emote_Sit_Chair_Start", "Emote_Sit_Chair_Loop", "Emote_Sit_Chair_End",
                "Emote_Lie_Down_Start", "Emote_Lie_Down_Loop", "Emote_Lie_Down_End",
                "Emote_Kneel_Start", "Emote_Kneel_Loop", "Emote_Kneel_End",
                "Emote_Sleep_Start", "Emote_Sleep_Loop", "Emote_Sleep_End"
            };
            foreach (var emote in actionEmotes)
            {
                bool isLoop = emote.Contains("Loop");
                AddEntry(emote, "Emote", isLoop ? 8 : 10, 15f, isLoop, false, existingClips);
            }

            // Expression emotes
            string[] expressionEmotes = {
                "Emote_Yawn", "Emote_Stretch", "Emote_Sneeze", "Emote_Cough",
                "Emote_Shiver", "Emote_Sweat", "Emote_Facepalm", "Emote_Flex",
                "Emote_Whistle", "Emote_Hum", "Emote_Sing", "Emote_Pray",
                "Emote_Meditate", "Emote_Exercise", "Emote_Eat", "Emote_Drink"
            };
            foreach (var emote in expressionEmotes)
            {
                AddEntry(emote, "Emote", 12, 15f, false, false, existingClips);
            }

            // Pose emotes - static poses
            string[] poseEmotes = {
                "Pose_Heroic", "Pose_Thoughtful", "Pose_Casual", "Pose_Formal",
                "Pose_Combat_Ready", "Pose_Defensive", "Pose_Aggressive",
                "Pose_Sitting", "Pose_Kneeling", "Pose_Lying"
            };
            foreach (var pose in poseEmotes)
            {
                AddEntry(pose, "Emote", 1, 15f, true, true, existingClips);
            }

            // Reaction emotes
            string[] reactionEmotes = {
                "React_Shock", "React_Awe", "React_Disappointment", "React_Relief",
                "React_Excitement", "React_Realization", "React_Frustration", "React_Celebration"
            };
            foreach (var react in reactionEmotes)
            {
                AddEntry(react, "Emote", 14, 15f, false, false, existingClips);
            }
        }

        /// <summary>
        /// Generate spell effect entries.
        /// ~40 entries for visual spell effects on the caster
        /// </summary>
        private void GenerateSpellEffectEntries(Dictionary<string, AnimationClip> existingClips)
        {
            // Buff effects
            string[] buffEffects = {
                "Effect_Buff_Strength", "Effect_Buff_Agility", "Effect_Buff_Intelligence",
                "Effect_Buff_Defense", "Effect_Buff_Speed", "Effect_Buff_Regen",
                "Effect_Shield_Magic", "Effect_Shield_Physical", "Effect_Shield_Elemental",
                "Effect_Aura_Holy", "Effect_Aura_Unholy", "Effect_Aura_Nature"
            };
            foreach (var effect in buffEffects)
            {
                AddEntry(effect, "SpellEffect", 10, 15f, true, false, existingClips);
            }

            // Debuff effects
            string[] debuffEffects = {
                "Effect_Debuff_Weakness", "Effect_Debuff_Slow", "Effect_Debuff_Confusion",
                "Effect_Debuff_Poison", "Effect_Debuff_Burn", "Effect_Debuff_Freeze",
                "Effect_Debuff_Shock", "Effect_Debuff_Curse", "Effect_Debuff_Silence"
            };
            foreach (var effect in debuffEffects)
            {
                AddEntry(effect, "SpellEffect", 10, 15f, true, false, existingClips);
            }

            // Transform effects
            string[] transformEffects = {
                "Transform_Start", "Transform_Loop", "Transform_End",
                "Transform_Polymorph", "Transform_Grow", "Transform_Shrink",
                "Transform_Ethereal", "Transform_Stone", "Transform_Invisible"
            };
            foreach (var effect in transformEffects)
            {
                bool isLoop = effect.Contains("Loop");
                AddEntry(effect, "SpellEffect", 12, 15f, isLoop, false, existingClips);
            }

            // Healing and resurrection
            string[] healEffects = {
                "Effect_Heal_Self", "Effect_Heal_Received", "Effect_Heal_Regen",
                "Effect_Resurrect_Start", "Effect_Resurrect_Rise", "Effect_Resurrect_Complete"
            };
            foreach (var effect in healEffects)
            {
                AddEntry(effect, "SpellEffect", 14, 15f, false, false, existingClips);
            }
        }

        /// <summary>
        /// Generate monster-specific entries.
        /// ~80 entries for creature-specific animations
        /// </summary>
        private void GenerateMonsterEntries(Dictionary<string, AnimationClip> existingClips)
        {
            // Generic monster actions (can be used by any monster type)
            string[] monsterBasics = {
                "Monster_Idle", "Monster_Walk", "Monster_Run", "Monster_Turn",
                "Monster_Attack1", "Monster_Attack2", "Monster_Attack3",
                "Monster_Special1", "Monster_Special2",
                "Monster_Hit", "Monster_Death", "Monster_Spawn", "Monster_Despawn"
            };
            foreach (var action in monsterBasics)
            {
                bool isIdle = action.Contains("Idle");
                int frames = action.Contains("Death") ? 20 : (action.Contains("Attack") ? 14 : 12);
                AddEntry(action, "Monster", frames, 15f, isIdle, false, existingClips);
            }

            // Quadruped actions
            string[] quadrupedActions = {
                "Quadruped_Idle", "Quadruped_Walk", "Quadruped_Run", "Quadruped_Sprint",
                "Quadruped_Attack_Bite", "Quadruped_Attack_Claw", "Quadruped_Attack_Charge",
                "Quadruped_Howl", "Quadruped_Growl", "Quadruped_Eat",
                "Quadruped_Sit", "Quadruped_Lie", "Quadruped_Sleep"
            };
            foreach (var action in quadrupedActions)
            {
                bool isIdle = action.Contains("Idle") || action.Contains("Sit") || action.Contains("Lie") || action.Contains("Sleep");
                int frames = action.Contains("Attack") ? 14 : 12;
                AddEntry(action, "Monster", frames, 15f, isIdle, false, existingClips);
            }

            // Flying creature actions
            string[] flyingActions = {
                "Flying_Idle", "Flying_Fly", "Flying_Glide", "Flying_Dive", "Flying_Rise",
                "Flying_Attack_Swoop", "Flying_Attack_Grab", "Flying_Attack_Breath",
                "Flying_Land", "Flying_TakeOff", "Flying_Hover"
            };
            foreach (var action in flyingActions)
            {
                bool isLoop = action.Contains("Fly") || action.Contains("Hover") || action.Contains("Glide");
                AddEntry(action, "Monster", 12, 15f, isLoop, false, existingClips);
            }

            // Aquatic creature actions
            string[] aquaticActions = {
                "Aquatic_Idle", "Aquatic_Swim", "Aquatic_SwimFast", "Aquatic_Float",
                "Aquatic_Attack_Bite", "Aquatic_Attack_Tail", "Aquatic_Attack_Ink",
                "Aquatic_Surface", "Aquatic_Dive", "Aquatic_Breach"
            };
            foreach (var action in aquaticActions)
            {
                bool isLoop = action.Contains("Swim") || action.Contains("Float");
                AddEntry(action, "Monster", 12, 15f, isLoop, false, existingClips);
            }

            // Undead actions
            string[] undeadActions = {
                "Undead_Idle", "Undead_Walk", "Undead_Shamble", "Undead_Crawl",
                "Undead_Attack_Claw", "Undead_Attack_Bite", "Undead_Attack_Grab",
                "Undead_Rise", "Undead_Collapse", "Undead_Moan"
            };
            foreach (var action in undeadActions)
            {
                bool isIdle = action.Contains("Idle");
                int frames = action.Contains("Rise") || action.Contains("Collapse") ? 16 : 12;
                AddEntry(action, "Monster", frames, 15f, isIdle, false, existingClips);
            }

            // Boss-specific actions
            string[] bossActions = {
                "Boss_Intro", "Boss_Taunt", "Boss_Enrage",
                "Boss_Attack_AoE", "Boss_Attack_Ultimate",
                "Boss_Summon", "Boss_Transform",
                "Boss_Phase2_Transition", "Boss_Death_Dramatic"
            };
            foreach (var action in bossActions)
            {
                AddEntry(action, "Monster", 20, 15f, false, false, existingClips);
            }
        }

        #endregion

        /// <summary>
        /// Get count of entries with assigned clips.
        /// </summary>
        public int GetClipCount()
        {
            int count = 0;
            foreach (var entry in Entries)
            {
                if (entry.HasClip) count++;
            }
            return count;
        }

        /// <summary>
        /// Get count of enabled entries.
        /// </summary>
        public int GetEnabledCount()
        {
            int count = 0;
            foreach (var entry in Entries)
            {
                if (entry.Enabled) count++;
            }
            return count;
        }

        #region Bulk Selection Helpers

        /// <summary>
        /// Get all unique category names from entries.
        /// </summary>
        public List<string> GetAllCategories()
        {
            var categories = new HashSet<string>();
            foreach (var entry in Entries)
            {
                if (!string.IsNullOrEmpty(entry.Category))
                    categories.Add(entry.Category);
            }
            var result = new List<string>(categories);
            result.Sort();
            return result;
        }

        /// <summary>
        /// Extract the weapon stance prefix from an action name.
        /// E.g., "Relaxed_Idle" returns "Relaxed", "1HSword_Walk" returns "1HSword".
        /// Returns null for actions without a stance prefix.
        /// </summary>
        public static string GetStanceFromActionName(string actionName)
        {
            if (string.IsNullOrEmpty(actionName))
                return null;

            // Known stance prefixes
            string[] stances = {
                "Relaxed", "Unarmed", "1HSword", "1HDagger", "1HSpear", "1HMace",
                "1HGun", "1HShield", "DualWield", "2HSword", "2HAxe", "2HPolearm",
                "2HStaff", "Bow", "Crossbow", "2HGun"
            };

            foreach (var stance in stances)
            {
                if (actionName.StartsWith(stance + "_"))
                    return stance;
            }

            return null;
        }

        /// <summary>
        /// Get all unique weapon stances present in the entries.
        /// </summary>
        public List<string> GetAllStances()
        {
            var stances = new HashSet<string>();
            foreach (var entry in Entries)
            {
                var stance = GetStanceFromActionName(entry.ActionName);
                if (stance != null)
                    stances.Add(stance);
            }
            var result = new List<string>(stances);
            // Sort in a logical order
            string[] orderedStances = {
                "Relaxed", "Unarmed", "1HSword", "1HDagger", "1HSpear", "1HMace",
                "1HGun", "1HShield", "DualWield", "2HSword", "2HAxe", "2HPolearm",
                "2HStaff", "Bow", "Crossbow", "2HGun"
            };
            result.Sort((a, b) => {
                int indexA = System.Array.IndexOf(orderedStances, a);
                int indexB = System.Array.IndexOf(orderedStances, b);
                if (indexA < 0) indexA = int.MaxValue;
                if (indexB < 0) indexB = int.MaxValue;
                return indexA.CompareTo(indexB);
            });
            return result;
        }

        /// <summary>
        /// Enable or disable all entries in a specific category.
        /// </summary>
        public void SetEnabledByCategory(string category, bool enabled)
        {
            foreach (var entry in Entries)
            {
                if (entry.Category == category)
                    entry.Enabled = enabled;
            }
        }

        /// <summary>
        /// Enable or disable all entries for a specific weapon stance.
        /// </summary>
        public void SetEnabledByStance(string stance, bool enabled)
        {
            foreach (var entry in Entries)
            {
                var entryStance = GetStanceFromActionName(entry.ActionName);
                if (entryStance == stance)
                    entry.Enabled = enabled;
            }
        }

        /// <summary>
        /// Enable or disable all entries.
        /// </summary>
        public void SetAllEnabled(bool enabled)
        {
            foreach (var entry in Entries)
            {
                entry.Enabled = enabled;
            }
        }

        /// <summary>
        /// Invert the enabled state of all entries.
        /// </summary>
        public void InvertEnabled()
        {
            foreach (var entry in Entries)
            {
                entry.Enabled = !entry.Enabled;
            }
        }

        /// <summary>
        /// Get count of enabled entries in a specific category.
        /// </summary>
        public int GetEnabledCountByCategory(string category)
        {
            int count = 0;
            foreach (var entry in Entries)
            {
                if (entry.Category == category && entry.Enabled)
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Get total count of entries in a specific category.
        /// </summary>
        public int GetCountByCategory(string category)
        {
            int count = 0;
            foreach (var entry in Entries)
            {
                if (entry.Category == category)
                    count++;
            }
            return count;
        }

        #endregion
    }
}
