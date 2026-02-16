using UnityEngine;
using UnityEditor;
using SpriteGeneration.Core;
using SpriteGeneration.Configuration;
using SpriteGeneration.Utilities;
using SpriteGeneration.Rendering;
using SpriteGeneration.Processing;
using System.IO;
using System.Collections.Generic;
using System.Linq;
// Alias to avoid conflict with UnityEditor.BodyPart
using BodyPart = SpriteGeneration.Configuration.BodyPart;

namespace SpriteGeneration.Editor
{
    /// <summary>
    /// Main editor window for sprite generation
    /// </summary>
    public class SpriteGenerationWindow : EditorWindow
    {
        private SpriteGenerationPipeline pipeline;
        private MaskRenderController maskRenderer;
        private SetupValidator setupValidator;
        private SpriteGenConfig config;

        private Vector2 scrollPosition;
        private bool showSetupSection = true;
        private bool showConfigSection = true;
        private bool showValidationSection = true;
        private bool showProgressSection = true;

        private SetupValidator.ValidationResult lastValidationResult;
        private string statusMessage = "Ready";
        private float progress = 0f;

        // Mask character selection
        private const string MASK_CHARACTERS_FOLDER = "Assets/SpriteGeneration/MaskCharacters";
        private string[] availableMaskPrefabs;
        private int selectedMaskIndex = 0;
        private GameObject selectedMaskPrefab;

        // Armor class selection (in header)
        private ArmorClass selectedArmorClass = ArmorClass.Naked;
        private int selectedArmorItemIndex = 0;

        // Item generation section foldout state
        private bool showItemGenerationSection = false;

        // VFX mode
        private bool showVFXSection = true;

        [MenuItem("Tools/Sprite Generation/Open Generator Window")]
        public static void ShowWindow()
        {
            var window = GetWindow<SpriteGenerationWindow>("Sprite Generator");
            window.minSize = new Vector2(500, 600);
            window.Show();
        }

        [MenuItem("Tools/Sprite Generation/Generate All Action IDs Config (One-Time)")]
        public static void GenerateAllActionIdsConfig()
        {
            if (!EditorUtility.DisplayDialog("Generate All Action IDs",
                "This will create a new DefaultConfig.json with ALL allocated action IDs (~7000 entries).\n\n" +
                "WARNING: If DefaultConfig.json already exists, it will be OVERWRITTEN!\n\n" +
                "This is a ONE-TIME operation. After generating, you should manually edit the JSON to add SourceClipName values over time.\n\n" +
                "Continue?",
                "Generate", "Cancel"))
            {
                return;
            }

            GenerateAllActionIdsConfigFile();
        }

        private static void GenerateAllActionIdsConfigFile()
        {
            var animations = new List<AnimationConfigData>();

            // === LOCOMOTION (1-700) ===
            string[] stanceNames = { "Relaxed", "Unarmed", "1HSword", "1HDagger", "1HSpear", "1HMace", "1HGun",
                                     "1HShield", "DualWield", "2HSword", "2HAxe", "2HPolearm", "2HStaff",
                                     "Bow", "Crossbow", "2HGun" };
            string[] locomotionActions = { "Idle", "IdleVariant1", "IdleVariant2", "IdleVariant3", "Walk", "Run",
                                           "Sprint", "Jump", "JumpForward", "Fall", "Land", "LandHard" };

            // Per-stance locomotion (1-672)
            for (int stance = 0; stance < 16; stance++)
            {
                int stanceStart = 1 + (stance * 42);
                for (int action = 0; action < 12; action++)
                {
                    int actionId = stanceStart + action;
                    string actionName = $"{stanceNames[stance]}_{locomotionActions[action]}";
                    bool isLooping = action == 0 || action == 1 || action == 2 || action == 3 || action == 4 || action == 5 || action == 6 || action == 9;
                    animations.Add(CreateAnimConfig(actionName, actionId, "Locomotion", isLooping));
                }
                // Reserved slots (12-41) per stance - skip for now
            }

            // Universal locomotion (673-700)
            AddUniversalLocomotion(animations);

            // === COMBAT (701-2000) ===
            AddCombatActions(animations);

            // === MAGIC/CASTING (2001-2650) ===
            AddMagicActions(animations);

            // === DEATH/HIT REACTIONS (2651-3000) ===
            AddDeathReactionActions(animations);

            // === INTERACTIONS (3001-3650) ===
            AddInteractionActions(animations);

            // === EMOTES/SOCIAL (3651-5300) ===
            AddEmoteActions(animations);

            // === SPELL EFFECTS (5301-5950) ===
            AddSpellEffectActions(animations);

            // === MONSTER-SPECIFIC (5951-7152) ===
            AddMonsterActions(animations);

            // Build the config data
            var configData = new DefaultConfigData
            {
                Version = "6.0",
                SelectedArmorClass = "Naked",
                SelectedRace = "Human",
                SelectedBodyType = "Male",
                ArmorItemIndex = 0,
                GenerateCompleteBody = true,
                Animations = animations,
                Rendering = new RenderingConfigData
                {
                    UseOrthographic = true,
                    OrthographicSize = 6f,
                    PixelDensity = 44f,
                    TargetChunkSize = 2,
                    Resolution = 512,
                    PixelSize = 2,
                    CameraFOV = 25.4f,
                    NumFrames = 10
                },
                Lighting = new LightingConfigData
                {
                    MainLightIntensity = 0.65f,
                    MainLightShadowStrength = 1f,
                    AmbientLightIntensity = 0.2f,
                    UnlitAmbientIntensity = 0f
                },
                Output = new OutputConfigData
                {
                    BasePath = "E:/Arena/Art/Source/Mobiles/Character",
                    GeneratePNG = true,
                    GenerateTIFF = true,
                    GenerateGIF = true,
                    GifDuration = 100
                }
            };

            // Save to file
            string defaultPath = "Assets/SpriteGeneration/DefaultConfig.json";
            string directory = Path.GetDirectoryName(defaultPath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonUtility.ToJson(configData, true);
            File.WriteAllText(defaultPath, json);
            AssetDatabase.Refresh();

            Debug.Log($"Generated DefaultConfig.json with {animations.Count} action IDs");
            EditorUtility.DisplayDialog("Success",
                $"Generated DefaultConfig.json with {animations.Count} action IDs.\n\n" +
                $"Path: {defaultPath}\n\n" +
                "You can now manually edit this file to add SourceClipName values.",
                "OK");
        }

        private static AnimationConfigData CreateAnimConfig(string name, int index, string category, bool looping, int directions = 8, int frames = 10)
        {
            return new AnimationConfigData
            {
                Enabled = true,
                ActionName = name,
                ActionIndex = index,
                Category = category,
                SourceClipName = "",
                NumFrames = frames,
                FramesPerSecond = 15f,
                Looping = looping,
                Directions = directions,
                GIFFrameDuration = 66
            };
        }

        private static void AddUniversalLocomotion(List<AnimationConfigData> animations)
        {
            // Swimming (673-682)
            animations.Add(CreateAnimConfig("Swim", 673, "Locomotion", true));
            animations.Add(CreateAnimConfig("SwimIdle", 674, "Locomotion", true));
            animations.Add(CreateAnimConfig("SwimUp", 675, "Locomotion", true));
            animations.Add(CreateAnimConfig("SwimDown", 676, "Locomotion", true));
            animations.Add(CreateAnimConfig("SwimSurface", 677, "Locomotion", false));
            animations.Add(CreateAnimConfig("SwimSubmerge", 678, "Locomotion", false));
            animations.Add(CreateAnimConfig("SwimSprint", 679, "Locomotion", true));

            // Climbing (683-692)
            animations.Add(CreateAnimConfig("Climb", 683, "Locomotion", true));
            animations.Add(CreateAnimConfig("ClimbDown", 684, "Locomotion", true));
            animations.Add(CreateAnimConfig("ClimbIdle", 685, "Locomotion", true));
            animations.Add(CreateAnimConfig("ClimbStart", 686, "Locomotion", false));
            animations.Add(CreateAnimConfig("ClimbEnd", 687, "Locomotion", false));
            animations.Add(CreateAnimConfig("ClimbJump", 688, "Locomotion", false));
            animations.Add(CreateAnimConfig("ClimbFall", 689, "Locomotion", false));
            animations.Add(CreateAnimConfig("LadderUp", 690, "Locomotion", true));
            animations.Add(CreateAnimConfig("LadderDown", 691, "Locomotion", true));
            animations.Add(CreateAnimConfig("LadderIdle", 692, "Locomotion", true));

            // Crouching/Sneaking (693-697)
            animations.Add(CreateAnimConfig("CrouchIdle", 693, "Locomotion", true));
            animations.Add(CreateAnimConfig("CrouchWalk", 694, "Locomotion", true));
            animations.Add(CreateAnimConfig("CrouchToStand", 695, "Locomotion", false));
            animations.Add(CreateAnimConfig("StandToCrouch", 696, "Locomotion", false));

            // Miscellaneous (698-700)
            animations.Add(CreateAnimConfig("Slide", 698, "Locomotion", true));
            animations.Add(CreateAnimConfig("Vault", 699, "Locomotion", false));
            animations.Add(CreateAnimConfig("Balance", 700, "Locomotion", true));
        }

        private static void AddCombatActions(List<AnimationConfigData> animations)
        {
            // Unarmed (701-800) - Note: idle is handled by locomotion stance (action 43)
            for (int i = 1; i <= 6; i++) animations.Add(CreateAnimConfig($"UnarmedAttack{i}", 701 + i, "Combat", false));
            for (int i = 1; i <= 10; i++) animations.Add(CreateAnimConfig($"UnarmedCombo{i}", 709 + i, "Combat", false));
            animations.Add(CreateAnimConfig("UnarmedBlock", 720, "Combat", true));
            animations.Add(CreateAnimConfig("UnarmedBlockHit", 721, "Combat", false));
            animations.Add(CreateAnimConfig("UnarmedParry", 722, "Combat", false));
            animations.Add(CreateAnimConfig("UnarmedCounter", 723, "Combat", false));
            for (int i = 1; i <= 3; i++) animations.Add(CreateAnimConfig($"UnarmedKick{i}", 729 + i, "Combat", false));
            animations.Add(CreateAnimConfig("UnarmedGrapple", 740, "Combat", false));
            animations.Add(CreateAnimConfig("UnarmedThrow", 741, "Combat", false));
            animations.Add(CreateAnimConfig("UnarmedTakedown", 742, "Combat", false));

            // 1H Weapons (801-950)
            animations.Add(CreateAnimConfig("1HIdle", 801, "Combat", true));
            for (int i = 1; i <= 8; i++) animations.Add(CreateAnimConfig($"1HAttack{i}", 801 + i, "Combat", false));
            for (int i = 1; i <= 20; i++) animations.Add(CreateAnimConfig($"1HCombo{i}", 809 + i, "Combat", false));
            animations.Add(CreateAnimConfig("1HBlock", 830, "Combat", true));
            animations.Add(CreateAnimConfig("1HBlockHit", 831, "Combat", false));
            animations.Add(CreateAnimConfig("1HParry", 832, "Combat", false));
            animations.Add(CreateAnimConfig("1HRiposte", 833, "Combat", false));
            animations.Add(CreateAnimConfig("1HThrust", 840, "Combat", false));
            animations.Add(CreateAnimConfig("1HOverhead", 841, "Combat", false));
            animations.Add(CreateAnimConfig("1HSweep", 842, "Combat", false));
            animations.Add(CreateAnimConfig("1HUppercut", 843, "Combat", false));
            for (int i = 1; i <= 20; i++) animations.Add(CreateAnimConfig($"1HSpecial{i}", 849 + i, "Combat", false));
            animations.Add(CreateAnimConfig("1HCharge", 870, "Combat", false));
            animations.Add(CreateAnimConfig("1HLeap", 871, "Combat", false));
            animations.Add(CreateAnimConfig("1HWhirlwind", 872, "Combat", false));

            // 2H Weapons (951-1100)
            animations.Add(CreateAnimConfig("2HIdle", 951, "Combat", true));
            for (int i = 1; i <= 8; i++) animations.Add(CreateAnimConfig($"2HAttack{i}", 951 + i, "Combat", false));
            for (int i = 1; i <= 20; i++) animations.Add(CreateAnimConfig($"2HCombo{i}", 959 + i, "Combat", false));
            animations.Add(CreateAnimConfig("2HBlock", 980, "Combat", true));
            animations.Add(CreateAnimConfig("2HBlockHit", 981, "Combat", false));
            animations.Add(CreateAnimConfig("2HParry", 982, "Combat", false));
            animations.Add(CreateAnimConfig("2HRiposte", 983, "Combat", false));
            animations.Add(CreateAnimConfig("2HThrust", 990, "Combat", false));
            animations.Add(CreateAnimConfig("2HOverhead", 991, "Combat", false));
            animations.Add(CreateAnimConfig("2HSweep", 992, "Combat", false));
            animations.Add(CreateAnimConfig("2HUppercut", 993, "Combat", false));
            animations.Add(CreateAnimConfig("2HSlam", 994, "Combat", false));
            for (int i = 1; i <= 20; i++) animations.Add(CreateAnimConfig($"2HSpecial{i}", 999 + i, "Combat", false));
            animations.Add(CreateAnimConfig("2HCharge", 1020, "Combat", false));
            animations.Add(CreateAnimConfig("2HLeap", 1021, "Combat", false));
            animations.Add(CreateAnimConfig("2HWhirlwind", 1022, "Combat", false));

            // Dual Wield (1101-1250)
            animations.Add(CreateAnimConfig("DualIdle", 1101, "Combat", true));
            for (int i = 1; i <= 8; i++) animations.Add(CreateAnimConfig($"DualAttack{i}", 1101 + i, "Combat", false));
            for (int i = 1; i <= 20; i++) animations.Add(CreateAnimConfig($"DualCombo{i}", 1109 + i, "Combat", false));
            animations.Add(CreateAnimConfig("DualBlock", 1130, "Combat", true));
            animations.Add(CreateAnimConfig("DualBlockHit", 1131, "Combat", false));
            animations.Add(CreateAnimConfig("DualParry", 1132, "Combat", false));
            animations.Add(CreateAnimConfig("DualRiposte", 1133, "Combat", false));
            animations.Add(CreateAnimConfig("DualFlurry", 1140, "Combat", false));
            animations.Add(CreateAnimConfig("DualCross", 1141, "Combat", false));
            for (int i = 1; i <= 20; i++) animations.Add(CreateAnimConfig($"DualSpecial{i}", 1149 + i, "Combat", false));

            // Ranged (1251-1400)
            animations.Add(CreateAnimConfig("BowIdle", 1251, "Combat", true));
            animations.Add(CreateAnimConfig("BowDraw", 1252, "Combat", false));
            animations.Add(CreateAnimConfig("BowHold", 1253, "Combat", true));
            animations.Add(CreateAnimConfig("BowRelease", 1254, "Combat", false));
            for (int i = 1; i <= 3; i++) animations.Add(CreateAnimConfig($"BowAttack{i}", 1254 + i, "Combat", false));
            animations.Add(CreateAnimConfig("BowPowerShot", 1258, "Combat", false));
            animations.Add(CreateAnimConfig("BowMultiShot", 1259, "Combat", false));
            animations.Add(CreateAnimConfig("BowRainArrows", 1260, "Combat", false));
            for (int i = 1; i <= 10; i++) animations.Add(CreateAnimConfig($"BowSpecial{i}", 1260 + i, "Combat", false));

            animations.Add(CreateAnimConfig("CrossbowIdle", 1271, "Combat", true));
            animations.Add(CreateAnimConfig("CrossbowLoad", 1272, "Combat", false));
            animations.Add(CreateAnimConfig("CrossbowAim", 1273, "Combat", true));
            animations.Add(CreateAnimConfig("CrossbowFire", 1274, "Combat", false));
            for (int i = 1; i <= 2; i++) animations.Add(CreateAnimConfig($"CrossbowAttack{i}", 1274 + i, "Combat", false));

            animations.Add(CreateAnimConfig("ThrowIdle", 1291, "Combat", true));
            animations.Add(CreateAnimConfig("ThrowWindup", 1292, "Combat", false));
            animations.Add(CreateAnimConfig("ThrowRelease", 1293, "Combat", false));
            animations.Add(CreateAnimConfig("ThrowQuick", 1294, "Combat", false));
            animations.Add(CreateAnimConfig("ThrowPower", 1295, "Combat", false));

            animations.Add(CreateAnimConfig("GunIdle", 1311, "Combat", true));
            animations.Add(CreateAnimConfig("GunAim", 1312, "Combat", true));
            animations.Add(CreateAnimConfig("GunFire", 1313, "Combat", false));
            animations.Add(CreateAnimConfig("GunReload", 1314, "Combat", false));

            // Shield (1401-1500)
            animations.Add(CreateAnimConfig("ShieldIdle", 1401, "Combat", true));
            animations.Add(CreateAnimConfig("ShieldBlock", 1402, "Combat", true));
            animations.Add(CreateAnimConfig("ShieldBlockHigh", 1403, "Combat", true));
            animations.Add(CreateAnimConfig("ShieldBlockLow", 1404, "Combat", true));
            animations.Add(CreateAnimConfig("ShieldBlockLeft", 1405, "Combat", true));
            animations.Add(CreateAnimConfig("ShieldBlockRight", 1406, "Combat", true));
            animations.Add(CreateAnimConfig("ShieldBlockHit", 1407, "Combat", false));
            animations.Add(CreateAnimConfig("ShieldBash", 1410, "Combat", false));
            animations.Add(CreateAnimConfig("ShieldSlam", 1411, "Combat", false));
            animations.Add(CreateAnimConfig("ShieldCharge", 1412, "Combat", false));
            animations.Add(CreateAnimConfig("ShieldThrow", 1413, "Combat", false));

            // Defensive (1501-1600)
            animations.Add(CreateAnimConfig("Dodge", 1501, "Combat", false));
            animations.Add(CreateAnimConfig("DodgeLeft", 1502, "Combat", false));
            animations.Add(CreateAnimConfig("DodgeRight", 1503, "Combat", false));
            animations.Add(CreateAnimConfig("DodgeBack", 1504, "Combat", false));
            animations.Add(CreateAnimConfig("DodgeForward", 1505, "Combat", false));
            animations.Add(CreateAnimConfig("Roll", 1510, "Combat", false));
            animations.Add(CreateAnimConfig("RollForward", 1511, "Combat", false));
            animations.Add(CreateAnimConfig("RollBack", 1512, "Combat", false));
            animations.Add(CreateAnimConfig("RollLeft", 1513, "Combat", false));
            animations.Add(CreateAnimConfig("RollRight", 1514, "Combat", false));
            animations.Add(CreateAnimConfig("Parry", 1520, "Combat", false));
            animations.Add(CreateAnimConfig("ParryHigh", 1521, "Combat", false));
            animations.Add(CreateAnimConfig("ParryLow", 1522, "Combat", false));
            animations.Add(CreateAnimConfig("ParryLeft", 1523, "Combat", false));
            animations.Add(CreateAnimConfig("ParryRight", 1524, "Combat", false));
            animations.Add(CreateAnimConfig("Riposte", 1530, "Combat", false));
            animations.Add(CreateAnimConfig("Deflect", 1540, "Combat", false));

            // Combat Utility (1601-1800)
            animations.Add(CreateAnimConfig("DrawWeapon", 1601, "Combat", false));
            animations.Add(CreateAnimConfig("Draw1H", 1602, "Combat", false));
            animations.Add(CreateAnimConfig("Draw2H", 1603, "Combat", false));
            animations.Add(CreateAnimConfig("DrawDual", 1604, "Combat", false));
            animations.Add(CreateAnimConfig("DrawBow", 1605, "Combat", false));
            animations.Add(CreateAnimConfig("DrawShield", 1606, "Combat", false));
            animations.Add(CreateAnimConfig("SheathWeapon", 1610, "Combat", false));
            animations.Add(CreateAnimConfig("Sheath1H", 1611, "Combat", false));
            animations.Add(CreateAnimConfig("Sheath2H", 1612, "Combat", false));
            animations.Add(CreateAnimConfig("SheathDual", 1613, "Combat", false));
            animations.Add(CreateAnimConfig("SheathBow", 1614, "Combat", false));
            animations.Add(CreateAnimConfig("SheathShield", 1615, "Combat", false));
            animations.Add(CreateAnimConfig("SwapWeapon", 1620, "Combat", false));
            animations.Add(CreateAnimConfig("Aim", 1630, "Combat", true));
            animations.Add(CreateAnimConfig("AimUp", 1631, "Combat", true));
            animations.Add(CreateAnimConfig("AimDown", 1632, "Combat", true));
            animations.Add(CreateAnimConfig("Reload", 1640, "Combat", false));

            // Mounted (1650-1699)
            animations.Add(CreateAnimConfig("Mount", 1650, "Combat", false));
            animations.Add(CreateAnimConfig("Dismount", 1651, "Combat", false));
            animations.Add(CreateAnimConfig("MountedIdle", 1652, "Combat", true));
            animations.Add(CreateAnimConfig("MountedIdleVariant1", 1653, "Combat", true));
            animations.Add(CreateAnimConfig("MountedIdleVariant2", 1654, "Combat", true));
            animations.Add(CreateAnimConfig("MountedWalk", 1655, "Combat", true));
            animations.Add(CreateAnimConfig("MountedRun", 1656, "Combat", true));
            animations.Add(CreateAnimConfig("MountedSprint", 1657, "Combat", true));
            animations.Add(CreateAnimConfig("MountedJump", 1658, "Combat", false));
            animations.Add(CreateAnimConfig("MountedLand", 1659, "Combat", false));
            animations.Add(CreateAnimConfig("MountedRear", 1660, "Combat", false));
            animations.Add(CreateAnimConfig("MountedCombatIdle", 1661, "Combat", true));
            animations.Add(CreateAnimConfig("MountedAttack1", 1662, "Combat", false));
            animations.Add(CreateAnimConfig("MountedAttack2", 1663, "Combat", false));
            animations.Add(CreateAnimConfig("MountedCast", 1664, "Combat", false));

            // Taunts & Victory (1700-1800)
            for (int i = 1; i <= 5; i++) animations.Add(CreateAnimConfig($"Taunt{i}", 1699 + i, "Combat", false));
            animations.Add(CreateAnimConfig("BattleCry", 1710, "Combat", false));
            animations.Add(CreateAnimConfig("BattleCry2", 1711, "Combat", false));
            for (int i = 1; i <= 3; i++) animations.Add(CreateAnimConfig($"Victory{i}", 1719 + i, "Combat", false));
            animations.Add(CreateAnimConfig("Defeat", 1730, "Combat", false));
            animations.Add(CreateAnimConfig("Execute", 1740, "Combat", false));
        }

        private static void AddMagicActions(List<AnimationConfigData> animations)
        {
            // Generic Casts (2001-2100)
            animations.Add(CreateAnimConfig("CastIdle", 2001, "Magic", true));
            animations.Add(CreateAnimConfig("CastQuick", 2002, "Magic", false));
            animations.Add(CreateAnimConfig("CastShort", 2003, "Magic", false));
            animations.Add(CreateAnimConfig("CastMedium", 2004, "Magic", false));
            animations.Add(CreateAnimConfig("CastLong", 2005, "Magic", false));
            animations.Add(CreateAnimConfig("CastVeryLong", 2006, "Magic", false));
            animations.Add(CreateAnimConfig("CastDirected", 2010, "Magic", false));
            animations.Add(CreateAnimConfig("CastAOE", 2011, "Magic", false));
            animations.Add(CreateAnimConfig("CastSelf", 2012, "Magic", false));
            animations.Add(CreateAnimConfig("CastSummon", 2013, "Magic", false));
            animations.Add(CreateAnimConfig("CastTouch", 2014, "Magic", false));
            animations.Add(CreateAnimConfig("CastCone", 2015, "Magic", false));
            animations.Add(CreateAnimConfig("CastLine", 2016, "Magic", false));
            animations.Add(CreateAnimConfig("CastUp", 2020, "Magic", false));
            animations.Add(CreateAnimConfig("CastDown", 2021, "Magic", false));
            for (int i = 1; i <= 20; i++) animations.Add(CreateAnimConfig($"CastVariant{i}", 2029 + i, "Magic", false));

            // Elemental Casts (2101-2200)
            string[] elements = { "Fire", "Ice", "Lightning", "Earth", "Water", "Wind" };
            int[] elementStarts = { 2101, 2110, 2120, 2130, 2140, 2150 };
            string[] elementVariants = { "", "Big", "Rain|Blizzard|Storm|Quake|Tsunami|Tornado" };
            for (int e = 0; e < elements.Length; e++)
            {
                animations.Add(CreateAnimConfig($"Cast{elements[e]}", elementStarts[e], "Magic", false));
                animations.Add(CreateAnimConfig($"Cast{elements[e]}Big", elementStarts[e] + 1, "Magic", false));
                animations.Add(CreateAnimConfig($"Cast{elements[e]}Special", elementStarts[e] + 2, "Magic", false));
            }

            // School Casts (2201-2300)
            animations.Add(CreateAnimConfig("CastHoly", 2201, "Magic", false));
            animations.Add(CreateAnimConfig("CastHolyBig", 2202, "Magic", false));
            animations.Add(CreateAnimConfig("CastSmite", 2203, "Magic", false));
            animations.Add(CreateAnimConfig("CastDark", 2210, "Magic", false));
            animations.Add(CreateAnimConfig("CastDarkBig", 2211, "Magic", false));
            animations.Add(CreateAnimConfig("CastCurse", 2212, "Magic", false));
            animations.Add(CreateAnimConfig("CastNature", 2220, "Magic", false));
            animations.Add(CreateAnimConfig("CastNatureBig", 2221, "Magic", false));
            animations.Add(CreateAnimConfig("CastEntangle", 2222, "Magic", false));
            animations.Add(CreateAnimConfig("CastArcane", 2230, "Magic", false));
            animations.Add(CreateAnimConfig("CastArcaneBig", 2231, "Magic", false));
            animations.Add(CreateAnimConfig("CastTeleport", 2232, "Magic", false));
            animations.Add(CreateAnimConfig("CastNecro", 2240, "Magic", false));
            animations.Add(CreateAnimConfig("CastNecroBig", 2241, "Magic", false));
            animations.Add(CreateAnimConfig("CastRaiseDead", 2242, "Magic", false));
            animations.Add(CreateAnimConfig("CastPsychic", 2250, "Magic", false));
            animations.Add(CreateAnimConfig("CastPsychicBig", 2251, "Magic", false));
            animations.Add(CreateAnimConfig("CastBlood", 2260, "Magic", false));
            animations.Add(CreateAnimConfig("CastBloodBig", 2261, "Magic", false));

            // Channeling (2301-2350)
            animations.Add(CreateAnimConfig("ChannelStart", 2301, "Magic", false));
            animations.Add(CreateAnimConfig("ChannelLoop", 2302, "Magic", true));
            animations.Add(CreateAnimConfig("ChannelEnd", 2303, "Magic", false));
            animations.Add(CreateAnimConfig("ChannelInterrupt", 2304, "Magic", false));
            animations.Add(CreateAnimConfig("ChannelBeam", 2310, "Magic", true));
            animations.Add(CreateAnimConfig("ChannelDrain", 2311, "Magic", true));
            animations.Add(CreateAnimConfig("ChannelHeal", 2312, "Magic", true));
            animations.Add(CreateAnimConfig("ChannelSummon", 2313, "Magic", true));

            // Magic Defense (2351-2400)
            animations.Add(CreateAnimConfig("MagicBlock", 2351, "Magic", true));
            animations.Add(CreateAnimConfig("MagicAbsorb", 2352, "Magic", false));
            animations.Add(CreateAnimConfig("MagicReflect", 2353, "Magic", false));
            animations.Add(CreateAnimConfig("MagicDispel", 2354, "Magic", false));
            animations.Add(CreateAnimConfig("MagicCounter", 2355, "Magic", false));

            // Magic Utility (2401-2500)
            animations.Add(CreateAnimConfig("MagicMeditate", 2401, "Magic", true));
            animations.Add(CreateAnimConfig("MagicFocus", 2402, "Magic", true));
            animations.Add(CreateAnimConfig("MagicCharge", 2403, "Magic", false));
            animations.Add(CreateAnimConfig("MagicRelease", 2404, "Magic", false));
            animations.Add(CreateAnimConfig("MagicTransform", 2410, "Magic", false));
            animations.Add(CreateAnimConfig("MagicShapeshift", 2411, "Magic", false));
            animations.Add(CreateAnimConfig("MagicPortal", 2420, "Magic", false));
            animations.Add(CreateAnimConfig("MagicTeleportIn", 2421, "Magic", false));
            animations.Add(CreateAnimConfig("MagicTeleportOut", 2422, "Magic", false));
        }

        private static void AddDeathReactionActions(List<AnimationConfigData> animations)
        {
            // Hit Reactions (2651-2750)
            string[] hitDirs = { "", "Front", "Back", "Left", "Right" };
            string[] hitTypes = { "Light", "Medium", "Heavy" };
            int[] hitStarts = { 2651, 2660, 2670 };
            for (int t = 0; t < hitTypes.Length; t++)
            {
                for (int d = 0; d < hitDirs.Length; d++)
                {
                    animations.Add(CreateAnimConfig($"Hit{hitTypes[t]}{hitDirs[d]}", hitStarts[t] + d, "DeathReaction", false));
                }
            }
            animations.Add(CreateAnimConfig("HitHead", 2680, "DeathReaction", false));
            animations.Add(CreateAnimConfig("HitTorso", 2681, "DeathReaction", false));
            animations.Add(CreateAnimConfig("HitArm", 2682, "DeathReaction", false));
            animations.Add(CreateAnimConfig("HitLeg", 2683, "DeathReaction", false));

            // Knockback/Knockdown (2751-2850)
            animations.Add(CreateAnimConfig("KnockbackLight", 2751, "DeathReaction", false));
            animations.Add(CreateAnimConfig("KnockbackHeavy", 2752, "DeathReaction", false));
            animations.Add(CreateAnimConfig("KnockbackFly", 2753, "DeathReaction", false));
            animations.Add(CreateAnimConfig("Knockdown", 2760, "DeathReaction", false));
            animations.Add(CreateAnimConfig("KnockdownFront", 2761, "DeathReaction", false));
            animations.Add(CreateAnimConfig("KnockdownBack", 2762, "DeathReaction", false));
            animations.Add(CreateAnimConfig("KnockdownLeft", 2763, "DeathReaction", false));
            animations.Add(CreateAnimConfig("KnockdownRight", 2764, "DeathReaction", false));
            animations.Add(CreateAnimConfig("GetUp", 2770, "DeathReaction", false));
            animations.Add(CreateAnimConfig("GetUpFront", 2771, "DeathReaction", false));
            animations.Add(CreateAnimConfig("GetUpBack", 2772, "DeathReaction", false));
            animations.Add(CreateAnimConfig("GetUpQuick", 2773, "DeathReaction", false));
            animations.Add(CreateAnimConfig("GetUpSlow", 2774, "DeathReaction", false));
            animations.Add(CreateAnimConfig("KnockdownStay", 2780, "DeathReaction", true));
            animations.Add(CreateAnimConfig("KnockdownLoop", 2781, "DeathReaction", true));
            animations.Add(CreateAnimConfig("KnockdownRoll", 2782, "DeathReaction", false));

            // Status Effects (2851-2900)
            animations.Add(CreateAnimConfig("Stun", 2851, "DeathReaction", false));
            animations.Add(CreateAnimConfig("StunLoop", 2852, "DeathReaction", true));
            animations.Add(CreateAnimConfig("StunRecover", 2853, "DeathReaction", false));
            animations.Add(CreateAnimConfig("Daze", 2855, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DazeLoop", 2856, "DeathReaction", true));
            animations.Add(CreateAnimConfig("Freeze", 2860, "DeathReaction", false));
            animations.Add(CreateAnimConfig("FreezeLoop", 2861, "DeathReaction", true));
            animations.Add(CreateAnimConfig("FreezeBreak", 2862, "DeathReaction", false));
            animations.Add(CreateAnimConfig("Sleep", 2865, "DeathReaction", false));
            animations.Add(CreateAnimConfig("SleepLoop", 2866, "DeathReaction", true));
            animations.Add(CreateAnimConfig("SleepWake", 2867, "DeathReaction", false));
            animations.Add(CreateAnimConfig("Paralyze", 2870, "DeathReaction", false));
            animations.Add(CreateAnimConfig("ParalyzeLoop", 2871, "DeathReaction", true));
            animations.Add(CreateAnimConfig("Fear", 2875, "DeathReaction", false));
            animations.Add(CreateAnimConfig("FearCower", 2876, "DeathReaction", true));
            animations.Add(CreateAnimConfig("Burn", 2880, "DeathReaction", false));
            animations.Add(CreateAnimConfig("BurnLoop", 2881, "DeathReaction", true));
            animations.Add(CreateAnimConfig("Electrocute", 2882, "DeathReaction", false));
            animations.Add(CreateAnimConfig("Poison", 2883, "DeathReaction", false));
            animations.Add(CreateAnimConfig("Bleed", 2884, "DeathReaction", false));

            // Death (2901-3000)
            for (int i = 1; i <= 5; i++) animations.Add(CreateAnimConfig($"Death{i}", 2900 + i, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathForward", 2910, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathBack", 2911, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathLeft", 2912, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathRight", 2913, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathKneel", 2920, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathSpin", 2921, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathSlump", 2922, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathBurning", 2930, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathFrozen", 2931, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathElectric", 2932, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathPoison", 2933, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathDissolve", 2934, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathExplode", 2935, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathVaporize", 2936, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathDrown", 2940, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathCrush", 2941, "DeathReaction", false));
            animations.Add(CreateAnimConfig("DeathLoop", 2950, "DeathReaction", true));
            animations.Add(CreateAnimConfig("Resurrect", 2960, "DeathReaction", false));
            animations.Add(CreateAnimConfig("ResurrectLoop", 2961, "DeathReaction", true));
            animations.Add(CreateAnimConfig("ResurrectEnd", 2962, "DeathReaction", false));
        }

        private static void AddInteractionActions(List<AnimationConfigData> animations)
        {
            // Object Interaction (3001-3100)
            animations.Add(CreateAnimConfig("PickUp", 3001, "Interaction", false));
            animations.Add(CreateAnimConfig("PickUpLow", 3002, "Interaction", false));
            animations.Add(CreateAnimConfig("PickUpHigh", 3003, "Interaction", false));
            animations.Add(CreateAnimConfig("PutDown", 3004, "Interaction", false));
            animations.Add(CreateAnimConfig("PutDownLow", 3005, "Interaction", false));
            animations.Add(CreateAnimConfig("PutDownHigh", 3006, "Interaction", false));
            animations.Add(CreateAnimConfig("Use", 3010, "Interaction", false));
            animations.Add(CreateAnimConfig("UseShort", 3011, "Interaction", false));
            animations.Add(CreateAnimConfig("UseLong", 3012, "Interaction", false));
            animations.Add(CreateAnimConfig("Open", 3020, "Interaction", false));
            animations.Add(CreateAnimConfig("OpenChest", 3021, "Interaction", false));
            animations.Add(CreateAnimConfig("OpenDoor", 3022, "Interaction", false));
            animations.Add(CreateAnimConfig("OpenCabinet", 3023, "Interaction", false));
            animations.Add(CreateAnimConfig("Close", 3025, "Interaction", false));
            animations.Add(CreateAnimConfig("CloseChest", 3026, "Interaction", false));
            animations.Add(CreateAnimConfig("CloseDoor", 3027, "Interaction", false));
            animations.Add(CreateAnimConfig("Push", 3030, "Interaction", false));
            animations.Add(CreateAnimConfig("PushHeavy", 3031, "Interaction", false));
            animations.Add(CreateAnimConfig("Pull", 3032, "Interaction", false));
            animations.Add(CreateAnimConfig("PullHeavy", 3033, "Interaction", false));
            animations.Add(CreateAnimConfig("Carry", 3035, "Interaction", true));
            animations.Add(CreateAnimConfig("CarryHeavy", 3036, "Interaction", true));
            animations.Add(CreateAnimConfig("CarryWalk", 3037, "Interaction", true));
            animations.Add(CreateAnimConfig("ThrowObject", 3040, "Interaction", false));
            animations.Add(CreateAnimConfig("Catch", 3041, "Interaction", false));
            animations.Add(CreateAnimConfig("Lever", 3050, "Interaction", false));
            animations.Add(CreateAnimConfig("Button", 3051, "Interaction", false));
            animations.Add(CreateAnimConfig("Turn", 3052, "Interaction", false));

            // Gathering (3101-3200)
            animations.Add(CreateAnimConfig("Gather", 3101, "Interaction", false));
            animations.Add(CreateAnimConfig("GatherLoop", 3102, "Interaction", true));
            animations.Add(CreateAnimConfig("GatherEnd", 3103, "Interaction", false));
            animations.Add(CreateAnimConfig("Mine", 3110, "Interaction", false));
            animations.Add(CreateAnimConfig("MineLoop", 3111, "Interaction", true));
            animations.Add(CreateAnimConfig("MineEnd", 3112, "Interaction", false));
            animations.Add(CreateAnimConfig("Chop", 3120, "Interaction", false));
            animations.Add(CreateAnimConfig("ChopLoop", 3121, "Interaction", true));
            animations.Add(CreateAnimConfig("ChopEnd", 3122, "Interaction", false));
            animations.Add(CreateAnimConfig("Fish", 3130, "Interaction", false));
            animations.Add(CreateAnimConfig("FishCast", 3131, "Interaction", false));
            animations.Add(CreateAnimConfig("FishWait", 3132, "Interaction", true));
            animations.Add(CreateAnimConfig("FishReel", 3133, "Interaction", false));
            animations.Add(CreateAnimConfig("FishCatch", 3134, "Interaction", false));
            animations.Add(CreateAnimConfig("Skin", 3140, "Interaction", false));
            animations.Add(CreateAnimConfig("SkinLoop", 3141, "Interaction", true));
            animations.Add(CreateAnimConfig("Herb", 3150, "Interaction", false));
            animations.Add(CreateAnimConfig("HerbLoop", 3151, "Interaction", true));
            animations.Add(CreateAnimConfig("Dig", 3160, "Interaction", false));
            animations.Add(CreateAnimConfig("DigLoop", 3161, "Interaction", true));

            // Crafting (3201-3300) - abbreviated
            animations.Add(CreateAnimConfig("Craft", 3201, "Interaction", false));
            animations.Add(CreateAnimConfig("CraftLoop", 3202, "Interaction", true));
            animations.Add(CreateAnimConfig("CraftEnd", 3203, "Interaction", false));
            animations.Add(CreateAnimConfig("Forge", 3210, "Interaction", false));
            animations.Add(CreateAnimConfig("ForgeHammer", 3211, "Interaction", true));
            animations.Add(CreateAnimConfig("ForgePump", 3212, "Interaction", true));
            animations.Add(CreateAnimConfig("ForgeQuench", 3213, "Interaction", false));
            animations.Add(CreateAnimConfig("Sew", 3220, "Interaction", false));
            animations.Add(CreateAnimConfig("SewLoop", 3221, "Interaction", true));
            animations.Add(CreateAnimConfig("Alchemy", 3230, "Interaction", false));
            animations.Add(CreateAnimConfig("AlchemyMix", 3231, "Interaction", true));
            animations.Add(CreateAnimConfig("AlchemyPour", 3232, "Interaction", false));
            animations.Add(CreateAnimConfig("Cook", 3240, "Interaction", false));
            animations.Add(CreateAnimConfig("CookStir", 3241, "Interaction", true));
            animations.Add(CreateAnimConfig("CookChop", 3242, "Interaction", true));
            animations.Add(CreateAnimConfig("CookFlip", 3243, "Interaction", false));
            animations.Add(CreateAnimConfig("Enchant", 3250, "Interaction", false));
            animations.Add(CreateAnimConfig("EnchantLoop", 3251, "Interaction", true));
            animations.Add(CreateAnimConfig("Carpentry", 3260, "Interaction", false));
            animations.Add(CreateAnimConfig("CarpentryLoop", 3261, "Interaction", true));
            animations.Add(CreateAnimConfig("Inscribe", 3270, "Interaction", false));
            animations.Add(CreateAnimConfig("InscribeLoop", 3271, "Interaction", true));

            // Reading/Writing (3301-3350)
            animations.Add(CreateAnimConfig("Read", 3301, "Interaction", true));
            animations.Add(CreateAnimConfig("ReadBook", 3302, "Interaction", true));
            animations.Add(CreateAnimConfig("ReadScroll", 3303, "Interaction", true));
            animations.Add(CreateAnimConfig("ReadMap", 3304, "Interaction", true));
            animations.Add(CreateAnimConfig("Write", 3310, "Interaction", true));
            animations.Add(CreateAnimConfig("WriteBook", 3311, "Interaction", true));
            animations.Add(CreateAnimConfig("WriteScroll", 3312, "Interaction", true));
            animations.Add(CreateAnimConfig("Study", 3320, "Interaction", false));
            animations.Add(CreateAnimConfig("StudyLoop", 3321, "Interaction", true));

            // Consumption (3351-3400)
            animations.Add(CreateAnimConfig("Eat", 3351, "Interaction", false));
            animations.Add(CreateAnimConfig("EatLoop", 3352, "Interaction", true));
            animations.Add(CreateAnimConfig("EatFinish", 3353, "Interaction", false));
            animations.Add(CreateAnimConfig("Drink", 3360, "Interaction", false));
            animations.Add(CreateAnimConfig("DrinkLoop", 3361, "Interaction", true));
            animations.Add(CreateAnimConfig("DrinkFinish", 3362, "Interaction", false));
            animations.Add(CreateAnimConfig("Potion", 3370, "Interaction", false));
            animations.Add(CreateAnimConfig("PotionQuick", 3371, "Interaction", false));

            // Social Interactions (3401-3500)
            animations.Add(CreateAnimConfig("Talk", 3401, "Interaction", false));
            animations.Add(CreateAnimConfig("TalkLoop", 3402, "Interaction", true));
            animations.Add(CreateAnimConfig("TalkAngry", 3403, "Interaction", false));
            animations.Add(CreateAnimConfig("TalkHappy", 3404, "Interaction", false));
            animations.Add(CreateAnimConfig("TalkSad", 3405, "Interaction", false));
            animations.Add(CreateAnimConfig("Listen", 3410, "Interaction", false));
            animations.Add(CreateAnimConfig("ListenLoop", 3411, "Interaction", true));
            animations.Add(CreateAnimConfig("Give", 3420, "Interaction", false));
            animations.Add(CreateAnimConfig("Receive", 3421, "Interaction", false));
            animations.Add(CreateAnimConfig("Trade", 3430, "Interaction", false));
            animations.Add(CreateAnimConfig("Barter", 3431, "Interaction", true));
            animations.Add(CreateAnimConfig("Pray", 3440, "Interaction", false));
            animations.Add(CreateAnimConfig("PrayKneel", 3441, "Interaction", false));
            animations.Add(CreateAnimConfig("PrayLoop", 3442, "Interaction", true));
        }

        private static void AddEmoteActions(List<AnimationConfigData> animations)
        {
            // Greetings (3651-3750)
            animations.Add(CreateAnimConfig("Wave", 3651, "Emote", false));
            animations.Add(CreateAnimConfig("WaveSmall", 3652, "Emote", false));
            animations.Add(CreateAnimConfig("WaveBig", 3653, "Emote", false));
            animations.Add(CreateAnimConfig("WaveBoth", 3654, "Emote", false));
            animations.Add(CreateAnimConfig("Bow", 3660, "Emote", false));
            animations.Add(CreateAnimConfig("BowDeep", 3661, "Emote", false));
            animations.Add(CreateAnimConfig("BowQuick", 3662, "Emote", false));
            animations.Add(CreateAnimConfig("Salute", 3670, "Emote", false));
            animations.Add(CreateAnimConfig("Nod", 3680, "Emote", false));
            animations.Add(CreateAnimConfig("NodYes", 3681, "Emote", false));
            animations.Add(CreateAnimConfig("ShakeNo", 3682, "Emote", false));
            animations.Add(CreateAnimConfig("Curtsy", 3690, "Emote", false));
            animations.Add(CreateAnimConfig("KneelBow", 3691, "Emote", false));
            animations.Add(CreateAnimConfig("Handshake", 3700, "Emote", false));
            animations.Add(CreateAnimConfig("HighFive", 3701, "Emote", false));
            animations.Add(CreateAnimConfig("FistBump", 3702, "Emote", false));
            animations.Add(CreateAnimConfig("Hug", 3710, "Emote", false));
            animations.Add(CreateAnimConfig("HugTight", 3711, "Emote", false));

            // Expressions (3751-3900)
            animations.Add(CreateAnimConfig("Laugh", 3751, "Emote", false));
            animations.Add(CreateAnimConfig("LaughSmall", 3752, "Emote", false));
            animations.Add(CreateAnimConfig("LaughBig", 3753, "Emote", false));
            animations.Add(CreateAnimConfig("LaughEvil", 3754, "Emote", false));
            animations.Add(CreateAnimConfig("Cry", 3760, "Emote", false));
            animations.Add(CreateAnimConfig("CryLoop", 3761, "Emote", true));
            animations.Add(CreateAnimConfig("Sob", 3762, "Emote", false));
            animations.Add(CreateAnimConfig("Angry", 3770, "Emote", false));
            animations.Add(CreateAnimConfig("AngryFist", 3771, "Emote", false));
            animations.Add(CreateAnimConfig("AngryStamp", 3772, "Emote", false));
            animations.Add(CreateAnimConfig("Sad", 3780, "Emote", false));
            animations.Add(CreateAnimConfig("SadSigh", 3781, "Emote", false));
            animations.Add(CreateAnimConfig("SadDespair", 3782, "Emote", false));
            animations.Add(CreateAnimConfig("Happy", 3790, "Emote", false));
            animations.Add(CreateAnimConfig("Cheer", 3791, "Emote", false));
            animations.Add(CreateAnimConfig("Celebrate", 3792, "Emote", false));
            animations.Add(CreateAnimConfig("Surprised", 3800, "Emote", false));
            animations.Add(CreateAnimConfig("Shocked", 3801, "Emote", false));
            animations.Add(CreateAnimConfig("Gasp", 3802, "Emote", false));
            animations.Add(CreateAnimConfig("Scared", 3810, "Emote", false));
            animations.Add(CreateAnimConfig("Cower", 3811, "Emote", true));
            animations.Add(CreateAnimConfig("Tremble", 3812, "Emote", true));
            animations.Add(CreateAnimConfig("Confused", 3820, "Emote", false));
            animations.Add(CreateAnimConfig("HeadScratch", 3821, "Emote", false));
            animations.Add(CreateAnimConfig("Bored", 3830, "Emote", false));
            animations.Add(CreateAnimConfig("Yawn", 3831, "Emote", false));
            animations.Add(CreateAnimConfig("Frustrated", 3840, "Emote", false));
            animations.Add(CreateAnimConfig("Facepalm", 3841, "Emote", false));
            animations.Add(CreateAnimConfig("Smug", 3850, "Emote", false));
            animations.Add(CreateAnimConfig("Gloat", 3851, "Emote", false));
            animations.Add(CreateAnimConfig("Embarrassed", 3860, "Emote", false));
            animations.Add(CreateAnimConfig("Blush", 3861, "Emote", false));

            // Poses (3901-4100)
            animations.Add(CreateAnimConfig("Sit", 3901, "Emote", false));
            animations.Add(CreateAnimConfig("SitLoop", 3902, "Emote", true));
            animations.Add(CreateAnimConfig("SitChair", 3903, "Emote", false));
            animations.Add(CreateAnimConfig("SitChairLoop", 3904, "Emote", true));
            animations.Add(CreateAnimConfig("SitLedge", 3905, "Emote", true));
            animations.Add(CreateAnimConfig("SitCross", 3906, "Emote", true));
            animations.Add(CreateAnimConfig("Lay", 3910, "Emote", false));
            animations.Add(CreateAnimConfig("LayLoop", 3911, "Emote", true));
            animations.Add(CreateAnimConfig("LayBack", 3912, "Emote", true));
            animations.Add(CreateAnimConfig("LayFront", 3913, "Emote", true));
            animations.Add(CreateAnimConfig("LaySide", 3914, "Emote", true));
            animations.Add(CreateAnimConfig("Lean", 3920, "Emote", false));
            animations.Add(CreateAnimConfig("LeanLoop", 3921, "Emote", true));
            animations.Add(CreateAnimConfig("LeanCasual", 3922, "Emote", true));
            animations.Add(CreateAnimConfig("LeanCool", 3923, "Emote", true));
            animations.Add(CreateAnimConfig("Stand", 3930, "Emote", true));
            animations.Add(CreateAnimConfig("StandHeroic", 3931, "Emote", true));
            animations.Add(CreateAnimConfig("StandCasual", 3932, "Emote", true));
            animations.Add(CreateAnimConfig("StandTired", 3933, "Emote", true));
            animations.Add(CreateAnimConfig("CrouchPose", 3940, "Emote", false));
            animations.Add(CreateAnimConfig("CrouchPoseLoop", 3941, "Emote", true));
            animations.Add(CreateAnimConfig("KneelPose", 3950, "Emote", false));
            animations.Add(CreateAnimConfig("KneelPoseLoop", 3951, "Emote", true));
            animations.Add(CreateAnimConfig("Flex", 3960, "Emote", false));
            animations.Add(CreateAnimConfig("FlexBoth", 3961, "Emote", false));
            for (int i = 1; i <= 3; i++) animations.Add(CreateAnimConfig($"Pose{i}", 3961 + i, "Emote", true));
            animations.Add(CreateAnimConfig("PoseAction", 3965, "Emote", true));
            animations.Add(CreateAnimConfig("PoseDramatic", 3966, "Emote", true));
            animations.Add(CreateAnimConfig("ArmsCrossed", 4001, "Emote", true));
            animations.Add(CreateAnimConfig("HandsOnHips", 4002, "Emote", true));
            animations.Add(CreateAnimConfig("HandsBehindBack", 4003, "Emote", true));
            animations.Add(CreateAnimConfig("LookAround", 4010, "Emote", false));
            animations.Add(CreateAnimConfig("LookUp", 4011, "Emote", false));
            animations.Add(CreateAnimConfig("LookDown", 4012, "Emote", false));
            animations.Add(CreateAnimConfig("Stretch", 4020, "Emote", false));
            animations.Add(CreateAnimConfig("StretchArms", 4021, "Emote", false));
            animations.Add(CreateAnimConfig("StretchBack", 4022, "Emote", false));

            // Dances (4101-4400)
            for (int i = 1; i <= 5; i++) animations.Add(CreateAnimConfig($"Dance{i}", 4100 + i, "Emote", true));
            animations.Add(CreateAnimConfig("DanceSilly", 4151, "Emote", true));
            animations.Add(CreateAnimConfig("DanceSexy", 4152, "Emote", true));
            animations.Add(CreateAnimConfig("DanceVictory", 4153, "Emote", true));
            animations.Add(CreateAnimConfig("DanceSad", 4154, "Emote", true));
            animations.Add(CreateAnimConfig("DancePartner", 4160, "Emote", true));
            for (int i = 1; i <= 3; i++) animations.Add(CreateAnimConfig($"DanceLoop{i}", 4169 + i, "Emote", true));

            // Actions (4401-4650)
            animations.Add(CreateAnimConfig("Clap", 4401, "Emote", false));
            animations.Add(CreateAnimConfig("ClapLoop", 4402, "Emote", true));
            animations.Add(CreateAnimConfig("ClapSlow", 4403, "Emote", false));
            animations.Add(CreateAnimConfig("Point", 4410, "Emote", false));
            animations.Add(CreateAnimConfig("PointUp", 4411, "Emote", false));
            animations.Add(CreateAnimConfig("PointDown", 4412, "Emote", false));
            animations.Add(CreateAnimConfig("PointLeft", 4413, "Emote", false));
            animations.Add(CreateAnimConfig("PointRight", 4414, "Emote", false));
            animations.Add(CreateAnimConfig("PointAt", 4415, "Emote", false));
            animations.Add(CreateAnimConfig("Shrug", 4420, "Emote", false));
            animations.Add(CreateAnimConfig("ShrugBig", 4421, "Emote", false));
            animations.Add(CreateAnimConfig("ThumbsUp", 4430, "Emote", false));
            animations.Add(CreateAnimConfig("ThumbsDown", 4431, "Emote", false));
            animations.Add(CreateAnimConfig("OK", 4432, "Emote", false));
            animations.Add(CreateAnimConfig("Peace", 4433, "Emote", false));
            animations.Add(CreateAnimConfig("RockOn", 4434, "Emote", false));
            animations.Add(CreateAnimConfig("Beckon", 4440, "Emote", false));
            animations.Add(CreateAnimConfig("Stop", 4441, "Emote", false));
            animations.Add(CreateAnimConfig("Halt", 4442, "Emote", false));
            animations.Add(CreateAnimConfig("Whistle", 4450, "Emote", false));
            animations.Add(CreateAnimConfig("WhistleLoud", 4451, "Emote", false));
            animations.Add(CreateAnimConfig("Sneeze", 4460, "Emote", false));
            animations.Add(CreateAnimConfig("Cough", 4461, "Emote", false));
            animations.Add(CreateAnimConfig("ClearThroat", 4462, "Emote", false));
            animations.Add(CreateAnimConfig("Spit", 4470, "Emote", false));
            animations.Add(CreateAnimConfig("Burp", 4471, "Emote", false));
            animations.Add(CreateAnimConfig("Kiss", 4490, "Emote", false));
            animations.Add(CreateAnimConfig("BlowKiss", 4491, "Emote", false));
            animations.Add(CreateAnimConfig("Wink", 4500, "Emote", false));
            animations.Add(CreateAnimConfig("Shiver", 4510, "Emote", true));
            animations.Add(CreateAnimConfig("Sweat", 4511, "Emote", false));
        }

        private static void AddSpellEffectActions(List<AnimationConfigData> animations)
        {
            // Effect Phases (5301-5400)
            animations.Add(CreateAnimConfig("EffectCast", 5301, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectCastLoop", 5302, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectCastEnd", 5303, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectTravel", 5310, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectTravelLoop", 5311, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectTravelFast", 5312, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectTravelSlow", 5313, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectImpact", 5320, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectImpactBig", 5321, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectImpactSmall", 5322, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectChannel", 5330, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectChannelLoop", 5331, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectChannelEnd", 5332, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectLinger", 5340, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectLingerLoop", 5341, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectLingerFade", 5342, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectFade", 5350, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectFadeSlow", 5351, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectFadeFast", 5352, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectCharge", 5360, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectChargeLoop", 5361, "SpellEffect", true));
            animations.Add(CreateAnimConfig("EffectRelease", 5362, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectPulse", 5370, "SpellEffect", false));
            animations.Add(CreateAnimConfig("EffectPulseLoop", 5371, "SpellEffect", true));

            // Effect Loops/Bursts (5401-5500)
            for (int i = 1; i <= 50; i++) animations.Add(CreateAnimConfig($"EffectLoop{i}", 5400 + i, "SpellEffect", true));
            for (int i = 1; i <= 50; i++) animations.Add(CreateAnimConfig($"EffectBurst{i}", 5450 + i, "SpellEffect", false));

            // Effect Types (5501-5700)
            string[] effectTypes = { "Fire", "Ice", "Lightning", "Holy", "Dark", "Nature", "Arcane", "Heal", "Buff", "Debuff", "Shield", "Summon", "Teleport", "Portal" };
            int[] effectStarts = { 5501, 5510, 5520, 5530, 5540, 5550, 5560, 5570, 5580, 5590, 5600, 5610, 5620, 5621 };
            for (int i = 0; i < effectTypes.Length; i++)
            {
                animations.Add(CreateAnimConfig($"Effect{effectTypes[i]}", effectStarts[i], "SpellEffect", false));
                if (effectTypes[i] != "Teleport" && effectTypes[i] != "Portal")
                {
                    animations.Add(CreateAnimConfig($"Effect{effectTypes[i]}Loop", effectStarts[i] + 1, "SpellEffect", true));
                }
                if (effectTypes[i] == "Shield")
                {
                    animations.Add(CreateAnimConfig("EffectShieldBreak", 5602, "SpellEffect", false));
                }
            }
            animations.Add(CreateAnimConfig("EffectPortalLoop", 5622, "SpellEffect", true));
        }

        private static void AddMonsterActions(List<AnimationConfigData> animations)
        {
            // Monster Idles (5951-6000)
            for (int i = 1; i <= 3; i++) animations.Add(CreateAnimConfig($"MonsterIdle{i}", 5950 + i, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterIdleAlert", 5954, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterIdleSleep", 5955, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterIdleEat", 5956, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterIdleGroom", 5957, "Monster", true));

            // Monster Vocalizations (6001-6050)
            animations.Add(CreateAnimConfig("MonsterRoar", 6001, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterRoarBig", 6002, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterGrowl", 6003, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterHiss", 6004, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterHowl", 6005, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterScream", 6006, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterChitter", 6007, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterGurgle", 6008, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterTaunt", 6010, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterThreaten", 6011, "Monster", false));

            // Monster Movement (6051-6150)
            animations.Add(CreateAnimConfig("MonsterWalk2", 6051, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterRun2", 6052, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterSprint", 6053, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterFly", 6060, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterFlyIdle", 6061, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterFlyUp", 6062, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterFlyDown", 6063, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterFlyTakeoff", 6064, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterFlyLand", 6065, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterBurrow", 6070, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterBurrowIdle", 6071, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterEmerge", 6072, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterSwim2", 6080, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterDive", 6081, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterSurface", 6082, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterClimb2", 6090, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterCling", 6091, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterSlither", 6100, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterCrawl", 6101, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterSkitter", 6102, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterHop", 6103, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterRoll", 6104, "Monster", true));

            // Monster Attacks (6151-6300)
            for (int i = 1; i <= 5; i++) animations.Add(CreateAnimConfig($"MonsterAttack{i}", 6150 + i, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterBite", 6171, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterBiteBig", 6172, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterClaw", 6173, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterClawBig", 6174, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterTail", 6175, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterTailSweep", 6176, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterWing", 6177, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterStomp", 6178, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterSlam", 6179, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterBreath", 6180, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterBreathLoop", 6181, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterSpit", 6182, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterSpray", 6183, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterGrab", 6190, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterThrow", 6191, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterDevour", 6192, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterCharge", 6200, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterLeap", 6201, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterPounce", 6202, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterLunge", 6203, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterSummon", 6210, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterBuff", 6211, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterHeal", 6212, "Monster", false));

            // Monster Reactions (6301-6400)
            for (int i = 1; i <= 3; i++) animations.Add(CreateAnimConfig($"MonsterHit{i}", 6300 + i, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterStagger", 6310, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterFlinch", 6311, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterStun", 6320, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterStunLoop", 6321, "Monster", true));
            for (int i = 1; i <= 3; i++) animations.Add(CreateAnimConfig($"MonsterDeath{i}", 6329 + i, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterDeathFly", 6340, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterDeathBurrow", 6341, "Monster", false));

            // Monster Behaviors (6401-6600)
            animations.Add(CreateAnimConfig("MonsterSpawn", 6401, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterSpawnLoop", 6402, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterDespawn", 6403, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterAggro", 6410, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterDeaggro", 6411, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterPatrol", 6420, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterSearch", 6421, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterInvestigate", 6422, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterFeed", 6430, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterFeedLoop", 6431, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterSleep", 6440, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterSleepLoop", 6441, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterWake", 6442, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterFlee", 6450, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterCower", 6451, "Monster", true));
            animations.Add(CreateAnimConfig("MonsterMate", 6460, "Monster", false));
            animations.Add(CreateAnimConfig("MonsterNest", 6461, "Monster", true));
        }

        private void OnEnable()
        {
            FindComponents();
            RefreshMaskPrefabList();
        }

        private void FindComponents()
        {
            pipeline = FindObjectOfType<SpriteGenerationPipeline>();
            maskRenderer = FindObjectOfType<MaskRenderController>();
            setupValidator = FindObjectOfType<SetupValidator>();

            // Try to load config
            string[] guids = AssetDatabase.FindAssets("t:SpriteGenConfig");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                config = AssetDatabase.LoadAssetAtPath<SpriteGenConfig>(path);
            }
        }

        private void RefreshMaskPrefabList()
        {
            var prefabList = new List<string> { "(None)" };

            // Check if folder exists
            if (AssetDatabase.IsValidFolder(MASK_CHARACTERS_FOLDER))
            {
                // Find all prefabs in the mask characters folder
                string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { MASK_CHARACTERS_FOLDER });
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    string fileName = System.IO.Path.GetFileNameWithoutExtension(path);
                    prefabList.Add(fileName);
                }
            }

            availableMaskPrefabs = prefabList.ToArray();

            // Try to keep current selection if it still exists
            if (selectedMaskPrefab != null)
            {
                string currentName = selectedMaskPrefab.name;
                int index = System.Array.IndexOf(availableMaskPrefabs, currentName);
                if (index >= 0)
                {
                    selectedMaskIndex = index;
                }
                else
                {
                    selectedMaskIndex = 0;
                    selectedMaskPrefab = null;
                }
            }
        }

        private void LoadSelectedMaskPrefab()
        {
            if (selectedMaskIndex <= 0 || availableMaskPrefabs == null || selectedMaskIndex >= availableMaskPrefabs.Length)
            {
                selectedMaskPrefab = null;
                return;
            }

            string prefabName = availableMaskPrefabs[selectedMaskIndex];
            string prefabPath = $"{MASK_CHARACTERS_FOLDER}/{prefabName}.prefab";
            selectedMaskPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        }

        private void OnGUI()
        {
            DrawHeader();
            DrawModeSection();

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            // Branch based on generation mode
            if (config != null && config.Mode == GenerationMode.VFX)
            {
                // VFX Mode UI
                DrawVFXSection();
                DrawSharedRenderingSection();  // Show shared rendering/lighting settings
            }
            else
            {
                // Character Mode UI (original)
                DrawSetupSection();
                DrawConfigurationSection();
            }

            DrawValidationSection();
            DrawControlSection();
            DrawProgressSection();

            EditorGUILayout.EndScrollView();

            DrawFooter();
        }

        /// <summary>
        /// Draw generation mode selector
        /// </summary>
        private void DrawModeSection()
        {
            EditorGUILayout.Space(5);
            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.LabelField("Generation Mode:", GUILayout.Width(110));

            if (config != null)
            {
                EditorGUI.BeginChangeCheck();
                config.Mode = (GenerationMode)EditorGUILayout.EnumPopup(config.Mode, GUILayout.Width(100));
                if (EditorGUI.EndChangeCheck())
                {
                    EditorUtility.SetDirty(config);
                }

                // Mode description
                GUILayout.Space(10);
                string modeDesc = config.Mode == GenerationMode.Character
                    ? "Render skinned mesh animations with masking"
                    : "Render VFX/particle effects to sprite sequences";
                EditorGUILayout.LabelField(modeDesc, EditorStyles.miniLabel);
            }
            else
            {
                EditorGUILayout.LabelField("(No config loaded)", EditorStyles.miniLabel);
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(5);
        }

        /// <summary>
        /// Draw VFX-specific settings section
        /// </summary>
        private void DrawVFXSection()
        {
            showVFXSection = EditorGUILayout.Foldout(showVFXSection, "VFX Effects", true);
            if (!showVFXSection) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            if (config == null)
            {
                EditorGUILayout.HelpBox("Please assign a configuration asset.", MessageType.Warning);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUI.BeginChangeCheck();

            // Summary header
            int enabledCount = config.GetEnabledVFXEffects().Count;
            int totalFrames = 0;
            foreach (var effect in config.GetEnabledVFXEffects())
            {
                totalFrames += effect.GetTotalFrameCount();
            }
            EditorGUILayout.LabelField($"VFX Effects ({enabledCount}/{config.VFXEffects.Count} enabled, {totalFrames} total frames)", EditorStyles.boldLabel);

            EditorGUILayout.Space(5);

            // Draw each effect
            for (int i = 0; i < config.VFXEffects.Count; i++)
            {
                var effect = config.VFXEffects[i];
                DrawVFXEffectEntry(effect, i);
            }

            // Add effect button
            EditorGUILayout.Space(5);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Add Effect"))
            {
                config.VFXEffects.Add(new VFXEffectConfig
                {
                    EffectName = $"Effect_{config.VFXEffects.Count}",
                    BodyId = 6001 + config.VFXEffects.Count
                });
            }
            if (GUILayout.Button("+ Add Fireball Preset"))
            {
                var fireball = new VFXEffectConfig
                {
                    EffectName = "Fireball",
                    BodyId = 6001,
                    Category = "fire"
                };
                fireball.LoadProjectileDefaults();
                config.VFXEffects.Add(fireball);
            }
            if (GUILayout.Button("+ Add Impact Preset"))
            {
                var impact = new VFXEffectConfig
                {
                    EffectName = "Explosion",
                    BodyId = 6002,
                    Category = "fire"
                };
                impact.LoadImpactDefaults();
                config.VFXEffects.Add(impact);
            }
            EditorGUILayout.EndHorizontal();

            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(config);
            }

            // Note about shared settings
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox(
                "Camera, resolution, lighting, and pixelation settings are inherited from the shared Rendering and Lighting sections below.",
                MessageType.Info);

            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// Draw a single VFX effect entry (similar to animation entries)
        /// </summary>
        private void DrawVFXEffectEntry(VFXEffectConfig effect, int index)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Header row: enabled toggle, name, body ID, remove button
            EditorGUILayout.BeginHorizontal();

            effect.Enabled = EditorGUILayout.Toggle(effect.Enabled, GUILayout.Width(20));

            // Foldout for details
            string label = $"{effect.EffectName} (ID: {effect.BodyId})";
            if (!effect.Enabled) label = $"[Disabled] {label}";

            bool showDetails = EditorGUILayout.Foldout(
                GetEffectFoldoutState(index),
                label,
                true
            );
            SetEffectFoldoutState(index, showDetails);

            if (GUILayout.Button("X", GUILayout.Width(25)))
            {
                config.VFXEffects.RemoveAt(index);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return;
            }
            EditorGUILayout.EndHorizontal();

            if (showDetails && effect.Enabled)
            {
                EditorGUI.indentLevel++;

                // Effect Identity
                effect.EffectName = EditorGUILayout.TextField("Effect Name", effect.EffectName);
                effect.BodyId = EditorGUILayout.IntSlider("Body ID", effect.BodyId, 6001, 11006);
                effect.Category = EditorGUILayout.TextField("Category", effect.Category);

                // VFX Prefab
                effect.VFXPrefab = (GameObject)EditorGUILayout.ObjectField(
                    "VFX Prefab", effect.VFXPrefab, typeof(GameObject), false);

                // Preset buttons
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Presets:", GUILayout.Width(60));
                if (GUILayout.Button("Impact", GUILayout.Width(60)))
                {
                    effect.LoadImpactDefaults();
                }
                if (GUILayout.Button("Projectile", GUILayout.Width(70)))
                {
                    effect.LoadProjectileDefaults();
                }
                if (GUILayout.Button("Sustained", GUILayout.Width(70)))
                {
                    effect.LoadSustainedDefaults();
                }
                EditorGUILayout.EndHorizontal();

                // Direction Settings
                EditorGUILayout.BeginHorizontal();
                effect.RenderDirections = EditorGUILayout.Toggle("Multi-Direction", effect.RenderDirections);
                if (effect.RenderDirections)
                {
                    effect.DirectionCount = EditorGUILayout.IntSlider(effect.DirectionCount, 1, 8);
                }
                EditorGUILayout.EndHorizontal();

                // Output Rotation
                effect.OutputRotation = EditorGUILayout.IntPopup("Output Rotation", effect.OutputRotation,
                    new string[] { "0°", "90°", "180°", "270°" },
                    new int[] { 0, 90, 180, 270 });

                // Actions - vertical layout for readability
                EditorGUILayout.LabelField($"Actions ({effect.Actions.Count}):");
                for (int j = 0; j < effect.Actions.Count; j++)
                {
                    var action = effect.Actions[j];

                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                    // Header row: enable + name + delete
                    EditorGUILayout.BeginHorizontal();
                    action.Enabled = EditorGUILayout.Toggle(action.Enabled, GUILayout.Width(20));
                    action.ActionName = EditorGUILayout.TextField(action.ActionName);
                    if (GUILayout.Button("X", GUILayout.Width(25)))
                    {
                        effect.Actions.RemoveAt(j);
                        j--;
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.EndVertical();
                        continue;
                    }
                    EditorGUILayout.EndHorizontal();

                    // Each setting on its own row
                    action.ActionId = EditorGUILayout.IntField("Action ID", action.ActionId);
                    action.FrameCount = EditorGUILayout.IntField("Frame Count", action.FrameCount);
                    action.EffectDuration = EditorGUILayout.FloatField("Duration (seconds)", action.EffectDuration);
                    action.IsMovingEffect = EditorGUILayout.Toggle("Trail Mode (for moving VFX)", action.IsMovingEffect);

                    if (action.IsMovingEffect)
                    {
                        EditorGUI.indentLevel++;
                        action.EndPosition.z = EditorGUILayout.FloatField("Travel Distance", action.EndPosition.z);
                        EditorGUI.indentLevel--;
                    }

                    EditorGUILayout.EndVertical();
                    EditorGUILayout.Space(2);
                }

                if (GUILayout.Button("+ Add Action"))
                {
                    effect.Actions.Add(new VFXActionConfig
                    {
                        ActionName = $"action_{effect.Actions.Count}",
                        ActionId = effect.Actions.Count
                    });
                }

                // Frame count summary
                EditorGUILayout.LabelField($"Total: {effect.GetTotalFrameCount()} frames", EditorStyles.miniLabel);

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        // Foldout state tracking for VFX effects
        private Dictionary<int, bool> vfxEffectFoldouts = new Dictionary<int, bool>();

        private bool GetEffectFoldoutState(int index)
        {
            if (!vfxEffectFoldouts.ContainsKey(index))
                vfxEffectFoldouts[index] = false;
            return vfxEffectFoldouts[index];
        }

        private void SetEffectFoldoutState(int index, bool state)
        {
            vfxEffectFoldouts[index] = state;
        }

        /// <summary>
        /// Draw shared rendering/lighting/output settings for VFX mode
        /// </summary>
        private void DrawSharedRenderingSection()
        {
            if (config == null) return;

            EditorGUILayout.Space(5);

            // === RENDERING SETTINGS ===
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Rendering Settings", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            config.Rendering.UseOrthographic = EditorGUILayout.Toggle("Orthographic:", config.Rendering.UseOrthographic);

            if (config.Rendering.UseOrthographic)
            {
                config.Rendering.OrthographicSize = EditorGUILayout.FloatField("Ortho Size:", config.Rendering.OrthographicSize);
                config.Rendering.PixelDensity = EditorGUILayout.FloatField("Pixel Density:", config.Rendering.PixelDensity);

                int calculatedRes = config.Rendering.GetCalculatedResolution();
                EditorGUILayout.LabelField("Calculated Resolution:", $"{calculatedRes}x{calculatedRes}");
            }
            else
            {
                config.Rendering.Resolution = EditorGUILayout.IntField("Resolution:", config.Rendering.Resolution);
            }

            config.Rendering.TargetChunkSize = EditorGUILayout.IntSlider("Pixelation Chunk Size:", config.Rendering.TargetChunkSize, 1, 8);

            Vector3 camPos = EditorGUILayout.Vector3Field("Camera Position:", config.Rendering.CameraPosition);
            if (camPos != config.Rendering.CameraPosition) config.Rendering.CameraPosition = camPos;

            Vector3 camRot = EditorGUILayout.Vector3Field("Camera Rotation:", config.Rendering.CameraRotation);
            if (camRot != config.Rendering.CameraRotation) config.Rendering.CameraRotation = camRot;

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(5);

            // === LIGHTING SETTINGS ===
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Lighting Settings", EditorStyles.boldLabel);

            bool useFlatLighting = config.Lighting.MainLightIntensity == 0f;
            bool newUseFlatLighting = EditorGUILayout.Toggle("Use Unlit Rendering:", useFlatLighting);

            if (newUseFlatLighting != useFlatLighting)
            {
                config.Lighting.MainLightIntensity = newUseFlatLighting ? 0f : 0.8f;
            }

            if (newUseFlatLighting)
            {
                config.Lighting.UnlitAmbientIntensity = EditorGUILayout.Slider("Unlit Brightness:", config.Lighting.UnlitAmbientIntensity, 0f, 2f);
            }
            else
            {
                config.Lighting.MainLightIntensity = EditorGUILayout.Slider("Main Light Intensity:", config.Lighting.MainLightIntensity, 0.1f, 2f);
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(5);

            // === VFX PIXELATION SETTINGS ===
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("VFX Pixelation (URP Render Feature)", EditorStyles.boldLabel);

            if (config.VFXRendering == null)
            {
                config.VFXRendering = new VFXRenderSettings();
            }

            config.VFXRendering.EnablePixelation = EditorGUILayout.Toggle("Enable Pixelation:", config.VFXRendering.EnablePixelation);

            if (config.VFXRendering.EnablePixelation)
            {
                EditorGUI.indentLevel++;
                config.VFXRendering.PixelBlockSize = EditorGUILayout.Slider("Pixel Block Size:", config.VFXRendering.PixelBlockSize, 1f, 16f);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Color & Dithering", EditorStyles.miniBoldLabel);

            config.VFXRendering.ColorLevels = EditorGUILayout.Slider("Color Levels (0=off):", config.VFXRendering.ColorLevels, 0f, 32f);

            if (config.VFXRendering.ColorLevels > 1)
            {
                EditorGUI.indentLevel++;
                config.VFXRendering.EnableDithering = EditorGUILayout.Toggle("Enable Dithering:", config.VFXRendering.EnableDithering);

                if (config.VFXRendering.EnableDithering)
                {
                    config.VFXRendering.DitheringSize = (DitheringMatrixSize)EditorGUILayout.EnumPopup("Dither Pattern:", config.VFXRendering.DitheringSize);
                    config.VFXRendering.DitheringIntensity = EditorGUILayout.Slider("Dither Intensity:", config.VFXRendering.DitheringIntensity, 0f, 1f);
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox(
                "Pixelation: Downscales then upscales to create chunky pixels.\n" +
                "Color Levels: Reduces colors per channel (8-16 for retro look).\n" +
                "Dithering: Creates smooth gradients with dot patterns.",
                MessageType.Info);

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(5);

            // === OUTPUT SETTINGS ===
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Output Settings", EditorStyles.boldLabel);

            // VFX mode uses VFXBasePath
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("VFX Output Path:", GUILayout.Width(100));
            config.Output.VFXBasePath = EditorGUILayout.TextField(config.Output.VFXBasePath);
            if (GUILayout.Button("Browse", GUILayout.Width(60)))
            {
                string path = EditorUtility.OpenFolderPanel("Select VFX Output Folder", config.Output.VFXBasePath, "");
                if (!string.IsNullOrEmpty(path))
                {
                    config.Output.VFXBasePath = path;
                }
            }
            EditorGUILayout.EndHorizontal();

            config.Output.GeneratePNG = EditorGUILayout.Toggle("Generate PNG:", config.Output.GeneratePNG);
            config.Output.GenerateTIFF = EditorGUILayout.Toggle("Generate TIFF:", config.Output.GenerateTIFF);
            config.Output.GenerateGIF = EditorGUILayout.Toggle("Generate GIF:", config.Output.GenerateGIF);

            EditorGUILayout.EndVertical();

            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(config);
            }
        }

        private void DrawHeader()
        {
            EditorGUILayout.Space(10);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel);
            titleStyle.fontSize = 20;
            titleStyle.alignment = TextAnchor.MiddleCenter;

            EditorGUILayout.LabelField("Unity Sprite Generator v6.0", titleStyle, GUILayout.Height(30));

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            // Mask character prefab selection
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Mask Character:", GUILayout.Width(100));

            if (availableMaskPrefabs == null || availableMaskPrefabs.Length == 0)
            {
                RefreshMaskPrefabList();
            }

            EditorGUI.BeginChangeCheck();
            selectedMaskIndex = EditorGUILayout.Popup(selectedMaskIndex, availableMaskPrefabs);
            if (EditorGUI.EndChangeCheck())
            {
                LoadSelectedMaskPrefab();
                // Try to detect race/body type from mask character name
                DetectRaceAndBodyTypeFromMask();
            }

            if (GUILayout.Button("Refresh", GUILayout.Width(60)))
            {
                RefreshMaskPrefabList();
            }

            EditorGUILayout.EndHorizontal();

            // Show selected mask info or warning
            if (selectedMaskIndex == 0 || selectedMaskPrefab == null)
            {
                EditorGUILayout.HelpBox("No mask character selected. Use 'Create Mask Character from Naked' tool first.", MessageType.Warning);
                if (GUILayout.Button("Open Mask Character Creator"))
                {
                    MaskCharacterBaker.ShowWindow();
                }
            }
            else
            {
                EditorGUILayout.LabelField($"Selected: {selectedMaskPrefab.name}", EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(5);

            // === ARMOR CLASS SELECTION (Required before setup) ===
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Armor Class Selection", EditorStyles.boldLabel);

            // Armor Class dropdown
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Armor Class:", GUILayout.Width(100));
            var newArmorClass = (ArmorClass)EditorGUILayout.EnumPopup(selectedArmorClass);
            EditorGUILayout.EndHorizontal();

            // Item variation slider
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Item Variation:", GUILayout.Width(100));
            var newItemIndex = EditorGUILayout.IntSlider(selectedArmorItemIndex, 0, 9);
            EditorGUILayout.EndHorizontal();

            // Show which parts will be generated
            string partsInfo = GetArmorClassPartsInfo(newArmorClass);
            EditorGUILayout.LabelField($"Parts: {partsInfo}", EditorStyles.miniLabel);

            // Detect changes and apply to config
            if (newArmorClass != selectedArmorClass || newItemIndex != selectedArmorItemIndex)
            {
                selectedArmorClass = newArmorClass;
                selectedArmorItemIndex = newItemIndex;

                // If config exists, apply the preset immediately
                if (config != null)
                {
                    config.SelectedArmorClass = selectedArmorClass;
                    config.ArmorItemIndex = selectedArmorItemIndex;
                    config.ApplyArmorClassPreset();
                    EditorUtility.SetDirty(config);
                    Debug.Log($"Applied armor class preset: {selectedArmorClass} (item {selectedArmorItemIndex})");
                }
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(5);

            // === WEAPON-ONLY GENERATION ===
            if (config != null)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                config.WeaponsOnly = EditorGUILayout.Toggle("Weapons Only", config.WeaponsOnly);

                if (config.WeaponsOnly)
                {
                    EditorGUI.indentLevel++;

                    if (config.CurrentWeapon == null)
                        config.CurrentWeapon = new WeaponConfig();

                    config.CurrentWeapon.WeaponName = EditorGUILayout.TextField("Weapon Name", config.CurrentWeapon.WeaponName);
                    config.CurrentWeapon.BodyId = EditorGUILayout.IntField("Body ID", config.CurrentWeapon.BodyId);
                    config.CurrentWeapon.Slot = (WeaponSlot)EditorGUILayout.EnumPopup("Weapon Slot", config.CurrentWeapon.Slot);

                    EditorGUILayout.HelpBox(
                        $"Only the {config.CurrentWeapon.Slot} part group will be generated.\n" +
                        $"Output: body_{config.CurrentWeapon.BodyId}/ with \"{config.CurrentWeapon.WeaponName}\" in metadata.",
                        MessageType.Info);

                    EditorGUI.indentLevel--;

                    // Re-apply preset to update body ID override
                    if (GUI.changed)
                    {
                        config.ApplyArmorClassPreset();
                        EditorUtility.SetDirty(config);
                    }
                }

                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(5);
            }

            // Validate selections before enabling setup button
            bool canSetup = selectedMaskIndex > 0 && selectedMaskPrefab != null;

            // One-click setup button
            EditorGUI.BeginDisabledGroup(!canSetup);
            GUI.backgroundColor = canSetup ? new Color(0.4f, 0.8f, 0.4f) : Color.gray;
            if (GUILayout.Button("Setup Sprite Generator", GUILayout.Height(35)))
            {
                RunAutoSetup();
            }
            GUI.backgroundColor = Color.white;
            EditorGUI.EndDisabledGroup();

            if (!canSetup)
            {
                EditorGUILayout.HelpBox("Select a mask character and armor class before running setup.", MessageType.Info);
            }

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
            EditorGUILayout.Space(5);
        }

        /// <summary>
        /// Try to detect race and body type from the mask character prefab name
        /// Expected naming: "MaskCharacter_Human_Male" or similar
        /// </summary>
        private void DetectRaceAndBodyTypeFromMask()
        {
            if (selectedMaskPrefab == null || config == null) return;

            string name = selectedMaskPrefab.name.ToLower();

            // Detect Race
            if (name.Contains("human")) config.SelectedRace = Race.Human;
            else if (name.Contains("elf")) config.SelectedRace = Race.Elf;
            else if (name.Contains("orc")) config.SelectedRace = Race.Orc;
            else if (name.Contains("undead")) config.SelectedRace = Race.Undead;

            // Detect Body Type
            if (name.Contains("femaleskinny") || name.Contains("female_skinny")) config.SelectedBodyType = BodyType.FemaleSkinny;
            else if (name.Contains("femalefat") || name.Contains("female_fat")) config.SelectedBodyType = BodyType.FemaleFat;
            else if (name.Contains("female")) config.SelectedBodyType = BodyType.Female;
            else if (name.Contains("maleskinny") || name.Contains("male_skinny")) config.SelectedBodyType = BodyType.MaleSkinny;
            else if (name.Contains("malefat") || name.Contains("male_fat")) config.SelectedBodyType = BodyType.MaleFat;
            else if (name.Contains("male")) config.SelectedBodyType = BodyType.Male;

            EditorUtility.SetDirty(config);
            Debug.Log($"Detected from mask: {config.SelectedRace} {config.SelectedBodyType}");
        }

        /// <summary>
        /// Get info string about which parts an armor class generates
        /// </summary>
        private string GetArmorClassPartsInfo(ArmorClass armorClass)
        {
            var parts = new List<string>();

            if (BodyIdAllocator.ArmorClassHasPart(armorClass, BodyPart.Head)) parts.Add("Head");
            if (BodyIdAllocator.ArmorClassHasPart(armorClass, BodyPart.Shoulders)) parts.Add("Shoulders");
            if (BodyIdAllocator.ArmorClassHasPart(armorClass, BodyPart.Torso)) parts.Add("Chest");
            if (BodyIdAllocator.ArmorClassHasPart(armorClass, BodyPart.Hands)) parts.Add("Gloves");
            if (BodyIdAllocator.ArmorClassHasPart(armorClass, BodyPart.Legs)) parts.Add("Legs");
            if (BodyIdAllocator.ArmorClassHasPart(armorClass, BodyPart.Boots)) parts.Add("Boots");

            return string.Join(", ", parts);
        }

        private void DrawSetupSection()
        {
            showSetupSection = EditorGUILayout.Foldout(showSetupSection, "Scene Setup", true);
            if (!showSetupSection) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Mask Renderer
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Mask Renderer:", GUILayout.Width(100));
            maskRenderer = (MaskRenderController)EditorGUILayout.ObjectField(
                maskRenderer, typeof(MaskRenderController), true);

            if (GUILayout.Button("Find", GUILayout.Width(50)))
            {
                maskRenderer = FindObjectOfType<MaskRenderController>();
                if (maskRenderer == null)
                {
                    // Try to find CharacterRenderer GameObject and add component
                    GameObject charRenderer = GameObject.Find("CharacterRenderer");
                    if (charRenderer != null)
                    {
                        maskRenderer = charRenderer.GetComponent<MaskRenderController>();
                        if (maskRenderer == null)
                        {
                            maskRenderer = charRenderer.AddComponent<MaskRenderController>();
                            Debug.Log("Added MaskRenderController to CharacterRenderer");
                            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(charRenderer.scene);
                        }
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            // Main Character
            if (maskRenderer != null)
            {
                // Allow editing main and mask character assignments
                SerializedObject so = new SerializedObject(maskRenderer);

                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(so.FindProperty("mainCharacter"), new GUIContent("Main Character:", "Current armor set to generate sprites for"));
                EditorGUILayout.PropertyField(so.FindProperty("maskCharacter"), new GUIContent("Mask Character:"));
                EditorGUILayout.PropertyField(so.FindProperty("partGroupsRoot"), new GUIContent("Part Groups Root:"));

                if (EditorGUI.EndChangeCheck())
                {
                    so.ApplyModifiedProperties();
                    // Mark scene as dirty to ensure changes are saved
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(maskRenderer.gameObject.scene);
                    // Refresh part groups when assignments change
                    maskRenderer.RefreshPartGroups();
                    Debug.Log("Part Groups Root updated and scene marked dirty");
                }
                else
                {
                    so.ApplyModifiedProperties();
                }

                if (maskRenderer.MaskCharacter == null)
                {
                    EditorGUILayout.HelpBox("Mask character not created!", MessageType.Warning);
                    if (GUILayout.Button("Create Mask Character"))
                    {
                        maskRenderer.CreateMaskCharacter();
                    }
                }

                // Part Groups Info
                var partGroups = maskRenderer.GetPartGroupNames();
                if (partGroups != null && partGroups.Count > 0)
                {
                    EditorGUILayout.LabelField($"Part Groups Found: {partGroups.Count}");
                    EditorGUI.indentLevel++;
                    foreach (var group in partGroups)
                    {
                        var parts = maskRenderer.GetPartsInGroup(group);
                        EditorGUILayout.LabelField($"• {group}: {parts.Count} parts");
                    }
                    EditorGUI.indentLevel--;
                }
                else
                {
                    EditorGUILayout.HelpBox("No part groups found! User must organize SK parts into groups.",
                        MessageType.Error);
                }
            }
            else
            {
                EditorGUILayout.HelpBox("MaskRenderController not found in scene!", MessageType.Error);
                if (GUILayout.Button("Create Components"))
                {
                    CreateRequiredComponents();
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawConfigurationSection()
        {
            showConfigSection = EditorGUILayout.Foldout(showConfigSection, "Configuration", true);
            if (!showConfigSection) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Configuration asset
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Config Asset:", GUILayout.Width(100));
            config = (SpriteGenConfig)EditorGUILayout.ObjectField(
                config, typeof(SpriteGenConfig), false);

            if (GUILayout.Button("Create", GUILayout.Width(60)))
            {
                CreateConfigAsset();
            }
            EditorGUILayout.EndHorizontal();

            if (config != null)
            {
                EditorGUI.indentLevel++;

                // === CURRENT ARMOR CLASS INFO (Read-only summary) ===
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Current Body ID Configuration", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox(config.GetBodyIdSummary(), MessageType.None);

                // === LIGHTING SECTION ===
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Lighting", EditorStyles.boldLabel);
                bool useFlatLighting = config.Lighting.MainLightIntensity == 0f;
                bool newUseFlatLighting = EditorGUILayout.Toggle("Use Unlit Rendering:", useFlatLighting);

                // Only change the intensity when the toggle actually changes
                if (newUseFlatLighting != useFlatLighting)
                {
                    config.Lighting.MainLightIntensity = newUseFlatLighting ? 0f : 0.8f;
                    EditorUtility.SetDirty(config);
                }

                if (newUseFlatLighting)
                {
                    // Show unlit ambient intensity control
                    float unlitIntensity = EditorGUILayout.Slider("Unlit Brightness:", config.Lighting.UnlitAmbientIntensity, 0f, 2f);
                    if (unlitIntensity != config.Lighting.UnlitAmbientIntensity)
                    {
                        config.Lighting.UnlitAmbientIntensity = unlitIntensity;
                        EditorUtility.SetDirty(config);
                    }
                }
                else
                {
                    // Show main light intensity control for standard lighting
                    float mainIntensity = EditorGUILayout.Slider("Main Light Intensity:", config.Lighting.MainLightIntensity, 0.1f, 2f);
                    if (mainIntensity != config.Lighting.MainLightIntensity)
                    {
                        config.Lighting.MainLightIntensity = mainIntensity;
                        EditorUtility.SetDirty(config);
                    }

                    // Light rotations are hardcoded for consistent shadow placement
                    EditorGUILayout.HelpBox("Light rotations are fixed: Main (60, 225, 0), Fill (60, 135, 0)", MessageType.Info);
                }

                // === BODY GENERATION SECTION ===
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Body Generation", EditorStyles.boldLabel);
                bool newGenerateCompleteBody = EditorGUILayout.Toggle(
                    new GUIContent("Generate Complete Body:",
                        "Enable for naked base character. Disable for equipment-only renders."),
                    config.GenerateCompleteBody);
                if (newGenerateCompleteBody != config.GenerateCompleteBody)
                {
                    config.GenerateCompleteBody = newGenerateCompleteBody;
                    EditorUtility.SetDirty(config);
                }

                // Camera settings
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Camera", EditorStyles.boldLabel);

                config.Rendering.UseOrthographic = EditorGUILayout.Toggle("Orthographic:",
                    config.Rendering.UseOrthographic);

                if (config.Rendering.UseOrthographic)
                {
                    // Orthographic settings
                    config.Rendering.OrthographicSize = EditorGUILayout.FloatField("Ortho Size:",
                        config.Rendering.OrthographicSize);
                    config.Rendering.PixelDensity = EditorGUILayout.FloatField("Pixel Density:",
                        config.Rendering.PixelDensity);

                    // Show calculated resolution
                    int calculatedRes = config.Rendering.GetCalculatedResolution();
                    EditorGUILayout.LabelField("Calculated Resolution:", $"{calculatedRes}x{calculatedRes}");
                }

                // Camera rotation (for both ortho and perspective)
                Vector3 camRot = EditorGUILayout.Vector3Field("Camera Rotation:", config.Rendering.CameraRotation);
                if (camRot != config.Rendering.CameraRotation)
                {
                    config.Rendering.CameraRotation = camRot;
                    EditorUtility.SetDirty(config);
                }
                else
                {
                    // Perspective settings
                    config.Rendering.Resolution = EditorGUILayout.IntField("Resolution:",
                        config.Rendering.Resolution);
                    config.Rendering.CameraFOV = EditorGUILayout.FloatField("Camera FOV:",
                        config.Rendering.CameraFOV);
                }

                // Pixelation settings
                config.Rendering.TargetChunkSize = EditorGUILayout.IntSlider("Chunk Size:",
                    config.Rendering.TargetChunkSize, 1, 8);

                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
                config.Output.BasePath = EditorGUILayout.TextField("Output Path:",
                    config.Output.BasePath);

                // Show resolved path for clarity
                EditorGUILayout.LabelField("Resolved:", config.Output.GetResolvedPath(), EditorStyles.miniLabel);

                EditorGUILayout.BeginHorizontal();
                config.Output.GeneratePNG = EditorGUILayout.Toggle("PNG", config.Output.GeneratePNG);
                config.Output.GenerateTIFF = EditorGUILayout.Toggle("TIFF", config.Output.GenerateTIFF);
                config.Output.GenerateGIF = EditorGUILayout.Toggle("GIF", config.Output.GenerateGIF);
                EditorGUILayout.EndHorizontal();

                // Item Generation Section
                EditorGUILayout.Space(10);
                showItemGenerationSection = EditorGUILayout.Foldout(showItemGenerationSection,
                    "Item Generation Settings", true, EditorStyles.foldoutHeader);

                if (showItemGenerationSection)
                {
                    EditorGUI.indentLevel++;
                    DrawItemGenerationSettings();
                    EditorGUI.indentLevel--;
                }

                // Paperdoll Generation Section
                EditorGUILayout.Space(10);
                DrawBodyPartsPaperdollSection();

                EditorGUILayout.Space(5);
                var allAnims = config.GetAnimationsToRender();
                var enabledAnims = config.GetEnabledAnimations();
                EditorGUILayout.LabelField($"Animations: {allAnims.Count} ({enabledAnims.Count} enabled with clips)");
                EditorGUILayout.LabelField($"Part Groups: {config.PartGroupMappings.Count}");

                EditorGUI.indentLevel--;

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Load Defaults"))
                {
                    if (EditorUtility.DisplayDialog("Load Defaults",
                        "This will reset ALL configuration to defaults.\nAnimations and part mappings will be reset.\n\nContinue?",
                        "Load Defaults", "Cancel"))
                    {
                        config.LoadDefaults();
                        EditorUtility.SetDirty(config);
                    }
                }

                if (GUILayout.Button("Load Part Mappings Only"))
                {
                    if (EditorUtility.DisplayDialog("Load Part Mappings",
                        "This will reset ONLY body ID part mappings to defaults.\nAnimations will NOT be affected.\n\nContinue?",
                        "Load Part Mappings", "Cancel"))
                    {
                        config.LoadDefaultPartMappings();
                        EditorUtility.SetDirty(config);
                    }
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Save as Default"))
                {
                    SaveConfigAsDefault();
                }
                EditorGUILayout.EndHorizontal();

                // Animation Library section
                EditorGUILayout.Space(10);
                EditorGUILayout.LabelField("Animation Library (Protected Storage)", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();

                config.AnimationLibrary = (AnimationLibrary)EditorGUILayout.ObjectField(
                    "Animation Library",
                    config.AnimationLibrary,
                    typeof(AnimationLibrary),
                    false
                );

                if (GUILayout.Button("Create New", GUILayout.Width(80)))
                {
                    CreateAnimationLibrary();
                }
                EditorGUILayout.EndHorizontal();

                if (config.AnimationLibrary != null)
                {
                    EditorGUILayout.HelpBox(
                        $"Library has {config.AnimationLibrary.Entries.Count} entries ({config.AnimationLibrary.GetClipCount()} with clips). " +
                        "This library is NOT affected by Load Defaults.",
                        MessageType.Info
                    );

                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Load Library Defaults"))
                    {
                        if (EditorUtility.DisplayDialog("Load Library Defaults",
                            "This will create default animation entries in the library.\n" +
                            "Existing clip assignments will be PRESERVED.",
                            "Load", "Cancel"))
                        {
                            config.AnimationLibrary.LoadDefaultEntries();
                            EditorUtility.SetDirty(config.AnimationLibrary);
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "Create an Animation Library to protect your clip assignments from LoadDefaults!",
                        MessageType.Warning
                    );
                }

                // Safe Defaults section
                EditorGUILayout.Space(5);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Load Safe Defaults (Preserves Animations)"))
                {
                    if (EditorUtility.DisplayDialog("Load Safe Defaults",
                        "This will reset render settings and part mappings to defaults.\n\n" +
                        "AnimationLibrary will NOT be affected.",
                        "Load Safe Defaults", "Cancel"))
                    {
                        config.LoadSafeDefaults();
                        EditorUtility.SetDirty(config);
                    }
                }

                if (GUILayout.Button("Reset Render Settings Only"))
                {
                    if (EditorUtility.DisplayDialog("Reset Render Settings",
                        "This will reset ONLY render and lighting settings to defaults.\n\n" +
                        "Animations and part mappings will NOT be affected.",
                        "Reset", "Cancel"))
                    {
                        config.LoadDefaultRenderSettings();
                        EditorUtility.SetDirty(config);
                    }
                }
                EditorGUILayout.EndHorizontal();

                // Show computed body IDs for current selection
                EditorGUILayout.Space(10);
                EditorGUILayout.LabelField("Computed Body IDs (Current Selection)", EditorStyles.boldLabel);
                EditorGUI.indentLevel++;
                GUI.enabled = false; // Read-only display
                var computedHead = config.GetComputedBodyId(BodyPart.Head, config.SelectedArmorClass, config.ArmorItemIndex);
                var computedTorso = config.GetComputedBodyId(BodyPart.Torso, config.SelectedArmorClass, config.ArmorItemIndex);
                var computedLegs = config.GetComputedBodyId(BodyPart.Legs, config.SelectedArmorClass, config.ArmorItemIndex);
                var computedHands = config.GetComputedBodyId(BodyPart.Hands, config.SelectedArmorClass, config.ArmorItemIndex);
                var computedBoots = config.GetComputedBodyId(BodyPart.Boots, config.SelectedArmorClass, config.ArmorItemIndex);
                EditorGUILayout.LabelField($"Head: {computedHead}  |  Torso: {computedTorso}  |  Legs: {computedLegs}");
                EditorGUILayout.LabelField($"Hands: {computedHands}  |  Boots: {computedBoots}");
                GUI.enabled = true;
                EditorGUI.indentLevel--;
            }
            else
            {
                EditorGUILayout.HelpBox("No configuration asset loaded!", MessageType.Warning);
            }

            EditorGUILayout.EndVertical();
        }

        private void CreateAnimationLibrary()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Animation Library",
                "AnimationLibrary",
                "asset",
                "Choose where to save the Animation Library"
            );

            if (!string.IsNullOrEmpty(path))
            {
                var library = ScriptableObject.CreateInstance<AnimationLibrary>();
                AssetDatabase.CreateAsset(library, path);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                config.AnimationLibrary = library;
                EditorUtility.SetDirty(config);

                Debug.Log($"Created AnimationLibrary at: {path}");
            }
        }

        /// <summary>
        /// Draw the Item Generation settings UI.
        /// </summary>
        private void DrawItemGenerationSettings()
        {
            if (config == null || config.ItemGeneration == null)
            {
                EditorGUILayout.HelpBox("Item generation config not initialized.", MessageType.Warning);
                return;
            }

            var itemConfig = config.ItemGeneration;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Enable toggle
            itemConfig.GenerateItems = EditorGUILayout.Toggle(
                new GUIContent("Generate Items", "Generate equipment item sprites alongside animations"),
                itemConfig.GenerateItems);

            if (!itemConfig.GenerateItems)
            {
                EditorGUILayout.HelpBox("Item generation is disabled. Enable to generate equipment icons.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.Space(5);

            // Output path
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            itemConfig.ItemOutputPath = EditorGUILayout.TextField("Item Output Path:", itemConfig.ItemOutputPath);
            if (GUILayout.Button("...", GUILayout.Width(30)))
            {
                string path = EditorUtility.OpenFolderPanel("Select Item Output Folder", itemConfig.ItemOutputPath, "");
                if (!string.IsNullOrEmpty(path))
                {
                    itemConfig.ItemOutputPath = path;
                    EditorUtility.SetDirty(config);
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            // Render settings
            EditorGUILayout.LabelField("Render Settings", EditorStyles.boldLabel);

            // Pose clip
            itemConfig.ItemPoseClip = (AnimationClip)EditorGUILayout.ObjectField(
                new GUIContent("Item Pose Clip", "Animation clip to use for item rendering (T-Pose recommended)"),
                itemConfig.ItemPoseClip,
                typeof(AnimationClip),
                false);

            if (itemConfig.ItemPoseClip == null)
            {
                itemConfig.ItemPoseClipName = EditorGUILayout.TextField(
                    new GUIContent("Pose Clip Name", "Fallback clip name if no clip assigned"),
                    itemConfig.ItemPoseClipName);
            }

            itemConfig.ItemPoseTime = EditorGUILayout.Slider(
                new GUIContent("Pose Time", "Normalized time in clip (0 = start)"),
                itemConfig.ItemPoseTime, 0f, 1f);

            itemConfig.ItemRenderDirection = EditorGUILayout.IntSlider(
                new GUIContent("Render Direction", "Direction to render (0=South, 4=North)"),
                itemConfig.ItemRenderDirection, 0, 7);

            // Show direction name
            string[] dirNames = { "South", "Southwest", "West", "Northwest", "North", "Northeast", "East", "Southeast" };
            EditorGUILayout.LabelField($"  → {dirNames[itemConfig.ItemRenderDirection]}");

            EditorGUILayout.Space(5);

            // Part configs summary
            EditorGUILayout.LabelField("Part Group Configurations", EditorStyles.boldLabel);

            int enabledParts = 0;
            int totalParts = itemConfig.PartConfigs?.Count ?? 0;
            if (itemConfig.PartConfigs != null)
            {
                enabledParts = itemConfig.PartConfigs.Count(p => p.Enabled);
            }

            EditorGUILayout.LabelField($"Configured Parts: {enabledParts}/{totalParts} enabled");

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Load Default Part Configs"))
            {
                if (EditorUtility.DisplayDialog("Load Defaults",
                    "This will reset all part group configurations to defaults.\nContinue?",
                    "Load Defaults", "Cancel"))
                {
                    itemConfig.LoadDefaults();
                    EditorUtility.SetDirty(config);
                }
            }

            if (GUILayout.Button("Preview Item IDs"))
            {
                ShowItemIdPreview();
            }
            EditorGUILayout.EndHorizontal();

            // Show part config list (collapsible)
            if (itemConfig.PartConfigs != null && itemConfig.PartConfigs.Count > 0)
            {
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Part Details:", EditorStyles.miniLabel);

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                foreach (var partConfig in itemConfig.PartConfigs)
                {
                    EditorGUILayout.BeginHorizontal();

                    partConfig.Enabled = EditorGUILayout.Toggle(partConfig.Enabled, GUILayout.Width(20));
                    EditorGUILayout.LabelField(partConfig.GroupName, GUILayout.Width(100));
                    EditorGUILayout.LabelField($"Layer: {partConfig.Layer}", GUILayout.Width(60));

                    string typeStr = "";
                    if (partConfig.IsArmor) typeStr = "[Armor]";
                    else if (partConfig.IsWeapon) typeStr = "[Weapon]";
                    EditorGUILayout.LabelField(typeStr, GUILayout.Width(60));

                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndVertical();
        }

        // Body parts paperdoll section state
        private bool showBodyPartsPaperdollSection = false;
        private string bodyPartsPaperdollStatus = "";
        private MessageType bodyPartsPaperdollStatusType = MessageType.Info;
        private Texture2D paperdollPreviewTexture = null;
        private string paperdollPreviewPath = null;
        private int paperdollPreviewSize = 256;

        /// <summary>
        /// Draw the Paperdoll Body Parts Generation settings UI.
        /// This section allows generating each body part separately for equipment clipping management.
        /// </summary>
        private void DrawBodyPartsPaperdollSection()
        {
            showBodyPartsPaperdollSection = EditorGUILayout.Foldout(showBodyPartsPaperdollSection,
                "Paperdoll Generation", true, EditorStyles.foldoutHeader);

            if (!showBodyPartsPaperdollSection) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Initialize config if needed
            if (config.PaperdollBodyParts == null)
            {
                config.PaperdollBodyParts = new SpriteGeneration.Configuration.PaperdollConfig();
                config.PaperdollBodyParts.LoadDefaults();
                EditorUtility.SetDirty(config);
            }

            // Enable toggle
            bool newEnabled = EditorGUILayout.Toggle(
                new GUIContent("Enable Body Parts Generation",
                    "Generate separate sprites for each body part (for equipment clipping)"),
                config.PaperdollBodyParts.Enabled);

            if (newEnabled != config.PaperdollBodyParts.Enabled)
            {
                config.PaperdollBodyParts.Enabled = newEnabled;
                EditorUtility.SetDirty(config);
            }

            if (!config.PaperdollBodyParts.Enabled)
            {
                EditorGUILayout.HelpBox(
                    "Body parts generation creates separate sprites for each naked body part.\n" +
                    "This allows CUO to hide parts when equipment is worn (avoiding clipping).",
                    MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.Space(5);

            // Output settings
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            config.PaperdollBodyParts.OutputBasePath = EditorGUILayout.TextField("Output Path:", config.PaperdollBodyParts.OutputBasePath);
            EditorGUILayout.LabelField("Resolved:", config.PaperdollBodyParts.GetResolvedPath(), EditorStyles.miniLabel);

            config.PaperdollBodyParts.RenderSeparateParts = EditorGUILayout.Toggle("Render Separate Parts", config.PaperdollBodyParts.RenderSeparateParts);
            config.PaperdollBodyParts.RenderCompletedBody = EditorGUILayout.Toggle("Render Complete Body", config.PaperdollBodyParts.RenderCompletedBody);

            EditorGUILayout.Space(5);

            // Camera settings
            EditorGUILayout.LabelField("Camera", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            bool newUsePerspective = EditorGUILayout.Toggle(
                new GUIContent("Use Perspective", "Perspective projection for natural 3D look"),
                config.Rendering.PaperdollUsePerspective);
            if (newUsePerspective != config.Rendering.PaperdollUsePerspective)
            {
                config.Rendering.PaperdollUsePerspective = newUsePerspective;
                EditorUtility.SetDirty(config);
            }

            if (config.Rendering.PaperdollUsePerspective)
            {
                config.Rendering.PaperdollFOV = EditorGUILayout.Slider("Field of View", config.Rendering.PaperdollFOV, 15f, 90f);
                config.Rendering.PaperdollCameraDistance = EditorGUILayout.Slider("Camera Distance", config.Rendering.PaperdollCameraDistance, 0.5f, 10f);
                config.Rendering.PaperdollCameraHeight = EditorGUILayout.Slider("Camera Height", config.Rendering.PaperdollCameraHeight, -2f, 4f);
            }
            else
            {
                config.Rendering.PaperdollOrthographicSize = EditorGUILayout.Slider("Orthographic Size", config.Rendering.PaperdollOrthographicSize, 1f, 10f);
            }

            EditorGUI.indentLevel--;

            EditorGUILayout.Space(5);

            // Rendering settings
            EditorGUILayout.LabelField("Rendering", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            config.Rendering.PaperdollResolution = EditorGUILayout.IntSlider("Resolution", config.Rendering.PaperdollResolution, 64, 2048);
            config.Rendering.PaperdollTargetChunkSize = EditorGUILayout.IntSlider(
                new GUIContent("Pixelation", "1 = crisp, higher = chunkier pixels"),
                config.Rendering.PaperdollTargetChunkSize, 1, 8);

            config.Rendering.PaperdollScaleToFit = EditorGUILayout.Toggle("Scale to Fit", config.Rendering.PaperdollScaleToFit);
            if (config.Rendering.PaperdollScaleToFit)
            {
                config.Rendering.PaperdollPadding = EditorGUILayout.IntSlider("Padding (px)", config.Rendering.PaperdollPadding, 0, 128);
            }

            EditorGUI.indentLevel--;

            EditorGUILayout.Space(5);

            // Lighting settings
            EditorGUILayout.LabelField("Lighting", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            config.Lighting.PaperdollMainIntensity = EditorGUILayout.Slider("Main Light", config.Lighting.PaperdollMainIntensity, 0f, 2f);
            config.Lighting.PaperdollFillIntensity = EditorGUILayout.Slider("Fill Light", config.Lighting.PaperdollFillIntensity, 0f, 1f);
            config.Lighting.PaperdollAmbientIntensity = EditorGUILayout.Slider("Ambient", config.Lighting.PaperdollAmbientIntensity, 0f, 1f);
            config.Lighting.PaperdollShadowStrength = EditorGUILayout.Slider("Shadow Strength", config.Lighting.PaperdollShadowStrength, 0f, 1f);

            EditorGUI.indentLevel--;

            EditorGUILayout.Space(5);

            // Post-processing settings
            EditorGUILayout.LabelField("Post-Processing", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            config.PaperdollBodyParts.EnablePostProcessing = EditorGUILayout.Toggle("Enable Post-Processing", config.PaperdollBodyParts.EnablePostProcessing);

            if (config.PaperdollBodyParts.EnablePostProcessing)
            {
                config.PaperdollBodyParts.Brightness = EditorGUILayout.Slider("Brightness", config.PaperdollBodyParts.Brightness, 0.5f, 2f);
                config.PaperdollBodyParts.Contrast = EditorGUILayout.Slider("Contrast", config.PaperdollBodyParts.Contrast, 0.5f, 2f);
                config.PaperdollBodyParts.Saturation = EditorGUILayout.Slider("Saturation", config.PaperdollBodyParts.Saturation, 0f, 2f);
                config.PaperdollBodyParts.BlackCrush = EditorGUILayout.Slider("Black Crush", config.PaperdollBodyParts.BlackCrush, 0f, 0.2f);

                EditorGUILayout.Space(3);
                config.PaperdollBodyParts.ColorLevels = EditorGUILayout.IntSlider("Color Levels (0=off)", config.PaperdollBodyParts.ColorLevels, 0, 64);
                if (config.PaperdollBodyParts.ColorLevels > 0)
                {
                    config.PaperdollBodyParts.EnableDithering = EditorGUILayout.Toggle("Enable Dithering", config.PaperdollBodyParts.EnableDithering);
                    if (config.PaperdollBodyParts.EnableDithering)
                    {
                        config.PaperdollBodyParts.DitherIntensity = EditorGUILayout.Slider("Dither Intensity", config.PaperdollBodyParts.DitherIntensity, 0f, 1f);
                    }
                }

                EditorGUILayout.Space(3);
                config.PaperdollBodyParts.EnableOutline = EditorGUILayout.Toggle("Enable Outline", config.PaperdollBodyParts.EnableOutline);
                if (config.PaperdollBodyParts.EnableOutline)
                {
                    config.PaperdollBodyParts.OutlineColor = EditorGUILayout.ColorField("Outline Color", config.PaperdollBodyParts.OutlineColor);
                    config.PaperdollBodyParts.OutlineThickness = EditorGUILayout.IntSlider("Outline Thickness", config.PaperdollBodyParts.OutlineThickness, 1, 4);
                }
            }

            EditorGUI.indentLevel--;

            EditorGUILayout.Space(5);

            // Body parts list
            EditorGUILayout.LabelField("Body Parts", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Each body part will be rendered as a separate sprite.\n" +
                "Layer order determines composite stacking (0 = back).",
                MessageType.Info);

            if (config.PaperdollBodyParts.BodyParts == null || config.PaperdollBodyParts.BodyParts.Count == 0)
            {
                if (GUILayout.Button("Load Default Parts"))
                {
                    config.PaperdollBodyParts.LoadDefaultParts();
                    EditorUtility.SetDirty(config);
                }
            }
            else
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                foreach (var part in config.PaperdollBodyParts.BodyParts)
                {
                    EditorGUILayout.BeginHorizontal();
                    part.Enabled = EditorGUILayout.Toggle(part.Enabled, GUILayout.Width(20));
                    EditorGUILayout.LabelField(part.GroupName, GUILayout.Width(100));
                    EditorGUILayout.LabelField("Layer:", GUILayout.Width(40));
                    part.LayerOrder = EditorGUILayout.IntField(part.LayerOrder, GUILayout.Width(40));
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.EndVertical();

                if (GUILayout.Button("Reset to Defaults"))
                {
                    config.PaperdollBodyParts.LoadDefaultParts();
                    EditorUtility.SetDirty(config);
                }
            }

            EditorGUILayout.Space(5);

            // Stances section
            EditorGUILayout.LabelField("Stances", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Stances define different poses for paperdoll rendering.\n" +
                "Only enabled stances will be generated (start with Idle only).",
                MessageType.Info);

            if (config.PaperdollBodyParts.Stances == null || config.PaperdollBodyParts.Stances.Stances.Count == 0)
            {
                if (GUILayout.Button("Load Default Stances"))
                {
                    config.PaperdollBodyParts.Stances = new SpriteGeneration.Configuration.StanceCollection();
                    config.PaperdollBodyParts.Stances.LoadDefaults();
                    EditorUtility.SetDirty(config);
                }
            }
            else
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                foreach (var stance in config.PaperdollBodyParts.Stances.Stances)
                {
                    EditorGUILayout.BeginHorizontal();
                    stance.Enabled = EditorGUILayout.Toggle(stance.Enabled, GUILayout.Width(20));
                    EditorGUILayout.LabelField(stance.DisplayName, GUILayout.Width(80));
                    if (stance.Enabled)
                    {
                        var newClip = (AnimationClip)EditorGUILayout.ObjectField(stance.AnimationClip, typeof(AnimationClip), false, GUILayout.MinWidth(150));
                        if (newClip != stance.AnimationClip)
                        {
                            stance.AnimationClip = newClip;
                            stance.AnimationClipName = newClip != null ? newClip.name : "";
                            EditorUtility.SetDirty(config);
                        }
                        EditorGUILayout.LabelField("Frame:", GUILayout.Width(42));
                        int newFrame = EditorGUILayout.IntField(stance.PoseFrame, GUILayout.Width(40));
                        if (newFrame != stance.PoseFrame)
                        {
                            stance.PoseFrame = Mathf.Max(0, newFrame);
                            EditorUtility.SetDirty(config);
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.Space(10);

            // Generation buttons
            EditorGUILayout.LabelField("Generation", EditorStyles.boldLabel);

            string bodyVariantKey = GetBodyVariantKey(config.SelectedRace, config.SelectedBodyType);
            string stanceIdDisplay = GetCurrentStanceId();
            string outputPath = System.IO.Path.Combine(config.PaperdollBodyParts.GetResolvedPath(), bodyVariantKey, stanceIdDisplay);

            EditorGUILayout.LabelField($"Variant: {bodyVariantKey}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Stance: {stanceIdDisplay}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Output: {outputPath}/", EditorStyles.miniLabel);

            EditorGUILayout.Space(5);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Generate Current Variant"))
            {
                GenerateBodyPartsForCurrentVariant();
            }

            EditorGUILayout.EndHorizontal();

            // Status
            if (!string.IsNullOrEmpty(bodyPartsPaperdollStatus))
            {
                EditorGUILayout.Space(5);
                EditorGUILayout.HelpBox(bodyPartsPaperdollStatus, bodyPartsPaperdollStatusType);
            }

            EditorGUILayout.Space(10);

            // Preview section
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            paperdollPreviewSize = EditorGUILayout.IntSlider("Preview Size", paperdollPreviewSize, 128, 512);
            if (GUILayout.Button("Refresh", GUILayout.Width(60)))
            {
                RefreshPaperdollPreview();
            }
            EditorGUILayout.EndHorizontal();

            // Auto-refresh: check if the file changed
            string expectedPath = System.IO.Path.Combine(config.PaperdollBodyParts.GetResolvedPath(), bodyVariantKey, stanceIdDisplay, "_composite.png");
            if (paperdollPreviewPath != expectedPath || paperdollPreviewTexture == null)
            {
                RefreshPaperdollPreview();
            }

            if (paperdollPreviewTexture != null)
            {
                EditorGUILayout.Space(5);

                // Draw preview centered with checkerboard background for transparency
                Rect previewRect = GUILayoutUtility.GetRect(paperdollPreviewSize, paperdollPreviewSize, GUILayout.ExpandWidth(false));

                // Center the preview
                float centerX = (EditorGUIUtility.currentViewWidth - paperdollPreviewSize) / 2f;
                previewRect.x = centerX;

                // Draw checkerboard background
                EditorGUI.DrawTextureTransparent(previewRect, paperdollPreviewTexture, ScaleMode.ScaleToFit);

                EditorGUILayout.LabelField($"File: {System.IO.Path.GetFileName(paperdollPreviewPath)}", EditorStyles.miniLabel);
            }
            else
            {
                EditorGUILayout.HelpBox("No preview available. Generate a paperdoll first.", MessageType.Info);
            }

            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// Get the current stance ID from config.
        /// </summary>
        private string GetCurrentStanceId()
        {
            if (config?.PaperdollBodyParts?.Stances?.Stances == null)
                return "idle";

            var enabledStances = config.PaperdollBodyParts.Stances.GetEnabledStances();
            if (enabledStances != null && enabledStances.Count > 0)
            {
                var stance = enabledStances[0];
                return !string.IsNullOrEmpty(stance.StanceId) ? stance.StanceId : "idle";
            }
            return "idle";
        }

        /// <summary>
        /// Refresh the paperdoll preview texture from disk.
        /// </summary>
        private void RefreshPaperdollPreview()
        {
            if (config == null || config.PaperdollBodyParts == null)
                return;

            string bodyVariantKey = GetBodyVariantKey(config.SelectedRace, config.SelectedBodyType);
            string stanceId = GetCurrentStanceId();
            string path = System.IO.Path.Combine(config.PaperdollBodyParts.GetResolvedPath(), bodyVariantKey, stanceId, "_composite.png");

            paperdollPreviewPath = path;

            if (System.IO.File.Exists(path))
            {
                // Load texture from file (not as asset, so it can be reloaded)
                byte[] fileData = System.IO.File.ReadAllBytes(path);
                if (paperdollPreviewTexture == null)
                {
                    paperdollPreviewTexture = new Texture2D(2, 2);
                }
                paperdollPreviewTexture.LoadImage(fileData);
            }
            else
            {
                paperdollPreviewTexture = null;
            }
        }

        /// <summary>
        /// Generate body parts paperdoll for the current variant.
        /// </summary>
        private void GenerateBodyPartsForCurrentVariant()
        {
            if (!Application.isPlaying)
            {
                bodyPartsPaperdollStatus = "Enter Play Mode to generate paperdoll sprites!";
                bodyPartsPaperdollStatusType = MessageType.Warning;
                return;
            }

            // Find or create pipeline
            if (pipeline == null)
            {
                pipeline = FindObjectOfType<SpriteGenerationPipeline>();
                if (pipeline == null)
                {
                    bodyPartsPaperdollStatus = "SpriteGenerationPipeline not found in scene!";
                    bodyPartsPaperdollStatusType = MessageType.Error;
                    return;
                }
            }

            if (pipeline.IsProcessing)
            {
                bodyPartsPaperdollStatus = "Generation already in progress!";
                bodyPartsPaperdollStatusType = MessageType.Warning;
                return;
            }

            // Ensure required components and config
            EnsureRequiredComponents(pipeline.gameObject);
            pipeline.InitializeComponents();

            // Assign config to pipeline
            SerializedObject so = new SerializedObject(pipeline);
            so.FindProperty("config").objectReferenceValue = config;
            so.ApplyModifiedProperties();

            string bodyVariantKey = GetBodyVariantKey(config.SelectedRace, config.SelectedBodyType);
            string outputPath = config.PaperdollBodyParts.GetResolvedPath();

            bodyPartsPaperdollStatus = $"Generating body parts for {bodyVariantKey}...";
            bodyPartsPaperdollStatusType = MessageType.Info;

            // Subscribe to completion to refresh preview
            System.Action onComplete = null;
            onComplete = () =>
            {
                bodyPartsPaperdollStatus = "Generation complete!";
                bodyPartsPaperdollStatusType = MessageType.Info;
                RefreshPaperdollPreview();
                Repaint();
                pipeline.OnProcessingComplete -= onComplete;
            };
            pipeline.OnProcessingComplete += onComplete;

            pipeline.StartPaperdollBodyPartsGeneration(bodyVariantKey, outputPath);
        }


        /// <summary>
        /// Get the body variant key string for a race and body type combination.
        /// </summary>
        private string GetBodyVariantKey(Race race, BodyType bodyType)
        {
            string raceStr = race.ToString().ToLowerInvariant();
            string genderStr = (bodyType == BodyType.Female || bodyType == BodyType.FemaleSkinny || bodyType == BodyType.FemaleFat)
                ? "female" : "male";
            string bodyStr = bodyType switch
            {
                BodyType.Male => "fit",
                BodyType.Female => "fit",
                BodyType.MaleSkinny => "slim",
                BodyType.FemaleSkinny => "slim",
                BodyType.MaleFat => "fat",
                BodyType.FemaleFat => "fat",
                _ => "fit"
            };
            return $"{raceStr}_{genderStr}_{bodyStr}";
        }


        /// <summary>
        /// Show a preview of the item IDs that will be generated.
        /// </summary>
        private void ShowItemIdPreview()
        {
            if (config == null) return;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Item ID Preview for {config.SelectedArmorClass} {config.SelectedRace} {config.SelectedBodyType}");
            sb.AppendLine($"Base Item Index: {config.ArmorItemIndex}");
            sb.AppendLine("---");

            if (config.PartGroupMappings != null)
            {
                foreach (var mapping in config.PartGroupMappings)
                {
                    foreach (var bodyIdConfig in mapping.BodyIDs)
                    {
                        int bodyId = int.Parse(bodyIdConfig.ID);
                        long itemId = SpriteGeneration.Configuration.ItemIdAllocator.BodyIdToEquipmentId(bodyId);
                        sb.AppendLine($"{mapping.GroupName}: Body {bodyId} → Item {itemId} (0x{itemId:X})");
                    }
                }
            }

            EditorUtility.DisplayDialog("Item ID Preview", sb.ToString(), "OK");
        }

        private void DrawValidationSection()
        {
            showValidationSection = EditorGUILayout.Foldout(showValidationSection, "Validation", true);
            if (!showValidationSection) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            if (GUILayout.Button("Validate Setup", GUILayout.Height(30)))
            {
                ValidateSetup();
            }

            if (lastValidationResult != null)
            {
                if (lastValidationResult.IsValid)
                {
                    EditorGUILayout.HelpBox("✓ Validation passed! Ready to generate sprites.",
                        MessageType.Info);
                }
                else
                {
                    EditorGUILayout.HelpBox($"✗ Validation failed with {lastValidationResult.Errors.Count} errors",
                        MessageType.Error);

                    if (lastValidationResult.Errors.Count > 0)
                    {
                        EditorGUILayout.LabelField("Errors:", EditorStyles.boldLabel);
                        EditorGUI.indentLevel++;
                        foreach (var error in lastValidationResult.Errors)
                        {
                            EditorGUILayout.LabelField($"• {error}", EditorStyles.wordWrappedLabel);
                        }
                        EditorGUI.indentLevel--;
                    }
                }

                if (lastValidationResult.Warnings.Count > 0)
                {
                    EditorGUILayout.Space(5);
                    EditorGUILayout.LabelField("Warnings:", EditorStyles.boldLabel);
                    EditorGUI.indentLevel++;
                    foreach (var warning in lastValidationResult.Warnings)
                    {
                        EditorGUILayout.LabelField($"• {warning}", EditorStyles.wordWrappedLabel);
                    }
                    EditorGUI.indentLevel--;
                }

                if (!lastValidationResult.IsValid && GUILayout.Button("Auto-Fix Issues"))
                {
                    if (setupValidator != null)
                    {
                        setupValidator.AutoFix();
                        ValidateSetup();
                    }
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawControlSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Generation Control", EditorStyles.boldLabel);

            bool canGenerate = pipeline != null && config != null &&
                              (lastValidationResult == null || lastValidationResult.IsValid);

            EditorGUI.BeginDisabledGroup(!canGenerate || (pipeline != null && pipeline.IsProcessing));

            if (GUILayout.Button("Start Generation", GUILayout.Height(40)))
            {
                StartGeneration();
            }

            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(pipeline == null || !pipeline.IsProcessing);

            if (GUILayout.Button("Stop Generation", GUILayout.Height(30)))
            {
                StopGeneration();
            }

            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndVertical();
        }

        private void DrawProgressSection()
        {
            if (pipeline == null || !showProgressSection) return;

            showProgressSection = EditorGUILayout.Foldout(showProgressSection, "Progress", true);
            if (!showProgressSection) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Status
            EditorGUILayout.LabelField("Status:", pipeline.CurrentStatus);

            // Progress bar
            EditorGUI.ProgressBar(
                EditorGUILayout.GetControlRect(GUILayout.Height(20)),
                pipeline.ProgressPercentage / 100f,
                $"{pipeline.ProgressPercentage:F1}%"
            );

            // Memory usage
            if (pipeline.IsProcessing)
            {
                var memoryManager = FindObjectOfType<MemoryManager>();
                if (memoryManager != null)
                {
                    var stats = memoryManager.GetMemoryStats();
                    EditorGUILayout.LabelField($"Memory: {stats.CurrentUsageMB} MB");
                    EditorGUILayout.LabelField($"Tracked Objects: {stats.TrackedObjectCount}");
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawFooter()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Documentation"))
            {
                Application.OpenURL("https://github.com/yourusername/unity-sprite-generator");
            }

            if (GUILayout.Button("Refresh"))
            {
                FindComponents();
            }

            if (GUILayout.Button("Clear Console"))
            {
                var assembly = System.Reflection.Assembly.GetAssembly(typeof(UnityEditor.Editor));
                var type = assembly.GetType("UnityEditor.LogEntries");
                var method = type.GetMethod("Clear");
                method.Invoke(new object(), null);
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField($"Status: {statusMessage}", EditorStyles.miniLabel);
        }

        private void ValidateSetup()
        {
            if (setupValidator == null)
            {
                setupValidator = FindObjectOfType<SetupValidator>();
                if (setupValidator == null)
                {
                    Debug.LogError("SetupValidator not found!");
                    return;
                }
            }

            lastValidationResult = setupValidator.ValidateSetup(maskRenderer,
                FindObjectOfType<AnimationSynchronizer>(), config);
        }

        private void StartGeneration()
        {
            if (pipeline == null)
            {
                pipeline = FindObjectOfType<SpriteGenerationPipeline>();
                if (pipeline == null)
                {
                    Debug.LogError("SpriteGenerationPipeline not found!");
                    return;
                }
            }

            if (config == null)
            {
                Debug.LogError("Configuration asset not assigned! Please assign a SpriteGenConfig asset.");
                EditorUtility.DisplayDialog("Error", "Configuration asset is missing! Please create and assign a config asset.", "OK");
                return;
            }

            // Check if we're in Play Mode - animations require Play Mode to work
            if (!EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Enter Play Mode",
                    "Sprite generation requires Play Mode to animate characters.\n\nPlease click the Play button, then click Start Generation.",
                    "OK");
                return;
            }

            Debug.Log($"Pipeline GameObject: {pipeline.gameObject.name}");

            // Ensure all required components are present
            bool componentsAdded = EnsureRequiredComponents(pipeline.gameObject);

            // Always re-initialize to ensure all component references are up to date
            pipeline.InitializeComponents();

            if (componentsAdded)
            {
                Debug.Log("Added missing components and re-initialized pipeline");
            }

            // Verify all components are found
            var validator = pipeline.gameObject.GetComponent<SetupValidator>();
            Debug.Log($"SetupValidator on {pipeline.gameObject.name}: {(validator != null ? "Found" : "NOT FOUND")}");

            // Assign config to pipeline using SerializedObject to ensure it's saved
            SerializedObject so = new SerializedObject(pipeline);
            so.FindProperty("config").objectReferenceValue = config;
            so.ApplyModifiedProperties();

            // Subscribe to events
            pipeline.OnStatusChanged += OnStatusChanged;
            pipeline.OnProgressChanged += OnProgressChanged;
            pipeline.OnProcessingComplete += OnProcessingComplete;
            pipeline.OnError += OnError;

            pipeline.StartGeneration();
            statusMessage = "Processing...";
        }

        private bool EnsureRequiredComponents(GameObject pipelineObj)
        {
            bool componentsAdded = false;

            // Ensure all required components exist
            if (pipelineObj.GetComponent<MaskRenderController>() == null)
            {
                pipelineObj.AddComponent<MaskRenderController>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<AnimationSynchronizer>() == null)
            {
                pipelineObj.AddComponent<AnimationSynchronizer>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<CameraController>() == null)
            {
                pipelineObj.AddComponent<CameraController>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<LightingController>() == null)
            {
                pipelineObj.AddComponent<LightingController>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<RenderCapture>() == null)
            {
                pipelineObj.AddComponent<RenderCapture>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<ImageProcessor>() == null)
            {
                pipelineObj.AddComponent<ImageProcessor>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<UOTiffConverter>() == null)
            {
                pipelineObj.AddComponent<UOTiffConverter>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<MetadataGenerator>() == null)
            {
                pipelineObj.AddComponent<MetadataGenerator>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<MemoryManager>() == null)
            {
                pipelineObj.AddComponent<MemoryManager>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<ErrorRecovery>() == null)
            {
                pipelineObj.AddComponent<ErrorRecovery>();
                componentsAdded = true;
            }

            if (pipelineObj.GetComponent<SetupValidator>() == null)
            {
                pipelineObj.AddComponent<SetupValidator>();
                Debug.Log("Added missing SetupValidator component");
                componentsAdded = true;
            }

            return componentsAdded;
        }

        private void StopGeneration()
        {
            if (pipeline != null)
            {
                pipeline.StopGeneration();
                statusMessage = "Stopped";
            }
        }

        private void OnStatusChanged(string status)
        {
            statusMessage = status;
            Repaint();
        }

        private void OnProgressChanged(float progressPercentage)
        {
            progress = progressPercentage;
            Repaint();
        }

        private void OnProcessingComplete()
        {
            statusMessage = "Generation Complete!";
            EditorUtility.DisplayDialog("Success", "Sprite generation completed successfully!", "OK");
            Repaint();
        }

        private void OnError(string error)
        {
            statusMessage = $"Error: {error}";
            EditorUtility.DisplayDialog("Error", error, "OK");
            Repaint();
        }

        private void CreateRequiredComponents()
        {
            GameObject pipelineObj = new GameObject("SpriteGenerationPipeline");

            // Add all required components
            pipeline = pipelineObj.AddComponent<SpriteGenerationPipeline>();
            maskRenderer = pipelineObj.AddComponent<MaskRenderController>();
            pipelineObj.AddComponent<AnimationSynchronizer>();
            pipelineObj.AddComponent<CameraController>();
            pipelineObj.AddComponent<LightingController>();
            pipelineObj.AddComponent<RenderCapture>();
            pipelineObj.AddComponent<ImageProcessor>();
            pipelineObj.AddComponent<UOTiffConverter>();
            pipelineObj.AddComponent<MetadataGenerator>();
            pipelineObj.AddComponent<MemoryManager>();
            pipelineObj.AddComponent<ErrorRecovery>();
            setupValidator = pipelineObj.AddComponent<SetupValidator>();

            Debug.Log("Created sprite generation components");
            FindComponents();
        }

        private void CreateConfigAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Save Config Asset",
                "SpriteGenConfig",
                "asset",
                "Choose location for config asset"
            );

            if (!string.IsNullOrEmpty(path))
            {
                config = ScriptableObject.CreateInstance<SpriteGenConfig>();
                config.LoadDefaults();
                AssetDatabase.CreateAsset(config, path);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }

        #region Auto Setup

        private const string CONFIG_ASSET_PATH = "Assets/SpriteGenConfig.asset";

        /// <summary>
        /// Mapping of Synty body part codes to part groups.
        /// Codes are extracted from the second-to-last segment of part names (e.g., "01HEAD" -> "HEAD")
        /// </summary>
        private static readonly Dictionary<string, string> BodyPartCodeToGroup = new Dictionary<string, string>
        {
            // Head Parts
            { "HEAD", "Head" },
            { "EYEL", "Head" },
            { "EYER", "Head" },
            { "EARL", "Head" },
            { "EARR", "Head" },
            { "NOSE", "Head" },
            { "TETH", "Head" },
            { "TONG", "Head" },
            { "AFAC", "Head" },
            { "AHED", "Head" },

            // Chest Parts - torso and arms
            { "TORS", "Chest" },
            { "AUPL", "Chest" },
            { "AUPR", "Chest" },
            { "ALWL", "Chest" },
            { "ALWR", "Chest" },

            // Gloves Parts
            { "HNDL", "Gloves" },
            { "HNDR", "Gloves" },

            // Legs Parts
            { "AKNL", "Legs" },
            { "AKNR", "Legs" },
            { "AHPL", "Legs" },
            { "AHPR", "Legs" },
            { "AHPF", "Legs" },
            { "AHPB", "Legs" },
            { "HIPS", "Legs" },

            // Boots Parts
            { "LEGL", "Boots" },
            { "LEGR", "Boots" },
            { "FOTL", "Boots" },
            { "FOTR", "Boots" },

            // Shoulders Parts
            { "ASHR", "Shoulders" },

            // Hair Parts
            { "EBRL", "Hair" },
            { "EBRR", "Hair" },
            { "HAIR", "Hair" },

            // Facial Hair Parts
            { "FCHR", "FacialHair" },

            // Back Parts
            { "ABAC", "Back" },
        };

        /// <summary>
        /// Find a GameObject by name, including disabled objects
        /// </summary>
        private GameObject FindGameObjectIncludingDisabled(string name)
        {
            // First try the fast path - active objects
            GameObject found = GameObject.Find(name);
            if (found != null) return found;

            // Search all root objects in all loaded scenes (includes disabled)
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;

                foreach (var rootObj in scene.GetRootGameObjects())
                {
                    // Check root object
                    if (rootObj.name == name) return rootObj;

                    // Search children (including disabled)
                    var result = FindInChildrenIncludingDisabled(rootObj.transform, name);
                    if (result != null) return result;
                }
            }

            return null;
        }

        /// <summary>
        /// Recursively search children for a GameObject by name (includes disabled)
        /// </summary>
        private GameObject FindInChildrenIncludingDisabled(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child.gameObject;

                var result = FindInChildrenIncludingDisabled(child, name);
                if (result != null) return result;
            }
            return null;
        }

        /// <summary>
        /// One-click auto setup that configures everything needed for sprite generation
        /// Mode-aware: VFX mode hides characters, Character mode shows and configures them
        /// </summary>
        private void RunAutoSetup()
        {
            Debug.Log("=== Starting Auto Setup ===");

            try
            {
                // Check generation mode
                bool isVFXMode = config != null && config.Mode == GenerationMode.VFX;

                if (isVFXMode)
                {
                    // VFX MODE SETUP
                    RunVFXModeSetup();
                }
                else
                {
                    // CHARACTER MODE SETUP
                    RunCharacterModeSetup();
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Auto Setup failed: {e.Message}\n{e.StackTrace}");
                EditorUtility.DisplayDialog("Setup Error", $"Auto setup failed:\n{e.Message}", "OK");
            }
        }

        /// <summary>
        /// Setup for VFX mode - hide characters, ensure pipeline exists
        /// </summary>
        private void RunVFXModeSetup()
        {
            Debug.Log("Running VFX Mode Setup...");

            // Step 1: Hide Combined Character and MaskCharacter if they exist
            GameObject combinedChar = FindGameObjectIncludingDisabled("SpriteGen_Character")
                                   ?? FindGameObjectIncludingDisabled("Combined Character");
            GameObject maskChar = FindGameObjectIncludingDisabled("MaskCharacter");

            if (combinedChar != null)
            {
                combinedChar.SetActive(false);
                Debug.Log("Disabled Combined Character for VFX mode");
            }

            if (maskChar != null)
            {
                maskChar.SetActive(false);
                Debug.Log("Disabled MaskCharacter for VFX mode");
            }

            // Step 2: Ensure pipeline components exist
            EnsurePipelineExists();

            // Step 3: Ensure config exists
            EnsureConfigExists();

            // Step 4: Validate VFX setup
            FindComponents();
            ValidateSetup();

            // Mark scene dirty
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());

            Debug.Log("=== VFX Mode Setup Complete ===");

            // Show summary
            int enabledEffects = config?.GetEnabledVFXEffects()?.Count ?? 0;
            int totalEffects = config?.VFXEffects?.Count ?? 0;

            EditorUtility.DisplayDialog("VFX Setup Complete",
                "VFX Mode setup completed!\n\n" +
                "• Combined Character: Hidden\n" +
                "• Mask Character: Hidden\n" +
                $"• VFX Effects: {enabledEffects}/{totalEffects} enabled\n\n" +
                "Assign VFX prefabs to your effects and click Generate.",
                "OK");
        }

        /// <summary>
        /// Setup for Character mode - show and configure characters
        /// </summary>
        private void RunCharacterModeSetup()
        {
            Debug.Log("Running Character Mode Setup...");

            // Step 1: Verify mask character prefab is selected
            if (selectedMaskPrefab == null)
            {
                EditorUtility.DisplayDialog("Setup Error",
                    "No mask character selected!\n\n" +
                    "Please select a mask character from the dropdown above, or create one using:\n" +
                    "Tools > Sprite Generation > Create Mask Character from Naked",
                    "OK");
                return;
            }

            // Step 2: Ensure pipeline components exist
            EnsurePipelineExists();

            // Step 3: Find or create MaskCharacter (search includes disabled objects)
            GameObject maskChar = FindGameObjectIncludingDisabled("MaskCharacter");
            if (maskChar == null)
            {
                // Instantiate from prefab
                maskChar = (GameObject)PrefabUtility.InstantiatePrefab(selectedMaskPrefab);
                maskChar.name = "MaskCharacter";
                Debug.Log($"Instantiated mask character from prefab: {selectedMaskPrefab.name}");
            }
            else
            {
                // Found existing - make sure it's enabled
                maskChar.SetActive(true);
                Debug.Log($"Found existing MaskCharacter in scene (enabled)");
            }

            // Step 4: Find the main character (search includes disabled objects)
            // Look for our renamed version first, then fall back to Synty's default name
            GameObject combinedChar = FindGameObjectIncludingDisabled("SpriteGen_Character")
                                   ?? FindGameObjectIncludingDisabled("Combined Character");
            if (combinedChar == null)
            {
                EditorUtility.DisplayDialog("Setup Error",
                    "Could not find 'SpriteGen_Character' or 'Combined Character' in the scene.\n\n" +
                    "Please ensure your armored character exists (use Synty Sidekick to create one).",
                    "OK");
                return;
            }

            // Rename away from "Combined Character" so Synty Sidekick stops overwriting it
            if (combinedChar.name == "Combined Character")
            {
                combinedChar.name = "SpriteGen_Character";
                Debug.Log("Renamed 'Combined Character' -> 'SpriteGen_Character' to prevent Synty Sidekick interference");
            }

            // Make sure the character is enabled
            combinedChar.SetActive(true);
            Debug.Log($"Found main character: {combinedChar.name} (enabled)");

            // Step 5: Create PartGroups and auto-assign parts
            GameObject partGroupsRoot = SetupPartGroups(combinedChar);

            // Step 5b: Reset any stale state from a previous generation run
            if (pipeline != null && pipeline.IsProcessing)
            {
                pipeline.StopGeneration();
                Debug.Log("Stopped running generation before re-setup");
            }

            var existingMaskRenderer = FindObjectOfType<MaskRenderController>();
            if (existingMaskRenderer != null && existingMaskRenderer.IsInitialized)
            {
                existingMaskRenderer.ResetState();
                Debug.Log("Reset MaskRenderController state before re-setup");
            }

            var existingAnimSync = FindObjectOfType<AnimationSynchronizer>();
            if (existingAnimSync != null && existingAnimSync.IsInitialized)
            {
                existingAnimSync.ResetToTPose();
                Debug.Log("Reset animation to T-pose before re-setup");
            }

            // Step 6: Configure MaskRenderController (no naked character needed anymore)
            ConfigureMaskRenderer(combinedChar, maskChar, partGroupsRoot);

            // Step 6b: Create bone-parented weapon part groups on hand bones
            SetupWeaponPartGroups(combinedChar);

            // Step 7: Ensure config exists
            EnsureConfigExists();

            // Step 8: Apply armor class preset from header selection
            if (config != null)
            {
                config.SelectedArmorClass = selectedArmorClass;
                config.ArmorItemIndex = selectedArmorItemIndex;
                // Race and body type should already be set from mask character detection
                config.ApplyArmorClassPreset();
                EditorUtility.SetDirty(config);
                Debug.Log($"Applied armor class preset: {selectedArmorClass} (item {selectedArmorItemIndex}) for {config.SelectedRace} {config.SelectedBodyType}");
            }

            // Step 9: Refresh and validate
            FindComponents();
            ValidateSetup();

            // Mark scene dirty
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());

            int animLibCount = config?.AnimationLibrary?.GetEnabledCount() ?? 0;

            Debug.Log("=== Character Mode Setup Complete ===");
            EditorUtility.DisplayDialog("Setup Complete",
                "Sprite Generator setup completed successfully!\n\n" +
                $"• Mask Character: {selectedMaskPrefab.name}\n" +
                $"• Armor Class: {selectedArmorClass}\n" +
                $"• Race/Body: {config?.SelectedRace} {config?.SelectedBodyType}\n" +
                "• Part Groups: Created and populated\n" +
                $"• Animation Library: {animLibCount} animations enabled\n\n" +
                "You can now start generating sprites.",
                "OK");
        }

        /// <summary>
        /// Save current configuration as the default configuration
        /// Exports to a JSON file that can be used to restore defaults
        /// </summary>
        private void SaveConfigAsDefault()
        {
            if (config == null)
            {
                EditorUtility.DisplayDialog("Error", "No configuration loaded!", "OK");
                return;
            }

            string defaultPath = "Assets/SpriteGeneration/DefaultConfig.json";
            string directory = Path.GetDirectoryName(defaultPath);

            // Ensure directory exists
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            try
            {
                // Create a serializable version of the config
                var configData = new DefaultConfigData
                {
                    Version = config.Version,
                    SelectedArmorClass = config.SelectedArmorClass.ToString(),
                    SelectedRace = config.SelectedRace.ToString(),
                    SelectedBodyType = config.SelectedBodyType.ToString(),
                    ArmorItemIndex = config.ArmorItemIndex,
                    GenerateCompleteBody = config.GenerateCompleteBody,
                    Animations = new List<AnimationConfigData>()
                };

                // Save animation configurations (without the actual clip references, just names)
                var animationsToSave = config.GetAnimationsToRender();
                foreach (var anim in animationsToSave)
                {
                    configData.Animations.Add(new AnimationConfigData
                    {
                        Enabled = anim.Enabled,
                        ActionName = anim.ActionName,
                        ActionIndex = anim.ActionIndex,
                        Category = anim.Category,
                        SourceClipName = anim.SourceClipName,
                        NumFrames = anim.NumFrames,
                        FramesPerSecond = anim.FramesPerSecond,
                        Looping = anim.Looping,
                        Directions = anim.Directions,
                        GIFFrameDuration = anim.GIFFrameDuration
                    });
                }

                // Save rendering settings
                configData.Rendering = new RenderingConfigData
                {
                    UseOrthographic = config.Rendering.UseOrthographic,
                    OrthographicSize = config.Rendering.OrthographicSize,
                    PixelDensity = config.Rendering.PixelDensity,
                    TargetChunkSize = config.Rendering.TargetChunkSize,
                    Resolution = config.Rendering.Resolution,
                    PixelSize = config.Rendering.PixelSize,
                    CameraFOV = config.Rendering.CameraFOV,
                    NumFrames = config.Rendering.NumFrames
                };

                // Save lighting settings
                configData.Lighting = new LightingConfigData
                {
                    MainLightIntensity = config.Lighting.MainLightIntensity,
                    MainLightShadowStrength = config.Lighting.MainLightShadowStrength,
                    AmbientLightIntensity = config.Lighting.AmbientLightIntensity,
                    UnlitAmbientIntensity = config.Lighting.UnlitAmbientIntensity
                };

                // Save output settings
                configData.Output = new OutputConfigData
                {
                    BasePath = config.Output.BasePath,
                    GeneratePNG = config.Output.GeneratePNG,
                    GenerateTIFF = config.Output.GenerateTIFF,
                    GenerateGIF = config.Output.GenerateGIF,
                    GifDuration = config.Output.GifDuration
                };

                string json = JsonUtility.ToJson(configData, true);
                File.WriteAllText(defaultPath, json);

                AssetDatabase.Refresh();

                Debug.Log($"Saved default configuration to: {defaultPath}");
                Debug.Log($"Saved {configData.Animations.Count} animation configurations");

                EditorUtility.DisplayDialog("Success",
                    $"Configuration saved as default!\n\n" +
                    $"• Animations: {configData.Animations.Count}\n" +
                    $"• Path: {defaultPath}\n\n" +
                    "Use 'Load Defaults' to restore this configuration.",
                    "OK");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to save default config: {e.Message}");
                EditorUtility.DisplayDialog("Error", $"Failed to save: {e.Message}", "OK");
            }
        }

        #region Default Config Data Classes

        [System.Serializable]
        private class DefaultConfigData
        {
            public string Version;
            public string SelectedArmorClass;
            public string SelectedRace;
            public string SelectedBodyType;
            public int ArmorItemIndex;
            public bool GenerateCompleteBody;
            public List<AnimationConfigData> Animations;
            public RenderingConfigData Rendering;
            public LightingConfigData Lighting;
            public OutputConfigData Output;
        }

        [System.Serializable]
        private class AnimationConfigData
        {
            public bool Enabled;
            public string ActionName;
            public int ActionIndex;
            public string Category;
            public string SourceClipName;
            public int NumFrames;
            public float FramesPerSecond;
            public bool Looping;
            public int Directions;
            public int GIFFrameDuration;
        }

        [System.Serializable]
        private class RenderingConfigData
        {
            public bool UseOrthographic;
            public float OrthographicSize;
            public float PixelDensity;
            public int TargetChunkSize;
            public int Resolution;
            public int PixelSize;
            public float CameraFOV;
            public int NumFrames;
        }

        [System.Serializable]
        private class LightingConfigData
        {
            public float MainLightIntensity;
            public float MainLightShadowStrength;
            public float AmbientLightIntensity;
            public float UnlitAmbientIntensity;
        }

        [System.Serializable]
        private class OutputConfigData
        {
            public string BasePath;
            public bool GeneratePNG;
            public bool GenerateTIFF;
            public bool GenerateGIF;
            public int GifDuration;
        }

        #endregion

        /// <summary>
        /// Ensure the pipeline GameObject and components exist
        /// </summary>
        private void EnsurePipelineExists()
        {
            if (pipeline == null)
            {
                pipeline = FindObjectOfType<SpriteGenerationPipeline>();
            }

            if (pipeline == null)
            {
                CreateRequiredComponents();
            }
            else
            {
                // Ensure all components are present
                EnsureRequiredComponents(pipeline.gameObject);
            }

            // Re-find components
            maskRenderer = FindObjectOfType<MaskRenderController>();
            setupValidator = FindObjectOfType<SetupValidator>();

            Debug.Log("Pipeline components ready");
        }

        /// <summary>
        /// Create PartGroups structure and auto-assign all SK_ parts
        /// </summary>
        private GameObject SetupPartGroups(GameObject combinedCharacter)
        {
            // Check if PartGroups already exists under Combined Character
            Transform existingPartGroups = combinedCharacter.transform.Find("PartGroups");
            GameObject partGroupsRoot;

            if (existingPartGroups != null)
            {
                partGroupsRoot = existingPartGroups.gameObject;
                Debug.Log("Found existing PartGroups under Combined Character");
            }
            else
            {
                // Create PartGroups as child of Combined Character
                partGroupsRoot = new GameObject("PartGroups");
                partGroupsRoot.transform.SetParent(combinedCharacter.transform);
                partGroupsRoot.transform.localPosition = Vector3.zero;
                partGroupsRoot.transform.localRotation = Quaternion.identity;
                Debug.Log("Created PartGroups under Combined Character");
            }

            // Create group containers
            string[] groupNames = { "Head_Parts", "Chest_Parts", "Gloves_Parts", "Legs_Parts",
                                  "Boots_Parts", "Shoulders_Parts", "Hair_Parts", "FacialHair_Parts", "Back_Parts" };

            foreach (var groupName in groupNames)
            {
                if (partGroupsRoot.transform.Find(groupName) == null)
                {
                    GameObject group = new GameObject(groupName);
                    group.transform.SetParent(partGroupsRoot.transform);
                }
            }

            // Find all SK_ parts that aren't already in PartGroups
            var skParts = combinedCharacter.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("SK_") && !IsChildOf(t, partGroupsRoot.transform))
                .ToList();

            Debug.Log($"Found {skParts.Count} SK_ parts to assign");

            // Auto-assign each part
            int assignedCount = 0;
            foreach (var part in skParts)
            {
                string groupName = SuggestGroupForPart(part.name);
                Transform group = partGroupsRoot.transform.Find($"{groupName}_Parts");

                if (group != null)
                {
                    part.SetParent(group);
                    assignedCount++;
                    Debug.Log($"Assigned {part.name} to {groupName}_Parts");
                }
            }

            Debug.Log($"Auto-assigned {assignedCount} parts to groups");
            return partGroupsRoot;
        }

        /// <summary>
        /// Check if a transform is a child (or descendant) of a parent
        /// </summary>
        private bool IsChildOf(Transform child, Transform parent)
        {
            if (child == null || parent == null) return false;
            Transform current = child.parent;
            while (current != null)
            {
                if (current == parent) return true;
                current = current.parent;
            }
            return false;
        }

        /// <summary>
        /// Extract the body part code from a Synty part name
        /// </summary>
        private string ExtractBodyPartCode(string partName)
        {
            if (string.IsNullOrEmpty(partName)) return null;

            string[] segments = partName.Split('_');
            if (segments.Length < 5) return null;

            string partCodeSegment = segments[segments.Length - 2];

            string code = "";
            bool foundLetter = false;
            foreach (char c in partCodeSegment)
            {
                if (char.IsLetter(c))
                {
                    foundLetter = true;
                    code += c;
                }
                else if (foundLetter)
                {
                    break;
                }
            }

            return code.ToUpper();
        }

        /// <summary>
        /// Suggest the appropriate group for a part based on its name
        /// </summary>
        private string SuggestGroupForPart(string partName)
        {
            string bodyPartCode = ExtractBodyPartCode(partName);

            if (!string.IsNullOrEmpty(bodyPartCode) && BodyPartCodeToGroup.TryGetValue(bodyPartCode, out string group))
            {
                return group;
            }

            // Fallback to keyword matching
            string upperName = partName.ToUpper();

            if (upperName.Contains("HEAD") || upperName.Contains("FACE") || upperName.Contains("EYE") ||
                upperName.Contains("MOUTH") || upperName.Contains("TEETH") || upperName.Contains("EAR"))
                return "Head";

            if (upperName.Contains("HAIR") && !upperName.Contains("FACIAL"))
                return "Hair";

            if (upperName.Contains("BEARD") || upperName.Contains("MUSTACHE") || upperName.Contains("FACIAL"))
                return "FacialHair";

            if (upperName.Contains("CHEST") || upperName.Contains("TORSO") || upperName.Contains("BODY") ||
                upperName.Contains("ARM") && !upperName.Contains("ARMOR"))
                return "Chest";

            if (upperName.Contains("HAND") || upperName.Contains("GLOVE") || upperName.Contains("GAUNTLET"))
                return "Gloves";

            if (upperName.Contains("LEG") || upperName.Contains("THIGH") || upperName.Contains("PANT"))
                return "Legs";

            if (upperName.Contains("FOOT") || upperName.Contains("BOOT") || upperName.Contains("SHOE"))
                return "Boots";

            if (upperName.Contains("SHOULDER") || upperName.Contains("PAULDRON"))
                return "Shoulders";

            if (upperName.Contains("CAPE") || upperName.Contains("CLOAK") || upperName.Contains("BACK"))
                return "Back";

            return "Chest"; // Default
        }

        /// <summary>
        /// Configure the MaskRenderController with character references
        /// </summary>
        private void ConfigureMaskRenderer(GameObject mainChar, GameObject maskChar, GameObject partGroupsRoot)
        {
            if (maskRenderer == null)
            {
                maskRenderer = FindObjectOfType<MaskRenderController>();
            }

            if (maskRenderer == null)
            {
                Debug.LogError("MaskRenderController not found!");
                return;
            }

            // Use SerializedObject to properly set the fields
            SerializedObject so = new SerializedObject(maskRenderer);

            so.FindProperty("mainCharacter").objectReferenceValue = mainChar;
            so.FindProperty("maskCharacter").objectReferenceValue = maskChar;
            so.FindProperty("partGroupsRoot").objectReferenceValue = partGroupsRoot.transform;

            so.ApplyModifiedProperties();

            // Refresh part groups
            maskRenderer.RefreshPartGroups();

            Debug.Log("MaskRenderController configured with all character references");
        }

        /// <summary>
        /// Create weapon part groups (Mainhand, Offhand, TwoHanded) on hand bones
        /// and register them in the MaskRenderController's BoneParentedPartGroups list.
        /// </summary>
        private void SetupWeaponPartGroups(GameObject combinedChar)
        {
            Debug.Log("SetupWeaponPartGroups: Starting weapon part group setup...");

            var maskRenderer = FindObjectOfType<MaskRenderController>();
            if (maskRenderer == null || maskRenderer.MainCharacter == null)
            {
                Debug.LogWarning("SetupWeaponPartGroups: MaskRenderController or MainCharacter not ready, skipping weapon setup");
                return;
            }

            var allBones = maskRenderer.MainCharacter.GetComponentsInChildren<Transform>();
            Debug.Log($"SetupWeaponPartGroups: Searching {allBones.Length} transforms for hand bones...");

            // Find hand bones using common naming patterns (case-insensitive)
            Transform rightHand = FindBoneByKeywords(allBones, new[] { "hand_r", "hand.r", "righthand", "r_hand" });
            Transform leftHand = FindBoneByKeywords(allBones, new[] { "hand_l", "hand.l", "lefthand", "l_hand" });

            if (rightHand == null && leftHand == null)
            {
                Debug.LogWarning("SetupWeaponPartGroups: Could not find hand bones on MainCharacter. " +
                                 "Weapon part groups must be created manually.");
                return;
            }

            var so = new SerializedObject(maskRenderer);
            var boneParentedProp = so.FindProperty("boneParentedPartGroups");

            if (rightHand != null)
            {
                CreateBoneParentedGroup(rightHand, "Mainhand_Parts", boneParentedProp);
                CreateBoneParentedGroup(rightHand, "TwoHanded_Parts", boneParentedProp);
                Debug.Log($"Weapon part groups created on right hand bone '{rightHand.name}'");
            }
            else
            {
                Debug.LogWarning("SetupWeaponPartGroups: Right hand bone not found. Mainhand/TwoHanded groups skipped.");
            }

            if (leftHand != null)
            {
                CreateBoneParentedGroup(leftHand, "Offhand_Parts", boneParentedProp);
                Debug.Log($"Weapon part group created on left hand bone '{leftHand.name}'");
            }
            else
            {
                Debug.LogWarning("SetupWeaponPartGroups: Left hand bone not found. Offhand group skipped.");
            }

            // Create sheathed weapon groups on hip and back bones
            Transform hipBone = FindBoneByKeywords(allBones, new[] { "pelvis", "hips", "hip" });
            Transform backBone = FindBoneByKeywords(allBones, new[] { "spine_03", "spine3", "upper_back", "spine.03" });

            if (hipBone != null)
            {
                CreateBoneParentedGroup(hipBone, "SheathedHip_Parts", boneParentedProp);
                Debug.Log($"Sheathed hip part group created on bone '{hipBone.name}'");
            }
            else
            {
                Debug.LogWarning("SetupWeaponPartGroups: Hip/pelvis bone not found. SheathedHip group skipped.");
            }

            if (backBone != null)
            {
                CreateBoneParentedGroup(backBone, "SheathedBack_Parts", boneParentedProp);
                Debug.Log($"Sheathed back part group created on bone '{backBone.name}'");
            }
            else
            {
                Debug.LogWarning("SetupWeaponPartGroups: Upper back/spine bone not found. SheathedBack group skipped.");
            }

            so.ApplyModifiedProperties();

            // Refresh so the new groups are picked up
            maskRenderer.RefreshPartGroups();
        }

        /// <summary>
        /// Find a bone transform by checking common naming conventions (case-insensitive, ignoring underscores).
        /// </summary>
        private static Transform FindBoneByKeywords(Transform[] bones, string[] keywords)
        {
            // Skip IK bones (ik_hand_r, ik_foot_l, etc.) - these don't drive animation.
            // We want the skeletal hand bones under the spine/arm chain.
            foreach (var bone in bones)
            {
                string lowerName = bone.name.ToLowerInvariant();

                // Skip any bone in an IK chain
                if (lowerName.Contains("ik_") || lowerName.Contains("ik "))
                    continue;

                string normalized = lowerName.Replace(" ", "").Replace("_", "").Replace(".", "");
                foreach (var keyword in keywords)
                {
                    string normalizedKeyword = keyword.ToLowerInvariant().Replace("_", "").Replace(".", "");
                    if (normalized == normalizedKeyword || normalized.EndsWith(normalizedKeyword))
                    {
                        return bone;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Create a bone-parented part group on a hand bone if it doesn't exist,
        /// and add it to the serialized boneParentedPartGroups list if not already present.
        /// </summary>
        private static void CreateBoneParentedGroup(Transform handBone, string groupName, SerializedProperty listProp)
        {
            // Check if it already exists on this bone
            Transform existing = handBone.Find(groupName);
            if (existing == null)
            {
                GameObject group = new GameObject(groupName);
                group.transform.SetParent(handBone);
                group.transform.localPosition = Vector3.zero;
                group.transform.localRotation = Quaternion.identity;
                group.transform.localScale = Vector3.one;
                existing = group.transform;
                Debug.Log($"Created bone-parented part group: {groupName} on {handBone.name}");
            }

            // Check if already in the serialized list
            for (int i = 0; i < listProp.arraySize; i++)
            {
                if (listProp.GetArrayElementAtIndex(i).objectReferenceValue == existing)
                    return; // Already registered
            }

            // Add to the list
            listProp.InsertArrayElementAtIndex(listProp.arraySize);
            listProp.GetArrayElementAtIndex(listProp.arraySize - 1).objectReferenceValue = existing;
        }

        /// <summary>
        /// Ensure a SpriteGenConfig asset exists
        /// </summary>
        private void EnsureConfigExists()
        {
            // Check if config already exists
            string[] guids = AssetDatabase.FindAssets("t:SpriteGenConfig");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                config = AssetDatabase.LoadAssetAtPath<SpriteGenConfig>(path);
                Debug.Log($"Found existing config at: {path}");
                return;
            }

            // Create new config
            config = ScriptableObject.CreateInstance<SpriteGenConfig>();
            config.LoadDefaults();
            AssetDatabase.CreateAsset(config, CONFIG_ASSET_PATH);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Created new config at: {CONFIG_ASSET_PATH}");
        }

        #endregion
    }
}