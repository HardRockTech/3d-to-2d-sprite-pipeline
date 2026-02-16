using UnityEngine;
using System;

/// <summary>
/// Configuration component for Static Item rendering.
/// Attach this to any GameObject to store its render settings persistently.
/// Works with StaticItemRenderer to enable re-rendering with saved settings.
/// </summary>
public class StaticItemRenderConfig : MonoBehaviour
{
    [Header("Item Identity")]
    [Tooltip("Unique key for this item (used in filenames)")]
    public string itemKey = "NewItem";

    [Tooltip("Item ID for tiledata registration (starts at 16384 for custom items)")]
    public int itemId = 16384;

    [Tooltip("Item type classification")]
    public string itemType = "StaticItem";

    [Tooltip("Human-readable description")]
    public string itemDescription = "";

    [Header("Render Settings")]
    [Tooltip("Pixels per world unit (controls detail/size consistency)")]
    [Range(10f, 50f)]
    public float pixelDensity = 25.6f;

    [Tooltip("Chunk size for pixelation effect (1 = no chunking, 2-8 = blocky pixels)")]
    [Range(1, 8)]
    public int chunkSize = 1;

    [Tooltip("Distance of camera from object")]
    [Range(5f, 50f)]
    public float cameraDistance = 15f;

    [Tooltip("Camera rotation (X=Pitch, Y=Yaw, Z=Roll)")]
    public Vector3 cameraRotation = new Vector3(45f, 45f, 0f);

    [Tooltip("Orthographic camera size")]
    [Range(1f, 50f)]
    public float orthoSize = 20f;

    [Header("Lighting Settings")]
    [Tooltip("Use unlit/fullbright rendering (no directional lights)")]
    public bool useUnlitRendering = false;

    [Tooltip("Light pitch angle (X rotation)")]
    [Range(-180f, 180f)]
    public float lightRotationX = 45f;

    [Tooltip("Light roll angle (Z rotation)")]
    [Range(-180f, 180f)]
    public float lightRotationZ = 0f;

    // Note: Light Y rotation is auto-calculated from camera Y rotation (cameraY - 45°)
    // This ensures shadows always fall to the northeast

    [Tooltip("Ambient intensity when using unlit rendering")]
    [Range(0f, 2f)]
    public float unlitAmbientIntensity = 1.0f;

    [Header("Slicing Configuration")]
    [Tooltip("How to slice the rendered sprite")]
    public SliceMode sliceMode = SliceMode.None;

    [Tooltip("Expected number of output tiles - reserves contiguous IDs to prevent conflicts with gaps")]
    [Range(1, 200)]
    public int expectedTileCount = 1;

    [Tooltip("Automatically calculate expected tile count based on render settings")]
    public bool autoCalculateTileCount = true;

    public enum SliceMode
    {
        None,       // No slicing - standard render
        Vertical,   // Slice into 32px-wide columns
        Horizontal, // Slice into 32px-tall rows
        Grid        // Slice into 32x32 tiles
    }

    [Header("Sprite Offset")]
    [Tooltip("X offset for sprite positioning in-game")]
    public int offsetX = 0;

    [Tooltip("Y offset for sprite positioning in-game")]
    public int offsetY = 0;

    [Header("Tiledata Configuration")]
    public TiledataSettings tiledata = new TiledataSettings();

    [Header("Animation Mode")]
    [Tooltip("Enable animation mode to capture multiple frames over time")]
    public bool isAnimated = false;

    [Tooltip("Animation settings (only used when isAnimated is true)")]
    public AnimationSettings animationSettings = new AnimationSettings();

    [Header("Building Piece Mode")]
    [Tooltip("Enable building piece mode for multi-angle rendering")]
    public bool isBuildingPiece = false;

    [Tooltip("Render at multiple angles (Front/Side/Back/OtherSide)")]
    public bool renderMultipleAngles = true;

    [Tooltip("Auto-scale walls and stairs to fit perfectly on 32px grid (64 Z per floor system)")]
    public bool autoScaleWalls = false;

    [Tooltip("Wall scaling mode: SingleTile scales to 32x64, SliceToGrid scales to grid with 64px height crop, SliceToGridFullHeight scales to grid keeping full height")]
    public WallScaleMode wallScaleMode = WallScaleMode.SingleTile;

    public enum WallScaleMode
    {
        SingleTile,           // Scale entire wall to exactly 32x64 pixels
        SliceToGrid,          // Scale width to nearest 32px multiple, slice into 32-wide columns, crop height to 64px
        SliceToGridFullHeight // Scale width to nearest 32px multiple, slice into 32-wide columns, keep full height
    }

    [Tooltip("Intelligently crop semi-transparent edge columns (for walls with 3D modeled ends)")]
    public bool cropWallEdges = false;

    [Tooltip("Maximum pixel columns to analyze/crop from each edge (only semi-transparent columns are removed)")]
    [Range(1, 8)]
    public int wallEdgeCropPixels = 2;

    [Tooltip("Fixed crop: Always crop exact number of pixels from both edges, then stretch to fit")]
    public bool fixedEdgeCrop = false;

    [Tooltip("Number of pixels to always crop from each edge")]
    [Range(1, 16)]
    public int fixedEdgeCropPixels = 2;

    [Tooltip("Generate 32x16, 32x32, 32x48 wall pieces for under-stairs (0°/180° only, stairs rise 16 Z per step)")]
    public bool generateUnderStairsWalls = false;

    [Tooltip("Computed scale factor (read-only, set during render) - non-uniform X,Y,Z")]
    public Vector3 computedAutoScale = Vector3.one;

    // Building dimension constants (64 Z per floor system)
    // See Documentation/Building_Tile_Specifications.md for full details
    public const int FLOOR_HEIGHT_Z = 64;       // One floor = 64 Z units = 64 pixels
    public const int STAIR_STEP_HEIGHT_Z = 16;  // Each stair step = 16 Z units = 16 pixels
    public const int STAIR_STEPS_PER_FLOOR = 4; // 4 steps × 16 Z = 64 Z per floor

    [Header("Render Metadata (Auto-populated)")]
    [Tooltip("Last time this item was rendered")]
    public string lastRenderedTime = "";

    [Tooltip("Output path of last render")]
    public string lastOutputPath = "";

    [Tooltip("Number of slices created in last render")]
    public int lastSliceCount = 0;

    /// <summary>
    /// Get calculated render resolution based on ortho size and pixel density
    /// </summary>
    public int CalculatedResolution
    {
        get { return Mathf.RoundToInt(orthoSize * 2 * pixelDensity); }
    }

    /// <summary>
    /// Mark this config as just rendered
    /// </summary>
    public void MarkRendered(string outputPath, int sliceCount)
    {
        lastRenderedTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        lastOutputPath = outputPath;
        lastSliceCount = sliceCount;
    }

    /// <summary>
    /// Reset to default static item settings
    /// </summary>
    public void ResetToDefaults()
    {
        pixelDensity = 25.6f;
        chunkSize = 1;
        cameraDistance = 15f;
        cameraRotation = new Vector3(45f, 45f, 0f);
        orthoSize = 20f;
        useUnlitRendering = false;
        lightRotationX = 45f;
        lightRotationZ = 0f;
        unlitAmbientIntensity = 1.0f;
        sliceMode = SliceMode.None;
        offsetX = 0;
        offsetY = 0;
        tiledata = new TiledataSettings();
        isAnimated = false;
        animationSettings = new AnimationSettings();
    }

    /// <summary>
    /// Copy settings from another config
    /// </summary>
    public void CopyFrom(StaticItemRenderConfig other)
    {
        if (other == null) return;

        // Don't copy identity - keep this object's identity
        // itemKey = other.itemKey;
        // itemId = other.itemId;
        // itemType = other.itemType;
        // itemDescription = other.itemDescription;

        // Copy render settings
        pixelDensity = other.pixelDensity;
        chunkSize = other.chunkSize;
        cameraDistance = other.cameraDistance;
        cameraRotation = other.cameraRotation;
        orthoSize = other.orthoSize;

        // Copy lighting (Y is auto-calculated, so only copy X and Z)
        useUnlitRendering = other.useUnlitRendering;
        lightRotationX = other.lightRotationX;
        lightRotationZ = other.lightRotationZ;
        unlitAmbientIntensity = other.unlitAmbientIntensity;

        // Copy slicing
        sliceMode = other.sliceMode;
        expectedTileCount = other.expectedTileCount;
        autoCalculateTileCount = other.autoCalculateTileCount;

        // Copy offset
        offsetX = other.offsetX;
        offsetY = other.offsetY;

        // Copy tiledata
        tiledata.CopyFrom(other.tiledata);

        // Copy animation settings
        isAnimated = other.isAnimated;
        animationSettings.CopyFrom(other.animationSettings);
    }
}

/// <summary>
/// Tiledata settings for static items
/// </summary>
[System.Serializable]
public class TiledataSettings
{
    [Header("Numeric Fields")]
    [Tooltip("Item weight in stones (0-255)")]
    [Range(0, 255)]
    public int weight = 1;

    [Tooltip("Visual height for Z-ordering (0-255)")]
    [Range(0, 255)]
    public int height = 0;

    [Tooltip("Light texture ID from lights.caa (0 = no light)")]
    public int lightIndex = 0;

    [Tooltip("Animation ID from anim.caa (0 = no animation)")]
    public int animID = 0;

    [Tooltip("Color hue/tint (0 = no hue)")]
    public int hue = 0;

    [Tooltip("Equipment layer (0 = not wearable)")]
    [Range(0, 255)]
    public int layer = 0;

    [Tooltip("Default stack count")]
    public int count = 1;

    [Header("Core Flags (Bits 0-31)")]
    public bool flag_Background = false;
    public bool flag_Weapon = false;
    public bool flag_Transparent = false;
    public bool flag_Translucent = false;
    public bool flag_Wall = false;
    public bool flag_Damaging = false;
    public bool flag_Impassable = false;
    public bool flag_Wet = false;
    public bool flag_Unknown1 = false;
    public bool flag_Surface = false;
    public bool flag_Bridge = false;
    public bool flag_Generic = false;
    public bool flag_Window = false;
    public bool flag_NoShoot = false;
    public bool flag_ArticleA = false;
    public bool flag_ArticleAn = false;
    public bool flag_Internal = false;
    public bool flag_Foliage = true;  // Default for static items
    public bool flag_PartialHue = false;
    public bool flag_NoHouse = false;
    public bool flag_Map = false;
    public bool flag_Container = false;
    public bool flag_Wearable = false;
    public bool flag_LightSource = false;
    public bool flag_Animation = false;
    public bool flag_NoDiagonal = false;
    public bool flag_Unknown2 = false;
    public bool flag_Armor = false;
    public bool flag_Roof = false;
    public bool flag_Door = false;
    public bool flag_StairBack = false;
    public bool flag_StairRight = false;

    [Header("Extended Flags (Bits 32-40)")]
    public bool flag_AlphaBlend = false;
    public bool flag_UseNewArt = false;
    public bool flag_ArtUsed = true;  // Default for static items
    public bool flag_WindAffected = false;
    public bool flag_NoShadow = false;
    public bool flag_PixelBleed = false;
    public bool flag_PlayAnimOnce = false;
    public bool flag_MultiMovable = false;

    [Header("Properties")]
    public bool prop_surface = false;
    public bool prop_foliage = true;  // Default for static items
    public bool prop_noShadow = false;
    public bool prop_artUsed = true;  // Default for static items
    public bool prop_wet = false;
    public bool prop_impassable = false;
    public bool prop_bridge = false;
    public bool prop_wall = false;
    public bool prop_roof = false;
    public bool prop_transparent = false;
    public bool prop_translucent = false;
    public bool prop_damaging = false;
    public bool prop_window = false;
    public bool prop_noShoot = false;
    public bool prop_articleA = false;
    public bool prop_articleAn = false;
    public bool prop_articleThe = false;
    public bool prop_generic = false;
    public bool prop_map = false;
    public bool prop_container = false;
    public bool prop_wearable = false;
    public bool prop_lightSource = false;
    public bool prop_animation = false;
    public bool prop_noDiagonal = false;
    public bool prop_armor = false;
    public bool prop_door = false;
    public bool prop_stairBack = false;
    public bool prop_stairRight = false;
    public bool prop_alphaBlend = false;
    public bool prop_useNewArt = false;
    public bool prop_pixelBleed = false;
    public bool prop_playAnimOnce = false;
    public bool prop_multiMovable = false;
    public bool prop_windAffected = false;  // Animation affected by wind waves
    public bool prop_hoverOver = false;
    public bool prop_partialHue = false;
    public bool prop_weapon = false;
    public bool prop_background = false;
    public bool prop_noHouse = false;
    public bool prop_unknown1 = false;

    /// <summary>
    /// Reset to static item defaults
    /// </summary>
    public void ResetToDefaults()
    {
        weight = 1;
        height = 0;
        lightIndex = 0;
        animID = 0;
        hue = 0;
        layer = 0;
        count = 1;

        // Reset all flags to false first
        flag_Background = false;
        flag_Weapon = false;
        flag_Transparent = false;
        flag_Translucent = false;
        flag_Wall = false;
        flag_Damaging = false;
        flag_Impassable = false;
        flag_Wet = false;
        flag_Unknown1 = false;
        flag_Surface = false;
        flag_Bridge = false;
        flag_Generic = false;
        flag_Window = false;
        flag_NoShoot = false;
        flag_ArticleA = false;
        flag_ArticleAn = false;
        flag_Internal = false;
        flag_Foliage = true;  // Static item default
        flag_PartialHue = false;
        flag_NoHouse = false;
        flag_Map = false;
        flag_Container = false;
        flag_Wearable = false;
        flag_LightSource = false;
        flag_Animation = false;
        flag_NoDiagonal = false;
        flag_Unknown2 = false;
        flag_Armor = false;
        flag_Roof = false;
        flag_Door = false;
        flag_StairBack = false;
        flag_StairRight = false;

        flag_AlphaBlend = false;
        flag_UseNewArt = false;
        flag_ArtUsed = true;  // Static item default
        flag_WindAffected = false;
        flag_NoShadow = false;
        flag_PixelBleed = false;
        flag_PlayAnimOnce = false;
        flag_MultiMovable = false;

        // Reset properties
        prop_surface = false;
        prop_foliage = true;  // Static item default
        prop_noShadow = false;
        prop_artUsed = true;  // Static item default
        prop_wet = false;
        prop_impassable = false;
        prop_bridge = false;
        prop_wall = false;
        prop_roof = false;
        prop_transparent = false;
        prop_translucent = false;
        prop_damaging = false;
        prop_window = false;
        prop_noShoot = false;
        prop_articleA = false;
        prop_articleAn = false;
        prop_articleThe = false;
        prop_generic = false;
        prop_map = false;
        prop_container = false;
        prop_wearable = false;
        prop_lightSource = false;
        prop_animation = false;
        prop_noDiagonal = false;
        prop_armor = false;
        prop_door = false;
        prop_stairBack = false;
        prop_stairRight = false;
        prop_alphaBlend = false;
        prop_useNewArt = false;
        prop_pixelBleed = false;
        prop_playAnimOnce = false;
        prop_multiMovable = false;
        prop_windAffected = false;
        prop_hoverOver = false;
        prop_partialHue = false;
        prop_weapon = false;
        prop_background = false;
        prop_noHouse = false;
        prop_unknown1 = false;
    }

    /// <summary>
    /// Copy settings from another tiledata config
    /// </summary>
    public void CopyFrom(TiledataSettings other)
    {
        if (other == null) return;

        weight = other.weight;
        height = other.height;
        lightIndex = other.lightIndex;
        animID = other.animID;
        hue = other.hue;
        layer = other.layer;
        count = other.count;

        // Copy all flags
        flag_Background = other.flag_Background;
        flag_Weapon = other.flag_Weapon;
        flag_Transparent = other.flag_Transparent;
        flag_Translucent = other.flag_Translucent;
        flag_Wall = other.flag_Wall;
        flag_Damaging = other.flag_Damaging;
        flag_Impassable = other.flag_Impassable;
        flag_Wet = other.flag_Wet;
        flag_Unknown1 = other.flag_Unknown1;
        flag_Surface = other.flag_Surface;
        flag_Bridge = other.flag_Bridge;
        flag_Generic = other.flag_Generic;
        flag_Window = other.flag_Window;
        flag_NoShoot = other.flag_NoShoot;
        flag_ArticleA = other.flag_ArticleA;
        flag_ArticleAn = other.flag_ArticleAn;
        flag_Internal = other.flag_Internal;
        flag_Foliage = other.flag_Foliage;
        flag_PartialHue = other.flag_PartialHue;
        flag_NoHouse = other.flag_NoHouse;
        flag_Map = other.flag_Map;
        flag_Container = other.flag_Container;
        flag_Wearable = other.flag_Wearable;
        flag_LightSource = other.flag_LightSource;
        flag_Animation = other.flag_Animation;
        flag_NoDiagonal = other.flag_NoDiagonal;
        flag_Unknown2 = other.flag_Unknown2;
        flag_Armor = other.flag_Armor;
        flag_Roof = other.flag_Roof;
        flag_Door = other.flag_Door;
        flag_StairBack = other.flag_StairBack;
        flag_StairRight = other.flag_StairRight;

        flag_AlphaBlend = other.flag_AlphaBlend;
        flag_UseNewArt = other.flag_UseNewArt;
        flag_ArtUsed = other.flag_ArtUsed;
        flag_WindAffected = other.flag_WindAffected;
        flag_NoShadow = other.flag_NoShadow;
        flag_PixelBleed = other.flag_PixelBleed;
        flag_PlayAnimOnce = other.flag_PlayAnimOnce;
        flag_MultiMovable = other.flag_MultiMovable;

        // Copy all properties
        prop_surface = other.prop_surface;
        prop_foliage = other.prop_foliage;
        prop_noShadow = other.prop_noShadow;
        prop_artUsed = other.prop_artUsed;
        prop_wet = other.prop_wet;
        prop_impassable = other.prop_impassable;
        prop_bridge = other.prop_bridge;
        prop_wall = other.prop_wall;
        prop_roof = other.prop_roof;
        prop_transparent = other.prop_transparent;
        prop_translucent = other.prop_translucent;
        prop_damaging = other.prop_damaging;
        prop_window = other.prop_window;
        prop_noShoot = other.prop_noShoot;
        prop_articleA = other.prop_articleA;
        prop_articleAn = other.prop_articleAn;
        prop_articleThe = other.prop_articleThe;
        prop_generic = other.prop_generic;
        prop_map = other.prop_map;
        prop_container = other.prop_container;
        prop_wearable = other.prop_wearable;
        prop_lightSource = other.prop_lightSource;
        prop_animation = other.prop_animation;
        prop_noDiagonal = other.prop_noDiagonal;
        prop_armor = other.prop_armor;
        prop_door = other.prop_door;
        prop_stairBack = other.prop_stairBack;
        prop_stairRight = other.prop_stairRight;
        prop_alphaBlend = other.prop_alphaBlend;
        prop_useNewArt = other.prop_useNewArt;
        prop_pixelBleed = other.prop_pixelBleed;
        prop_playAnimOnce = other.prop_playAnimOnce;
        prop_multiMovable = other.prop_multiMovable;
        prop_windAffected = other.prop_windAffected;
        prop_hoverOver = other.prop_hoverOver;
        prop_partialHue = other.prop_partialHue;
        prop_weapon = other.prop_weapon;
        prop_background = other.prop_background;
        prop_noHouse = other.prop_noHouse;
        prop_unknown1 = other.prop_unknown1;
    }
}
