using System;
using System.Collections.Generic;

namespace SpriteGeneration.Configuration
{
    /// <summary>
    /// Action category for classification
    /// </summary>
    public enum ActionCategory
    {
        Invalid = 0,
        Locomotion = 1,
        Combat = 2,
        Magic = 3,
        DeathReaction = 4,
        Interaction = 5,
        Emote = 6,
        SpellEffect = 7,
        Monster = 8
    }

    /// <summary>
    /// Locomotion stance types for movement animations (per ActionIdAllocationPlan.md)
    /// </summary>
    public enum LocomotionStance
    {
        Relaxed = 0,
        Unarmed = 1,
        Sword1H = 2,
        Dagger1H = 3,
        Spear1H = 4,
        Mace1H = 5,
        Gun1H = 6,
        SwordShield = 7,
        DualWield = 8,
        Sword2H = 9,
        Axe2H = 10,
        Polearm2H = 11,
        Staff2H = 12,
        Bow = 13,
        Crossbow = 14,
        Gun2H = 15
    }

    /// <summary>
    /// Locomotion actions within a stance
    /// </summary>
    public enum StanceLocomotion
    {
        Idle = 0,
        IdleVariant1 = 1,
        IdleVariant2 = 2,
        IdleVariant3 = 3,
        Walk = 4,
        Run = 5,
        Sprint = 6,
        Jump = 7,
        JumpForward = 8,
        Fall = 9,
        Land = 10,
        LandHard = 11
    }

    /// <summary>
    /// Static utility class for computing Action IDs based on ActionIdAllocationPlan.md.
    /// IDs are computed at runtime from action names - never stored.
    /// </summary>
    public static class ActionIdAllocator
    {
        #region Range Constants

        public const int INVALID = 0;

        public const int LOCOMOTION_START = 1;
        public const int LOCOMOTION_END = 700;
        public const int LOCOMOTION_STANCE_SIZE = 42;
        public const int LOCOMOTION_STANCE_COUNT = 16;
        public const int LOCOMOTION_UNIVERSAL_START = 673;

        public const int COMBAT_START = 701;
        public const int COMBAT_END = 2000;

        public const int MAGIC_START = 2001;
        public const int MAGIC_END = 2650;

        public const int DEATH_REACTION_START = 2651;
        public const int DEATH_REACTION_END = 3000;

        public const int INTERACTION_START = 3001;
        public const int INTERACTION_END = 3650;

        public const int EMOTE_START = 3651;
        public const int EMOTE_END = 5300;

        public const int SPELL_EFFECT_START = 5301;
        public const int SPELL_EFFECT_END = 5950;

        public const int MONSTER_START = 5951;
        public const int MONSTER_END = 7152;

        public const int UNALLOCATED_START = 7153;

        #endregion

        #region Stance Name Mappings

        private static readonly Dictionary<string, LocomotionStance> StanceNameMap = new Dictionary<string, LocomotionStance>(StringComparer.OrdinalIgnoreCase)
        {
            { "Relaxed", LocomotionStance.Relaxed },
            { "Unarmed", LocomotionStance.Unarmed },
            { "1HSword", LocomotionStance.Sword1H },
            { "1HDagger", LocomotionStance.Dagger1H },
            { "1HSpear", LocomotionStance.Spear1H },
            { "1HMace", LocomotionStance.Mace1H },
            { "1HGun", LocomotionStance.Gun1H },
            { "1HShield", LocomotionStance.SwordShield },
            { "DualWield", LocomotionStance.DualWield },
            { "2HSword", LocomotionStance.Sword2H },
            { "2HAxe", LocomotionStance.Axe2H },
            { "2HPolearm", LocomotionStance.Polearm2H },
            { "2HStaff", LocomotionStance.Staff2H },
            { "Bow", LocomotionStance.Bow },
            { "Crossbow", LocomotionStance.Crossbow },
            { "2HGun", LocomotionStance.Gun2H }
        };

        private static readonly Dictionary<string, StanceLocomotion> LocomotionNameMap = new Dictionary<string, StanceLocomotion>(StringComparer.OrdinalIgnoreCase)
        {
            { "Idle", StanceLocomotion.Idle },
            { "IdleVariant1", StanceLocomotion.IdleVariant1 },
            { "IdleVariant2", StanceLocomotion.IdleVariant2 },
            { "IdleVariant3", StanceLocomotion.IdleVariant3 },
            { "Walk", StanceLocomotion.Walk },
            { "Run", StanceLocomotion.Run },
            { "Sprint", StanceLocomotion.Sprint },
            { "Jump", StanceLocomotion.Jump },
            { "JumpForward", StanceLocomotion.JumpForward },
            { "Fall", StanceLocomotion.Fall },
            { "Land", StanceLocomotion.Land },
            { "LandHard", StanceLocomotion.LandHard }
        };

        // Direct action name to ID mapping for non-locomotion actions
        // Organized by category per ActionIdAllocationPlan.md
        private static readonly Dictionary<string, int> DirectActionMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            // ============================================
            // UNIVERSAL LOCOMOTION (673-700)
            // ============================================

            // Swimming (673-679)
            { "Swim", 673 },
            { "SwimIdle", 674 },
            { "SwimUp", 675 },
            { "SwimDown", 676 },
            { "SwimSurface", 677 },
            { "SwimSubmerge", 678 },
            { "SwimSprint", 679 },

            // Climbing (683-692)
            { "Climb", 683 },
            { "ClimbDown", 684 },
            { "ClimbIdle", 685 },
            { "ClimbStart", 686 },
            { "ClimbEnd", 687 },
            { "ClimbJump", 688 },
            { "ClimbFall", 689 },
            { "LadderUp", 690 },
            { "LadderDown", 691 },
            { "LadderIdle", 692 },

            // Crouching/Sneaking (693-697)
            { "CrouchIdle", 693 },
            { "CrouchWalk", 694 },
            { "CrouchToStand", 695 },
            { "StandToCrouch", 696 },

            // Miscellaneous (698-700)
            { "Slide", 698 },
            { "Vault", 699 },
            { "Balance", 700 },

            // ============================================
            // COMBAT - UNARMED (701-800)
            // Note: Unarmed idle is handled by locomotion stance (action 43)
            // ============================================
            { "UnarmedAttack1", 702 },
            { "UnarmedAttack2", 703 },
            { "UnarmedAttack3", 704 },
            { "UnarmedAttack4", 705 },
            { "UnarmedAttack5", 706 },
            { "UnarmedAttack6", 707 },
            { "UnarmedCombo1", 710 },
            { "UnarmedCombo2", 711 },
            { "UnarmedCombo3", 712 },
            { "UnarmedCombo4", 713 },
            { "UnarmedCombo5", 714 },
            { "UnarmedCombo6", 715 },
            { "UnarmedCombo7", 716 },
            { "UnarmedCombo8", 717 },
            { "UnarmedCombo9", 718 },
            { "UnarmedCombo10", 719 },
            { "UnarmedBlock", 720 },
            { "UnarmedBlockHit", 721 },
            { "UnarmedParry", 722 },
            { "UnarmedCounter", 723 },
            { "UnarmedKick1", 730 },
            { "UnarmedKick2", 731 },
            { "UnarmedKick3", 732 },
            { "UnarmedGrapple", 740 },
            { "UnarmedThrow", 741 },
            { "UnarmedTakedown", 742 },

            // ============================================
            // COMBAT - 1H WEAPONS (801-950)
            // ============================================
            { "1HIdle", 801 },
            { "1HAttack1", 802 },
            { "1HAttack2", 803 },
            { "1HAttack3", 804 },
            { "1HAttack4", 805 },
            { "1HAttack5", 806 },
            { "1HAttack6", 807 },
            { "1HAttack7", 808 },
            { "1HAttack8", 809 },
            { "1HCombo1", 810 },
            { "1HCombo2", 811 },
            { "1HCombo3", 812 },
            { "1HCombo4", 813 },
            { "1HCombo5", 814 },
            { "1HCombo6", 815 },
            { "1HCombo7", 816 },
            { "1HCombo8", 817 },
            { "1HCombo9", 818 },
            { "1HCombo10", 819 },
            { "1HCombo11", 820 },
            { "1HCombo12", 821 },
            { "1HCombo13", 822 },
            { "1HCombo14", 823 },
            { "1HCombo15", 824 },
            { "1HCombo16", 825 },
            { "1HCombo17", 826 },
            { "1HCombo18", 827 },
            { "1HCombo19", 828 },
            { "1HCombo20", 829 },
            { "1HBlock", 830 },
            { "1HBlockHit", 831 },
            { "1HParry", 832 },
            { "1HRiposte", 833 },
            { "1HThrust", 840 },
            { "1HOverhead", 841 },
            { "1HSweep", 842 },
            { "1HUppercut", 843 },
            { "1HSpecial1", 850 },
            { "1HSpecial2", 851 },
            { "1HSpecial3", 852 },
            { "1HSpecial4", 853 },
            { "1HSpecial5", 854 },
            { "1HSpecial6", 855 },
            { "1HSpecial7", 856 },
            { "1HSpecial8", 857 },
            { "1HSpecial9", 858 },
            { "1HSpecial10", 859 },
            { "1HSpecial11", 860 },
            { "1HSpecial12", 861 },
            { "1HSpecial13", 862 },
            { "1HSpecial14", 863 },
            { "1HSpecial15", 864 },
            { "1HSpecial16", 865 },
            { "1HSpecial17", 866 },
            { "1HSpecial18", 867 },
            { "1HSpecial19", 868 },
            { "1HSpecial20", 869 },
            { "1HCharge", 870 },
            { "1HLeap", 871 },
            { "1HWhirlwind", 872 },

            // ============================================
            // COMBAT - 2H WEAPONS (951-1100)
            // ============================================
            { "2HIdle", 951 },
            { "2HAttack1", 952 },
            { "2HAttack2", 953 },
            { "2HAttack3", 954 },
            { "2HAttack4", 955 },
            { "2HAttack5", 956 },
            { "2HAttack6", 957 },
            { "2HAttack7", 958 },
            { "2HAttack8", 959 },
            { "2HCombo1", 960 },
            { "2HCombo2", 961 },
            { "2HCombo3", 962 },
            { "2HCombo4", 963 },
            { "2HCombo5", 964 },
            { "2HCombo6", 965 },
            { "2HCombo7", 966 },
            { "2HCombo8", 967 },
            { "2HCombo9", 968 },
            { "2HCombo10", 969 },
            { "2HCombo11", 970 },
            { "2HCombo12", 971 },
            { "2HCombo13", 972 },
            { "2HCombo14", 973 },
            { "2HCombo15", 974 },
            { "2HCombo16", 975 },
            { "2HCombo17", 976 },
            { "2HCombo18", 977 },
            { "2HCombo19", 978 },
            { "2HCombo20", 979 },
            { "2HBlock", 980 },
            { "2HBlockHit", 981 },
            { "2HParry", 982 },
            { "2HRiposte", 983 },
            { "2HThrust", 990 },
            { "2HOverhead", 991 },
            { "2HSweep", 992 },
            { "2HUppercut", 993 },
            { "2HSlam", 994 },
            { "2HSpecial1", 1000 },
            { "2HSpecial2", 1001 },
            { "2HSpecial3", 1002 },
            { "2HSpecial4", 1003 },
            { "2HSpecial5", 1004 },
            { "2HSpecial6", 1005 },
            { "2HSpecial7", 1006 },
            { "2HSpecial8", 1007 },
            { "2HSpecial9", 1008 },
            { "2HSpecial10", 1009 },
            { "2HSpecial11", 1010 },
            { "2HSpecial12", 1011 },
            { "2HSpecial13", 1012 },
            { "2HSpecial14", 1013 },
            { "2HSpecial15", 1014 },
            { "2HSpecial16", 1015 },
            { "2HSpecial17", 1016 },
            { "2HSpecial18", 1017 },
            { "2HSpecial19", 1018 },
            { "2HSpecial20", 1019 },
            { "2HCharge", 1020 },
            { "2HLeap", 1021 },
            { "2HWhirlwind", 1022 },

            // ============================================
            // COMBAT - DUAL WIELD (1101-1250)
            // ============================================
            { "DualIdle", 1101 },
            { "DualAttack1", 1102 },
            { "DualAttack2", 1103 },
            { "DualAttack3", 1104 },
            { "DualAttack4", 1105 },
            { "DualAttack5", 1106 },
            { "DualAttack6", 1107 },
            { "DualAttack7", 1108 },
            { "DualAttack8", 1109 },
            { "DualCombo1", 1110 },
            { "DualCombo2", 1111 },
            { "DualCombo3", 1112 },
            { "DualCombo4", 1113 },
            { "DualCombo5", 1114 },
            { "DualCombo6", 1115 },
            { "DualCombo7", 1116 },
            { "DualCombo8", 1117 },
            { "DualCombo9", 1118 },
            { "DualCombo10", 1119 },
            { "DualCombo11", 1120 },
            { "DualCombo12", 1121 },
            { "DualCombo13", 1122 },
            { "DualCombo14", 1123 },
            { "DualCombo15", 1124 },
            { "DualCombo16", 1125 },
            { "DualCombo17", 1126 },
            { "DualCombo18", 1127 },
            { "DualCombo19", 1128 },
            { "DualCombo20", 1129 },
            { "DualBlock", 1130 },
            { "DualBlockHit", 1131 },
            { "DualParry", 1132 },
            { "DualRiposte", 1133 },
            { "DualFlurry", 1140 },
            { "DualCross", 1141 },
            { "DualSpecial1", 1150 },
            { "DualSpecial2", 1151 },
            { "DualSpecial3", 1152 },
            { "DualSpecial4", 1153 },
            { "DualSpecial5", 1154 },
            { "DualSpecial6", 1155 },
            { "DualSpecial7", 1156 },
            { "DualSpecial8", 1157 },
            { "DualSpecial9", 1158 },
            { "DualSpecial10", 1159 },
            { "DualSpecial11", 1160 },
            { "DualSpecial12", 1161 },
            { "DualSpecial13", 1162 },
            { "DualSpecial14", 1163 },
            { "DualSpecial15", 1164 },
            { "DualSpecial16", 1165 },
            { "DualSpecial17", 1166 },
            { "DualSpecial18", 1167 },
            { "DualSpecial19", 1168 },
            { "DualSpecial20", 1169 },

            // ============================================
            // COMBAT - RANGED (1251-1400)
            // ============================================
            { "BowIdle", 1251 },
            { "BowDraw", 1252 },
            { "BowHold", 1253 },
            { "BowRelease", 1254 },
            { "BowAttack1", 1255 },
            { "BowAttack2", 1256 },
            { "BowAttack3", 1257 },
            { "BowPowerShot", 1258 },
            { "BowMultiShot", 1259 },
            { "BowRainArrows", 1260 },
            { "BowSpecial1", 1261 },
            { "BowSpecial2", 1262 },
            { "BowSpecial3", 1263 },
            { "BowSpecial4", 1264 },
            { "BowSpecial5", 1265 },
            { "BowSpecial6", 1266 },
            { "BowSpecial7", 1267 },
            { "BowSpecial8", 1268 },
            { "BowSpecial9", 1269 },
            { "BowSpecial10", 1270 },
            { "CrossbowIdle", 1271 },
            { "CrossbowLoad", 1272 },
            { "CrossbowAim", 1273 },
            { "CrossbowFire", 1274 },
            { "CrossbowAttack1", 1275 },
            { "CrossbowAttack2", 1276 },
            { "CrossbowSpecial1", 1277 },
            { "CrossbowSpecial2", 1278 },
            { "CrossbowSpecial3", 1279 },
            { "CrossbowSpecial4", 1280 },
            { "CrossbowSpecial5", 1281 },
            { "ThrowIdle", 1291 },
            { "ThrowWindup", 1292 },
            { "ThrowRelease", 1293 },
            { "ThrowQuick", 1294 },
            { "ThrowPower", 1295 },
            { "GunIdle", 1311 },
            { "GunAim", 1312 },
            { "GunFire", 1313 },
            { "GunReload", 1314 },

            // ============================================
            // COMBAT - SHIELD (1401-1500)
            // ============================================
            { "ShieldIdle", 1401 },
            { "ShieldRaise", 1401 },
            { "ShieldLower", 1401 },
            { "ShieldBlock", 1402 },
            { "ShieldBlockHigh", 1403 },
            { "ShieldBlockMid", 1402 },
            { "ShieldBlockLow", 1404 },
            { "ShieldBlockLeft", 1405 },
            { "ShieldBlockRight", 1406 },
            { "ShieldBlockHit", 1407 },
            { "ShieldBlockImpact", 1407 },
            { "ShieldBash", 1410 },
            { "ShieldSlam", 1411 },
            { "ShieldCharge", 1412 },
            { "ShieldThrow", 1413 },

            // ============================================
            // COMBAT - DEFENSIVE (1501-1600)
            // ============================================
            { "Dodge", 1501 },
            { "DodgeLeft", 1502 },
            { "DodgeRight", 1503 },
            { "DodgeBack", 1504 },
            { "DodgeForward", 1505 },
            { "Roll", 1510 },
            { "RollForward", 1511 },
            { "RollBack", 1512 },
            { "RollLeft", 1513 },
            { "RollRight", 1514 },
            { "Parry", 1520 },
            { "ParryHigh", 1521 },
            { "ParryMid", 1520 },
            { "ParryLow", 1522 },
            { "ParryLeft", 1523 },
            { "ParryRight", 1524 },
            { "ParryRiposte", 1530 },
            { "Riposte", 1530 },
            { "RiposteVariant1", 1531 },
            { "RiposteVariant2", 1532 },
            { "RiposteVariant3", 1533 },
            { "RiposteVariant4", 1534 },
            { "RiposteVariant5", 1535 },
            { "Deflect", 1540 },

            // ============================================
            // COMBAT - UTILITY (1601-1800)
            // ============================================
            { "DrawWeapon", 1601 },
            { "Draw1H", 1602 },
            { "Unsheathe1H", 1602 },
            { "Draw2H", 1603 },
            { "Unsheathe2H", 1603 },
            { "DrawDual", 1604 },
            { "DrawBow", 1605 },
            { "UnsheatheBow", 1605 },
            { "DrawShield", 1606 },
            { "UnsheatheShield", 1606 },
            { "SheathWeapon", 1610 },
            { "Sheath1H", 1611 },
            { "Sheathe1H", 1611 },
            { "Sheath2H", 1612 },
            { "Sheathe2H", 1612 },
            { "SheathDual", 1613 },
            { "SheathBow", 1614 },
            { "SheatheBow", 1614 },
            { "SheathShield", 1615 },
            { "SheatheShield", 1615 },
            { "SwapWeapon", 1620 },
            { "Aim", 1630 },
            { "AimUp", 1631 },
            { "AimDown", 1632 },
            { "Reload", 1640 },

            // Mounted (1650-1699)
            { "Mount", 1650 },
            { "Dismount", 1651 },
            { "MountedIdle", 1652 },
            { "MountedIdleVariant1", 1653 },
            { "MountedIdleVariant2", 1654 },
            { "MountedWalk", 1655 },
            { "MountedRun", 1656 },
            { "MountedSprint", 1657 },
            { "MountedJump", 1658 },
            { "MountedLand", 1659 },
            { "MountedRear", 1660 },
            { "MountedCombatIdle", 1661 },
            { "MountedAttack1", 1662 },
            { "MountedAttack2", 1663 },
            { "MountedCast", 1664 },

            // Taunts/Victory (1700-1800)
            { "Taunt1", 1700 },
            { "Taunt2", 1701 },
            { "Taunt3", 1702 },
            { "Taunt4", 1703 },
            { "Taunt5", 1704 },
            { "BattleCry", 1710 },
            { "BattleCry2", 1711 },
            { "Victory", 1720 },
            { "Victory1", 1720 },
            { "Victory2", 1721 },
            { "Victory3", 1722 },
            { "Defeat", 1730 },
            { "Defeat1", 1730 },
            { "Defeat2", 1730 },
            { "Execute", 1740 },
            { "ExecuteVariant1", 1741 },
            { "ExecuteVariant2", 1742 },
            { "ExecuteVariant3", 1743 },

            // ============================================
            // MAGIC - GENERIC CASTS (2001-2100)
            // ============================================
            { "CastIdle", 2001 },
            { "CastQuick", 2002 },
            { "CastShort", 2003 },
            { "CastMedium", 2004 },
            { "CastLong", 2005 },
            { "CastVeryLong", 2006 },
            { "CastRitual", 2006 },
            { "CastDirected", 2010 },
            { "CastForward", 2010 },
            { "CastAOE", 2011 },
            { "CastArea", 2011 },
            { "CastGround", 2011 },
            { "CastSelf", 2012 },
            { "CastSummon", 2013 },
            { "CastTouch", 2014 },
            { "CastCone", 2015 },
            { "CastLine", 2016 },
            { "CastUp", 2020 },
            { "CastDown", 2021 },
            { "CastVariant1", 2030 },
            { "CastVariant2", 2031 },
            { "CastVariant3", 2032 },
            { "CastVariant4", 2033 },
            { "CastVariant5", 2034 },
            { "CastVariant6", 2035 },
            { "CastVariant7", 2036 },
            { "CastVariant8", 2037 },
            { "CastVariant9", 2038 },
            { "CastVariant10", 2039 },

            // ============================================
            // MAGIC - ELEMENTAL CASTS (2101-2200)
            // ============================================
            { "CastFire", 2101 },
            { "CastFireBig", 2102 },
            { "CastFireRain", 2103 },
            { "CastIce", 2110 },
            { "CastIceBig", 2111 },
            { "CastBlizzard", 2112 },
            { "CastLightning", 2120 },
            { "CastLightningBig", 2121 },
            { "CastStorm", 2122 },
            { "CastEarth", 2130 },
            { "CastEarthBig", 2131 },
            { "CastQuake", 2132 },
            { "CastWater", 2140 },
            { "CastWaterBig", 2141 },
            { "CastTsunami", 2142 },
            { "CastWind", 2150 },
            { "CastWindBig", 2151 },
            { "CastTornado", 2152 },

            // ============================================
            // MAGIC - SCHOOL CASTS (2201-2300)
            // ============================================
            { "CastHoly", 2201 },
            { "CastHolyBig", 2202 },
            { "CastSmite", 2203 },
            { "CastDark", 2210 },
            { "CastDarkBig", 2211 },
            { "CastCurse", 2212 },
            { "CastNature", 2220 },
            { "CastNatureBig", 2221 },
            { "CastEntangle", 2222 },
            { "CastArcane", 2230 },
            { "CastArcaneBig", 2231 },
            { "CastTeleport", 2232 },
            { "CastNecro", 2240 },
            { "CastNecroBig", 2241 },
            { "CastRaiseDead", 2242 },
            { "CastPsychic", 2250 },
            { "CastPsychicBig", 2251 },
            { "CastBlood", 2260 },
            { "CastBloodBig", 2261 },

            // ============================================
            // MAGIC - CHANNELING (2301-2350)
            // ============================================
            { "ChannelStart", 2301 },
            { "ChannelLoop", 2302 },
            { "ChannelEnd", 2303 },
            { "ChannelInterrupt", 2304 },
            { "ChannelBeam", 2310 },
            { "ChannelBeamStart", 2310 },
            { "ChannelBeamHold", 2310 },
            { "ChannelBeamEnd", 2310 },
            { "ChannelDrain", 2311 },
            { "ChannelHeal", 2312 },
            { "ChannelSummon", 2313 },

            // ============================================
            // MAGIC - DEFENSE (2351-2400)
            // ============================================
            { "MagicBlock", 2351 },
            { "MagicAbsorb", 2352 },
            { "MagicReflect", 2353 },
            { "MagicDispel", 2354 },
            { "MagicCounter", 2355 },

            // ============================================
            // MAGIC - UTILITY (2401-2500)
            // ============================================
            { "MeditateStart", 2401 },
            { "MeditateLoop", 2401 },
            { "MeditateEnd", 2401 },
            { "MagicMeditate", 2401 },
            { "MagicFocus", 2402 },
            { "MagicCharge", 2403 },
            { "MagicRelease", 2404 },
            { "MagicTransform", 2410 },
            { "MagicShapeshift", 2411 },
            { "MagicPortal", 2420 },
            { "MagicTeleportIn", 2421 },
            { "TeleportIn", 2421 },
            { "MagicTeleportOut", 2422 },
            { "TeleportOut", 2422 },
            { "ReadTome", 3302 },
            { "UseWand", 2404 },
            { "UseStaff", 2404 },
            { "SummonStart", 2013 },
            { "SummonLoop", 2313 },
            { "SummonEnd", 2013 },

            // ============================================
            // HIT REACTIONS (2651-2750)
            // ============================================
            { "HitLight", 2651 },
            { "HitLightFront", 2652 },
            { "HitLightBack", 2653 },
            { "HitLightLeft", 2654 },
            { "HitLightRight", 2655 },
            { "HitMedium", 2660 },
            { "HitMediumFront", 2661 },
            { "HitMediumBack", 2662 },
            { "HitMediumLeft", 2663 },
            { "HitMediumRight", 2664 },
            { "HitHeavy", 2670 },
            { "HitHeavyFront", 2671 },
            { "HitHeavyBack", 2672 },
            { "HitHeavyLeft", 2673 },
            { "HitHeavyRight", 2674 },
            { "HitHead", 2680 },
            { "HitTorso", 2681 },
            { "HitArm", 2682 },
            { "HitLeg", 2683 },

            // ============================================
            // KNOCKBACK/KNOCKDOWN (2751-2850)
            // ============================================
            { "KnockbackSmall", 2751 },
            { "KnockbackLight", 2751 },
            { "KnockbackMedium", 2752 },
            { "KnockbackHeavy", 2752 },
            { "KnockbackLarge", 2753 },
            { "KnockbackFly", 2753 },
            { "Knockdown", 2760 },
            { "KnockdownFront", 2761 },
            { "KnockdownBack", 2762 },
            { "KnockdownLeft", 2763 },
            { "KnockdownRight", 2764 },
            { "GetUp", 2770 },
            { "GetUpFront", 2771 },
            { "GetUpBack", 2772 },
            { "GetUpQuick", 2773 },
            { "GetUpSlow", 2774 },
            { "KnockdownStay", 2780 },
            { "KnockdownLoop", 2781 },
            { "KnockdownRoll", 2782 },

            // ============================================
            // STATUS EFFECTS (2851-2900)
            // ============================================
            { "Stun", 2851 },
            { "StatusStunnedStart", 2851 },
            { "StunLoop", 2852 },
            { "StatusStunnedLoop", 2852 },
            { "StunRecover", 2853 },
            { "StatusStunnedEnd", 2853 },
            { "Daze", 2855 },
            { "DazeLoop", 2856 },
            { "Freeze", 2860 },
            { "FreezeLoop", 2861 },
            { "FreezeBreak", 2862 },
            { "Sleep", 2865 },
            { "SleepLoop", 2866 },
            { "SleepWake", 2867 },
            { "Paralyze", 2870 },
            { "ParalyzeLoop", 2871 },
            { "Fear", 2875 },
            { "FearCower", 2876 },
            { "StatusPoisoned", 2883 },
            { "StatusBurning", 2880 },
            { "StatusFrozen", 2860 },
            { "StatusElectrocuted", 2882 },
            { "StatusConfused", 2855 },
            { "StatusFeared", 2875 },
            { "StatusSlowed", 2870 },
            { "StatusHasted", 2870 },
            { "StatusBuffed", 2870 },
            { "Burn", 2880 },
            { "BurnLoop", 2881 },
            { "Electrocute", 2882 },
            { "Poison", 2883 },
            { "Bleed", 2884 },

            // ============================================
            // DEATH (2901-3000)
            // ============================================
            { "Death1", 2901 },
            { "Death2", 2902 },
            { "Death3", 2903 },
            { "Death4", 2904 },
            { "Death5", 2905 },
            { "DeathForward", 2910 },
            { "DeathBackward", 2911 },
            { "DeathBack", 2911 },
            { "DeathLeft", 2912 },
            { "DeathRight", 2913 },
            { "DeathKneel", 2920 },
            { "DeathSpin", 2921 },
            { "DeathCollapse", 2922 },
            { "DeathSlump", 2922 },
            { "DeathDramatic", 2920 },
            { "DeathBurning", 2930 },
            { "DeathFrozen", 2931 },
            { "DeathElectric", 2932 },
            { "DeathElectrocuted", 2932 },
            { "DeathPoison", 2933 },
            { "DeathPoisoned", 2933 },
            { "DeathDissolve", 2934 },
            { "DeathDisintegrate", 2934 },
            { "DeathExplode", 2935 },
            { "DeathVaporize", 2936 },
            { "DeathDrown", 2940 },
            { "DeathCrush", 2941 },
            { "DeathLoop", 2950 },
            { "Resurrect", 2960 },
            { "ResurrectLoop", 2961 },
            { "ResurrectEnd", 2962 },

            // ============================================
            // INTERACTIONS - OBJECT (3001-3100)
            // ============================================
            { "PickUp", 3001 },
            { "PickUpLow", 3002 },
            { "PickUpHigh", 3003 },
            { "PutDown", 3004 },
            { "PutDownLow", 3005 },
            { "PutDownHigh", 3006 },
            { "Use", 3010 },
            { "UseShort", 3011 },
            { "UseLong", 3012 },
            { "Open", 3020 },
            { "OpenChest", 3021 },
            { "OpenDoor", 3022 },
            { "OpenCabinet", 3023 },
            { "Close", 3025 },
            { "CloseChest", 3026 },
            { "CloseDoor", 3027 },
            { "Push", 3030 },
            { "PushHeavy", 3031 },
            { "Pull", 3032 },
            { "PullHeavy", 3033 },
            { "Carry", 3035 },
            { "CarryHeavy", 3036 },
            { "CarryWalk", 3037 },
            { "ThrowObject", 3040 },
            { "Catch", 3041 },
            { "Lever", 3050 },
            { "Button", 3051 },
            { "Turn", 3052 },

            // ============================================
            // INTERACTIONS - GATHERING (3101-3200)
            // ============================================
            { "Gather", 3101 },
            { "GatherLoop", 3102 },
            { "GatherEnd", 3103 },
            { "Mine", 3110 },
            { "MineLoop", 3111 },
            { "MineEnd", 3112 },
            { "Chop", 3120 },
            { "ChopLoop", 3121 },
            { "ChopEnd", 3122 },
            { "Fish", 3130 },
            { "FishCast", 3131 },
            { "FishWait", 3132 },
            { "FishReel", 3133 },
            { "FishCatch", 3134 },
            { "Skin", 3140 },
            { "SkinLoop", 3141 },
            { "Herb", 3150 },
            { "HerbLoop", 3151 },
            { "Dig", 3160 },
            { "DigLoop", 3161 },

            // ============================================
            // INTERACTIONS - CRAFTING (3201-3300)
            // ============================================
            { "Craft", 3201 },
            { "CraftLoop", 3202 },
            { "CraftEnd", 3203 },
            { "Forge", 3210 },
            { "ForgeHammer", 3211 },
            { "ForgePump", 3212 },
            { "ForgeQuench", 3213 },
            { "Sew", 3220 },
            { "SewLoop", 3221 },
            { "Alchemy", 3230 },
            { "AlchemyMix", 3231 },
            { "AlchemyPour", 3232 },
            { "Cook", 3240 },
            { "CookStir", 3241 },
            { "CookChop", 3242 },
            { "CookFlip", 3243 },
            { "Enchant", 3250 },
            { "EnchantLoop", 3251 },
            { "Carpentry", 3260 },
            { "CarpentryLoop", 3261 },
            { "Inscribe", 3270 },
            { "InscribeLoop", 3271 },

            // ============================================
            // INTERACTIONS - READING/WRITING (3301-3350)
            // ============================================
            { "Read", 3301 },
            { "ReadBook", 3302 },
            { "ReadScroll", 3303 },
            { "ReadMap", 3304 },
            { "Write", 3310 },
            { "WriteBook", 3311 },
            { "WriteScroll", 3312 },
            { "Study", 3320 },
            { "StudyLoop", 3321 },

            // ============================================
            // INTERACTIONS - CONSUMPTION (3351-3400)
            // ============================================
            { "Eat", 3351 },
            { "EatLoop", 3352 },
            { "EatFinish", 3353 },
            { "Drink", 3360 },
            { "DrinkLoop", 3361 },
            { "DrinkFinish", 3362 },
            { "Potion", 3370 },
            { "PotionQuick", 3371 },

            // ============================================
            // INTERACTIONS - SOCIAL (3401-3500)
            // ============================================
            { "Talk", 3401 },
            { "TalkLoop", 3402 },
            { "TalkAngry", 3403 },
            { "TalkHappy", 3404 },
            { "TalkSad", 3405 },
            { "Listen", 3410 },
            { "ListenLoop", 3411 },
            { "Give", 3420 },
            { "Receive", 3421 },
            { "Trade", 3430 },
            { "Barter", 3431 },
            { "Pray", 3440 },
            { "PrayKneel", 3441 },
            { "PrayLoop", 3442 },

            // ============================================
            // EMOTES - GREETINGS (3651-3750)
            // ============================================
            { "Wave", 3651 },
            { "WaveSmall", 3652 },
            { "WaveBig", 3653 },
            { "WaveBoth", 3654 },
            { "Bow", 3660 },
            { "BowDeep", 3661 },
            { "BowQuick", 3662 },
            { "BowJapanese", 3663 },
            { "Salute", 3670 },
            { "SaluteVariant", 3671 },
            { "Nod", 3680 },
            { "NodYes", 3681 },
            { "ShakeNo", 3682 },
            { "Curtsy", 3690 },
            { "KneelEmote", 3691 },
            { "KneelBow", 3692 },
            { "Handshake", 3700 },
            { "HighFive", 3701 },
            { "FistBump", 3702 },
            { "Hug", 3710 },
            { "HugTight", 3711 },

            // ============================================
            // EMOTES - EXPRESSIONS (3751-3900)
            // ============================================
            { "Laugh", 3751 },
            { "LaughSmall", 3752 },
            { "LaughBig", 3753 },
            { "LaughEvil", 3754 },
            { "Cry", 3760 },
            { "CryLoop", 3761 },
            { "Sob", 3762 },
            { "Angry", 3770 },
            { "AngryFist", 3771 },
            { "AngryStamp", 3772 },
            { "Sad", 3780 },
            { "SadSigh", 3781 },
            { "SadDespair", 3782 },
            { "Happy", 3790 },
            { "Cheer", 3791 },
            { "Celebrate", 3792 },
            { "Surprised", 3800 },
            { "Shocked", 3801 },
            { "Gasp", 3802 },
            { "Scared", 3810 },
            { "Cower", 3811 },
            { "Tremble", 3812 },
            { "Confused", 3820 },
            { "HeadScratch", 3821 },
            { "Bored", 3830 },
            { "Yawn", 3831 },
            { "Frustrated", 3840 },
            { "Facepalm", 3841 },
            { "Smug", 3850 },
            { "Gloat", 3851 },
            { "Embarrassed", 3860 },
            { "Blush", 3861 },

            // ============================================
            // EMOTES - POSES (3901-4100)
            // ============================================
            { "Sit", 3901 },
            { "SitLoop", 3902 },
            { "SitChair", 3903 },
            { "SitChairLoop", 3904 },
            { "SitLedge", 3905 },
            { "SitCross", 3906 },
            { "Lay", 3910 },
            { "LayLoop", 3911 },
            { "LayBack", 3912 },
            { "LayFront", 3913 },
            { "LaySide", 3914 },
            { "Lean", 3920 },
            { "LeanLoop", 3921 },
            { "LeanCasual", 3922 },
            { "LeanCool", 3923 },
            { "Stand", 3930 },
            { "StandHeroic", 3931 },
            { "StandCasual", 3932 },
            { "StandTired", 3933 },
            { "CrouchPose", 3940 },
            { "CrouchPoseLoop", 3941 },
            { "KneelPose", 3950 },
            { "KneelPoseLoop", 3951 },
            { "Flex", 3960 },
            { "FlexBoth", 3961 },
            { "Pose1", 3962 },
            { "Pose2", 3963 },
            { "Pose3", 3964 },
            { "PoseAction", 3965 },
            { "PoseDramatic", 3966 },
            { "ArmsCrossed", 4001 },
            { "HandsOnHips", 4002 },
            { "HandsBehindBack", 4003 },
            { "LookAround", 4010 },
            { "LookUp", 4011 },
            { "LookDown", 4012 },
            { "Stretch", 4020 },
            { "StretchArms", 4021 },
            { "StretchBack", 4022 },

            // ============================================
            // EMOTES - DANCES (4101-4400)
            // ============================================
            { "Dance1", 4101 },
            { "Dance2", 4102 },
            { "Dance3", 4103 },
            { "Dance4", 4104 },
            { "Dance5", 4105 },
            { "Dance6", 4106 },
            { "Dance7", 4107 },
            { "Dance8", 4108 },
            { "Dance9", 4109 },
            { "Dance10", 4110 },
            { "DanceSilly", 4151 },
            { "DanceSexy", 4152 },
            { "DanceVictory", 4153 },
            { "DanceSad", 4154 },
            { "DancePartner", 4160 },
            { "DanceLoop1", 4170 },
            { "DanceLoop2", 4171 },
            { "DanceLoop3", 4172 },

            // ============================================
            // EMOTES - ACTIONS (4401-4650)
            // ============================================
            { "Clap", 4401 },
            { "ClapLoop", 4402 },
            { "ClapSlow", 4403 },
            { "Point", 4410 },
            { "PointUp", 4411 },
            { "PointDown", 4412 },
            { "PointLeft", 4413 },
            { "PointRight", 4414 },
            { "PointAt", 4415 },
            { "Shrug", 4420 },
            { "ShrugBig", 4421 },
            { "ThumbsUp", 4430 },
            { "ThumbsDown", 4431 },
            { "OK", 4432 },
            { "Peace", 4433 },
            { "RockOn", 4434 },
            { "Beckon", 4440 },
            { "Stop", 4441 },
            { "Halt", 4442 },
            { "Whistle", 4450 },
            { "WhistleLoud", 4451 },
            { "Sneeze", 4460 },
            { "Cough", 4461 },
            { "ClearThroat", 4462 },
            { "Spit", 4470 },
            { "Burp", 4471 },
            { "Bite", 4480 },
            { "Lick", 4481 },
            { "Blow", 4482 },
            { "Kiss", 4490 },
            { "BlowKiss", 4491 },
            { "Wink", 4500 },
            { "Blink", 4501 },
            { "Shiver", 4510 },
            { "Sweat", 4511 },

            // ============================================
            // SPELL EFFECTS - PHASES (5301-5400)
            // ============================================
            { "EffectCast", 5301 },
            { "EffectCastLoop", 5302 },
            { "EffectCastEnd", 5303 },
            { "EffectTravel", 5310 },
            { "EffectTravelLoop", 5311 },
            { "EffectTravelFast", 5312 },
            { "EffectTravelSlow", 5313 },
            { "EffectImpact", 5320 },
            { "EffectImpactBig", 5321 },
            { "EffectImpactSmall", 5322 },
            { "EffectChannel", 5330 },
            { "EffectChannelLoop", 5331 },
            { "EffectChannelEnd", 5332 },
            { "EffectLinger", 5340 },
            { "EffectLingerLoop", 5341 },
            { "EffectLingerFade", 5342 },
            { "EffectFade", 5350 },
            { "EffectFadeSlow", 5351 },
            { "EffectFadeFast", 5352 },
            { "EffectCharge", 5360 },
            { "EffectChargeLoop", 5361 },
            { "EffectRelease", 5362 },
            { "EffectPulse", 5370 },
            { "EffectPulseLoop", 5371 },

            // ============================================
            // SPELL EFFECTS - TYPES (5501-5700)
            // ============================================
            { "EffectFire", 5501 },
            { "EffectFireLoop", 5502 },
            { "EffectFireBig", 5503 },
            { "EffectIce", 5510 },
            { "EffectIceLoop", 5511 },
            { "EffectIceBig", 5512 },
            { "EffectLightning", 5520 },
            { "EffectLightningLoop", 5521 },
            { "EffectLightningBig", 5522 },
            { "EffectHoly", 5530 },
            { "EffectHolyLoop", 5531 },
            { "EffectDark", 5540 },
            { "EffectDarkLoop", 5541 },
            { "EffectNature", 5550 },
            { "EffectNatureLoop", 5551 },
            { "EffectArcane", 5560 },
            { "EffectArcaneLoop", 5561 },
            { "EffectHeal", 5570 },
            { "EffectHealLoop", 5571 },
            { "EffectBuff", 5580 },
            { "EffectBuffLoop", 5581 },
            { "EffectDebuff", 5590 },
            { "EffectDebuffLoop", 5591 },
            { "EffectShield", 5600 },
            { "EffectShieldLoop", 5601 },
            { "EffectShieldBreak", 5602 },
            { "EffectSummon", 5610 },
            { "EffectSummonLoop", 5611 },
            { "EffectTeleport", 5620 },
            { "EffectPortal", 5621 },
            { "EffectPortalLoop", 5622 },

            // ============================================
            // MONSTER - IDLES (5951-6000)
            // ============================================
            { "MonsterIdle1", 5951 },
            { "MonsterIdle2", 5952 },
            { "MonsterIdle3", 5953 },
            { "MonsterIdleAlert", 5954 },
            { "MonsterIdleSleep", 5955 },
            { "MonsterIdleEat", 5956 },
            { "MonsterIdleGroom", 5957 },

            // ============================================
            // MONSTER - VOCALIZATIONS (6001-6050)
            // ============================================
            { "MonsterRoar", 6001 },
            { "MonsterRoarBig", 6002 },
            { "MonsterGrowl", 6003 },
            { "MonsterHiss", 6004 },
            { "MonsterHowl", 6005 },
            { "MonsterScream", 6006 },
            { "MonsterChitter", 6007 },
            { "MonsterGurgle", 6008 },
            { "MonsterTaunt", 6010 },
            { "MonsterThreaten", 6011 },

            // ============================================
            // MONSTER - MOVEMENT (6051-6150)
            // ============================================
            { "MonsterWalk2", 6051 },
            { "MonsterRun2", 6052 },
            { "MonsterSprint", 6053 },
            { "MonsterFly", 6060 },
            { "MonsterFlyIdle", 6061 },
            { "MonsterFlyUp", 6062 },
            { "MonsterFlyDown", 6063 },
            { "MonsterFlyTakeoff", 6064 },
            { "MonsterFlyLand", 6065 },
            { "MonsterBurrow", 6070 },
            { "MonsterBurrowIdle", 6071 },
            { "MonsterEmerge", 6072 },
            { "MonsterSwim2", 6080 },
            { "MonsterDive", 6081 },
            { "MonsterSurface", 6082 },
            { "MonsterClimb2", 6090 },
            { "MonsterCling", 6091 },
            { "MonsterSlither", 6100 },
            { "MonsterCrawl", 6101 },
            { "MonsterSkitter", 6102 },
            { "MonsterHop", 6103 },
            { "MonsterRoll", 6104 },

            // ============================================
            // MONSTER - ATTACKS (6151-6300)
            // ============================================
            { "MonsterAttack1", 6151 },
            { "MonsterAttack2", 6152 },
            { "MonsterAttack3", 6153 },
            { "MonsterAttack4", 6154 },
            { "MonsterAttack5", 6155 },
            { "MonsterBite", 6171 },
            { "MonsterBiteBig", 6172 },
            { "MonsterClaw", 6173 },
            { "MonsterClawBig", 6174 },
            { "MonsterTail", 6175 },
            { "MonsterTailSweep", 6176 },
            { "MonsterWing", 6177 },
            { "MonsterStomp", 6178 },
            { "MonsterSlam", 6179 },
            { "MonsterBreath", 6180 },
            { "MonsterBreathLoop", 6181 },
            { "MonsterSpit", 6182 },
            { "MonsterSpray", 6183 },
            { "MonsterGrab", 6190 },
            { "MonsterThrow", 6191 },
            { "MonsterDevour", 6192 },
            { "MonsterCharge", 6200 },
            { "MonsterLeap", 6201 },
            { "MonsterPounce", 6202 },
            { "MonsterLunge", 6203 },
            { "MonsterSummon", 6210 },
            { "MonsterBuff", 6211 },
            { "MonsterHeal", 6212 },

            // ============================================
            // MONSTER - REACTIONS (6301-6400)
            // ============================================
            { "MonsterHit1", 6301 },
            { "MonsterHit2", 6302 },
            { "MonsterHit3", 6303 },
            { "MonsterStagger", 6310 },
            { "MonsterFlinch", 6311 },
            { "MonsterStun", 6320 },
            { "MonsterStunLoop", 6321 },
            { "MonsterDeath1", 6330 },
            { "MonsterDeath2", 6331 },
            { "MonsterDeath3", 6332 },
            { "MonsterDeathFly", 6340 },
            { "MonsterDeathBurrow", 6341 },

            // ============================================
            // MONSTER - BEHAVIORS (6401-6600)
            // ============================================
            { "MonsterSpawn", 6401 },
            { "MonsterSpawnLoop", 6402 },
            { "MonsterDespawn", 6403 },
            { "MonsterAggro", 6410 },
            { "MonsterDeaggro", 6411 },
            { "MonsterPatrol", 6420 },
            { "MonsterSearch", 6421 },
            { "MonsterInvestigate", 6422 },
            { "MonsterFeed", 6430 },
            { "MonsterFeedLoop", 6431 },
            { "MonsterSleep", 6440 },
            { "MonsterSleepLoop", 6441 },
            { "MonsterWake", 6442 },
            { "MonsterFlee", 6450 },
            { "MonsterCower", 6451 },
            { "MonsterMate", 6460 },
            { "MonsterNest", 6461 }
        };

        #endregion

        #region Combat Suffix Maps

        // Weapon prefixes that share the same combat suffix mappings
        private static readonly string[] Prefixes1H = { "1HSword", "1HDagger", "1HMace", "1HSpear", "1HGun" };
        private static readonly string[] Prefixes2H = { "2HSword", "2HAxe", "2HPolearm", "2HStaff", "2HGun" };

        // 1H weapon suffix → action ID (all 1H weapon types share the same IDs)
        private static readonly Dictionary<string, int> Combat1HMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Attack_Slash", 802 },
            { "Attack_Thrust", 803 },
            { "Attack_Overhead", 804 },
            { "Attack_Backhand", 805 },
            { "Attack_Combo1", 810 },
            { "Attack_Combo2", 811 },
            { "Attack_Combo3", 812 },
            { "Attack_Power", 870 },
            { "Attack_Special", 850 }
        };

        // 2H weapon suffix → action ID
        private static readonly Dictionary<string, int> Combat2HMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Attack_Slash", 952 },
            { "Attack_Thrust", 953 },
            { "Attack_Overhead", 954 },
            { "Attack_Sweep", 955 },
            { "Attack_Combo1", 960 },
            { "Attack_Combo2", 961 },
            { "Attack_Combo3", 962 },
            { "Attack_Power", 1020 },
            { "Attack_Special", 1000 }
        };

        // Unarmed suffix → action ID (strip "Unarmed_" prefix)
        private static readonly Dictionary<string, int> UnarmedCombatMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Punch_Jab", 702 },
            { "Punch_Cross", 703 },
            { "Punch_Hook", 704 },
            { "Punch_Uppercut", 705 },
            { "Kick_Front", 730 },
            { "Kick_Roundhouse", 731 },
            { "Kick_Side", 732 },
            { "Kick_Low", 706 },
            { "Combo1", 710 },
            { "Combo2", 711 },
            { "Combo3", 712 },
            { "Grapple_Grab", 740 },
            { "Grapple_Throw", 741 },
            { "Grapple_Hold", 742 },
            { "Special1", 723 },
            { "Special2", 722 }
        };

        // DualWield suffix → action ID (strip "DualWield_" prefix)
        private static readonly Dictionary<string, int> DualWieldCombatMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Attack_LeftSlash", 1102 },
            { "Attack_RightSlash", 1103 },
            { "Attack_CrossSlash", 1104 },
            { "Attack_DoubleThrust", 1105 },
            { "Attack_Flurry", 1140 },
            { "Combo1", 1110 },
            { "Combo2", 1111 },
            { "Combo3", 1112 },
            { "Attack_Power", 1150 },
            { "Attack_Special", 1151 }
        };

        /// <summary>
        /// Try to resolve a combat action name with weapon-specific prefixes.
        /// Handles names like "1HSword_Attack_Slash" → 802, "Unarmed_Punch_Jab" → 702, etc.
        /// </summary>
        private static int TryResolveCombatAction(string actionName)
        {
            // Unarmed_ prefix
            if (actionName.StartsWith("Unarmed_", StringComparison.OrdinalIgnoreCase))
            {
                string suffix = actionName.Substring(8); // "Unarmed_".Length
                if (UnarmedCombatMap.TryGetValue(suffix, out int id))
                    return id;
            }

            // DualWield_ prefix
            if (actionName.StartsWith("DualWield_", StringComparison.OrdinalIgnoreCase))
            {
                string suffix = actionName.Substring(10); // "DualWield_".Length
                if (DualWieldCombatMap.TryGetValue(suffix, out int id))
                    return id;
            }

            // 1H weapon prefixes
            foreach (var prefix in Prefixes1H)
            {
                if (actionName.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase))
                {
                    string suffix = actionName.Substring(prefix.Length + 1);
                    if (Combat1HMap.TryGetValue(suffix, out int id))
                        return id;
                }
            }

            // 2H weapon prefixes
            foreach (var prefix in Prefixes2H)
            {
                if (actionName.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase))
                {
                    string suffix = actionName.Substring(prefix.Length + 1);
                    if (Combat2HMap.TryGetValue(suffix, out int id))
                        return id;
                }
            }

            // Ranged: Bow_ and Crossbow_ prefixes
            if (actionName.StartsWith("Bow_", StringComparison.OrdinalIgnoreCase))
            {
                string suffix = actionName.Substring(4);
                if (RangedBowMap.TryGetValue(suffix, out int id))
                    return id;
            }
            if (actionName.StartsWith("Crossbow_", StringComparison.OrdinalIgnoreCase))
            {
                string suffix = actionName.Substring(9);
                if (RangedCrossbowMap.TryGetValue(suffix, out int id))
                    return id;
            }

            // Shield_ prefix
            if (actionName.StartsWith("Shield_", StringComparison.OrdinalIgnoreCase))
            {
                string suffix = actionName.Substring(7);
                if (ShieldActionMap.TryGetValue(suffix, out int id))
                    return id;
            }

            // Defensive actions: Dodge_, Roll_, Parry_, Block_ prefixes
            if (DefensiveActionMap.TryGetValue(actionName, out int defId))
                return defId;

            // Combat utility: Sheathe_, Unsheathe_, Stance_Change_ etc.
            if (CombatUtilityMap.TryGetValue(actionName, out int utilId))
                return utilId;

            // Magic: {Element}_Cast/Channel/Release and {School}_Cast/Channel patterns
            int magicId = TryResolveMagicAction(actionName);
            if (magicId != INVALID)
                return magicId;

            // Interaction: Interact_ and Talk_ prefixed names
            if (InteractionMap.TryGetValue(actionName, out int interactId))
                return interactId;

            // Death/Reaction: Death_, Hit_, Knockback_, Knockdown_, GetUp_, Stagger_, Status_ prefixed names
            if (DeathReactionMap.TryGetValue(actionName, out int deathId))
                return deathId;

            return INVALID;
        }

        // Shield suffix map (strip "Shield_" prefix)
        private static readonly Dictionary<string, int> ShieldActionMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Block_High", 1403 },
            { "Block_Mid", 1402 },
            { "Block_Low", 1404 },
            { "Block_Impact", 1407 },
            { "Bash", 1410 },
            { "Slam", 1411 },
            { "Raise", 1401 },
            { "Lower", 1401 }
        };

        // Defensive actions with underscores
        private static readonly Dictionary<string, int> DefensiveActionMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Dodge_Left", 1502 },
            { "Dodge_Right", 1503 },
            { "Dodge_Back", 1504 },
            { "Dodge_Forward", 1505 },
            { "Roll_Left", 1513 },
            { "Roll_Right", 1514 },
            { "Roll_Back", 1512 },
            { "Roll_Forward", 1511 },
            { "Parry_High", 1521 },
            { "Parry_Mid", 1520 },
            { "Parry_Low", 1522 },
            { "Parry_Riposte", 1530 },
            { "Block_Start", 1402 },
            { "Block_Hold", 1402 },
            { "Block_End", 1402 },
            { "Block_Stagger", 1407 }
        };

        // Combat utility actions with underscores
        private static readonly Dictionary<string, int> CombatUtilityMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Sheathe_1H", 1611 },
            { "Sheathe_2H", 1612 },
            { "Sheathe_Bow", 1614 },
            { "Sheathe_Shield", 1615 },
            { "Unsheathe_1H", 1602 },
            { "Unsheathe_2H", 1603 },
            { "Unsheathe_Bow", 1605 },
            { "Unsheathe_Shield", 1606 },
            { "Stance_Change_Offensive", 1620 },
            { "Stance_Change_Defensive", 1620 },
            { "Stance_Change_Balanced", 1620 },
            { "Ready_Combat", 1601 },
            { "Ready_Idle", 1610 }
        };

        // Elemental and school magic name resolution
        private static readonly Dictionary<string, int> ElementCastMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Fire", 2101 }, { "Ice", 2110 }, { "Lightning", 2120 },
            { "Earth", 2130 }, { "Wind", 2150 }, { "Water", 2140 },
            { "Light", 2201 }, { "Dark", 2210 }
        };

        private static readonly Dictionary<string, int> ElementChannelMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Fire", 2310 }, { "Ice", 2310 }, { "Lightning", 2310 },
            { "Earth", 2310 }, { "Wind", 2310 }, { "Water", 2310 },
            { "Light", 2312 }, { "Dark", 2311 }
        };

        private static readonly Dictionary<string, int> SchoolCastMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Arcane", 2230 }, { "Divine", 2201 }, { "Nature", 2220 },
            { "Necromancy", 2240 }, { "Illusion", 2230 }, { "Enchantment", 2230 }
        };

        private static int TryResolveMagicAction(string actionName)
        {
            // Pattern: {Element}_Cast, {Element}_Channel, {Element}_Release
            // Pattern: {School}_Cast, {School}_Channel
            int underscoreIdx = actionName.IndexOf('_');
            if (underscoreIdx <= 0 || underscoreIdx >= actionName.Length - 1)
                return INVALID;

            string prefix = actionName.Substring(0, underscoreIdx);
            string suffix = actionName.Substring(underscoreIdx + 1);

            if (suffix.Equals("Cast", StringComparison.OrdinalIgnoreCase))
            {
                if (ElementCastMap.TryGetValue(prefix, out int id))
                    return id;
                if (SchoolCastMap.TryGetValue(prefix, out int schoolId))
                    return schoolId;
            }
            else if (suffix.Equals("Channel", StringComparison.OrdinalIgnoreCase))
            {
                if (ElementChannelMap.TryGetValue(prefix, out int id))
                    return id;
                if (SchoolCastMap.TryGetValue(prefix, out int schoolId))
                    return schoolId + 1; // Channel variant
            }
            else if (suffix.Equals("Release", StringComparison.OrdinalIgnoreCase))
            {
                if (ElementCastMap.TryGetValue(prefix, out int id))
                    return id + 1; // Release variant (e.g., CastFireBig)
            }

            return INVALID;
        }

        // Interaction actions with underscores
        private static readonly Dictionary<string, int> InteractionMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Interact_Door_Open", 3022 },
            { "Interact_Door_Close", 3027 },
            { "Interact_Door_Knock", 3020 },
            { "Interact_Chest_Open", 3021 },
            { "Interact_Chest_Close", 3026 },
            { "Interact_Chest_Search", 3021 },
            { "Interact_Lever_Pull", 3050 },
            { "Interact_Button_Press", 3051 },
            { "Interact_Wheel_Turn", 3052 },
            { "Interact_PickUp_Low", 3002 },
            { "Interact_PickUp_Mid", 3001 },
            { "Interact_PickUp_High", 3003 },
            { "Interact_Place_Low", 3005 },
            { "Interact_Place_Mid", 3004 },
            { "Interact_Place_High", 3006 },
            { "Interact_Push", 3030 },
            { "Interact_Pull", 3032 },
            { "Interact_Carry", 3035 },
            { "Talk_Start", 3401 },
            { "Talk_Loop", 3402 },
            { "Talk_End", 3401 },
            { "Talk_Gesture1", 3403 },
            { "Talk_Gesture2", 3404 },
            { "Talk_Gesture3", 3405 },
            { "Use_Potion", 3370 },
            { "Use_Food", 3351 },
            { "Use_Drink", 3360 },
            { "Use_Scroll", 3303 },
            { "Use_Book", 3302 },
            { "Use_Key", 3010 },
            { "Use_Tool", 3010 },
            { "Use_Instrument", 3010 },
            { "Use_Torch", 3010 },
            { "Equip_Helmet", 3010 },
            { "Equip_Armor", 3010 },
            { "Equip_Weapon", 1601 },
            { "Equip_Shield", 1606 },
            { "Unequip_Helmet", 3010 },
            { "Unequip_Armor", 3010 },
            { "Unequip_Weapon", 1610 },
            { "Unequip_Shield", 1615 },
            { "Give_Item", 3420 },
            { "Receive_Item", 3421 },
            { "Greet_Bow", 3660 },
            { "Greet_Wave", 3651 },
            { "Greet_Handshake", 3700 },
            { "Greet_Salute", 3670 }
        };

        // Death/Reaction actions with underscores
        private static readonly Dictionary<string, int> DeathReactionMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Death_Forward", 2910 },
            { "Death_Backward", 2911 },
            { "Death_Left", 2912 },
            { "Death_Right", 2913 },
            { "Death_Spin", 2921 },
            { "Death_Collapse", 2922 },
            { "Death_Dramatic", 2920 },
            { "Death_Drowning", 2940 },
            { "Death_Burning", 2930 },
            { "Death_Frozen", 2931 },
            { "Death_Electrocuted", 2932 },
            { "Death_Poisoned", 2933 },
            { "Death_Disintegrate", 2934 },
            { "Hit_Light_Front", 2652 },
            { "Hit_Light_Back", 2653 },
            { "Hit_Light_Left", 2654 },
            { "Hit_Light_Right", 2655 },
            { "Hit_Medium_Front", 2661 },
            { "Hit_Medium_Back", 2662 },
            { "Hit_Medium_Left", 2663 },
            { "Hit_Medium_Right", 2664 },
            { "Hit_Heavy_Front", 2671 },
            { "Hit_Heavy_Back", 2672 },
            { "Hit_Heavy_Left", 2673 },
            { "Hit_Heavy_Right", 2674 },
            { "Hit_Head", 2680 },
            { "Hit_Torso", 2681 },
            { "Hit_ArmLeft", 2682 },
            { "Hit_ArmRight", 2682 },
            { "Hit_LegLeft", 2683 },
            { "Hit_LegRight", 2683 },
            { "Hit_Critical", 2670 },
            { "Hit_Blocked", 2651 },
            { "Knockback_Small", 2751 },
            { "Knockback_Medium", 2752 },
            { "Knockback_Large", 2753 },
            { "Knockdown_Front", 2761 },
            { "Knockdown_Back", 2762 },
            { "Knockdown_FlyingFront", 2753 },
            { "Knockdown_FlyingBack", 2753 },
            { "GetUp_Front", 2771 },
            { "GetUp_Back", 2772 },
            { "GetUp_Quick", 2773 },
            { "Stagger_Forward", 2751 },
            { "Stagger_Back", 2751 },
            { "Stagger_Left", 2751 },
            { "Stagger_Right", 2751 },
            { "Status_Stunned_Start", 2851 },
            { "Status_Stunned_Loop", 2852 },
            { "Status_Stunned_End", 2853 },
            { "Status_Poisoned", 2883 },
            { "Status_Burning", 2880 },
            { "Status_Frozen", 2860 },
            { "Status_Electrocuted", 2882 },
            { "Status_Confused", 2855 },
            { "Status_Feared", 2875 },
            { "Status_Slowed", 2870 },
            { "Status_Hasted", 2870 },
            { "Status_Buffed", 2870 }
        };

        // Bow suffix → action ID
        private static readonly Dictionary<string, int> RangedBowMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Draw", 1252 },
            { "Aim_Start", 1252 },
            { "Aim_Hold", 1253 },
            { "Fire", 1254 },
            { "Fire_Quick", 1255 },
            { "Reload", 1256 },
            { "Special_MultiShot", 1259 },
            { "Special_PowerShot", 1258 }
        };

        // Crossbow suffix → action ID
        private static readonly Dictionary<string, int> RangedCrossbowMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Draw", 1272 },
            { "Aim_Start", 1273 },
            { "Aim_Hold", 1273 },
            { "Fire", 1274 },
            { "Fire_Quick", 1275 },
            { "Reload", 1272 },
            { "Special_MultiShot", 1279 },
            { "Special_PowerShot", 1278 }
        };

        #endregion

        #region Public Methods

        /// <summary>
        /// Get the action ID for a given action name.
        /// Supports both stance locomotion (e.g., "Relaxed_Idle") and direct actions (e.g., "Death1").
        /// </summary>
        public static int GetActionId(string actionName)
        {
            if (string.IsNullOrEmpty(actionName))
                return INVALID;

            // First check direct mapping with exact name
            if (DirectActionMap.TryGetValue(actionName, out int directId))
                return directId;

            // Try normalized name (remove underscores) for magic/combat actions
            // This allows both "Cast_Medium" and "CastMedium" to work
            string normalized = actionName.Replace("_", "");
            if (normalized != actionName && DirectActionMap.TryGetValue(normalized, out int normalizedId))
                return normalizedId;

            // Try to parse as stance locomotion (e.g., "Relaxed_Idle", "Bow_Walk")
            int underscoreIndex = actionName.IndexOf('_');
            if (underscoreIndex > 0 && underscoreIndex < actionName.Length - 1)
            {
                string stancePart = actionName.Substring(0, underscoreIndex);
                string actionPart = actionName.Substring(underscoreIndex + 1);

                if (StanceNameMap.TryGetValue(stancePart, out LocomotionStance stance) &&
                    LocomotionNameMap.TryGetValue(actionPart, out StanceLocomotion locomotion))
                {
                    return GetStanceLocomotion(stance, locomotion);
                }
            }

            // Try combat action resolution (weapon prefix + suffix patterns)
            int combatId = TryResolveCombatAction(actionName);
            if (combatId != INVALID)
                return combatId;

            // Unknown action
            return INVALID;
        }

        /// <summary>
        /// Get locomotion action ID for a specific locomotion stance using the formula:
        /// ActionId = 1 + (StanceIndex × 42) + ActionOffset
        /// </summary>
        public static int GetStanceLocomotion(LocomotionStance stance, StanceLocomotion action)
        {
            return LOCOMOTION_START + ((int)stance * LOCOMOTION_STANCE_SIZE) + (int)action;
        }

        /// <summary>
        /// Decode a locomotion action ID into stance and action.
        /// </summary>
        public static (LocomotionStance stance, StanceLocomotion action)? DecodeStanceLocomotion(int actionId)
        {
            if (actionId < LOCOMOTION_START || actionId >= LOCOMOTION_UNIVERSAL_START)
                return null;

            int offset = actionId - LOCOMOTION_START;
            int stanceIndex = offset / LOCOMOTION_STANCE_SIZE;
            int actionIndex = offset % LOCOMOTION_STANCE_SIZE;

            if (stanceIndex >= LOCOMOTION_STANCE_COUNT || actionIndex >= 12)
                return null;

            return ((LocomotionStance)stanceIndex, (StanceLocomotion)actionIndex);
        }

        /// <summary>
        /// Get the category for an action ID.
        /// </summary>
        public static ActionCategory GetCategory(int actionId)
        {
            return actionId switch
            {
                0 => ActionCategory.Invalid,
                >= LOCOMOTION_START and <= LOCOMOTION_END => ActionCategory.Locomotion,
                >= COMBAT_START and <= COMBAT_END => ActionCategory.Combat,
                >= MAGIC_START and <= MAGIC_END => ActionCategory.Magic,
                >= DEATH_REACTION_START and <= DEATH_REACTION_END => ActionCategory.DeathReaction,
                >= INTERACTION_START and <= INTERACTION_END => ActionCategory.Interaction,
                >= EMOTE_START and <= EMOTE_END => ActionCategory.Emote,
                >= SPELL_EFFECT_START and <= SPELL_EFFECT_END => ActionCategory.SpellEffect,
                >= MONSTER_START and <= MONSTER_END => ActionCategory.Monster,
                _ => ActionCategory.Invalid
            };
        }

        /// <summary>
        /// Get the category name for an action ID.
        /// </summary>
        public static string GetCategoryName(int actionId)
        {
            return GetCategory(actionId).ToString();
        }

        /// <summary>
        /// Check if an action ID is in the allocated range.
        /// </summary>
        public static bool IsAllocated(int actionId)
        {
            return actionId >= LOCOMOTION_START && actionId <= MONSTER_END;
        }

        /// <summary>
        /// Get the range for a category.
        /// </summary>
        public static (int start, int end) GetCategoryRange(ActionCategory category)
        {
            return category switch
            {
                ActionCategory.Locomotion => (LOCOMOTION_START, LOCOMOTION_END),
                ActionCategory.Combat => (COMBAT_START, COMBAT_END),
                ActionCategory.Magic => (MAGIC_START, MAGIC_END),
                ActionCategory.DeathReaction => (DEATH_REACTION_START, DEATH_REACTION_END),
                ActionCategory.Interaction => (INTERACTION_START, INTERACTION_END),
                ActionCategory.Emote => (EMOTE_START, EMOTE_END),
                ActionCategory.SpellEffect => (SPELL_EFFECT_START, SPELL_EFFECT_END),
                ActionCategory.Monster => (MONSTER_START, MONSTER_END),
                _ => (0, 0)
            };
        }

        /// <summary>
        /// Build the action name from stance and locomotion.
        /// </summary>
        public static string BuildActionName(LocomotionStance stance, StanceLocomotion locomotion)
        {
            string stanceName = stance switch
            {
                LocomotionStance.Relaxed => "Relaxed",
                LocomotionStance.Unarmed => "Unarmed",
                LocomotionStance.Sword1H => "1HSword",
                LocomotionStance.Dagger1H => "1HDagger",
                LocomotionStance.Spear1H => "1HSpear",
                LocomotionStance.Mace1H => "1HMace",
                LocomotionStance.Gun1H => "1HGun",
                LocomotionStance.SwordShield => "1HShield",
                LocomotionStance.DualWield => "DualWield",
                LocomotionStance.Sword2H => "2HSword",
                LocomotionStance.Axe2H => "2HAxe",
                LocomotionStance.Polearm2H => "2HPolearm",
                LocomotionStance.Staff2H => "2HStaff",
                LocomotionStance.Bow => "Bow",
                LocomotionStance.Crossbow => "Crossbow",
                LocomotionStance.Gun2H => "2HGun",
                _ => "Unknown"
            };

            return $"{stanceName}_{locomotion}";
        }

        #endregion
    }
}
