using UnityEngine;
using System;

/// <summary>
/// Configuration component for Building Piece rendering.
/// Attach this to any GameObject to store its render settings persistently.
/// Works with BuildingPieceRenderer to enable re-rendering with saved settings.
/// </summary>
public class BuildingPieceRenderConfig : MonoBehaviour
{
    [Header("Item Identity")]
    [Tooltip("Unique key for this item (used in filenames)")]
    public string itemKey = "Wall_Stone_01";

    [Tooltip("Item ID for tiledata registration (building pieces start at 20000)")]
    public int itemId = 20000;

    [Tooltip("Item type classification")]
    public string itemType = "BuildingPiece";

    [Tooltip("Human-readable description")]
    public string itemDescription = "";

    [Header("Building Piece Settings")]
    [Tooltip("Type of building piece")]
    public BuildingPieceType pieceType = BuildingPieceType.Wall;

    [Tooltip("Material type (Stone, Wood, Brick, etc.)")]
    public string materialType = "Stone";

    // Duplicated here because runtime scripts can't reference Editor scripts
    public enum BuildingPieceType
    {
        Wall,
        Floor,
        Roof,
        Stairs,
        Column,
        Arch,
        Fence
    }

    [Header("Multi-Angle Rendering")]
    [Tooltip("Render at multiple angles (object rotates, camera/lighting stays fixed)")]
    public bool renderMultipleAngles = true;
    public bool renderFront = true;
    public bool renderSide = true;
    public bool renderBack = false;
    public bool renderOtherSide = false;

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

    [Tooltip("Ambient intensity when using unlit rendering")]
    [Range(0f, 2f)]
    public float unlitAmbientIntensity = 1.0f;

    [Header("Slicing Configuration")]
    [Tooltip("How to slice the rendered sprite")]
    public SliceMode sliceMode = SliceMode.None;

    // Duplicated here because runtime scripts can't reference Editor scripts
    public enum SliceMode
    {
        None,
        Vertical,
        Horizontal,
        Grid
    }

    [Header("Sprite Offset")]
    [Tooltip("X offset for sprite positioning in-game")]
    public int offsetX = 0;

    [Tooltip("Y offset for sprite positioning in-game")]
    public int offsetY = 0;

    [Header("Tiledata Configuration")]
    public BuildingTiledataSettings tiledata = new BuildingTiledataSettings();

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
    /// Reset to default building piece settings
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
        renderMultipleAngles = true;
        renderFront = true;
        renderSide = true;
        renderBack = false;
        renderOtherSide = false;
        tiledata = new BuildingTiledataSettings();
    }
}

/// <summary>
/// Tiledata settings for building pieces
/// </summary>
[System.Serializable]
public class BuildingTiledataSettings
{
    [Header("Numeric Fields")]
    [Tooltip("Item weight in stones (0-255)")]
    [Range(0, 255)]
    public int weight = 255;  // Building pieces are heavy

    [Tooltip("Visual height for Z-ordering (0-255)")]
    [Range(0, 255)]
    public int height = 20;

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

    [Header("Core Flags (Bits 0-31) - Building Defaults")]
    public bool flag_Background = false;
    public bool flag_Weapon = false;
    public bool flag_Transparent = false;
    public bool flag_Translucent = false;
    public bool flag_Wall = true;         // BUILDING DEFAULT
    public bool flag_Damaging = false;
    public bool flag_Impassable = true;   // BUILDING DEFAULT
    public bool flag_Wet = false;
    public bool flag_Unknown1 = false;
    public bool flag_Surface = false;
    public bool flag_Bridge = false;
    public bool flag_Generic = false;
    public bool flag_Window = false;
    public bool flag_NoShoot = true;      // BUILDING DEFAULT
    public bool flag_ArticleA = false;
    public bool flag_ArticleAn = false;
    public bool flag_Internal = false;
    public bool flag_Foliage = false;     // Buildings are NOT foliage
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
    public bool flag_ArtUsed = true;
    public bool flag_WindAffected = false;
    public bool flag_NoShadow = false;
    public bool flag_PixelBleed = false;
    public bool flag_PlayAnimOnce = false;
    public bool flag_MultiMovable = false;

    [Header("Properties - Building Defaults")]
    public bool prop_surface = false;
    public bool prop_foliage = false;
    public bool prop_noShadow = false;
    public bool prop_artUsed = true;
    public bool prop_wet = false;
    public bool prop_impassable = true;
    public bool prop_bridge = false;
    public bool prop_wall = true;
    public bool prop_roof = false;
    public bool prop_transparent = false;
    public bool prop_translucent = false;
    public bool prop_damaging = false;
    public bool prop_window = false;
    public bool prop_noShoot = true;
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
    public bool prop_hoverOver = false;
    public bool prop_partialHue = false;
    public bool prop_weapon = false;
    public bool prop_background = false;
    public bool prop_noHouse = false;
    public bool prop_unknown1 = false;

    /// <summary>
    /// Reset to building piece defaults
    /// </summary>
    public void ResetToDefaults()
    {
        weight = 255;
        height = 20;
        lightIndex = 0;
        animID = 0;
        hue = 0;
        layer = 0;
        count = 1;

        // Building piece defaults
        flag_Wall = true;
        flag_Impassable = true;
        flag_NoShoot = true;
        flag_ArtUsed = true;
        flag_Foliage = false;

        prop_wall = true;
        prop_impassable = true;
        prop_noShoot = true;
        prop_artUsed = true;
        prop_foliage = false;

        // Reset everything else to false
        flag_Background = false;
        flag_Weapon = false;
        flag_Transparent = false;
        flag_Translucent = false;
        flag_Damaging = false;
        flag_Wet = false;
        flag_Unknown1 = false;
        flag_Surface = false;
        flag_Bridge = false;
        flag_Generic = false;
        flag_Window = false;
        flag_ArticleA = false;
        flag_ArticleAn = false;
        flag_Internal = false;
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
        flag_WindAffected = false;
        flag_NoShadow = false;
        flag_PixelBleed = false;
        flag_PlayAnimOnce = false;
        flag_MultiMovable = false;

        prop_surface = false;
        prop_noShadow = false;
        prop_wet = false;
        prop_bridge = false;
        prop_roof = false;
        prop_transparent = false;
        prop_translucent = false;
        prop_damaging = false;
        prop_window = false;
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
        prop_hoverOver = false;
        prop_partialHue = false;
        prop_weapon = false;
        prop_background = false;
        prop_noHouse = false;
        prop_unknown1 = false;
    }
}
