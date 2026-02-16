using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Static Item Renderer for Arena Teleport
/// Renders 3D models to 2D sprites with isometric camera view
/// Similar to StaticItemGenerator2.0.py but in Unity
/// Version: 2.0 - Added StaticItemRenderConfig component integration and Archive system
/// </summary>
public class StaticItemRenderer : EditorWindow
{
    // Configuration (editable in UI)
    private float targetPixelDensity = 25.6f; // pixels per world unit (maintains consistent density across all assets)
    private int targetChunkSize = 2; // size of each "chunky pixel" in final output (1 = no chunking, 2 = 2x2 blocks, etc.)
    private float cameraDistance = 15f;
    private float cameraRotationX = 45f; // X rotation (pitch) - tilts camera up/down
    private float cameraRotationY = 45f; // Y rotation (yaw) - rotates camera left/right
    private float cameraRotationZ = 0f;  // Z rotation (roll) - tilts camera sideways
    private float orthoSize = 20f;

    // Calculated render resolution (computed from orthoSize * targetPixelDensity)
    private int CalculatedRenderResolution
    {
        get { return Mathf.RoundToInt(orthoSize * 2 * targetPixelDensity); }
    }

    // Light configuration
    private float lightRotationX = 45f; // X rotation (pitch) - tilts light up/down
    // lightRotationY is now auto-calculated from cameraRotationY to always cast shadows to the northeast
    private float lightRotationZ = 0f;  // Z rotation (roll) - tilts light sideways
    private bool useUnlitRendering = true; // Use unlit/fullbright rendering (no directional lights)
    private float unlitAmbientIntensity = 1.0f; // Ambient intensity when unlit

    // Calculated light Y rotation - light from southwest to cast shadows northeast
    private float CalculatedLightRotationY
    {
        get { return cameraRotationY + 45f; }
    }

    // Paths (portable - automatically resolves to project root)
    private string outputBasePath = "";
    private string manifestPath = "";
    private string projectRoot = "";

    /// <summary>
    /// Gets the current output path - always outputs to Items/ folder.
    /// Building pieces and regular items share the same output location.
    /// </summary>
    private string CurrentOutputPath
    {
        get
        {
            return outputBasePath;
        }
    }

    /// <summary>
    /// Gets the full output directory for the current item.
    /// </summary>
    private string GetItemOutputDirectory(int id)
    {
        return Path.Combine(CurrentOutputPath, $"item_{id}");
    }

    /// <summary>
    /// Gets the relative path for manifest entries.
    /// </summary>
    private string GetManifestRelativePath(int id, string fileName)
    {
        return $"Art/Source/Items/item_{id}/{fileName}";
    }

    // UI
    private GameObject targetObject;
    private string itemKey = "PineTree_01";
    private int itemId = 100000;  // Default to start of static item range
    private string itemType = "StaticItem";
    private string itemDescription = "";

    // Auto ID assignment
    private bool autoAssignId = true;

    // Component integration
    private StaticItemRenderConfig currentConfig = null;
    private bool autoSyncWithComponent = true;

    // === TILEDATA CONFIGURATION ===
    private bool showTiledataConfig = false;

    // === TILEDATA NUMERIC FIELDS ===
    private int tiledata_weight = 1;      // Item weight in stones (0-255)
    private int tiledata_height = 0;      // Visual height for Z-ordering (0-255)
    private int tiledata_lightIndex = 0;  // Light texture ID from lights.caa (0-65535)
    private int tiledata_animID = 0;      // Animation ID from anim.caa (0-65535)
    private int tiledata_hue = 0;         // Color hue/tint (0-65535)
    private int tiledata_layer = 0;       // Equipment layer (0-255, 0=not wearable)
    private int tiledata_count = 1;       // Default stack count

    // Core Flags (Bits 0-31 - Original UO)
    private bool flag_Background = false;
    private bool flag_Weapon = false;
    private bool flag_Transparent = false;
    private bool flag_Translucent = false;
    private bool flag_Wall = false;
    private bool flag_Damaging = false;
    private bool flag_Impassable = false;
    private bool flag_Wet = false;
    private bool flag_Unknown1 = false;
    private bool flag_Surface = false;
    private bool flag_Bridge = false;
    private bool flag_Generic = false;
    private bool flag_Window = false;
    private bool flag_NoShoot = false;
    private bool flag_ArticleA = false;
    private bool flag_ArticleAn = false;
    private bool flag_Internal = false;
    private bool flag_Foliage = true; // STATIC ITEM DEFAULT (trees, etc.)
    private bool flag_PartialHue = false;
    private bool flag_NoHouse = false;
    private bool flag_Map = false;
    private bool flag_Container = false;
    private bool flag_Wearable = false;
    private bool flag_LightSource = false;
    private bool flag_Animation = false;
    private bool flag_NoDiagonal = false;
    private bool flag_Unknown2 = false;
    private bool flag_Armor = false;
    private bool flag_Roof = false;
    private bool flag_Door = false;
    private bool flag_StairBack = false;
    private bool flag_StairRight = false;

    // Extended Flags (Bits 32-40 - High Seas Era)
    private bool flag_AlphaBlend = false;
    private bool flag_UseNewArt = false;
    private bool flag_ArtUsed = true;
    private bool flag_WindAffected = false;
    private bool flag_NoShadow = false; // Static items usually cast shadows
    private bool flag_PixelBleed = false;
    private bool flag_PlayAnimOnce = false;
    private bool flag_MultiMovable = false;

    // All properties (from actual tiledata files)
    private bool prop_surface = false;
    private bool prop_foliage = true; // STATIC ITEM DEFAULT
    private bool prop_noShadow = false;
    private bool prop_artUsed = true;
    private bool prop_wet = false;
    private bool prop_impassable = false;
    private bool prop_bridge = false;
    private bool prop_wall = false;
    private bool prop_roof = false;
    private bool prop_transparent = false;
    private bool prop_translucent = false;
    private bool prop_damaging = false;
    private bool prop_window = false;
    private bool prop_noShoot = false;
    private bool prop_articleA = false;
    private bool prop_articleAn = false;
    private bool prop_articleThe = false;
    private bool prop_generic = false;
    private bool prop_map = false;
    private bool prop_container = false;
    private bool prop_wearable = false;
    private bool prop_lightSource = false;
    private bool prop_animation = false;
    private bool prop_noDiagonal = false;
    private bool prop_armor = false;
    private bool prop_door = false;
    private bool prop_stairBack = false;
    private bool prop_stairRight = false;
    private bool prop_alphaBlend = false;
    private bool prop_useNewArt = false;
    private bool prop_pixelBleed = false;
    private bool prop_playAnimOnce = false;
    private bool prop_multiMovable = false;
    private bool prop_windAffected = false;  // Animation affected by wind waves
    private bool prop_hoverOver = false;
    private bool prop_partialHue = false;
    private bool prop_weapon = false;
    private bool prop_background = false;
    private bool prop_noHouse = false;
    private bool prop_unknown1 = false;

    // Rendering components
    private Camera renderCamera;
    private Light renderLight;
    private RenderTexture renderTexture;

    // UI State
    private Vector2 scrollPosition;

    // Sprite offset configuration
    private int customOriginX = 0;
    private int customOriginY = 0;

    // Slicing configuration
    public enum SliceMode
    {
        None,       // No slicing - standard render
        Vertical,   // Slice into 32px-wide columns (for horizontal objects like walls)
        Horizontal, // Slice into 32px-tall rows (for tall objects like characters)
        Grid,       // Slice into 32x32 tiles (for large floor items)
        WallHorizontal  // Slice into BOTH 32px and 64px tall rows, full width (for 90° wall pieces)
    }

    private SliceMode sliceMode = SliceMode.None;
    private bool generateBlueprint = false; // Generate CentrED blueprint XML for sliced objects

    // Expected tile count for contiguous ID reservation
    // When slicing/multi-angle is enabled, set this to reserve enough consecutive IDs
    // Prevents conflicts when there are gaps in the ID space
    private int expectedTileCount = 1;
    private bool autoCalculateTileCount = true;
    private bool testModeIds = false; // Use 170000+ range for testing

    // Animation mode settings
    private bool isAnimated = false;
    private AnimationSettings.AnimationSourceType animSourceType = AnimationSettings.AnimationSourceType.TimeBased;
    private int animFrameCount = 8;
    private float animDuration = 2.0f;
    private float animStartDelay = 0f;
    private int animFrameInterval = 2;
    private AnimationSettings.FrameSequenceType animFrameSequence = AnimationSettings.FrameSequenceType.Sequential;

    // === BUILDING PIECE MODE ===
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

    private bool isBuildingPiece = false;
    private BuildingPieceType pieceType = BuildingPieceType.Wall;
    private string materialType = "Stone";

    // Multi-angle rendering (building pieces only)
    private bool renderMultipleAngles = true;
    private bool renderFront = true;
    private bool renderSide = true;
    private bool renderBack = false;
    private bool renderOtherSide = false;

    // Auto-scale for walls and stairs (building pieces only)
    // Scales objects so width/height aligns to 32px grid (one floor = 20 Z = 64 pixels @ Z_SCREEN_FACTOR=3.2)
    // Uses non-uniform scaling to hit exact target dimensions
    private bool autoScaleWalls = false;
    private WallScaleMode wallScaleMode = WallScaleMode.SingleTile;
    private bool cropWallEdges = false;      // Intelligent crop: only semi-transparent edges
    private int wallEdgeCropPixels = 2;      // Max pixels to analyze for intelligent crop
    private bool fixedEdgeCrop = false;      // Fixed crop: always crop exact amount from both edges
    private int fixedEdgeCropPixels = 2;     // Pixels to always crop from each edge
    private bool generateUnderStairsWalls = false; // Generate 32x14 wall pieces for under-stairs
    private Vector3 computedAutoScale = Vector3.one;

    // Wall scaling modes
    public enum WallScaleMode
    {
        SingleTile,           // Scale entire wall to exactly 32x64 pixels
        SliceToGrid,          // Scale width to nearest 32px multiple, slice into 32-wide columns, crop height to 64px
        SliceToGridFullHeight // Scale width to nearest 32px multiple, slice into 32-wide columns, keep full height
    }

    // Building dimension constants (classic Z feel: 20 Z per floor, 64 pixels @ Z_SCREEN_FACTOR=3.2)
    private const int FLOOR_HEIGHT_Z = 20;      // One floor = 20 Z units = 64 pixels
    private const int STAIR_STEP_HEIGHT_Z = 5;  // Each stair step = 5 Z units
    private const int STAIR_STEPS_PER_FLOOR = 4; // 4 steps × 5 Z = 20 Z per floor
    private const int STAIR_TILEDATA_HEIGHT = 5; // TileData height for stairs = 5 Z
    private const float MAX_HEIGHT_UNITS = 20.0f; // Must match ObjectHeightMap.shader _MaxHeight

    /// <summary>
    /// Compute TileData height (game Z units) from the 3D model's Y-axis bounding box.
    /// Uses pixelDensity / Z_SCREEN_FACTOR to convert Unity Y units to game Z.
    /// 1 Unity Y unit = ~8 game Z (pixelDensity 25.6 / Z_SCREEN_FACTOR 3.2).
    /// </summary>
    int ComputeGameZHeight(GameObject obj)
    {
        var renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 0;

        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (var r in renderers)
        {
            if (!r.gameObject.activeInHierarchy || !r.enabled) continue;
            minY = Mathf.Min(minY, r.bounds.min.y);
            maxY = Mathf.Max(maxY, r.bounds.max.y);
        }

        if (minY >= maxY) return 0;

        float unityHeight = maxY - minY;
        // 1 Unity Y unit ≈ 8 game Z (pixelDensity 25.6 / Z_SCREEN_FACTOR 3.2)
        int gameZ = Mathf.RoundToInt(unityHeight * 8.0f);
        return Mathf.Clamp(gameZ, 0, 255);
    }

    // Padding modes for edge slices - controls where content is positioned
    enum PadMode
    {
        Right,      // Pad on right side (content aligned left)
        Left,       // Pad on left side (content aligned right)
        Top,        // Pad on top (content aligned bottom)
        Bottom,     // Pad on bottom (content aligned top)
        RightTop,   // Pad on right and top (content at bottom-left)
        LeftTop,    // Pad on left and top (content at bottom-right)
        RightBottom,// Pad on right and bottom (content at top-left)
        LeftBottom  // Pad on left and bottom (content at top-right)
    }

    /// <summary>
    /// Combines a horizontal pad mode (Left/Right) with a vertical pad mode (Top/Bottom)
    /// into a corner pad mode. If vertical mode is just Top with no actual padding needed,
    /// returns the horizontal mode alone.
    /// </summary>
    PadMode GetCombinedPadMode(PadMode horizontal, PadMode vertical)
    {
        // If no vertical padding needed (using Top as default), just return horizontal
        if (vertical == PadMode.Top && horizontal == PadMode.Right) return PadMode.RightTop;
        if (vertical == PadMode.Top && horizontal == PadMode.Left) return PadMode.LeftTop;
        if (vertical == PadMode.Bottom && horizontal == PadMode.Right) return PadMode.RightBottom;
        if (vertical == PadMode.Bottom && horizontal == PadMode.Left) return PadMode.LeftBottom;

        // Fallback
        return horizontal;
    }

    // Data structure for individual slices
    class SliceData
    {
        public Texture2D texture;
        public string nameSuffix;  // e.g., "_0", "_1", "_2"
        public int sliceIndex;
    }

    /// <summary>
    /// Tracks data for a single tile in a CentrED blueprint
    /// </summary>
    class BlueprintTileData
    {
        public int itemId;          // The static item ID (100000+)
        public string itemName;     // The item key/name
        public short x;             // X offset in tiles (from origin)
        public short y;             // Y offset in tiles (from origin)
        public short z;             // Z offset (usually 0)
    }

    [MenuItem("Arena Teleport/Static Item Renderer")]
    public static void ShowWindow()
    {
        GetWindow<StaticItemRenderer>("Static Item Renderer");
    }

    void OnEnable()
    {
        // Initialize portable paths when window opens - ALWAYS recalculate to ensure correct paths
        projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        outputBasePath = Path.Combine(projectRoot, "Art", "Source", "Items");
        manifestPath = Path.Combine(projectRoot, "Art", "Source", "_Registry", "MANIFEST.json");

        Debug.Log($"[StaticItemRenderer] === PATH CONFIGURATION ===");
        Debug.Log($"[StaticItemRenderer] Unity Assets Path: {Application.dataPath}");
        Debug.Log($"[StaticItemRenderer] Project Root: {projectRoot}");
        Debug.Log($"[StaticItemRenderer] Output Path: {outputBasePath}");
        Debug.Log($"[StaticItemRenderer] Output Path Exists: {Directory.Exists(outputBasePath)}");
        Debug.Log($"[StaticItemRenderer] Manifest Path: {manifestPath}");
        Debug.Log($"[StaticItemRenderer] Manifest Exists: {File.Exists(manifestPath)}");
        Debug.Log($"[StaticItemRenderer] ================================");

        // Subscribe to selection change
        Selection.selectionChanged += OnSelectionChanged;
    }

    void OnDisable()
    {
        // Unsubscribe from selection change
        Selection.selectionChanged -= OnSelectionChanged;
    }

    void OnSelectionChanged()
    {
        // Auto-detect config component on selected object
        if (Selection.activeGameObject != null)
        {
            var config = Selection.activeGameObject.GetComponent<StaticItemRenderConfig>();
            if (config != null && autoSyncWithComponent)
            {
                targetObject = Selection.activeGameObject;
                LoadFromComponent(config);
                Repaint();
            }
        }
    }

    /// <summary>
    /// Load all settings from a StaticItemRenderConfig component
    /// </summary>
    void LoadFromComponent(StaticItemRenderConfig config)
    {
        if (config == null) return;

        currentConfig = config;

        // Identity
        itemKey = config.itemKey;
        itemId = config.itemId;
        itemType = config.itemType;
        itemDescription = config.itemDescription;

        // Render settings
        targetPixelDensity = config.pixelDensity;
        targetChunkSize = config.chunkSize;
        cameraDistance = config.cameraDistance;
        cameraRotationX = config.cameraRotation.x;
        cameraRotationY = config.cameraRotation.y;
        cameraRotationZ = config.cameraRotation.z;
        orthoSize = config.orthoSize;

        // Lighting (Y is auto-calculated from camera Y, so only load X and Z)
        useUnlitRendering = config.useUnlitRendering;
        lightRotationX = config.lightRotationX;
        lightRotationZ = config.lightRotationZ;
        unlitAmbientIntensity = config.unlitAmbientIntensity;

        // Slicing
        sliceMode = (SliceMode)config.sliceMode;
        expectedTileCount = config.expectedTileCount;
        autoCalculateTileCount = config.autoCalculateTileCount;

        // Offset
        customOriginX = config.offsetX;
        customOriginY = config.offsetY;

        // Tiledata
        LoadTiledataFromConfig(config.tiledata);

        // Animation mode
        isAnimated = config.isAnimated;
        animSourceType = config.animationSettings.sourceType;
        animFrameCount = config.animationSettings.frameCount;
        animDuration = config.animationSettings.animationDuration;
        animStartDelay = config.animationSettings.startDelay;
        animFrameInterval = config.animationSettings.frameInterval;
        animFrameSequence = config.animationSettings.frameSequence;

        // Building piece mode
        isBuildingPiece = config.isBuildingPiece;
        renderMultipleAngles = config.renderMultipleAngles;
        autoScaleWalls = config.autoScaleWalls;
        wallScaleMode = (WallScaleMode)config.wallScaleMode;
        cropWallEdges = config.cropWallEdges;
        wallEdgeCropPixels = config.wallEdgeCropPixels;
        fixedEdgeCrop = config.fixedEdgeCrop;
        fixedEdgeCropPixels = config.fixedEdgeCropPixels;
        generateUnderStairsWalls = config.generateUnderStairsWalls;
        computedAutoScale = config.computedAutoScale;

        Debug.Log($"[StaticItemRenderer] Loaded settings from component: {config.gameObject.name}");
    }

    /// <summary>
    /// Save all current settings to the component
    /// </summary>
    void SaveToComponent(StaticItemRenderConfig config)
    {
        if (config == null) return;

        Undo.RecordObject(config, "Update Static Item Config");

        // Identity
        config.itemKey = itemKey;
        config.itemId = itemId;
        config.itemType = itemType;
        config.itemDescription = itemDescription;

        // Render settings
        config.pixelDensity = targetPixelDensity;
        config.chunkSize = targetChunkSize;
        config.cameraDistance = cameraDistance;
        config.cameraRotation = new Vector3(cameraRotationX, cameraRotationY, cameraRotationZ);
        config.orthoSize = orthoSize;

        // Lighting (Y is auto-calculated from camera Y, so only save X and Z)
        config.useUnlitRendering = useUnlitRendering;
        config.lightRotationX = lightRotationX;
        config.lightRotationZ = lightRotationZ;
        config.unlitAmbientIntensity = unlitAmbientIntensity;

        // Slicing
        config.sliceMode = (StaticItemRenderConfig.SliceMode)sliceMode;
        config.expectedTileCount = expectedTileCount;
        config.autoCalculateTileCount = autoCalculateTileCount;

        // Offset
        config.offsetX = customOriginX;
        config.offsetY = customOriginY;

        // Tiledata
        SaveTiledataToConfig(config.tiledata);

        // Animation mode
        config.isAnimated = isAnimated;
        config.animationSettings.sourceType = animSourceType;
        config.animationSettings.frameCount = animFrameCount;
        config.animationSettings.animationDuration = animDuration;
        config.animationSettings.startDelay = animStartDelay;
        config.animationSettings.frameInterval = animFrameInterval;
        config.animationSettings.frameSequence = animFrameSequence;

        // Building piece mode
        config.isBuildingPiece = isBuildingPiece;
        config.renderMultipleAngles = renderMultipleAngles;
        config.autoScaleWalls = autoScaleWalls;
        config.wallScaleMode = (StaticItemRenderConfig.WallScaleMode)wallScaleMode;
        config.cropWallEdges = cropWallEdges;
        config.wallEdgeCropPixels = wallEdgeCropPixels;
        config.fixedEdgeCrop = fixedEdgeCrop;
        config.fixedEdgeCropPixels = fixedEdgeCropPixels;
        config.generateUnderStairsWalls = generateUnderStairsWalls;
        config.computedAutoScale = computedAutoScale;

        EditorUtility.SetDirty(config);

        Debug.Log($"[StaticItemRenderer] Saved settings to component: {config.gameObject.name}");
    }

    /// <summary>
    /// Load tiledata settings from config
    /// </summary>
    void LoadTiledataFromConfig(TiledataSettings td)
    {
        // Numeric
        tiledata_weight = td.weight;
        tiledata_height = td.height;
        tiledata_lightIndex = td.lightIndex;
        tiledata_animID = td.animID;
        tiledata_hue = td.hue;
        tiledata_layer = td.layer;
        tiledata_count = td.count;

        // Core flags
        flag_Background = td.flag_Background;
        flag_Weapon = td.flag_Weapon;
        flag_Transparent = td.flag_Transparent;
        flag_Translucent = td.flag_Translucent;
        flag_Wall = td.flag_Wall;
        flag_Damaging = td.flag_Damaging;
        flag_Impassable = td.flag_Impassable;
        flag_Wet = td.flag_Wet;
        flag_Unknown1 = td.flag_Unknown1;
        flag_Surface = td.flag_Surface;
        flag_Bridge = td.flag_Bridge;
        flag_Generic = td.flag_Generic;
        flag_Window = td.flag_Window;
        flag_NoShoot = td.flag_NoShoot;
        flag_ArticleA = td.flag_ArticleA;
        flag_ArticleAn = td.flag_ArticleAn;
        flag_Internal = td.flag_Internal;
        flag_Foliage = td.flag_Foliage;
        flag_PartialHue = td.flag_PartialHue;
        flag_NoHouse = td.flag_NoHouse;
        flag_Map = td.flag_Map;
        flag_Container = td.flag_Container;
        flag_Wearable = td.flag_Wearable;
        flag_LightSource = td.flag_LightSource;
        flag_Animation = td.flag_Animation;
        flag_NoDiagonal = td.flag_NoDiagonal;
        flag_Unknown2 = td.flag_Unknown2;
        flag_Armor = td.flag_Armor;
        flag_Roof = td.flag_Roof;
        flag_Door = td.flag_Door;
        flag_StairBack = td.flag_StairBack;
        flag_StairRight = td.flag_StairRight;

        // Extended flags
        flag_AlphaBlend = td.flag_AlphaBlend;
        flag_UseNewArt = td.flag_UseNewArt;
        flag_ArtUsed = td.flag_ArtUsed;
        flag_WindAffected = td.flag_WindAffected;
        flag_NoShadow = td.flag_NoShadow;
        flag_PixelBleed = td.flag_PixelBleed;
        flag_PlayAnimOnce = td.flag_PlayAnimOnce;
        flag_MultiMovable = td.flag_MultiMovable;

        // Properties
        prop_surface = td.prop_surface;
        prop_foliage = td.prop_foliage;
        prop_noShadow = td.prop_noShadow;
        prop_artUsed = td.prop_artUsed;
        prop_wet = td.prop_wet;
        prop_impassable = td.prop_impassable;
        prop_bridge = td.prop_bridge;
        prop_wall = td.prop_wall;
        prop_roof = td.prop_roof;
        prop_transparent = td.prop_transparent;
        prop_translucent = td.prop_translucent;
        prop_damaging = td.prop_damaging;
        prop_window = td.prop_window;
        prop_noShoot = td.prop_noShoot;
        prop_articleA = td.prop_articleA;
        prop_articleAn = td.prop_articleAn;
        prop_articleThe = td.prop_articleThe;
        prop_generic = td.prop_generic;
        prop_map = td.prop_map;
        prop_container = td.prop_container;
        prop_wearable = td.prop_wearable;
        prop_lightSource = td.prop_lightSource;
        prop_animation = td.prop_animation;
        prop_noDiagonal = td.prop_noDiagonal;
        prop_armor = td.prop_armor;
        prop_door = td.prop_door;
        prop_stairBack = td.prop_stairBack;
        prop_stairRight = td.prop_stairRight;
        prop_alphaBlend = td.prop_alphaBlend;
        prop_useNewArt = td.prop_useNewArt;
        prop_pixelBleed = td.prop_pixelBleed;
        prop_playAnimOnce = td.prop_playAnimOnce;
        prop_multiMovable = td.prop_multiMovable;
        prop_windAffected = td.prop_windAffected;
        prop_hoverOver = td.prop_hoverOver;
        prop_partialHue = td.prop_partialHue;
        prop_weapon = td.prop_weapon;
        prop_background = td.prop_background;
        prop_noHouse = td.prop_noHouse;
        prop_unknown1 = td.prop_unknown1;
    }

    /// <summary>
    /// Save tiledata settings to config
    /// </summary>
    void SaveTiledataToConfig(TiledataSettings td)
    {
        // Numeric
        td.weight = tiledata_weight;
        td.height = tiledata_height;
        td.lightIndex = tiledata_lightIndex;
        td.animID = tiledata_animID;
        td.hue = tiledata_hue;
        td.layer = tiledata_layer;
        td.count = tiledata_count;

        // Core flags
        td.flag_Background = flag_Background;
        td.flag_Weapon = flag_Weapon;
        td.flag_Transparent = flag_Transparent;
        td.flag_Translucent = flag_Translucent;
        td.flag_Wall = flag_Wall;
        td.flag_Damaging = flag_Damaging;
        td.flag_Impassable = flag_Impassable;
        td.flag_Wet = flag_Wet;
        td.flag_Unknown1 = flag_Unknown1;
        td.flag_Surface = flag_Surface;
        td.flag_Bridge = flag_Bridge;
        td.flag_Generic = flag_Generic;
        td.flag_Window = flag_Window;
        td.flag_NoShoot = flag_NoShoot;
        td.flag_ArticleA = flag_ArticleA;
        td.flag_ArticleAn = flag_ArticleAn;
        td.flag_Internal = flag_Internal;
        td.flag_Foliage = flag_Foliage;
        td.flag_PartialHue = flag_PartialHue;
        td.flag_NoHouse = flag_NoHouse;
        td.flag_Map = flag_Map;
        td.flag_Container = flag_Container;
        td.flag_Wearable = flag_Wearable;
        td.flag_LightSource = flag_LightSource;
        td.flag_Animation = flag_Animation;
        td.flag_NoDiagonal = flag_NoDiagonal;
        td.flag_Unknown2 = flag_Unknown2;
        td.flag_Armor = flag_Armor;
        td.flag_Roof = flag_Roof;
        td.flag_Door = flag_Door;
        td.flag_StairBack = flag_StairBack;
        td.flag_StairRight = flag_StairRight;

        // Extended flags
        td.flag_AlphaBlend = flag_AlphaBlend;
        td.flag_UseNewArt = flag_UseNewArt;
        td.flag_ArtUsed = flag_ArtUsed;
        td.flag_WindAffected = flag_WindAffected;
        td.flag_NoShadow = flag_NoShadow;
        td.flag_PixelBleed = flag_PixelBleed;
        td.flag_PlayAnimOnce = flag_PlayAnimOnce;
        td.flag_MultiMovable = flag_MultiMovable;

        // Properties
        td.prop_surface = prop_surface;
        td.prop_foliage = prop_foliage;
        td.prop_noShadow = prop_noShadow;
        td.prop_artUsed = prop_artUsed;
        td.prop_wet = prop_wet;
        td.prop_impassable = prop_impassable;
        td.prop_bridge = prop_bridge;
        td.prop_wall = prop_wall;
        td.prop_roof = prop_roof;
        td.prop_transparent = prop_transparent;
        td.prop_translucent = prop_translucent;
        td.prop_damaging = prop_damaging;
        td.prop_window = prop_window;
        td.prop_noShoot = prop_noShoot;
        td.prop_articleA = prop_articleA;
        td.prop_articleAn = prop_articleAn;
        td.prop_articleThe = prop_articleThe;
        td.prop_generic = prop_generic;
        td.prop_map = prop_map;
        td.prop_container = prop_container;
        td.prop_wearable = prop_wearable;
        td.prop_lightSource = prop_lightSource;
        td.prop_animation = prop_animation;
        td.prop_noDiagonal = prop_noDiagonal;
        td.prop_armor = prop_armor;
        td.prop_door = prop_door;
        td.prop_stairBack = prop_stairBack;
        td.prop_stairRight = prop_stairRight;
        td.prop_alphaBlend = prop_alphaBlend;
        td.prop_useNewArt = prop_useNewArt;
        td.prop_pixelBleed = prop_pixelBleed;
        td.prop_playAnimOnce = prop_playAnimOnce;
        td.prop_multiMovable = prop_multiMovable;
        td.prop_windAffected = prop_windAffected;
        td.prop_hoverOver = prop_hoverOver;
        td.prop_partialHue = prop_partialHue;
        td.prop_weapon = prop_weapon;
        td.prop_background = prop_background;
        td.prop_noHouse = prop_noHouse;
        td.prop_unknown1 = prop_unknown1;
    }

    /// <summary>
    /// Create or get the StaticItemArchive folder structure in the scene
    /// </summary>
    void EnsureArchiveStructure()
    {
        // Find or create StaticItemArchive root
        GameObject archiveRoot = GameObject.Find("StaticItemArchive");
        if (archiveRoot == null)
        {
            archiveRoot = new GameObject("StaticItemArchive");
            Undo.RegisterCreatedObjectUndo(archiveRoot, "Create Static Item Archive");
            Debug.Log("[StaticItemRenderer] Created StaticItemArchive root");
        }

        // Find or create Pending folder
        Transform pendingFolder = archiveRoot.transform.Find("Pending");
        if (pendingFolder == null)
        {
            GameObject pending = new GameObject("Pending");
            pending.transform.SetParent(archiveRoot.transform);
            Undo.RegisterCreatedObjectUndo(pending, "Create Pending Folder");
            Debug.Log("[StaticItemRenderer] Created Pending folder");
        }

        // Find or create Rendered folder
        Transform renderedFolder = archiveRoot.transform.Find("Rendered");
        if (renderedFolder == null)
        {
            GameObject rendered = new GameObject("Rendered");
            rendered.transform.SetParent(archiveRoot.transform);
            Undo.RegisterCreatedObjectUndo(rendered, "Create Rendered Folder");
            Debug.Log("[StaticItemRenderer] Created Rendered folder");
        }
    }

    /// <summary>
    /// Move an object to the Rendered archive folder
    /// </summary>
    void MoveToRenderedArchive(GameObject obj)
    {
        EnsureArchiveStructure();

        GameObject archiveRoot = GameObject.Find("StaticItemArchive");
        Transform renderedFolder = archiveRoot.transform.Find("Rendered");

        if (renderedFolder != null && obj.transform.parent != renderedFolder)
        {
            Undo.SetTransformParent(obj.transform, renderedFolder, "Move to Rendered Archive");
            Debug.Log($"[StaticItemRenderer] Moved {obj.name} to Rendered archive");
        }
    }

    /// <summary>
    /// Add StaticItemRenderConfig component to an object if it doesn't have one.
    /// Also unpacks prefabs completely before adding the component.
    /// </summary>
    StaticItemRenderConfig EnsureConfigComponent(GameObject obj)
    {
        if (obj == null) return null;

        // Unpack prefab completely if it's a prefab instance
        if (PrefabUtility.IsPartOfAnyPrefab(obj))
        {
            // Get the root of the prefab instance
            GameObject prefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(obj);
            if (prefabRoot != null)
            {
                Undo.RegisterFullObjectHierarchyUndo(prefabRoot, "Unpack Prefab");
                PrefabUtility.UnpackPrefabInstance(prefabRoot, PrefabUnpackMode.Completely, InteractionMode.UserAction);
                Debug.Log($"[StaticItemRenderer] Unpacked prefab: {prefabRoot.name}");
            }
        }

        var config = obj.GetComponent<StaticItemRenderConfig>();
        if (config == null)
        {
            config = Undo.AddComponent<StaticItemRenderConfig>(obj);
            config.itemKey = obj.name;
            Debug.Log($"[StaticItemRenderer] Added StaticItemRenderConfig to {obj.name}");
        }

        return config;
    }

    void OnGUI()
    {
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        GUILayout.Label("Static Item & Building Piece Renderer v2.1", EditorStyles.boldLabel);
        GUILayout.Label(isBuildingPiece ? "Mode: Building Piece" : "Mode: Static Item", EditorStyles.miniLabel);
        GUILayout.Space(5);

        // === COMPONENT INTEGRATION SECTION ===
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("Component Integration", EditorStyles.boldLabel);

        // Check if target has config component
        bool hasConfig = targetObject != null && targetObject.GetComponent<StaticItemRenderConfig>() != null;
        string configStatus = hasConfig ? "Config component attached" : "No config component";
        EditorGUILayout.LabelField("Status:", configStatus);

        autoSyncWithComponent = EditorGUILayout.Toggle("Auto-sync with Component", autoSyncWithComponent);

        EditorGUILayout.BeginHorizontal();

        // Add Config Component button
        GUI.enabled = targetObject != null && !hasConfig;
        if (GUILayout.Button("Add Config Component", GUILayout.Height(25)))
        {
            var config = EnsureConfigComponent(targetObject);
            SaveToComponent(config);
            currentConfig = config;

            // Auto-create shadow mask if object has meshes and doesn't already have one
            var existingMasks = targetObject.GetComponentsInChildren<SpriteGeneration.Rendering.ShadowMaskMesh>(true);
            if (existingMasks.Length == 0)
            {
                var meshFilters = targetObject.GetComponentsInChildren<MeshFilter>();
                if (meshFilters.Length > 0)
                {
                    SpriteGeneration.Rendering.ShadowMaskGenerator.CreateFromClippedMesh(targetObject, 0.10f);
                    Debug.Log("[StaticItemRenderer] Auto-created shadow mask for new config component");
                }
            }
        }
        GUI.enabled = true;

        // Load from Component button
        GUI.enabled = hasConfig;
        if (GUILayout.Button("Load from Component", GUILayout.Height(25)))
        {
            LoadFromComponent(targetObject.GetComponent<StaticItemRenderConfig>());
        }

        // Save to Component button
        if (GUILayout.Button("Save to Component", GUILayout.Height(25)))
        {
            SaveToComponent(targetObject.GetComponent<StaticItemRenderConfig>());
        }
        GUI.enabled = true;

        EditorGUILayout.EndHorizontal();

        // Archive management
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Create Archive Structure", GUILayout.Height(25)))
        {
            EnsureArchiveStructure();
        }

        GUI.enabled = targetObject != null;
        if (GUILayout.Button("Move to Rendered Archive", GUILayout.Height(25)))
        {
            MoveToRenderedArchive(targetObject);
        }
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();

        GUILayout.Space(10);

        GUILayout.Label("Settings", EditorStyles.boldLabel);

        // Show output path (read-only display with existence check)
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Output Path:", GUILayout.Width(150));
        GUI.enabled = false;
        string displayPath = CurrentOutputPath;
        EditorGUILayout.TextField(displayPath);
        GUI.enabled = true;
        if (Directory.Exists(displayPath))
        {
            EditorGUILayout.LabelField("OK", GUILayout.Width(30));
        }
        else
        {
            EditorGUILayout.LabelField("MISSING", GUILayout.Width(60));
        }
        EditorGUILayout.EndHorizontal();

        // Show manifest path (read-only display with existence check)
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Manifest Path:", GUILayout.Width(150));
        GUI.enabled = false;
        EditorGUILayout.TextField(manifestPath);
        GUI.enabled = true;
        if (File.Exists(manifestPath))
        {
            EditorGUILayout.LabelField("OK", GUILayout.Width(30));
        }
        else
        {
            EditorGUILayout.LabelField("MISSING", GUILayout.Width(60));
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "Paths are automatically calculated relative to the project root.\n" +
            "This ensures portability across different machines and user accounts.",
            MessageType.Info
        );

        GUILayout.Space(10);

        GUILayout.Label("Render Target", EditorStyles.boldLabel);
        targetObject = (GameObject)EditorGUILayout.ObjectField("Object to Render:", targetObject, typeof(GameObject), true);
        itemKey = EditorGUILayout.TextField("Item Key:", itemKey);

        // Item ID with auto-assign option
        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginDisabledGroup(autoAssignId);
        itemId = EditorGUILayout.IntField("Item ID:", itemId);
        EditorGUI.EndDisabledGroup();
        autoAssignId = EditorGUILayout.ToggleLeft("Auto", autoAssignId, GUILayout.Width(50));
        EditorGUILayout.EndHorizontal();

        // Show valid range info
        EditorGUILayout.LabelField("", $"Valid range: {SpriteGeneration.Editor.IdAutoAllocator.STATIC_ITEM_START:N0} - {SpriteGeneration.Editor.IdAutoAllocator.STATIC_ITEM_END:N0}", EditorStyles.miniLabel);

        // Validate ID and show warning if needed
        if (!autoAssignId)
        {
            var (isValid, warning) = SpriteGeneration.Editor.IdAutoAllocator.ValidateStaticItemId(itemId);
            if (!isValid && !string.IsNullOrEmpty(warning))
            {
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
            }
        }

        itemType = EditorGUILayout.TextField("Item Type:", itemType);
        itemDescription = EditorGUILayout.TextField("Description:", itemDescription);
        if (string.IsNullOrEmpty(itemDescription))
        {
            itemDescription = $"Static item: {itemKey}";
        }
        GUILayout.Space(10);

        // === SHADOW MASK ===
        GUILayout.Label("Shadow Mask", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Shadow masks define which parts of an object cast point light shadows.\n" +
            "Click 'Create Shadow Mask' to clip the bottom portion of the mesh as a shadow caster.\n" +
            "Objects without a shadow mask will not cast point light shadows.",
            MessageType.Info);

        if (targetObject != null)
        {
            var existingMasks = targetObject.GetComponentsInChildren<SpriteGeneration.Rendering.ShadowMaskMesh>(true);
            if (existingMasks.Length > 0)
            {
                EditorGUILayout.LabelField($"Shadow masks: {existingMasks.Length}", EditorStyles.miniLabel);
                foreach (var mask in existingMasks)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.ObjectField(mask.gameObject, typeof(GameObject), true);
                    mask.isActive = EditorGUILayout.ToggleLeft("Active", mask.isActive, GUILayout.Width(60));
                    mask.clipPercent = EditorGUILayout.Slider(mask.clipPercent, 0.01f, 1.0f);
                    if (GUILayout.Button("X", GUILayout.Width(22)))
                    {
                        DestroyImmediate(mask.gameObject);
                        GUIUtility.ExitGUI();
                    }
                    EditorGUILayout.EndHorizontal();
                }

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Regenerate All Shadow Masks", GUILayout.Height(22)))
                {
                    float clip = existingMasks.Length > 0 ? existingMasks[0].clipPercent : 0.10f;
                    foreach (var mask in existingMasks)
                        DestroyImmediate(mask.gameObject);
                    SpriteGeneration.Rendering.ShadowMaskGenerator.CreateFromClippedMesh(targetObject, clip);
                }
                if (GUILayout.Button("Remove All", GUILayout.Height(22)))
                {
                    foreach (var mask in existingMasks)
                        DestroyImmediate(mask.gameObject);
                    GUIUtility.ExitGUI();
                }
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                if (GUILayout.Button("Create Shadow Mask", GUILayout.Height(25)))
                {
                    SpriteGeneration.Rendering.ShadowMaskGenerator.CreateFromClippedMesh(targetObject, 0.10f);
                }
            }
        }
        else
        {
            EditorGUI.BeginDisabledGroup(true);
            GUILayout.Button("Create Shadow Mask (select object first)", GUILayout.Height(25));
            EditorGUI.EndDisabledGroup();
        }

        GUILayout.Space(10);

        // === SLICING CONFIGURATION ===
        GUILayout.Label("Slicing Configuration", EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "Slice Mode:\n" +
            "• None: Standard rendering (no slicing)\n" +
            "• Vertical: Slice into 32px-wide columns (for walls, fences)\n" +
            "• Horizontal: Slice into 32px-tall rows (for tall objects)\n" +
            "• Grid: Slice into 32x32 tiles (for large floor items)",
            MessageType.Info
        );

        sliceMode = (SliceMode)EditorGUILayout.EnumPopup("Slice Mode:", sliceMode);

        if (sliceMode != SliceMode.None)
        {
            EditorGUILayout.HelpBox(
                $"Slicing will create multiple items with sequential IDs starting at {itemId}.\n" +
                $"Each slice will be named: {itemKey}_0, {itemKey}_1, etc.\n" +
                "Edge slices smaller than 32px will be padded with transparency.",
                MessageType.Warning
            );

            // Blueprint generation option
            generateBlueprint = EditorGUILayout.Toggle("Generate CentrED Blueprint", generateBlueprint);
            if (generateBlueprint)
            {
                EditorGUILayout.HelpBox(
                    "Will generate an XML blueprint file for CentrED that combines all slices.\n" +
                    "Blueprint is saved to: Art/Source/Blueprints/{itemKey}.xml",
                    MessageType.Info
                );
            }
        }
        GUILayout.Space(10);

        // === SPRITE OFFSET CONFIGURATION ===
        GUILayout.Label("Sprite Offset Configuration", EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "Set sprite offset values for positioning in-game.\n" +
            "These values will be written to the JSON metadata.\n" +
            "Leave at 0,0 to configure manually after generation.",
            MessageType.Info
        );

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Offset X:", GUILayout.Width(70));
        customOriginX = EditorGUILayout.IntField(customOriginX, GUILayout.Width(80));
        EditorGUILayout.LabelField("pixels", GUILayout.Width(50));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Offset Y:", GUILayout.Width(70));
        customOriginY = EditorGUILayout.IntField(customOriginY, GUILayout.Width(80));
        EditorGUILayout.LabelField("pixels", GUILayout.Width(50));
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(10);

        // === TILEDATA CONFIGURATION ===
        showTiledataConfig = EditorGUILayout.Foldout(showTiledataConfig, "Tiledata Flags & Properties Configuration", true, EditorStyles.foldoutHeader);
        if (showTiledataConfig)
        {
            EditorGUILayout.HelpBox("Configure flags and properties for JSON export.\nStatic items typically use: Foliage, ArtUsed", MessageType.Info);

            GUILayout.Space(5);
            if (GUILayout.Button("Reset to Static Item Defaults"))
            {
                ResetToStaticItemDefaults();
            }
            GUILayout.Space(5);

            // === NUMERIC TILEDATA FIELDS ===
            GUILayout.Label("Tiledata Numeric Fields", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "These fields are written to tiledata.caa and control gameplay behavior.\n" +
                "Leave at defaults unless you need specific functionality.",
                MessageType.Info
            );

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Weight (stones):", GUILayout.Width(120));
            tiledata_weight = EditorGUILayout.IntSlider(tiledata_weight, 0, 255);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Height (Z):", GUILayout.Width(120));
            int autoHeight = targetObject != null ? ComputeGameZHeight(targetObject) : 0;
            if (autoHeight > 0 && tiledata_height == 0) tiledata_height = autoHeight;
            EditorGUILayout.LabelField($"(auto: {autoHeight})", EditorStyles.miniLabel, GUILayout.Width(80));
            tiledata_height = EditorGUILayout.IntSlider(tiledata_height, 0, 255);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Light Index:", GUILayout.Width(120));
            tiledata_lightIndex = EditorGUILayout.IntSlider(tiledata_lightIndex, 0, 100);
            EditorGUILayout.LabelField($"(0 = no light)", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Animation ID:", GUILayout.Width(120));
            tiledata_animID = EditorGUILayout.IntField(tiledata_animID);
            EditorGUILayout.LabelField($"(0 = no animation)", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Hue/Tint:", GUILayout.Width(120));
            tiledata_hue = EditorGUILayout.IntField(tiledata_hue);
            EditorGUILayout.LabelField($"(0 = no hue)", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Layer (wearable):", GUILayout.Width(120));
            tiledata_layer = EditorGUILayout.IntSlider(tiledata_layer, 0, 255);
            EditorGUILayout.LabelField($"(0 = not wearable)", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Stack Count:", GUILayout.Width(120));
            tiledata_count = EditorGUILayout.IntField(tiledata_count);
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(10);

            // Render the flags/properties UI
            RenderTiledataUI();
        }
        GUILayout.Space(10);

        // Render Configuration UI
        GUILayout.Label("Render Configuration", EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "Pixel Density: Controls size/detail consistency across assets (higher = more pixels per world unit)\n" +
            "Chunk Size: Controls 'chunkiness' independently (1 = crisp, 2 = blocky 2x2 pixels, etc.)\n" +
            "These work together: high density + high chunk size = detailed but chunky look",
            MessageType.Info
        );

        targetPixelDensity = EditorGUILayout.Slider("Pixel Density (detail):", targetPixelDensity, 10f, 50f);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Calculated Resolution:", EditorStyles.boldLabel, GUILayout.Width(150));
        EditorGUILayout.LabelField($"{CalculatedRenderResolution} x {CalculatedRenderResolution} px", GUILayout.Width(120));
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(5);
        targetChunkSize = EditorGUILayout.IntSlider("Chunk Size (chunkiness):", targetChunkSize, 1, 8);
        orthoSize = EditorGUILayout.Slider("Ortho Size:", orthoSize, 1f, 50f);
        GUILayout.Space(5);
        GUILayout.Label("Camera Position & Rotation", EditorStyles.boldLabel);

        // Preset camera angle buttons
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Isometric", GUILayout.Width(80)))
        {
            cameraRotationX = 45f;
            cameraRotationY = 45f;
            cameraRotationZ = 0f;
            Debug.Log("Camera preset: Isometric (45°, 45°, 0°)");
        }
        if (GUILayout.Button("Top-Down", GUILayout.Width(80)))
        {
            cameraRotationX = 90f;
            cameraRotationY = 0f;
            cameraRotationZ = 0f;
            Debug.Log("Camera preset: Top-Down (90°, 0°, 0°)");
        }
        if (GUILayout.Button("Front", GUILayout.Width(80)))
        {
            cameraRotationX = 0f;
            cameraRotationY = 0f;
            cameraRotationZ = 0f;
            Debug.Log("Camera preset: Front (0°, 0°, 0°)");
        }
        if (GUILayout.Button("Side", GUILayout.Width(80)))
        {
            cameraRotationX = 0f;
            cameraRotationY = 90f;
            cameraRotationZ = 0f;
            Debug.Log("Camera preset: Side (0°, 90°, 0°)");
        }
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(3);
        cameraDistance = EditorGUILayout.Slider("Camera Distance:", cameraDistance, 5f, 50f);
        cameraRotationX = EditorGUILayout.Slider("Camera Rotation X (Pitch):", cameraRotationX, -180f, 180f);
        cameraRotationY = EditorGUILayout.Slider("Camera Rotation Y (Yaw):", cameraRotationY, -180f, 180f);
        cameraRotationZ = EditorGUILayout.Slider("Camera Rotation Z (Roll):", cameraRotationZ, -180f, 180f);

        GUILayout.Space(5);
        GUILayout.Label("Lighting (Flat Ambient)", EditorStyles.boldLabel);
        unlitAmbientIntensity = EditorGUILayout.Slider("Ambient Brightness:", unlitAmbientIntensity, 0f, 2f);

        GUILayout.Space(5);
        GUILayout.Label($"Render: {CalculatedRenderResolution}x{CalculatedRenderResolution}, {targetChunkSize}x chunk, {targetPixelDensity:F1} px/unit | Camera: ({cameraRotationX:F0}°, {cameraRotationY:F0}°, {cameraRotationZ:F0}°)", EditorStyles.miniLabel);
        GUILayout.Space(10);

        // Animation Mode Section
        GUILayout.Space(10);
        GUILayout.Label("Animation Mode", EditorStyles.boldLabel);
        
        isAnimated = EditorGUILayout.Toggle("Enable Animation:", isAnimated);
        
        if (isAnimated)
        {
            EditorGUI.indentLevel++;
            
            EditorGUILayout.HelpBox(
                "Animation mode captures multiple frames over time to create animated sprites.\n" +
                "Frames are saved as sequential item IDs and animdata JSON is generated.",
                MessageType.Info
            );
            
            animSourceType = (AnimationSettings.AnimationSourceType)EditorGUILayout.EnumPopup("Animation Source:", animSourceType);
            
            animFrameCount = EditorGUILayout.IntSlider("Frame Count:", animFrameCount, 2, 64);
            animDuration = EditorGUILayout.Slider("Duration (seconds):", animDuration, 0.1f, 10f);
            animStartDelay = EditorGUILayout.Slider("Start Delay:", animStartDelay, 0f, 5f);
            animFrameInterval = EditorGUILayout.IntSlider("Frame Interval (~50ms):", animFrameInterval, 1, 10);
            animFrameSequence = (AnimationSettings.FrameSequenceType)EditorGUILayout.EnumPopup("Frame Sequence:", animFrameSequence);
            
            float totalDuration = animFrameCount * animFrameInterval * 0.05f;
            EditorGUILayout.LabelField($"Total playback: {totalDuration:F2}s ({animFrameCount} frames)", EditorStyles.miniLabel);

            EditorGUI.indentLevel--;
        }

        GUILayout.Space(10);

        // === BUILDING PIECE MODE ===
        GUILayout.Label("Building Piece Mode", EditorStyles.boldLabel);

        isBuildingPiece = EditorGUILayout.Toggle("Enable Building Mode:", isBuildingPiece);

        if (isBuildingPiece)
        {
            EditorGUI.indentLevel++;

            EditorGUILayout.HelpBox(
                "Building mode enables multi-angle rendering and applies building-specific defaults.\n" +
                "Use this for walls, floors, roofs, and other architectural elements.",
                MessageType.Info
            );

            // Building piece type
            pieceType = (BuildingPieceType)EditorGUILayout.EnumPopup("Piece Type:", pieceType);
            materialType = EditorGUILayout.TextField("Material Type:", materialType);

            // Apply type defaults button
            if (GUILayout.Button("Apply Building Defaults", GUILayout.Height(20)))
            {
                ApplyBuildingDefaults();
            }

            GUILayout.Space(5);

            // Multi-angle rendering options
            GUILayout.Label("Multi-Angle Rendering", EditorStyles.boldLabel);
            renderMultipleAngles = EditorGUILayout.Toggle("Enable Multi-Angle:", renderMultipleAngles);

            if (renderMultipleAngles)
            {
                EditorGUI.indentLevel++;
                renderFront = EditorGUILayout.Toggle("Front (0°)", renderFront);
                renderSide = EditorGUILayout.Toggle("Side (90°)", renderSide);
                renderBack = EditorGUILayout.Toggle("Back (180°)", renderBack);
                renderOtherSide = EditorGUILayout.Toggle("Other Side (270°)", renderOtherSide);
                EditorGUI.indentLevel--;

                int angleCount = (renderFront ? 1 : 0) + (renderSide ? 1 : 0) + (renderBack ? 1 : 0) + (renderOtherSide ? 1 : 0);
                EditorGUILayout.HelpBox(
                    $"Will render {angleCount} angle(s) with automatic slicing:\n" +
                    "• Front/Back (0°/180°): Vertical slicing\n" +
                    "• Side/OtherSide (90°/270°): Horizontal slicing",
                    MessageType.Info);
            }

            // Auto-scale option (walls and stairs)
            // Uses 64 Z per floor system - see Documentation/Building_Tile_Specifications.md
            if (pieceType == BuildingPieceType.Wall || pieceType == BuildingPieceType.Stairs)
            {
                GUILayout.Space(5);
                GUILayout.Label("Auto-Scale (32px Grid)", EditorStyles.boldLabel);
                autoScaleWalls = EditorGUILayout.Toggle("Enable Auto-Scale:", autoScaleWalls);

                if (autoScaleWalls)
                {
                    EditorGUI.indentLevel++;

                    // Wall-specific mode selection
                    if (pieceType == BuildingPieceType.Wall)
                    {
                        wallScaleMode = (WallScaleMode)EditorGUILayout.EnumPopup("Wall Mode:", wallScaleMode);

                        string helpText = wallScaleMode == WallScaleMode.SingleTile
                            ? "Front/Back (0°/180°): Scales wall to exactly 32x64 pixels.\n" +
                              "Use for simple walls that fit in one tile."
                            : "Front/Back (0°/180°): Scales width to nearest 32px multiple, then slices.\n" +
                              "Width rounds to nearest: 145px→160px, 139px→128px.\n" +
                              "Creates multiple 32-wide columns, each cropped to 64px height.";
                        helpText += "\n\nSide (90°/270°): Always creates 10px wide walls with variants:\n" +
                                    "• Left-aligned & Right-aligned on 32px tile\n" +
                                    "• 32px, 48px & 64px height variants";
                        EditorGUILayout.HelpBox(helpText, MessageType.Info);

                        // Edge crop options (for walls with 3D modeled ends)
                        EditorGUILayout.Space(5);
                        GUILayout.Label("Edge Crop Options", EditorStyles.miniBoldLabel);

                        // Intelligent crop
                        cropWallEdges = EditorGUILayout.Toggle("Smart Crop:", cropWallEdges);
                        if (cropWallEdges)
                        {
                            EditorGUI.indentLevel++;
                            wallEdgeCropPixels = EditorGUILayout.IntSlider("Max Scan Pixels:", wallEdgeCropPixels, 1, 8);
                            EditorGUILayout.HelpBox(
                                $"Scans up to {wallEdgeCropPixels}px from each edge.\n" +
                                "Only removes columns that are mostly semi-transparent.\n" +
                                "Solid edges are preserved.",
                                MessageType.None);
                            EditorGUI.indentLevel--;
                        }

                        // Fixed crop
                        fixedEdgeCrop = EditorGUILayout.Toggle("Fixed Crop:", fixedEdgeCrop);
                        if (fixedEdgeCrop)
                        {
                            EditorGUI.indentLevel++;
                            fixedEdgeCropPixels = EditorGUILayout.IntSlider("Crop Pixels:", fixedEdgeCropPixels, 1, 16);
                            EditorGUILayout.HelpBox(
                                $"Always crops exactly {fixedEdgeCropPixels}px from BOTH edges.\n" +
                                "Result is then stretched to fill 32x64.",
                                MessageType.None);
                            EditorGUI.indentLevel--;
                        }

                        // Under-stairs wall variants
                        EditorGUILayout.Space(5);
                        generateUnderStairsWalls = EditorGUILayout.Toggle("Under-Stairs Walls:", generateUnderStairsWalls);
                        if (generateUnderStairsWalls)
                        {
                            EditorGUILayout.HelpBox(
                                "Generates additional 32x16, 32x32, 32x48 variants.\n" +
                                "For walls visible under stairs (16 Z per stair step).\n" +
                                "Only applies to Front/Back (0°/180°) walls.",
                                MessageType.None);
                        }
                    }
                    else
                    {
                        // Stairs help text
                        string helpText = "Auto-scale will pre-render to measure dimensions, then scale\n" +
                              "the object to fit 32x48 pixels (16 Z per stair, 4 stairs per floor).";
                        EditorGUILayout.HelpBox(helpText, MessageType.Info);
                    }

                    // Show computed scale if we have one
                    if (computedAutoScale != Vector3.one)
                    {
                        GUI.enabled = false;
                        EditorGUILayout.Vector3Field("Computed Scale:", computedAutoScale);
                        GUI.enabled = true;
                    }
                    EditorGUI.indentLevel--;
                }
            }

            // Show output path for building pieces
            GUILayout.Space(5);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Output:", GUILayout.Width(50));
            GUI.enabled = false;
            EditorGUILayout.TextField($"Items/item_{itemId}");
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
        }

        GUILayout.Space(10);

        // === ID RESERVATION (always visible) ===
        GUILayout.Label("ID Reservation", EditorStyles.boldLabel);

        // Test mode toggle - uses 170000+ range to avoid conflicts
        testModeIds = EditorGUILayout.Toggle("Test Mode (170000+):", testModeIds);
        if (testModeIds)
        {
            EditorGUILayout.HelpBox("Test mode enabled - IDs will be allocated from 170000+ range.", MessageType.Warning);
        }

        // Calculate suggested count based on settings
        int suggestedCount = 1;
        if (isBuildingPiece && renderMultipleAngles)
        {
            // Walls with auto-scale typically generate 4-8 tiles per front/back angle, 8-16 per side angle
            int tilesPerFrontBack = (wallScaleMode == WallScaleMode.SingleTile) ? 2 : 8; // _B and _T variants or slices
            int tilesPerSide = 16; // Multiple height variants with L/R alignment

            int frontBackAngles = ((renderFront ? 1 : 0) + (renderBack ? 1 : 0));
            int sideAngles = ((renderSide ? 1 : 0) + (renderOtherSide ? 1 : 0));

            suggestedCount = (frontBackAngles * tilesPerFrontBack) + (sideAngles * tilesPerSide);
            if (generateUnderStairsWalls) suggestedCount += frontBackAngles * 6; // 3 heights × 2 variants
        }
        else if (sliceMode != SliceMode.None)
        {
            // For non-building sliced items, estimate based on slice mode
            suggestedCount = 4; // Conservative default for sliced items
        }
        suggestedCount = Mathf.Max(1, suggestedCount);

        // Multiply by animation frame count for animated items
        if (isAnimated)
        {
            suggestedCount *= animFrameCount;
        }

        // Auto-calculate toggle
        autoCalculateTileCount = EditorGUILayout.Toggle("Auto-Calculate:", autoCalculateTileCount);

        if (autoCalculateTileCount)
        {
            // Use suggested count
            expectedTileCount = suggestedCount;
            GUI.enabled = false;
            EditorGUILayout.IntField("Expected Tile Count:", expectedTileCount);
            GUI.enabled = true;
        }
        else
        {
            // Manual entry
            expectedTileCount = EditorGUILayout.IntField("Expected Tile Count:", expectedTileCount);
            if (expectedTileCount < 1) expectedTileCount = 1;
            EditorGUILayout.LabelField($"(Suggested: ~{suggestedCount})", EditorStyles.miniLabel);
        }

        string helpMessage = $"Reserves {expectedTileCount} contiguous IDs to prevent conflicts with gaps.";
        if (isAnimated)
        {
            int baseTiles = expectedTileCount / animFrameCount;
            helpMessage += $"\n({baseTiles} tiles × {animFrameCount} animation frames)";
        }
        helpMessage += "\nUnused IDs won't be marked as used.";
        EditorGUILayout.HelpBox(helpMessage, MessageType.Info);

        GUILayout.Space(10);

        if (GUILayout.Button("Setup Render Scene", GUILayout.Height(30)))
        {
            SetupRenderScene();
        }

        GUI.enabled = targetObject != null;

        // Determine render mode: Animation > Building Piece > Single Item
        if (isAnimated)
        {
            if (GUILayout.Button("Render Animated Item", GUILayout.Height(40)))
            {
                if (autoAssignId)
                {
                    // Reserve contiguous block of IDs based on expected tile count
                    int startFrom = testModeIds ? SpriteGeneration.Editor.IdAutoAllocator.TEST_MODE_START : -1;
                    itemId = SpriteGeneration.Editor.IdAutoAllocator.GetNextStaticItemId(expectedTileCount, startFrom);
                    if (itemId < 0)
                    {
                        EditorUtility.DisplayDialog("ID Allocation Failed",
                            $"Cannot find {expectedTileCount} contiguous IDs in the static item range.\n" +
                            "Free up IDs, reduce expected tile count, or manually assign.", "OK");
                        return;
                    }
                    Debug.Log($"[StaticItemRenderer] Auto-assigned ID: {itemId} (reserved {expectedTileCount} contiguous IDs){(testModeIds ? " [TEST MODE]" : "")}");
                }
                RenderAnimatedItem();
            }
        }
        else if (isBuildingPiece && renderMultipleAngles)
        {
            // Building piece with multi-angle rendering
            if (GUILayout.Button("Render Building Piece (Multi-Angle)", GUILayout.Height(40)))
            {
                if (autoAssignId)
                {
                    // Reserve contiguous block of IDs based on expected tile count
                    int startFrom = testModeIds ? SpriteGeneration.Editor.IdAutoAllocator.TEST_MODE_START : -1;
                    itemId = SpriteGeneration.Editor.IdAutoAllocator.GetNextStaticItemId(expectedTileCount, startFrom);
                    if (itemId < 0)
                    {
                        EditorUtility.DisplayDialog("ID Allocation Failed",
                            $"Cannot find {expectedTileCount} contiguous IDs in the static item range.\n" +
                            "Free up IDs, reduce expected tile count, or manually assign.", "OK");
                        return;
                    }
                    Debug.Log($"[StaticItemRenderer] Auto-assigned ID: {itemId} (reserved {expectedTileCount} contiguous IDs){(testModeIds ? " [TEST MODE]" : "")}");
                }
                RenderMultipleAngles();
            }
        }
        else
        {
            // Single item (either regular static item or building piece without multi-angle)
            string buttonText = isBuildingPiece ? "Render Building Piece (Single)" : "Render Single Item";
            if (GUILayout.Button(buttonText, GUILayout.Height(40)))
            {
                if (autoAssignId)
                {
                    // Reserve contiguous block of IDs based on expected tile count
                    int startFrom = testModeIds ? SpriteGeneration.Editor.IdAutoAllocator.TEST_MODE_START : -1;
                    itemId = SpriteGeneration.Editor.IdAutoAllocator.GetNextStaticItemId(expectedTileCount, startFrom);
                    if (itemId < 0)
                    {
                        EditorUtility.DisplayDialog("ID Allocation Failed",
                            $"Cannot find {expectedTileCount} contiguous IDs in the static item range.\n" +
                            "Free up IDs, reduce expected tile count, or manually assign.", "OK");
                        return;
                    }
                    Debug.Log($"[StaticItemRenderer] Auto-assigned ID: {itemId} (reserved {expectedTileCount} contiguous IDs){(testModeIds ? " [TEST MODE]" : "")}");
                }
                RenderSingleItem();
            }
        }
        GUI.enabled = true;

        GUILayout.Space(10);
        if (GUILayout.Button("Batch Render from Pending", GUILayout.Height(40)))
        {
            BatchRenderFromPending();
        }

        GUILayout.Space(10);
        if (GUILayout.Button("Cleanup Render Scene", GUILayout.Height(30)))
        {
            CleanupRenderScene();
        }

        EditorGUILayout.EndScrollView();
    }

    void RenderTiledataUI()
    {
        GUILayout.Label("Core Flags (Bits 0-31 - Original UO)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Static items typically use: Surface, ArtUsed, NoShadow", MessageType.None);

        // Terrain flags
        GUILayout.Label("Terrain", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        flag_Surface = EditorGUILayout.ToggleLeft("Surface", flag_Surface, GUILayout.Width(100));
        flag_Wet = EditorGUILayout.ToggleLeft("Wet", flag_Wet, GUILayout.Width(100));
        flag_Bridge = EditorGUILayout.ToggleLeft("Bridge", flag_Bridge, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        flag_Impassable = EditorGUILayout.ToggleLeft("Impassable", flag_Impassable, GUILayout.Width(100));
        flag_Damaging = EditorGUILayout.ToggleLeft("Damaging", flag_Damaging, GUILayout.Width(100));
        flag_Background = EditorGUILayout.ToggleLeft("Background", flag_Background, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Structure flags
        GUILayout.Space(3);
        GUILayout.Label("Structure", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        flag_Wall = EditorGUILayout.ToggleLeft("Wall", flag_Wall, GUILayout.Width(100));
        flag_Roof = EditorGUILayout.ToggleLeft("Roof", flag_Roof, GUILayout.Width(100));
        flag_Door = EditorGUILayout.ToggleLeft("Door", flag_Door, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        flag_Window = EditorGUILayout.ToggleLeft("Window", flag_Window, GUILayout.Width(100));
        flag_StairBack = EditorGUILayout.ToggleLeft("StairBack", flag_StairBack, GUILayout.Width(100));
        flag_StairRight = EditorGUILayout.ToggleLeft("StairRight", flag_StairRight, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        flag_NoShoot = EditorGUILayout.ToggleLeft("NoShoot", flag_NoShoot, GUILayout.Width(100));
        flag_NoDiagonal = EditorGUILayout.ToggleLeft("NoDiagonal", flag_NoDiagonal, GUILayout.Width(100));
        flag_NoHouse = EditorGUILayout.ToggleLeft("NoHouse", flag_NoHouse, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Visual flags
        GUILayout.Space(3);
        GUILayout.Label("Visual", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        flag_Transparent = EditorGUILayout.ToggleLeft("Transparent", flag_Transparent, GUILayout.Width(100));
        flag_Translucent = EditorGUILayout.ToggleLeft("Translucent", flag_Translucent, GUILayout.Width(100));
        flag_Foliage = EditorGUILayout.ToggleLeft("Foliage", flag_Foliage, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        flag_PartialHue = EditorGUILayout.ToggleLeft("PartialHue", flag_PartialHue, GUILayout.Width(100));
        flag_LightSource = EditorGUILayout.ToggleLeft("LightSource", flag_LightSource, GUILayout.Width(100));
        flag_Animation = EditorGUILayout.ToggleLeft("Animation", flag_Animation, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Item flags
        GUILayout.Space(3);
        GUILayout.Label("Item/Object", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        flag_Container = EditorGUILayout.ToggleLeft("Container", flag_Container, GUILayout.Width(100));
        flag_Wearable = EditorGUILayout.ToggleLeft("Wearable", flag_Wearable, GUILayout.Width(100));
        flag_Generic = EditorGUILayout.ToggleLeft("Generic", flag_Generic, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        flag_Weapon = EditorGUILayout.ToggleLeft("Weapon", flag_Weapon, GUILayout.Width(100));
        flag_Armor = EditorGUILayout.ToggleLeft("Armor", flag_Armor, GUILayout.Width(100));
        flag_Map = EditorGUILayout.ToggleLeft("Map", flag_Map, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Grammar flags
        GUILayout.Space(3);
        GUILayout.Label("Grammar", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        flag_ArticleA = EditorGUILayout.ToggleLeft("ArticleA", flag_ArticleA, GUILayout.Width(100));
        flag_ArticleAn = EditorGUILayout.ToggleLeft("ArticleAn", flag_ArticleAn, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Internal/Unknown
        GUILayout.Space(3);
        GUILayout.Label("Internal/Debug", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        flag_Internal = EditorGUILayout.ToggleLeft("Internal", flag_Internal, GUILayout.Width(100));
        flag_Unknown1 = EditorGUILayout.ToggleLeft("Unknown1", flag_Unknown1, GUILayout.Width(100));
        flag_Unknown2 = EditorGUILayout.ToggleLeft("Unknown2", flag_Unknown2, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Extended Flags (High Seas)
        GUILayout.Space(8);
        GUILayout.Label("Extended Flags (Bits 32-40 - High Seas Era)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        flag_AlphaBlend = EditorGUILayout.ToggleLeft("AlphaBlend", flag_AlphaBlend, GUILayout.Width(100));
        flag_UseNewArt = EditorGUILayout.ToggleLeft("UseNewArt", flag_UseNewArt, GUILayout.Width(100));
        flag_ArtUsed = EditorGUILayout.ToggleLeft("ArtUsed", flag_ArtUsed, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        flag_NoShadow = EditorGUILayout.ToggleLeft("NoShadow", flag_NoShadow, GUILayout.Width(100));
        flag_PixelBleed = EditorGUILayout.ToggleLeft("PixelBleed", flag_PixelBleed, GUILayout.Width(100));
        flag_PlayAnimOnce = EditorGUILayout.ToggleLeft("PlayAnimOnce", flag_PlayAnimOnce, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        flag_MultiMovable = EditorGUILayout.ToggleLeft("MultiMovable", flag_MultiMovable, GUILayout.Width(100));
        flag_WindAffected = EditorGUILayout.ToggleLeft("WindAffected", flag_WindAffected, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(10);
        GUILayout.Label("Properties (exported to 'properties' object)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Static items typically use: foliage=true, artUsed=true, noShadow=false", MessageType.None);

        // Core terrain properties
        GUILayout.Label("Core Terrain", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        prop_surface = EditorGUILayout.ToggleLeft("surface", prop_surface, GUILayout.Width(100));
        prop_foliage = EditorGUILayout.ToggleLeft("foliage", prop_foliage, GUILayout.Width(100));
        prop_noShadow = EditorGUILayout.ToggleLeft("noShadow", prop_noShadow, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        prop_artUsed = EditorGUILayout.ToggleLeft("artUsed", prop_artUsed, GUILayout.Width(100));
        prop_wet = EditorGUILayout.ToggleLeft("wet", prop_wet, GUILayout.Width(100));
        prop_impassable = EditorGUILayout.ToggleLeft("impassable", prop_impassable, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        prop_bridge = EditorGUILayout.ToggleLeft("bridge", prop_bridge, GUILayout.Width(100));
        prop_damaging = EditorGUILayout.ToggleLeft("damaging", prop_damaging, GUILayout.Width(100));
        prop_background = EditorGUILayout.ToggleLeft("background", prop_background, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Building/Structure properties
        GUILayout.Space(5);
        GUILayout.Label("Structure", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        prop_wall = EditorGUILayout.ToggleLeft("wall", prop_wall, GUILayout.Width(100));
        prop_roof = EditorGUILayout.ToggleLeft("roof", prop_roof, GUILayout.Width(100));
        prop_window = EditorGUILayout.ToggleLeft("window", prop_window, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        prop_door = EditorGUILayout.ToggleLeft("door", prop_door, GUILayout.Width(100));
        prop_stairBack = EditorGUILayout.ToggleLeft("stairBack", prop_stairBack, GUILayout.Width(100));
        prop_stairRight = EditorGUILayout.ToggleLeft("stairRight", prop_stairRight, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        prop_noShoot = EditorGUILayout.ToggleLeft("noShoot", prop_noShoot, GUILayout.Width(100));
        prop_noDiagonal = EditorGUILayout.ToggleLeft("noDiagonal", prop_noDiagonal, GUILayout.Width(100));
        prop_noHouse = EditorGUILayout.ToggleLeft("noHouse", prop_noHouse, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Visual properties
        GUILayout.Space(5);
        GUILayout.Label("Visual", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        prop_transparent = EditorGUILayout.ToggleLeft("transparent", prop_transparent, GUILayout.Width(100));
        prop_translucent = EditorGUILayout.ToggleLeft("translucent", prop_translucent, GUILayout.Width(100));
        prop_alphaBlend = EditorGUILayout.ToggleLeft("alphaBlend", prop_alphaBlend, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        prop_pixelBleed = EditorGUILayout.ToggleLeft("pixelBleed", prop_pixelBleed, GUILayout.Width(100));
        prop_partialHue = EditorGUILayout.ToggleLeft("partialHue", prop_partialHue, GUILayout.Width(100));
        prop_lightSource = EditorGUILayout.ToggleLeft("lightSource", prop_lightSource, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        prop_animation = EditorGUILayout.ToggleLeft("animation", prop_animation, GUILayout.Width(100));
        prop_playAnimOnce = EditorGUILayout.ToggleLeft("playAnimOnce", prop_playAnimOnce, GUILayout.Width(100));
        prop_useNewArt = EditorGUILayout.ToggleLeft("useNewArt", prop_useNewArt, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Item/Object properties
        GUILayout.Space(5);
        GUILayout.Label("Item/Object", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        prop_container = EditorGUILayout.ToggleLeft("container", prop_container, GUILayout.Width(100));
        prop_wearable = EditorGUILayout.ToggleLeft("wearable", prop_wearable, GUILayout.Width(100));
        prop_weapon = EditorGUILayout.ToggleLeft("weapon", prop_weapon, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        prop_armor = EditorGUILayout.ToggleLeft("armor", prop_armor, GUILayout.Width(100));
        prop_generic = EditorGUILayout.ToggleLeft("generic", prop_generic, GUILayout.Width(100));
        prop_map = EditorGUILayout.ToggleLeft("map", prop_map, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        prop_multiMovable = EditorGUILayout.ToggleLeft("multiMovable", prop_multiMovable, GUILayout.Width(100));
        prop_windAffected = EditorGUILayout.ToggleLeft("windAffected", prop_windAffected, GUILayout.Width(100));
        prop_hoverOver = EditorGUILayout.ToggleLeft("hoverOver", prop_hoverOver, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Article properties
        GUILayout.Space(5);
        GUILayout.Label("Grammar", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        prop_articleA = EditorGUILayout.ToggleLeft("articleA", prop_articleA, GUILayout.Width(100));
        prop_articleAn = EditorGUILayout.ToggleLeft("articleAn", prop_articleAn, GUILayout.Width(100));
        prop_articleThe = EditorGUILayout.ToggleLeft("articleThe", prop_articleThe, GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();

        // Unknown/Debug
        GUILayout.Space(5);
        GUILayout.Label("Debug", EditorStyles.miniLabel);
        prop_unknown1 = EditorGUILayout.ToggleLeft("unknown1", prop_unknown1, GUILayout.Width(100));
    }

    void ResetToStaticItemDefaults()
    {
        Debug.Log("Resetting to static item defaults...");

        // Reset numeric tiledata fields
        tiledata_weight = 1;
        tiledata_height = 0;
        tiledata_lightIndex = 0;
        tiledata_animID = 0;
        tiledata_hue = 0;
        tiledata_layer = 0;
        tiledata_count = 1;

        // Core Flags - Static item defaults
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
        flag_Foliage = true; // STATIC ITEM DEFAULT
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

        // Extended Flags - Static item defaults
        flag_AlphaBlend = false;
        flag_UseNewArt = false;
        flag_ArtUsed = true; // STATIC ITEM DEFAULT
        flag_WindAffected = false;
        flag_NoShadow = false; // Static items cast shadows
        flag_PixelBleed = false;
        flag_PlayAnimOnce = false;
        flag_MultiMovable = false;

        // Common static item properties
        prop_surface = false;
        prop_foliage = true;
        prop_noShadow = false;
        prop_artUsed = true;
        prop_wet = false;
        prop_impassable = false;

        // All others false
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
        prop_hoverOver = false;
        prop_partialHue = false;
        prop_weapon = false;
        prop_background = false;
        prop_noHouse = false;
        prop_unknown1 = false;

        Debug.Log("[OK] Reset complete");
    }

    /// <summary>
    /// Apply default tiledata values for building pieces based on the selected piece type.
    /// </summary>
    void ApplyBuildingDefaults()
    {
        Debug.Log($"Applying building piece defaults for: {pieceType}");

        // Reset to base building defaults first
        // Numeric fields (using classic Z feel: 20 Z per floor - see Documentation/Building_Tile_Specifications.md)
        tiledata_weight = 255;  // Building pieces are heavy
        tiledata_height = FLOOR_HEIGHT_Z;   // Default wall height = one floor = 20 Z
        tiledata_lightIndex = 0;
        tiledata_animID = 0;
        tiledata_hue = 0;
        tiledata_layer = 0;
        tiledata_count = 1;

        // Core Flags - Building piece defaults
        flag_Background = false;
        flag_Weapon = false;
        flag_Transparent = false;
        flag_Translucent = false;
        flag_Wall = true;           // BUILDING DEFAULT
        flag_Damaging = false;
        flag_Impassable = true;     // BUILDING DEFAULT
        flag_Wet = false;
        flag_Unknown1 = false;
        flag_Surface = false;
        flag_Bridge = false;
        flag_Generic = false;
        flag_Window = false;
        flag_NoShoot = true;        // BUILDING DEFAULT
        flag_ArticleA = false;
        flag_ArticleAn = false;
        flag_Internal = false;
        flag_Foliage = false;       // Buildings are NOT foliage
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

        // Extended Flags
        flag_AlphaBlend = false;
        flag_UseNewArt = false;
        flag_ArtUsed = true;
        flag_WindAffected = false;
        flag_NoShadow = true;       // BUILDING DEFAULT - buildings don't cast shadows
        flag_PixelBleed = false;
        flag_PlayAnimOnce = false;
        flag_MultiMovable = false;

        // Properties - Building defaults
        prop_surface = false;
        prop_foliage = false;
        prop_noShadow = true;       // BUILDING DEFAULT - buildings don't cast shadows
        prop_artUsed = true;
        prop_wet = false;
        prop_impassable = true;
        prop_bridge = false;
        prop_wall = true;
        prop_roof = false;
        prop_transparent = false;
        prop_translucent = false;
        prop_damaging = false;
        prop_window = false;
        prop_noShoot = true;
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

        // Apply piece-specific overrides
        switch (pieceType)
        {
            case BuildingPieceType.Wall:
                flag_Wall = true;
                prop_wall = true;
                flag_Impassable = true;
                prop_impassable = true;
                flag_NoShoot = true;
                prop_noShoot = true;
                break;

            case BuildingPieceType.Floor:
                flag_Surface = true;
                prop_surface = true;
                flag_Wall = false;
                prop_wall = false;
                flag_Impassable = false;
                prop_impassable = false;
                flag_NoShoot = false;
                prop_noShoot = false;
                break;

            case BuildingPieceType.Roof:
                flag_Roof = true;
                prop_roof = true;
                flag_Wall = false;
                prop_wall = false;
                break;

            case BuildingPieceType.Stairs:
                // Stairs: 4 steps per floor, 16 Z rise per step = 64 Z total
                // Uses Bridge flag to halve CalcHeight for smooth stepping
                flag_StairBack = true;
                prop_stairBack = true;
                flag_Wall = false;
                prop_wall = false;
                flag_Impassable = false;
                prop_impassable = false;
                flag_Surface = true;
                prop_surface = true;
                flag_Bridge = true;     // Required for stair stepping
                prop_bridge = true;
                tiledata_height = STAIR_TILEDATA_HEIGHT;  // 5 Z per stair step
                break;

            case BuildingPieceType.Fence:
                flag_Wall = true;
                prop_wall = true;
                flag_Impassable = true;
                prop_impassable = true;
                flag_NoShoot = false; // Can shoot over/through fences
                prop_noShoot = false;
                tiledata_height = 10; // Lower height
                break;

            case BuildingPieceType.Column:
                flag_Wall = false;
                prop_wall = false;
                flag_Impassable = true;
                prop_impassable = true;
                break;

            case BuildingPieceType.Arch:
                flag_Wall = false;
                prop_wall = false;
                flag_Impassable = false;
                prop_impassable = false;
                break;
        }

        // Update item type
        itemType = "BuildingPiece";

        Debug.Log($"[OK] Applied {pieceType} defaults");
    }

    void SetupRenderScene()
    {
        Debug.Log("=== Setting up render scene ===");

        // Create or find render camera
        GameObject camObj = GameObject.Find("StaticItemRenderCamera");
        if (camObj == null)
        {
            camObj = new GameObject("StaticItemRenderCamera");
        }

        renderCamera = camObj.GetComponent<Camera>();
        if (renderCamera == null)
        {
            renderCamera = camObj.AddComponent<Camera>();
        }

        // Configure camera - position at distance along forward direction, then apply rotation
        // Start with camera pointing at origin from distance away
        camObj.transform.position = new Vector3(0, 0, -cameraDistance);
        camObj.transform.rotation = Quaternion.Euler(cameraRotationX, cameraRotationY, cameraRotationZ);

        // Move camera to its rotated position
        camObj.transform.position = -camObj.transform.forward * cameraDistance;

        renderCamera.orthographic = true;
        renderCamera.orthographicSize = orthoSize;
        renderCamera.clearFlags = CameraClearFlags.SolidColor;
        renderCamera.backgroundColor = new Color(0, 0, 0, 0); // Transparent
        renderCamera.nearClipPlane = 0.1f;
        renderCamera.farClipPlane = 100f;

        Debug.Log($"[OK] Camera positioned at {camObj.transform.position}");
        Debug.Log($"[OK] Camera rotation: {camObj.transform.eulerAngles}");

        // Remove any existing light from the scene
        GameObject lightObj = GameObject.Find("StaticItemRenderLight");
        if (lightObj != null)
        {
            DestroyImmediate(lightObj);
        }
        renderLight = null;

        // Flat unlit rendering - no directional lights, pure ambient
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white * unlitAmbientIntensity;
        RenderSettings.ambientIntensity = unlitAmbientIntensity;
        Debug.Log($"[OK] Unlit rendering configured (ambient intensity: {unlitAmbientIntensity})");

        // Create render texture
        if (renderTexture != null)
        {
            renderTexture.Release();
        }

        int resolution = CalculatedRenderResolution;
        renderTexture = new RenderTexture(resolution, resolution, 24);
        renderTexture.format = RenderTextureFormat.ARGB32;
        renderTexture.antiAliasing = 1;

        Debug.Log($"[OK] Render texture created: {resolution}x{resolution} (orthoSize={orthoSize}, density={targetPixelDensity:F1} px/unit)");

        Debug.Log("=== Setup complete ===");
    }

    void RenderSingleItem()
    {
        if (targetObject == null)
        {
            Debug.LogError("No target object selected!");
            return;
        }

        if (renderCamera == null)
        {
            Debug.LogError("Render camera not set up. Click 'Setup Render Scene' first.");
            return;
        }

        Debug.Log($"\n=== Rendering: {targetObject.name} ===");
        Debug.Log($"  Using offsets: X={customOriginX}px, Y={customOriginY}px");

        // Position object at origin
        Vector3 originalPos = targetObject.transform.position;
        Quaternion originalRot = targetObject.transform.rotation;
        Vector3 originalScale = targetObject.transform.localScale;

        targetObject.transform.position = Vector3.zero;
        targetObject.transform.rotation = Quaternion.identity;

        // Apply auto-scale for walls and stairs if enabled (64 Z per floor system)
        // Walls: scale to 32×64 (32 base + 32 wall height)
        // Stairs: scale to fit within 32×32
        if (autoScaleWalls && isBuildingPiece && (pieceType == BuildingPieceType.Wall || pieceType == BuildingPieceType.Stairs))
        {
            Debug.Log($"[AutoScale] === AUTO-SCALE ENABLED for {pieceType} ===");
            Debug.Log($"[AutoScale] Object: {targetObject.name}");
            Debug.Log($"[AutoScale] Object original scale: {originalScale}");
            Debug.Log($"[AutoScale] Object current scale: {targetObject.transform.localScale}");

            // Pre-render to measure current dimensions
            Vector2Int measuredDimensions = PreRenderAndMeasureDimensions();

            if (measuredDimensions.x > 0 && measuredDimensions.y > 0)
            {
                // Calculate scale based on piece type and dimensions
                computedAutoScale = CalculateAutoScale(measuredDimensions);

                // Apply scale to the object (component-wise multiplication)
                Vector3 newScale = Vector3.Scale(originalScale, computedAutoScale);
                targetObject.transform.localScale = newScale;

                Debug.Log($"[AutoScale] Computed scale factors: {computedAutoScale}");
                Debug.Log($"[AutoScale] Original scale: {originalScale}");
                Debug.Log($"[AutoScale] New scale applied: {newScale}");
                Debug.Log($"[AutoScale] Object scale after apply: {targetObject.transform.localScale}");
            }
            else
            {
                Debug.LogWarning("[AutoScale] Pre-render failed, proceeding without auto-scale");
                computedAutoScale = Vector3.one;
            }
        }
        else
        {
            if (isBuildingPiece)
            {
                Debug.Log($"[AutoScale] Auto-scale DISABLED for {pieceType} (autoScaleWalls={autoScaleWalls})");
            }
            computedAutoScale = Vector3.one;
        }

        // Auto-calculate height if not manually overridden
        if (tiledata_height == 0 && targetObject != null)
            tiledata_height = ComputeGameZHeight(targetObject);

        int resolution = CalculatedRenderResolution;

        // Hide shadow mask meshes from all non-shadow render passes
        var shadowMeshRenderers = new List<(Renderer r, bool wasEnabled)>();
        if (targetObject != null)
        {
            foreach (var mask in targetObject.GetComponentsInChildren<SpriteGeneration.Rendering.ShadowMaskMesh>(true))
            {
                var r = mask.GetComponent<Renderer>();
                if (r != null)
                {
                    shadowMeshRenderers.Add((r, r.enabled));
                    r.enabled = false;
                }
            }
        }

        // Create a second camera + RT for shadow mask (renders in parallel concept — same frame, separate target)
        Texture2D shadowRenderedImage = null;
        bool hasShadowMasks = SpriteGeneration.Rendering.ShadowMaskCaptureHelper.Initialize() &&
                              SpriteGeneration.Rendering.ShadowMaskCaptureHelper.HasShadowMasks(targetObject);

        // Render diffuse
        renderCamera.targetTexture = renderTexture;
        renderCamera.Render();

        RenderTexture.active = renderTexture;
        Texture2D renderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
        renderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
        renderedImage.Apply();
        RenderTexture.active = null;
        renderCamera.targetTexture = null;

        Debug.Log($"[OK] Rendered to texture at {resolution}x{resolution}");

        // Normal map capture (same object position, same camera, shadow meshes still hidden)
        Texture2D normalRenderedImage = null;
        if (SpriteGeneration.Rendering.NormalCaptureHelper.Initialize())
        {
            var savedMats = SpriteGeneration.Rendering.NormalCaptureHelper.SwapMaterials();
            Color savedClearColor = renderCamera.backgroundColor;
            renderCamera.backgroundColor = new Color(0.5f, 0.5f, 1.0f, 0f);

            renderCamera.targetTexture = renderTexture;
            renderCamera.Render();

            RenderTexture.active = renderTexture;
            normalRenderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
            normalRenderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            normalRenderedImage.Apply();
            RenderTexture.active = null;
            renderCamera.targetTexture = null;

            renderCamera.backgroundColor = savedClearColor;
            SpriteGeneration.Rendering.NormalCaptureHelper.RestoreMaterials(savedMats);
            Debug.Log("[OK] Normal map captured");
        }

        // Height map capture (shadow meshes still hidden)
        Texture2D heightRenderedImage = null;
        if (SpriteGeneration.Rendering.HeightCaptureHelper.Initialize())
        {
            var savedMats = SpriteGeneration.Rendering.HeightCaptureHelper.SwapMaterials();
            Color savedClearColor = renderCamera.backgroundColor;
            renderCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);

            renderCamera.targetTexture = renderTexture;
            renderCamera.Render();

            RenderTexture.active = renderTexture;
            heightRenderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
            heightRenderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            heightRenderedImage.Apply();
            RenderTexture.active = null;

            renderCamera.targetTexture = null;

            renderCamera.backgroundColor = savedClearColor;
            SpriteGeneration.Rendering.HeightCaptureHelper.RestoreMaterials(savedMats);
            Debug.Log("[OK] Height map captured");
        }

        // Restore shadow mesh renderers for shadow mask capture
        foreach (var (r, wasEnabled) in shadowMeshRenderers)
        {
            if (r != null) r.enabled = wasEnabled;
        }

        // Shadow mask capture (renders only ShadowMaskMesh children via its own visibility toggling)
        if (hasShadowMasks)
        {
            shadowRenderedImage = SpriteGeneration.Rendering.ShadowMaskCaptureHelper.CaptureShadowMask(
                targetObject, renderCamera, renderTexture, resolution);
            if (shadowRenderedImage != null)
                Debug.Log("[OK] Shadow mask captured");
        }

        // Process image (crop and chunk, but don't convert transparent yet)
        Debug.Log("[RENDER] Starting image processing...");
        Rect diffuseContentBounds = GetContentBounds(renderedImage);
        Texture2D processed = ProcessImage(renderedImage);

        if (processed == null)
        {
            Debug.LogError("[RENDER] ProcessImage returned null - aborting!");
            targetObject.transform.position = originalPos;
            targetObject.transform.rotation = originalRot;
            targetObject.transform.localScale = originalScale;
            DestroyImmediate(renderedImage);
            if (normalRenderedImage != null) DestroyImmediate(normalRenderedImage);
            return;
        }

        Debug.Log($"[RENDER] Image processed successfully: {processed.width}x{processed.height}");

        // Process normal map: same crop bounds as diffuse, no chunking
        Texture2D processedNormal = null;
        if (normalRenderedImage != null && diffuseContentBounds.width > 0 && diffuseContentBounds.height > 0)
        {
            processedNormal = CropTexture(normalRenderedImage, diffuseContentBounds);
            DestroyImmediate(normalRenderedImage);
            normalRenderedImage = null;

            if (processedNormal != null)
            {
                Texture2D alphaTransferred = SpriteGeneration.Rendering.NormalCaptureHelper.TransferAlpha(processedNormal, processed);
                DestroyImmediate(processedNormal);
                processedNormal = alphaTransferred;
            }
            Debug.Log($"[RENDER] Normal map processed: {processedNormal?.width}x{processedNormal?.height}");
        }

        // Process height map: same crop bounds as diffuse, no chunking
        Texture2D processedHeight = null;
        if (heightRenderedImage != null && diffuseContentBounds.width > 0 && diffuseContentBounds.height > 0)
        {
            processedHeight = CropTexture(heightRenderedImage, diffuseContentBounds);
            DestroyImmediate(heightRenderedImage);
            heightRenderedImage = null;

            if (processedHeight != null)
            {
                Texture2D alphaTransferred = SpriteGeneration.Rendering.HeightCaptureHelper.TransferAlpha(processedHeight, processed);
                DestroyImmediate(processedHeight);
                processedHeight = alphaTransferred;
            }
            Debug.Log($"[RENDER] Height map processed: {processedHeight?.width}x{processedHeight?.height}");
        }

        // Process shadow mask: same crop bounds as diffuse
        Texture2D processedShadow = null;
        if (shadowRenderedImage != null && diffuseContentBounds.width > 0 && diffuseContentBounds.height > 0)
        {
            processedShadow = CropTexture(shadowRenderedImage, diffuseContentBounds);
            DestroyImmediate(shadowRenderedImage);
            shadowRenderedImage = null;

            if (processedShadow != null)
            {
                Texture2D alphaTransferred = SpriteGeneration.Rendering.ShadowMaskCaptureHelper.TransferAlpha(processedShadow, processed);
                DestroyImmediate(processedShadow);
                processedShadow = alphaTransferred;
            }
            Debug.Log($"[RENDER] Shadow mask processed: {processedShadow?.width}x{processedShadow?.height}");
        }

        // Force resize to exact target dimensions if auto-scaling is enabled
        // Skip resize for walls in SliceToGrid mode (we'll slice first, then crop each slice)
        bool shouldForceResize = autoScaleWalls && isBuildingPiece &&
            ((pieceType == BuildingPieceType.Wall && wallScaleMode == WallScaleMode.SingleTile) ||
             pieceType == BuildingPieceType.Stairs);

        if (shouldForceResize)
        {
            // For walls: apply edge cropping before scaling
            if (pieceType == BuildingPieceType.Wall)
            {
                // Smart crop: only removes semi-transparent edge columns
                if (cropWallEdges && wallEdgeCropPixels > 0)
                {
                    Debug.Log($"[RENDER] Smart crop: scanning up to {wallEdgeCropPixels}px from each edge");
                    Texture2D cropped = CropEdgeColumns(processed, wallEdgeCropPixels);
                    if (cropped != processed)
                    {
                        DestroyImmediate(processed);
                        processed = cropped;
                    }
                }

                // Fixed crop: always remove exact pixels from both edges
                if (fixedEdgeCrop && fixedEdgeCropPixels > 0)
                {
                    Debug.Log($"[RENDER] Fixed crop: removing {fixedEdgeCropPixels}px from each edge");
                    Texture2D cropped = CropEdgeColumnsFixed(processed, fixedEdgeCropPixels);
                    if (cropped != processed)
                    {
                        DestroyImmediate(processed);
                        processed = cropped;
                    }
                }
            }

            int targetWidth = 32;
            // Walls: 64px tall, Stairs: 48px tall (16 Z per stair, 4 stairs per floor)
            int targetHeight = (pieceType == BuildingPieceType.Wall) ? 64 : (pieceType == BuildingPieceType.Stairs) ? 48 : 32;

            Debug.Log($"[RENDER] Auto-scale enabled for {pieceType}, forcing resize to {targetWidth}x{targetHeight}");
            Texture2D resized = ForceResizeToTarget(processed, targetWidth, targetHeight);

            if (resized != processed)
            {
                DestroyImmediate(processed);
                processed = resized;
            }

            Debug.Log($"[RENDER] After force resize: {processed.width}x{processed.height}");
        }

        // For walls in SliceToGrid/SliceToGridFullHeight mode: crop edges and re-scale to grid before slicing
        bool isSliceToGridMode = wallScaleMode == WallScaleMode.SliceToGrid || wallScaleMode == WallScaleMode.SliceToGridFullHeight;
        if (pieceType == BuildingPieceType.Wall && isSliceToGridMode && autoScaleWalls)
        {
            // Smart crop: only removes semi-transparent edge columns
            if (cropWallEdges && wallEdgeCropPixels > 0)
            {
                Debug.Log($"[RENDER] {wallScaleMode} smart crop: scanning up to {wallEdgeCropPixels}px from each edge");
                Texture2D cropped = CropEdgeColumns(processed, wallEdgeCropPixels);
                if (cropped != processed)
                {
                    DestroyImmediate(processed);
                    processed = cropped;
                }
            }

            // Fixed crop: always remove exact pixels from both edges
            if (fixedEdgeCrop && fixedEdgeCropPixels > 0)
            {
                Debug.Log($"[RENDER] {wallScaleMode} fixed crop: removing {fixedEdgeCropPixels}px from each edge");
                Texture2D cropped = CropEdgeColumnsFixed(processed, fixedEdgeCropPixels);
                if (cropped != processed)
                {
                    DestroyImmediate(processed);
                    processed = cropped;
                }
            }

            // Re-scale width to nearest 32px multiple (since we may have cropped)
            int targetTiles = Mathf.Max(1, Mathf.RoundToInt((float)processed.width / 32f));
            int targetWidth = targetTiles * 32;
            if (processed.width != targetWidth)
            {
                Debug.Log($"[RENDER] {wallScaleMode}: Re-scaling width from {processed.width}px to {targetWidth}px ({targetTiles} tiles)");
                Texture2D scaled = ScaleTexture(processed, targetWidth, processed.height);
                if (scaled != processed)
                {
                    DestroyImmediate(processed);
                    processed = scaled;
                }
            }
        }

        // Determine effective slice mode
        // For walls in SliceToGrid/SliceToGridFullHeight mode, use Vertical slicing
        SliceMode effectiveSliceMode = sliceMode;
        if (pieceType == BuildingPieceType.Wall && isSliceToGridMode && autoScaleWalls)
        {
            effectiveSliceMode = SliceMode.Vertical;
            Debug.Log($"[RENDER] Wall {wallScaleMode}: Using Vertical slicing for {processed.width}x{processed.height}");
        }

        // Apply slicing if enabled
        Debug.Log($"[RENDER] Starting slicing with mode: {effectiveSliceMode}");
        List<SliceData> slices = SliceTexture(processed, effectiveSliceMode);

        // Slice normal map identically if available
        List<SliceData> normalSlices = null;
        if (processedNormal != null)
        {
            normalSlices = SliceTexture(processedNormal, effectiveSliceMode);
            Debug.Log($"[RENDER] Normal map sliced: {normalSlices.Count} slices");
        }

        // Slice height map identically if available
        List<SliceData> heightSlices = null;
        if (processedHeight != null)
        {
            heightSlices = SliceTexture(processedHeight, effectiveSliceMode);
            Debug.Log($"[RENDER] Height map sliced: {heightSlices.Count} slices");
        }

        // Slice shadow mask identically if available
        List<SliceData> shadowSlices = null;
        if (processedShadow != null)
        {
            shadowSlices = SliceTexture(processedShadow, effectiveSliceMode);
            Debug.Log($"[RENDER] Shadow mask sliced: {shadowSlices.Count} slices");
        }

        // Calculate grid dimensions for blueprint generation
        const int SLICE_SIZE = 32;
        int gridCols = Mathf.CeilToInt((float)processed.width / SLICE_SIZE);
        int gridRows = Mathf.CeilToInt((float)processed.height / SLICE_SIZE);
        Debug.Log($"[RENDER] Grid dimensions: {gridCols} cols x {gridRows} rows");

        Debug.Log($"[RENDER] Slicing complete: Mode={effectiveSliceMode}, Created {slices.Count} slice(s) (before filtering)");

        // For walls in SliceToGrid mode ONLY: generate both _B (bottom kept) and _T (top kept) variants
        // (SliceToGridFullHeight skips this - it keeps full height)
        if (pieceType == BuildingPieceType.Wall && wallScaleMode == WallScaleMode.SliceToGrid && autoScaleWalls)
        {
            Debug.Log($"[RENDER] Wall SliceToGrid: Generating _B and _T variants for {slices.Count} slices");
            List<SliceData> expandedSlices = new List<SliceData>();

            for (int i = 0; i < slices.Count; i++)
            {
                SliceData slice = slices[i];

                if (slice.texture.height > 64)
                {
                    // Generate _B variant (keep bottom 64px, crop from top)
                    Texture2D croppedB = CropToHeight(slice.texture, 64, keepBottom: true);
                    SliceData sliceB = new SliceData
                    {
                        texture = croppedB,
                        sliceIndex = slice.sliceIndex,
                        nameSuffix = slice.nameSuffix + "_B"
                    };
                    expandedSlices.Add(sliceB);
                    Debug.Log($"[RENDER] Slice {i}_B: Cropped to {croppedB.width}x{croppedB.height} (bottom kept)");

                    // Generate _T variant (keep top 64px, crop from bottom)
                    Texture2D croppedT = CropToHeight(slice.texture, 64, keepBottom: false);
                    SliceData sliceT = new SliceData
                    {
                        texture = croppedT,
                        sliceIndex = slice.sliceIndex,
                        nameSuffix = slice.nameSuffix + "_T"
                    };
                    expandedSlices.Add(sliceT);
                    Debug.Log($"[RENDER] Slice {i}_T: Cropped to {croppedT.width}x{croppedT.height} (top kept)");

                    // Clean up original slice texture
                    if (slice.texture != processed)
                    {
                        DestroyImmediate(slice.texture);
                    }
                }
                else if (slice.texture.height != 64)
                {
                    // Slice is shorter than 64 - just crop/pad it once (no B/T variants needed)
                    Texture2D cropped = CropToHeight(slice.texture, 64, keepBottom: true);
                    if (cropped != slice.texture)
                    {
                        DestroyImmediate(slice.texture);
                        slice.texture = cropped;
                    }
                    expandedSlices.Add(slice);
                    Debug.Log($"[RENDER] Slice {i}: Adjusted to {cropped.width}x{cropped.height}");
                }
                else
                {
                    // Already 64px height - keep as is
                    expandedSlices.Add(slice);
                }
            }

            slices = expandedSlices;
            Debug.Log($"[RENDER] Wall SliceToGrid: Expanded to {slices.Count} total slices");
        }

        // Filter out empty (100% transparent) slices
        Debug.Log("[RENDER] Filtering empty slices...");
        List<SliceData> nonEmptySlices = new List<SliceData>();
        int skippedCount = 0;

        foreach (SliceData slice in slices)
        {
            if (IsTextureEmpty(slice.texture))
            {
                // Slice is 100% transparent - skip it
                Debug.Log($"  [SKIP] Empty slice {slice.sliceIndex} (100% transparent)");

                // Cleanup the empty texture
                if (slice.texture != processed)
                {
                    DestroyImmediate(slice.texture);
                }

                skippedCount++;
            }
            else
            {
                // Slice has content - keep it
                nonEmptySlices.Add(slice);
            }
        }

        Debug.Log($"[RENDER] Filtered: {nonEmptySlices.Count} non-empty slices, {skippedCount} empty slices skipped");

        // Save each non-empty slice with sequential IDs
        Debug.Log("[SAVE] Starting save operations...");
        int currentItemId = itemId;

        // Track tiles for blueprint generation
        List<BlueprintTileData> blueprintTiles = new List<BlueprintTileData>();

        foreach (SliceData slice in nonEmptySlices)
        {
            try
            {
                // For walls: solidify semi-transparent pixels so walls fill their expected space
                if (pieceType == BuildingPieceType.Wall)
                {
                    SolidifyWallPixels(slice.texture);
                }

                // Convert transparent to black AFTER slicing (per-slice)
                ConvertTransparentToBlack(slice.texture);

                // Use configured offset values from UI
                int sliceOffsetX = customOriginX;
                int sliceOffsetY = customOriginY;

                // Generate unique name for this slice
                string sliceItemKey = itemKey + slice.nameSuffix;

                // Output directory (uses helper for building piece support)
                string outputDir = GetItemOutputDirectory(currentItemId);

                Debug.Log($"[SAVE] Creating directory: {outputDir}");
                Directory.CreateDirectory(outputDir);
                Debug.Log($"[SAVE] Directory exists: {Directory.Exists(outputDir)}");

                string pngPath = Path.Combine(outputDir, $"{sliceItemKey}.png");
                string jsonPath = Path.Combine(outputDir, $"{sliceItemKey}.json");

                byte[] pngBytes = slice.texture.EncodeToPNG();

                Debug.Log($"[SAVE] Writing PNG: {pngPath}");
                File.WriteAllBytes(pngPath, pngBytes);
                Debug.Log($"[SAVE] PNG written successfully, size: {new FileInfo(pngPath).Length} bytes");

                // Save normal map PNG if available
                if (normalSlices != null)
                {
                    SliceData normalSlice = normalSlices.Find(ns => ns.sliceIndex == slice.sliceIndex);
                    if (normalSlice != null && normalSlice.texture != null)
                    {
                        string normalPngPath = Path.Combine(outputDir, $"{sliceItemKey}_normal.png");
                        byte[] normalPngBytes = normalSlice.texture.EncodeToPNG();
                        File.WriteAllBytes(normalPngPath, normalPngBytes);
                        Debug.Log($"[SAVE] Normal map saved: {normalPngPath}");
                    }
                }

                // Save height map PNG if available
                if (heightSlices != null)
                {
                    SliceData heightSlice = heightSlices.Find(hs => hs.sliceIndex == slice.sliceIndex);
                    if (heightSlice != null && heightSlice.texture != null)
                    {
                        string heightPngPath = Path.Combine(outputDir, $"{sliceItemKey}_height.png");
                        byte[] heightPngBytes = heightSlice.texture.EncodeToPNG();
                        File.WriteAllBytes(heightPngPath, heightPngBytes);
                        Debug.Log($"[SAVE] Height map saved: {heightPngPath}");
                    }
                }

                // Save shadow mask PNG if available
                if (shadowSlices != null)
                {
                    SliceData shadowSlice = shadowSlices.Find(ss => ss.sliceIndex == slice.sliceIndex);
                    if (shadowSlice != null && shadowSlice.texture != null)
                    {
                        string shadowPngPath = Path.Combine(outputDir, $"{sliceItemKey}_shadow.png");
                        byte[] shadowPngBytes = shadowSlice.texture.EncodeToPNG();
                        File.WriteAllBytes(shadowPngPath, shadowPngBytes);
                        Debug.Log($"[SAVE] Shadow mask saved: {shadowPngPath}");
                    }
                }



                // Generate metadata (uses slice-specific offsets)
                Debug.Log($"[SAVE] Writing JSON: {jsonPath}");
                GenerateMetadata(slice.texture, jsonPath, sliceItemKey, currentItemId, sliceOffsetX, sliceOffsetY);

                // Verify JSON was written
                if (File.Exists(jsonPath))
                {
                    Debug.Log($"[SAVE] JSON verified: {jsonPath}");
                }
                else
                {
                    Debug.LogError($"[SAVE] JSON MISSING after write: {jsonPath}");
                }

                // Update manifest with this item (uses helper for building piece support)
                string relativePathForManifest = GetManifestRelativePath(currentItemId, $"{sliceItemKey}.png");
                UpdateManifest(sliceItemKey, currentItemId, relativePathForManifest);

                Debug.Log($"[OK] Saved slice {slice.sliceIndex}: {sliceItemKey} (ID: {currentItemId}) to {outputDir}");

                // Track tile for blueprint generation
                // CentrED uses 0-based static indices, not full asset IDs
                // Full asset ID = 100000 + static index, so we subtract 100000
                const int STATIC_ID_BASE = 100000;
                if (generateBlueprint && sliceMode != SliceMode.None)
                {
                    // Calculate grid position from slice index
                    // Slices are created in row-major order (left-to-right, top-to-bottom)
                    // Y is inverted: image top (row 0) maps to highest Y value
                    short tileX = (short)(slice.sliceIndex % gridCols);
                    short imageRow = (short)(slice.sliceIndex / gridCols);
                    short tileY = (short)(gridRows - 1 - imageRow); // Invert Y axis

                    blueprintTiles.Add(new BlueprintTileData
                    {
                        itemId = currentItemId - STATIC_ID_BASE, // Convert to static index for CentrED
                        itemName = sliceItemKey,
                        x = tileX,
                        y = tileY,
                        z = 0
                    });
                }

                // Generate under-stairs variants for walls (single-angle is always front-facing)
                if (pieceType == BuildingPieceType.Wall && generateUnderStairsWalls)
                {
                    currentItemId++; // Move to next ID before generating variants
                    int underStairsCount = GenerateUnderStairsVariants(slice.texture, sliceItemKey, currentItemId, sliceOffsetX, sliceOffsetY);
                    currentItemId += underStairsCount - 1; // -1 because the finally block will add 1
                    Debug.Log($"[UnderStairs] Generated {underStairsCount} under-stairs variants");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[SAVE ERROR] Failed to save slice {slice.sliceIndex}: {e.Message}");
                Debug.LogError($"[SAVE ERROR] Stack trace: {e.StackTrace}");
            }
            finally
            {
                // Cleanup slice texture (but not the original processed texture)
                if (slice.texture != processed)
                {
                    DestroyImmediate(slice.texture);
                }

                // Increment ID for next slice
                currentItemId++;
            }
        }

        Debug.Log($"=== Render complete: {nonEmptySlices.Count} items created (IDs {itemId} to {currentItemId - 1}) ===");
        if (skippedCount > 0)
        {
            Debug.Log($"    ({skippedCount} empty slices were skipped)");
        }

        // Generate blueprint if enabled and we have sliced tiles
        if (generateBlueprint && blueprintTiles.Count > 0)
        {
            GenerateBlueprintXml(blueprintTiles, itemKey);
        }

        // Restore original transform
        targetObject.transform.position = originalPos;
        targetObject.transform.rotation = originalRot;
        targetObject.transform.localScale = originalScale;

        // Cleanup temporary textures
        DestroyImmediate(renderedImage);
        if (processed != null && processed != renderedImage)
        {
            DestroyImmediate(processed);
        }
        if (normalRenderedImage != null) DestroyImmediate(normalRenderedImage);
        if (processedNormal != null) DestroyImmediate(processedNormal);
        if (normalSlices != null)
        {
            foreach (var ns in normalSlices)
            {
                if (ns.texture != null) DestroyImmediate(ns.texture);
            }
        }
        if (heightRenderedImage != null) DestroyImmediate(heightRenderedImage);
        if (processedHeight != null) DestroyImmediate(processedHeight);
        if (heightSlices != null)
        {
            foreach (var hs in heightSlices)
            {
                if (hs.texture != null) DestroyImmediate(hs.texture);
            }
        }
        if (shadowRenderedImage != null) DestroyImmediate(shadowRenderedImage);
        if (processedShadow != null) DestroyImmediate(processedShadow);
        if (shadowSlices != null)
        {
            foreach (var ss in shadowSlices)
            {
                if (ss.texture != null) DestroyImmediate(ss.texture);
            }
        }

        // === COMPONENT INTEGRATION: Save settings and mark as rendered ===
        var config = targetObject.GetComponent<StaticItemRenderConfig>();
        if (config != null)
        {
            // Save current settings to component
            SaveToComponent(config);

            // Mark as rendered with metadata
            string outputDir = Path.Combine(outputBasePath, $"item_{itemId}");
            config.MarkRendered(outputDir, nonEmptySlices.Count);

            EditorUtility.SetDirty(config);
            Debug.Log($"[StaticItemRenderer] Saved render settings to component");
        }

        // Optionally move to archive
        if (config != null)
        {
            MoveToRenderedArchive(targetObject);
        }
    }

    /// <summary>
    /// Renders the target object at multiple angles (0°, 90°, 180°, 270°).
    /// Used for building pieces that need to be viewed from different directions.
    /// Camera and lighting remain static; the object is rotated.
    /// </summary>
    int RenderMultipleAngles()
    {
        if (targetObject == null)
        {
            Debug.LogError("No target object selected!");
            return 0;
        }

        if (renderCamera == null)
        {
            Debug.LogError("Render camera not set up. Click 'Setup Render Scene' first.");
            return 0;
        }

        Debug.Log($"\n=== Multi-Angle Rendering: {targetObject.name} ===");

        List<float> anglesToRender = new List<float>();
        List<string> angleNames = new List<string>();
        List<SliceMode> sliceModes = new List<SliceMode>();

        // Determine slice modes based on piece type
        // Walls: Front/Back = Vertical (32px columns), Side = WallHorizontal (32px and 64px rows)
        // Stairs: All angles use None (single 32x32 tile, no slicing)
        SliceMode frontBackMode = (pieceType == BuildingPieceType.Stairs) ? SliceMode.None : SliceMode.Vertical;
        SliceMode sideMode = (pieceType == BuildingPieceType.Stairs) ? SliceMode.None : SliceMode.WallHorizontal;

        if (renderFront) { anglesToRender.Add(0f); angleNames.Add("Front"); sliceModes.Add(frontBackMode); }
        if (renderSide) { anglesToRender.Add(90f); angleNames.Add("Side"); sliceModes.Add(sideMode); }
        if (renderBack) { anglesToRender.Add(180f); angleNames.Add("Back"); sliceModes.Add(frontBackMode); }
        if (renderOtherSide) { anglesToRender.Add(270f); angleNames.Add("OtherSide"); sliceModes.Add(sideMode); }

        // For multi-angle rendering, we'll calculate auto-scale PER ANGLE in RenderAtAngle
        // because rotating the object changes its rendered dimensions
        // Just set a flag here to indicate auto-scale should be calculated per-angle
        // Auto-calculate height if not manually overridden
        if (tiledata_height == 0 && targetObject != null)
            tiledata_height = ComputeGameZHeight(targetObject);

        bool calculateAutoScalePerAngle = autoScaleWalls && isBuildingPiece &&
            (pieceType == BuildingPieceType.Wall || pieceType == BuildingPieceType.Stairs);

        if (calculateAutoScalePerAngle)
        {
            Debug.Log($"[AutoScale] Auto-scale enabled for {pieceType} - will calculate per-angle");
        }

        // Reset computed scale - will be calculated per-angle
        computedAutoScale = Vector3.one;

        // Initialize capture helpers once for all angles
        if (!SpriteGeneration.Rendering.NormalCaptureHelper.Initialize())
            Debug.LogWarning("NormalCaptureHelper failed to initialize.");
        if (!SpriteGeneration.Rendering.HeightCaptureHelper.Initialize())
            Debug.LogWarning("HeightCaptureHelper failed to initialize.");

        int successCount = 0;
        int totalItemsGenerated = 0;
        string baseKey = itemKey;
        int currentId = itemId;

        for (int i = 0; i < anglesToRender.Count; i++)
        {
            float angle = anglesToRender[i];
            string angleName = angleNames[i];
            SliceMode angleSliceMode = sliceModes[i];

            Debug.Log($"\n--- Rendering angle: {angleName} ({angle}°) with {angleSliceMode} slicing (starting ID: {currentId}) ---");

            int itemsGenerated;

            // Special handling for wall side angles (90°/270°) with auto-scale enabled
            bool isSideAngle = (Mathf.Abs(angle - 90f) < 1f) || (Mathf.Abs(angle - 270f) < 1f);
            bool useWallSideRendering = isSideAngle && pieceType == BuildingPieceType.Wall && autoScaleWalls;

            if (useWallSideRendering)
            {
                Debug.Log($"[WallSide] Using special wall side rendering for {angleName} ({angle}°)");
                itemsGenerated = RenderWallSideAngle(angle, angleName, baseKey, currentId);
            }
            else
            {
                // Render with rotation applied to object and automatic slicing
                itemsGenerated = RenderAtAngle(angle, angleName, baseKey, currentId, angleSliceMode);
            }

            if (itemsGenerated > 0)
            {
                successCount++;
                totalItemsGenerated += itemsGenerated;
                currentId += itemsGenerated; // Advance ID by number of slices generated
            }
            else if (itemsGenerated == 0)
            {
                Debug.LogWarning($"[WARN] Angle {angleName} produced no visible slices");
            }
        }

        Debug.Log($"\n=== Multi-Angle Render Complete: {successCount}/{anglesToRender.Count} angles successful, {totalItemsGenerated} total items generated ===");

        return successCount;
    }

    /// <summary>
    /// Renders the target object at a specific rotation angle.
    /// </summary>
    /// <param name="rotationAngle">Y-axis rotation angle in degrees</param>
    /// <param name="angleSuffix">Suffix to append to the item key (e.g., "Front", "Side")</param>
    /// <param name="baseKey">Base item key name</param>
    /// <param name="currentId">Starting item ID for this render</param>
    /// <param name="overrideSliceMode">Optional slice mode override. If null, uses the global sliceMode setting.</param>
    /// <returns>Number of items generated (slices saved), or -1 on failure</returns>
    int RenderAtAngle(float rotationAngle, string angleSuffix, string baseKey, int currentId, SliceMode? overrideSliceMode = null)
    {
        // Store original transform
        Vector3 originalPos = targetObject.transform.position;
        Quaternion originalRot = targetObject.transform.rotation;
        Vector3 originalScale = targetObject.transform.localScale;

        // Position object at origin with rotation
        targetObject.transform.position = Vector3.zero;
        targetObject.transform.rotation = Quaternion.Euler(0f, rotationAngle, 0f);

        // Calculate and apply auto-scale PER ANGLE (because rotation changes rendered dimensions)
        if (autoScaleWalls && isBuildingPiece && (pieceType == BuildingPieceType.Wall || pieceType == BuildingPieceType.Stairs))
        {
            Debug.Log($"[AutoScale] Calculating auto-scale for {pieceType} at angle {rotationAngle}°...");

            // Pre-render at THIS rotation to measure dimensions
            Vector2Int measuredDimensions = PreRenderAndMeasureDimensionsAtCurrentTransform();

            if (measuredDimensions.x > 0 && measuredDimensions.y > 0)
            {
                Debug.Log($"[AutoScale] === Processing angle {rotationAngle}° ===");
                Debug.Log($"[AutoScale] Measured dimensions: {measuredDimensions.x}x{measuredDimensions.y}");

                computedAutoScale = CalculateAutoScale(measuredDimensions);

                // At 90°/270° rotation, the object's local X and Z axes swap in screen space
                Vector3 adjustedScale = computedAutoScale;
                bool isSideAngle = (Mathf.Abs(rotationAngle - 90f) < 5f) || (Mathf.Abs(rotationAngle - 270f) < 5f);
                Debug.Log($"[AutoScale] Angle {rotationAngle}° isSideAngle={isSideAngle}");

                if (isSideAngle)
                {
                    adjustedScale = new Vector3(computedAutoScale.z, computedAutoScale.y, computedAutoScale.x);
                    Debug.Log($"[AutoScale] Side angle {rotationAngle}° - swapped X/Z: {computedAutoScale} -> {adjustedScale}");
                }

                Vector3 newScale = Vector3.Scale(originalScale, adjustedScale);
                targetObject.transform.localScale = newScale;

                Debug.Log($"[AutoScale] Original scale: {originalScale}");
                Debug.Log($"[AutoScale] Computed scale: {computedAutoScale}");
                Debug.Log($"[AutoScale] Adjusted scale: {adjustedScale}");
                Debug.Log($"[AutoScale] Applied scale (iteration 1): {newScale}");

                // ITERATIVE CORRECTION: With 60° camera pitch, all axes are coupled.
                // This gets us close to target - 2D scaling in ForceResizeToTarget will finish the job.
                if (pieceType == BuildingPieceType.Stairs)
                {
                    const int TARGET = 32;
                    const int MAX_ITERATIONS = 3;

                    for (int iter = 0; iter < MAX_ITERATIONS; iter++)
                    {
                        Vector2Int currentDimensions = PreRenderAndMeasureDimensionsAtCurrentTransform();
                        Debug.Log($"[AutoScale] Iteration {iter + 1}: measured {currentDimensions.x}x{currentDimensions.y}");

                        // If close enough, stop iterating - 2D scaling will handle the rest
                        if (Mathf.Abs(currentDimensions.x - TARGET) <= 2 && Mathf.Abs(currentDimensions.y - TARGET) <= 2)
                        {
                            Debug.Log($"[AutoScale] Close enough at iteration {iter + 1}, 2D scaling will finish");
                            break;
                        }

                        float widthRatio = (float)TARGET / currentDimensions.x;
                        float heightRatio = (float)TARGET / currentDimensions.y;
                        Debug.Log($"[AutoScale] Correction: widthRatio={widthRatio:F3}, heightRatio={heightRatio:F3}");

                        Vector3 currentScale = targetObject.transform.localScale;

                        if (isSideAngle)
                        {
                            currentScale.z *= widthRatio;
                            currentScale.y *= heightRatio;
                            currentScale.x *= heightRatio;
                        }
                        else
                        {
                            currentScale.x *= widthRatio;
                            currentScale.y *= heightRatio;
                            currentScale.z *= heightRatio;
                        }

                        targetObject.transform.localScale = currentScale;
                        Debug.Log($"[AutoScale] New scale: {currentScale}");
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[AutoScale] Pre-render failed at {rotationAngle}°, proceeding without auto-scale");
                computedAutoScale = Vector3.one;
            }
        }

        // Render
        renderCamera.targetTexture = renderTexture;
        renderCamera.Render();

        // Read pixels
        int resolution = CalculatedRenderResolution;
        RenderTexture.active = renderTexture;
        Texture2D renderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
        renderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
        renderedImage.Apply();
        RenderTexture.active = null;

        // Normal map capture (same object position, same camera)
        Texture2D normalRenderedImage = null;
        bool captureNormals = SpriteGeneration.Rendering.NormalCaptureHelper.IsInitialized;
        if (captureNormals)
        {
            var savedMats = SpriteGeneration.Rendering.NormalCaptureHelper.SwapMaterials();
            Color savedClearColor = renderCamera.backgroundColor;
            renderCamera.backgroundColor = new Color(0.5f, 0.5f, 1.0f, 0f);

            renderCamera.Render();

            RenderTexture.active = renderTexture;
            normalRenderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
            normalRenderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            normalRenderedImage.Apply();
            RenderTexture.active = null;

            renderCamera.backgroundColor = savedClearColor;
            SpriteGeneration.Rendering.NormalCaptureHelper.RestoreMaterials(savedMats);
        }

        // Height map capture (same object position, same camera) — grayscale surface height
        Texture2D heightRenderedImage = null;
        bool captureHeights = SpriteGeneration.Rendering.HeightCaptureHelper.IsInitialized;
        if (captureHeights)
        {
            var savedMats = SpriteGeneration.Rendering.HeightCaptureHelper.SwapMaterials();
            Color savedClearColor = renderCamera.backgroundColor;
            renderCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);

            renderCamera.Render();

            RenderTexture.active = renderTexture;
            heightRenderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
            heightRenderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            heightRenderedImage.Apply();
            RenderTexture.active = null;

            renderCamera.backgroundColor = savedClearColor;
            SpriteGeneration.Rendering.HeightCaptureHelper.RestoreMaterials(savedMats);
        }

        renderCamera.targetTexture = null;

        Debug.Log($"[OK] Rendered to texture at {resolution}x{resolution}");

        // Process image
        Rect diffuseContentBounds = GetContentBounds(renderedImage);
        Texture2D processed = ProcessImage(renderedImage);

        if (processed == null)
        {
            Debug.LogError("[RENDER] ProcessImage returned null - aborting!");
            targetObject.transform.position = originalPos;
            targetObject.transform.rotation = originalRot;
            targetObject.transform.localScale = originalScale;
            DestroyImmediate(renderedImage);
            if (normalRenderedImage != null) DestroyImmediate(normalRenderedImage);
            if (heightRenderedImage != null) DestroyImmediate(heightRenderedImage);
            return -1;
        }

        // Process normal map: same crop bounds as diffuse, no chunking
        Texture2D processedNormal = null;
        if (normalRenderedImage != null && diffuseContentBounds.width > 0 && diffuseContentBounds.height > 0)
        {
            processedNormal = CropTexture(normalRenderedImage, diffuseContentBounds);
            DestroyImmediate(normalRenderedImage);
            normalRenderedImage = null;

            if (processedNormal != null)
            {
                Texture2D alphaTransferred = SpriteGeneration.Rendering.NormalCaptureHelper.TransferAlpha(processedNormal, processed);
                DestroyImmediate(processedNormal);
                processedNormal = alphaTransferred;
            }
        }

        // Process height map: same crop bounds as diffuse, no chunking
        Texture2D processedHeight = null;
        if (heightRenderedImage != null && diffuseContentBounds.width > 0 && diffuseContentBounds.height > 0)
        {
            processedHeight = CropTexture(heightRenderedImage, diffuseContentBounds);
            DestroyImmediate(heightRenderedImage);
            heightRenderedImage = null;

            if (processedHeight != null)
            {
                Texture2D alphaTransferred = SpriteGeneration.Rendering.HeightCaptureHelper.TransferAlpha(processedHeight, processed);
                DestroyImmediate(processedHeight);
                processedHeight = alphaTransferred;
            }
        }

        // Force resize to exact target dimensions if auto-scaling is enabled
        // Skip resize for walls in SliceToGrid mode (we'll slice first, then crop each slice)
        bool shouldForceResizeMulti = autoScaleWalls && isBuildingPiece &&
            ((pieceType == BuildingPieceType.Wall && wallScaleMode == WallScaleMode.SingleTile) ||
             pieceType == BuildingPieceType.Stairs);

        if (shouldForceResizeMulti)
        {
            // For walls: apply edge cropping before scaling
            if (pieceType == BuildingPieceType.Wall)
            {
                // Smart crop: only removes semi-transparent edge columns
                if (cropWallEdges && wallEdgeCropPixels > 0)
                {
                    Debug.Log($"[RENDER] Smart crop: scanning up to {wallEdgeCropPixels}px from each edge");
                    Texture2D cropped = CropEdgeColumns(processed, wallEdgeCropPixels);
                    if (cropped != processed)
                    {
                        DestroyImmediate(processed);
                        processed = cropped;
                    }
                }

                // Fixed crop: always remove exact pixels from both edges
                if (fixedEdgeCrop && fixedEdgeCropPixels > 0)
                {
                    Debug.Log($"[RENDER] Fixed crop: removing {fixedEdgeCropPixels}px from each edge");
                    Texture2D cropped = CropEdgeColumnsFixed(processed, fixedEdgeCropPixels);
                    if (cropped != processed)
                    {
                        DestroyImmediate(processed);
                        processed = cropped;
                    }
                }
            }

            int targetWidth = 32;
            // Walls: 64px tall, Stairs: 48px tall (16 Z per stair, 4 stairs per floor)
            int targetHeight = (pieceType == BuildingPieceType.Wall) ? 64 : (pieceType == BuildingPieceType.Stairs) ? 48 : 32;

            Debug.Log($"[RENDER] Auto-scale enabled for {pieceType}, forcing resize to {targetWidth}x{targetHeight}");
            Texture2D resized = ForceResizeToTarget(processed, targetWidth, targetHeight);

            if (resized != processed)
            {
                DestroyImmediate(processed);
                processed = resized;
            }

            Debug.Log($"[RENDER] After force resize: {processed.width}x{processed.height}");

            // Validate stairs corners to check if scaling is correct
            if (pieceType == BuildingPieceType.Stairs)
            {
                ValidateStairsCorners(processed, rotationAngle);
            }
        }

        // For walls in SliceToGrid/SliceToGridFullHeight mode: crop edges and re-scale to grid before slicing
        bool isSliceToGridMode = wallScaleMode == WallScaleMode.SliceToGrid || wallScaleMode == WallScaleMode.SliceToGridFullHeight;
        if (pieceType == BuildingPieceType.Wall && isSliceToGridMode && autoScaleWalls)
        {
            // Smart crop: only removes semi-transparent edge columns
            if (cropWallEdges && wallEdgeCropPixels > 0)
            {
                Debug.Log($"[RENDER] {wallScaleMode} smart crop: scanning up to {wallEdgeCropPixels}px from each edge");
                Texture2D cropped = CropEdgeColumns(processed, wallEdgeCropPixels);
                if (cropped != processed)
                {
                    DestroyImmediate(processed);
                    processed = cropped;
                }
            }

            // Fixed crop: always remove exact pixels from both edges
            if (fixedEdgeCrop && fixedEdgeCropPixels > 0)
            {
                Debug.Log($"[RENDER] {wallScaleMode} fixed crop: removing {fixedEdgeCropPixels}px from each edge");
                Texture2D cropped = CropEdgeColumnsFixed(processed, fixedEdgeCropPixels);
                if (cropped != processed)
                {
                    DestroyImmediate(processed);
                    processed = cropped;
                }
            }

            // Re-scale width to nearest 32px multiple (since we may have cropped)
            int targetTiles = Mathf.Max(1, Mathf.RoundToInt((float)processed.width / 32f));
            int targetWidth = targetTiles * 32;
            if (processed.width != targetWidth)
            {
                Debug.Log($"[RENDER] {wallScaleMode}: Re-scaling width from {processed.width}px to {targetWidth}px ({targetTiles} tiles)");
                Texture2D scaled = ScaleTexture(processed, targetWidth, processed.height);
                if (scaled != processed)
                {
                    DestroyImmediate(processed);
                    processed = scaled;
                }
            }
        }

        // Apply slicing - use override mode if provided, otherwise use global sliceMode
        // For walls in SliceToGrid/SliceToGridFullHeight mode, use Vertical slicing
        SliceMode effectiveSliceMode = overrideSliceMode ?? sliceMode;
        if (pieceType == BuildingPieceType.Wall && isSliceToGridMode && autoScaleWalls)
        {
            effectiveSliceMode = SliceMode.Vertical;
            Debug.Log($"[RENDER] Wall {wallScaleMode}: Using Vertical slicing for {processed.width}x{processed.height}");
        }
        List<SliceData> slices = SliceTexture(processed, effectiveSliceMode);

        // Slice normal map identically if available
        List<SliceData> normalSlices = null;
        if (processedNormal != null)
        {
            normalSlices = SliceTexture(processedNormal, effectiveSliceMode);
            Debug.Log($"[RENDER] Normal map sliced: {normalSlices.Count} slices");
        }

        // Slice height map identically if available
        List<SliceData> heightSlices = null;
        if (processedHeight != null)
        {
            heightSlices = SliceTexture(processedHeight, effectiveSliceMode);
            Debug.Log($"[RENDER] Height map sliced: {heightSlices.Count} slices");
        }

        // For walls in SliceToGrid mode ONLY: generate both _B (bottom kept) and _T (top kept) variants
        // (SliceToGridFullHeight skips this - it keeps full height)
        if (pieceType == BuildingPieceType.Wall && wallScaleMode == WallScaleMode.SliceToGrid && autoScaleWalls)
        {
            Debug.Log($"[RENDER] Wall SliceToGrid: Generating _B and _T variants for {slices.Count} slices");
            List<SliceData> expandedSlices = new List<SliceData>();

            for (int i = 0; i < slices.Count; i++)
            {
                SliceData slice = slices[i];

                if (slice.texture.height > 64)
                {
                    // Generate _B variant (keep bottom 64px, crop from top)
                    Texture2D croppedB = CropToHeight(slice.texture, 64, keepBottom: true);
                    SliceData sliceB = new SliceData
                    {
                        texture = croppedB,
                        sliceIndex = slice.sliceIndex,
                        nameSuffix = slice.nameSuffix + "_B"
                    };
                    expandedSlices.Add(sliceB);
                    Debug.Log($"[RENDER] Slice {i}_B: Cropped to {croppedB.width}x{croppedB.height} (bottom kept)");

                    // Generate _T variant (keep top 64px, crop from bottom)
                    Texture2D croppedT = CropToHeight(slice.texture, 64, keepBottom: false);
                    SliceData sliceT = new SliceData
                    {
                        texture = croppedT,
                        sliceIndex = slice.sliceIndex,
                        nameSuffix = slice.nameSuffix + "_T"
                    };
                    expandedSlices.Add(sliceT);
                    Debug.Log($"[RENDER] Slice {i}_T: Cropped to {croppedT.width}x{croppedT.height} (top kept)");

                    // Clean up original slice texture
                    if (slice.texture != processed)
                    {
                        DestroyImmediate(slice.texture);
                    }
                }
                else if (slice.texture.height != 64)
                {
                    // Slice is shorter than 64 - just crop/pad it once (no B/T variants needed)
                    Texture2D cropped = CropToHeight(slice.texture, 64, keepBottom: true);
                    if (cropped != slice.texture)
                    {
                        DestroyImmediate(slice.texture);
                        slice.texture = cropped;
                    }
                    expandedSlices.Add(slice);
                    Debug.Log($"[RENDER] Slice {i}: Adjusted to {cropped.width}x{cropped.height}");
                }
                else
                {
                    // Already 64px height - keep as is
                    expandedSlices.Add(slice);
                }
            }

            slices = expandedSlices;
            Debug.Log($"[RENDER] Wall SliceToGrid: Expanded to {slices.Count} total slices");
        }

        // Filter empty slices
        List<SliceData> nonEmptySlices = new List<SliceData>();
        foreach (SliceData slice in slices)
        {
            if (!IsTextureEmpty(slice.texture))
            {
                nonEmptySlices.Add(slice);
            }
            else if (slice.texture != processed)
            {
                DestroyImmediate(slice.texture);
            }
        }

        // Save each non-empty slice
        int sliceItemId = currentId;
        string angleKey = string.IsNullOrEmpty(angleSuffix) ? baseKey : $"{baseKey}_{angleSuffix}";

        foreach (SliceData slice in nonEmptySlices)
        {
            // For walls: solidify semi-transparent pixels so walls fill their expected space
            if (pieceType == BuildingPieceType.Wall)
            {
                SolidifyWallPixels(slice.texture);
            }

            ConvertTransparentToBlack(slice.texture);

            string sliceItemKey = angleKey + slice.nameSuffix;
            string outputDir = GetItemOutputDirectory(sliceItemId);
            Directory.CreateDirectory(outputDir);

            string pngPath = Path.Combine(outputDir, $"{sliceItemKey}.png");
            string jsonPath = Path.Combine(outputDir, $"{sliceItemKey}.json");

            byte[] pngBytes = slice.texture.EncodeToPNG();
            File.WriteAllBytes(pngPath, pngBytes);

            // Save normal map PNG if available
            if (normalSlices != null)
            {
                SliceData normalSlice = normalSlices.Find(ns => ns.sliceIndex == slice.sliceIndex);
                if (normalSlice != null && normalSlice.texture != null)
                {
                    string normalPngPath = Path.Combine(outputDir, $"{sliceItemKey}_normal.png");
                    byte[] normalPngBytes = normalSlice.texture.EncodeToPNG();
                    File.WriteAllBytes(normalPngPath, normalPngBytes);
                    Debug.Log($"[SAVE] Normal map saved: {normalPngPath}");
                }
            }

            // Save height map PNG if available
            if (heightSlices != null)
            {
                SliceData heightSlice = heightSlices.Find(hs => hs.sliceIndex == slice.sliceIndex);
                if (heightSlice != null && heightSlice.texture != null)
                {
                    string heightPngPath = Path.Combine(outputDir, $"{sliceItemKey}_height.png");
                    byte[] heightPngBytes = heightSlice.texture.EncodeToPNG();
                    File.WriteAllBytes(heightPngPath, heightPngBytes);
                    Debug.Log($"[SAVE] Height map saved: {heightPngPath}");
                }
            }

            // Generate metadata (include rotation angle for reference)
            GenerateMetadata(slice.texture, jsonPath, sliceItemKey, sliceItemId, customOriginX, customOriginY, rotationAngle);

            // Update manifest
            string relativePathForManifest = GetManifestRelativePath(sliceItemId, $"{sliceItemKey}.png");
            UpdateManifest(sliceItemKey, sliceItemId, relativePathForManifest);

            Debug.Log($"[OK] Saved: {sliceItemKey} (ID: {sliceItemId})");

            // Generate under-stairs variants for front/back walls only (0° and 180°)
            bool isFrontBackWall = (Mathf.Approximately(rotationAngle, 0f) || Mathf.Approximately(rotationAngle, 180f));
            if (pieceType == BuildingPieceType.Wall && generateUnderStairsWalls && isFrontBackWall)
            {
                sliceItemId++; // Move to next ID before generating variants
                int underStairsCount = GenerateUnderStairsVariants(slice.texture, sliceItemKey, sliceItemId, customOriginX, customOriginY);
                sliceItemId += underStairsCount - 1; // -1 because we add 1 at the end of loop
                Debug.Log($"[UnderStairs] Generated {underStairsCount} under-stairs variants for {sliceItemKey}");
            }

            if (slice.texture != processed)
            {
                DestroyImmediate(slice.texture);
            }

            sliceItemId++;
        }

        // Restore original transform
        targetObject.transform.position = originalPos;
        targetObject.transform.rotation = originalRot;
        targetObject.transform.localScale = originalScale;

        // Cleanup
        DestroyImmediate(renderedImage);
        if (processed != null)
        {
            DestroyImmediate(processed);
        }
        if (normalRenderedImage != null) DestroyImmediate(normalRenderedImage);
        if (processedNormal != null) DestroyImmediate(processedNormal);
        if (normalSlices != null)
        {
            foreach (var ns in normalSlices)
            {
                if (ns.texture != null) DestroyImmediate(ns.texture);
            }
        }
        if (heightRenderedImage != null) DestroyImmediate(heightRenderedImage);
        if (processedHeight != null) DestroyImmediate(processedHeight);
        if (heightSlices != null)
        {
            foreach (var hs in heightSlices)
            {
                if (hs.texture != null) DestroyImmediate(hs.texture);
            }
        }

        // Return total items generated (slices + under-stairs variants)
        // sliceItemId has been incremented for each item saved
        return sliceItemId - currentId;
    }

    /// <summary>
    /// Special rendering for wall side angles (90°/270°).
    /// Creates 8px wide walls with left/right alignment variants at 32px and 64px heights.
    /// </summary>
    /// <param name="rotationAngle">Y-axis rotation angle (90 or 270)</param>
    /// <param name="angleSuffix">Suffix for the angle (e.g., "Side", "OtherSide")</param>
    /// <param name="baseKey">Base item key name</param>
    /// <param name="currentId">Starting item ID</param>
    /// <returns>Number of items generated (4 variants: L32, R32, L64, R64)</returns>
    int RenderWallSideAngle(float rotationAngle, string angleSuffix, string baseKey, int currentId)
    {
        const int WALL_SIDE_WIDTH = 10;   // Side walls are 10px wide
        const int TILE_WIDTH = 32;        // Tile canvas is 32px wide
        const int HEIGHT_SHORT = 32;      // Short wall height (base only)
        const int HEIGHT_MED = 48;        // Medium wall height
        const int HEIGHT_TALL = 64;       // Tall wall height (base + wall)

        Debug.Log($"[WallSide] === Rendering wall side at {rotationAngle}° ===");

        // Store original transform
        Vector3 originalPos = targetObject.transform.position;
        Quaternion originalRot = targetObject.transform.rotation;
        Vector3 originalScale = targetObject.transform.localScale;

        // Position object at origin with rotation
        targetObject.transform.position = Vector3.zero;
        targetObject.transform.rotation = Quaternion.Euler(0f, rotationAngle, 0f);

        // Calculate scale to make wall 8px wide
        Vector2Int measuredDimensions = PreRenderAndMeasureDimensionsAtCurrentTransform();
        if (measuredDimensions.x <= 0 || measuredDimensions.y <= 0)
        {
            Debug.LogError($"[WallSide] Pre-render failed at {rotationAngle}°");
            targetObject.transform.position = originalPos;
            targetObject.transform.rotation = originalRot;
            targetObject.transform.localScale = originalScale;
            return -1;
        }

        Debug.Log($"[WallSide] Measured dimensions: {measuredDimensions.x}x{measuredDimensions.y}");

        // Calculate uniform scale to achieve target width
        float scaleForWidth = (float)WALL_SIDE_WIDTH / (float)measuredDimensions.x;

        // At 90°/270° rotation, the object's local X and Z axes swap in screen space
        Vector3 adjustedScale = new Vector3(scaleForWidth, scaleForWidth, scaleForWidth);
        adjustedScale = new Vector3(adjustedScale.z, adjustedScale.y, adjustedScale.x); // Swap X/Z for side angles

        Vector3 newScale = Vector3.Scale(originalScale, adjustedScale);
        targetObject.transform.localScale = newScale;

        Debug.Log($"[WallSide] Scale for {WALL_SIDE_WIDTH}px width: {scaleForWidth:F4}");
        Debug.Log($"[WallSide] Applied scale: {newScale}");

        // Render
        renderCamera.targetTexture = renderTexture;
        renderCamera.Render();

        // Read pixels
        int resolution = CalculatedRenderResolution;
        RenderTexture.active = renderTexture;
        Texture2D renderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
        renderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
        renderedImage.Apply();
        RenderTexture.active = null;

        // Normal map capture
        Texture2D normalRenderedImage = null;
        bool captureNormals = SpriteGeneration.Rendering.NormalCaptureHelper.IsInitialized;
        if (captureNormals)
        {
            var savedMats = SpriteGeneration.Rendering.NormalCaptureHelper.SwapMaterials();
            Color savedClearColor = renderCamera.backgroundColor;
            renderCamera.backgroundColor = new Color(0.5f, 0.5f, 1.0f, 0f);

            renderCamera.Render();

            RenderTexture.active = renderTexture;
            normalRenderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
            normalRenderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            normalRenderedImage.Apply();
            RenderTexture.active = null;

            renderCamera.backgroundColor = savedClearColor;
            SpriteGeneration.Rendering.NormalCaptureHelper.RestoreMaterials(savedMats);
        }

        // Height map capture — grayscale surface height
        Texture2D heightRenderedImage = null;
        bool captureHeights = SpriteGeneration.Rendering.HeightCaptureHelper.IsInitialized;
        if (captureHeights)
        {
            var savedMats = SpriteGeneration.Rendering.HeightCaptureHelper.SwapMaterials();
            Color savedClearColor = renderCamera.backgroundColor;
            renderCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);

            renderCamera.Render();

            RenderTexture.active = renderTexture;
            heightRenderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
            heightRenderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            heightRenderedImage.Apply();
            RenderTexture.active = null;

            renderCamera.backgroundColor = savedClearColor;
            SpriteGeneration.Rendering.HeightCaptureHelper.RestoreMaterials(savedMats);
        }

        renderCamera.targetTexture = null;

        // Compute content bounds before processing (used for normal/height crop)
        Rect diffuseContentBounds = GetContentBounds(renderedImage);

        // Process image (trim, etc.)
        Texture2D processed = ProcessImage(renderedImage);
        DestroyImmediate(renderedImage);

        if (processed == null)
        {
            Debug.LogError("[WallSide] ProcessImage returned null");
            targetObject.transform.position = originalPos;
            targetObject.transform.rotation = originalRot;
            targetObject.transform.localScale = originalScale;
            if (normalRenderedImage != null) DestroyImmediate(normalRenderedImage);
            if (heightRenderedImage != null) DestroyImmediate(heightRenderedImage);
            return -1;
        }

        Debug.Log($"[WallSide] Processed image: {processed.width}x{processed.height}");

        // Process and save normal map for wall side
        if (normalRenderedImage != null && diffuseContentBounds.width > 0 && diffuseContentBounds.height > 0)
        {
            Texture2D croppedNormal = CropTexture(normalRenderedImage, diffuseContentBounds);
            DestroyImmediate(normalRenderedImage);
            normalRenderedImage = null;

            if (croppedNormal != null)
            {
                Texture2D resizedNormal = ForceResizeToTarget(croppedNormal, processed.width, processed.height);
                if (resizedNormal != croppedNormal) DestroyImmediate(croppedNormal);

                Texture2D alphaTransferred = SpriteGeneration.Rendering.NormalCaptureHelper.TransferAlpha(resizedNormal, processed);
                DestroyImmediate(resizedNormal);

                string normalOutputDir = GetItemOutputDirectory(currentId);
                Directory.CreateDirectory(normalOutputDir);
                string normalKey = $"{baseKey}_{angleSuffix}";
                string normalPngPath = Path.Combine(normalOutputDir, $"{normalKey}_normal.png");
                byte[] normalPngBytes = alphaTransferred.EncodeToPNG();
                File.WriteAllBytes(normalPngPath, normalPngBytes);
                DestroyImmediate(alphaTransferred);
                Debug.Log($"[WallSide] Normal map saved: {normalPngPath}");
            }
        }
        if (normalRenderedImage != null) { DestroyImmediate(normalRenderedImage); normalRenderedImage = null; }

        // Process and save height map for wall side
        if (heightRenderedImage != null && diffuseContentBounds.width > 0 && diffuseContentBounds.height > 0)
        {
            Texture2D croppedHeight = CropTexture(heightRenderedImage, diffuseContentBounds);
            DestroyImmediate(heightRenderedImage);
            heightRenderedImage = null;

            if (croppedHeight != null)
            {
                Texture2D resizedHeight = ForceResizeToTarget(croppedHeight, processed.width, processed.height);
                if (resizedHeight != croppedHeight) DestroyImmediate(croppedHeight);

                Texture2D alphaTransferred = SpriteGeneration.Rendering.HeightCaptureHelper.TransferAlpha(resizedHeight, processed);
                DestroyImmediate(resizedHeight);

                string heightOutputDir = GetItemOutputDirectory(currentId);
                Directory.CreateDirectory(heightOutputDir);
                string heightKey = $"{baseKey}_{angleSuffix}";
                string heightPngPath = Path.Combine(heightOutputDir, $"{heightKey}_height.png");
                byte[] heightPngBytes = alphaTransferred.EncodeToPNG();
                File.WriteAllBytes(heightPngPath, heightPngBytes);
                DestroyImmediate(alphaTransferred);
                Debug.Log($"[WallSide] Height map saved: {heightPngPath}");
            }
        }
        if (heightRenderedImage != null) { DestroyImmediate(heightRenderedImage); heightRenderedImage = null; }

        // Force the width to exactly target width (bilinear scale)
        Texture2D scaledWidth = ForceResizeToTarget(processed, WALL_SIDE_WIDTH, processed.height);
        if (scaledWidth != processed)
        {
            DestroyImmediate(processed);
            processed = scaledWidth;
        }
        Debug.Log($"[WallSide] After force resize to {WALL_SIDE_WIDTH}px width: {processed.width}x{processed.height}");

        string angleKey = $"{baseKey}_{angleSuffix}";
        int sliceItemId = currentId;
        int itemsGenerated = 0;

        // Slice horizontally into 32px tall rows (wall extends vertically on screen)
        // For each row, generate L (left-aligned) and R (right-aligned) variants
        int numSlices32 = Mathf.CeilToInt((float)processed.height / HEIGHT_SHORT);
        int numSlices48 = Mathf.CeilToInt((float)processed.height / HEIGHT_MED);
        int numSlices64 = Mathf.CeilToInt((float)processed.height / HEIGHT_TALL);

        Debug.Log($"[WallSide] Wall height {processed.height}px -> {numSlices32} slices @32px, {numSlices48} slices @48px, {numSlices64} slices @64px");

        // Generate 32px height slices (horizontal rows from bottom to top)
        for (int sliceIdx = 0; sliceIdx < numSlices32; sliceIdx++)
        {
            int srcY = sliceIdx * HEIGHT_SHORT;
            int sliceHeight = Mathf.Min(HEIGHT_SHORT, processed.height - srcY);

            // Extract this horizontal slice from the source
            Texture2D slice32 = new Texture2D(processed.width, sliceHeight, TextureFormat.ARGB32, false);
            slice32.filterMode = FilterMode.Point;
            Color[] slicePixels = processed.GetPixels(0, srcY, processed.width, sliceHeight);
            slice32.SetPixels(slicePixels);
            slice32.Apply();

            // Generate L and R variants for this slice
            foreach (bool alignLeft in new[] { true, false })
            {
                string alignSuffix = alignLeft ? "_L" : "_R";
                string sliceSuffix = $"_32_{sliceIdx}{alignSuffix}";

                Texture2D variant = CreateWallSideVariant(slice32, TILE_WIDTH, HEIGHT_SHORT, alignLeft);

                if (variant == null || IsTextureEmpty(variant))
                {
                    if (variant != null) DestroyImmediate(variant);
                    continue;
                }

                SolidifyWallPixels(variant);
                ConvertTransparentToBlack(variant);
                SaveWallSideVariant(variant, angleKey, sliceSuffix, sliceItemId, rotationAngle);
                DestroyImmediate(variant);
                sliceItemId++;
                itemsGenerated++;
            }

            DestroyImmediate(slice32);
        }

        // Generate 48px height slices from BOTTOM (slice 0 = bottom 48px, going up)
        Debug.Log($"[WallSide] Generating 48px slices from BOTTOM...");
        for (int sliceIdx = 0; sliceIdx < numSlices48; sliceIdx++)
        {
            int srcY = sliceIdx * HEIGHT_MED;
            int sliceHeight = Mathf.Min(HEIGHT_MED, processed.height - srcY);

            if (sliceHeight <= 0) continue;

            Texture2D slice48 = new Texture2D(processed.width, sliceHeight, TextureFormat.ARGB32, false);
            slice48.filterMode = FilterMode.Point;
            Color[] slicePixels = processed.GetPixels(0, srcY, processed.width, sliceHeight);
            slice48.SetPixels(slicePixels);
            slice48.Apply();

            foreach (bool alignLeft in new[] { true, false })
            {
                string alignSuffix = alignLeft ? "_L" : "_R";
                string sliceSuffix = $"_48_{sliceIdx}{alignSuffix}_B";

                Texture2D variant = CreateWallSideVariant(slice48, TILE_WIDTH, HEIGHT_MED, alignLeft);

                if (variant == null || IsTextureEmpty(variant))
                {
                    if (variant != null) DestroyImmediate(variant);
                    continue;
                }

                SolidifyWallPixels(variant);
                ConvertTransparentToBlack(variant);
                SaveWallSideVariant(variant, angleKey, sliceSuffix, sliceItemId, rotationAngle);
                DestroyImmediate(variant);
                sliceItemId++;
                itemsGenerated++;
            }

            DestroyImmediate(slice48);
        }

        // Generate 48px height slices from TOP (slice 0 = top 48px, going down)
        Debug.Log($"[WallSide] Generating 48px slices from TOP...");
        for (int sliceIdx = 0; sliceIdx < numSlices48; sliceIdx++)
        {
            int srcY = processed.height - ((sliceIdx + 1) * HEIGHT_MED);
            int sliceHeight = HEIGHT_MED;

            if (srcY < 0)
            {
                sliceHeight = HEIGHT_MED + srcY;
                srcY = 0;
            }

            if (sliceHeight <= 0) continue;

            Texture2D slice48 = new Texture2D(processed.width, sliceHeight, TextureFormat.ARGB32, false);
            slice48.filterMode = FilterMode.Point;
            Color[] slicePixels = processed.GetPixels(0, srcY, processed.width, sliceHeight);
            slice48.SetPixels(slicePixels);
            slice48.Apply();

            foreach (bool alignLeft in new[] { true, false })
            {
                string alignSuffix = alignLeft ? "_L" : "_R";
                string sliceSuffix = $"_48_{sliceIdx}{alignSuffix}_T";

                Texture2D variant = CreateWallSideVariant(slice48, TILE_WIDTH, HEIGHT_MED, alignLeft);

                if (variant == null || IsTextureEmpty(variant))
                {
                    if (variant != null) DestroyImmediate(variant);
                    continue;
                }

                SolidifyWallPixels(variant);
                ConvertTransparentToBlack(variant);
                SaveWallSideVariant(variant, angleKey, sliceSuffix, sliceItemId, rotationAngle);
                DestroyImmediate(variant);
                sliceItemId++;
                itemsGenerated++;
            }

            DestroyImmediate(slice48);
        }

        // Generate 64px height slices from BOTTOM (slice 0 = bottom 64px, going up)
        Debug.Log($"[WallSide] Generating 64px slices from BOTTOM...");
        for (int sliceIdx = 0; sliceIdx < numSlices64; sliceIdx++)
        {
            int srcY = sliceIdx * HEIGHT_TALL;
            int sliceHeight = Mathf.Min(HEIGHT_TALL, processed.height - srcY);

            if (sliceHeight <= 0) continue;

            // Extract this horizontal slice from the source (from bottom)
            Texture2D slice64 = new Texture2D(processed.width, sliceHeight, TextureFormat.ARGB32, false);
            slice64.filterMode = FilterMode.Point;
            Color[] slicePixels = processed.GetPixels(0, srcY, processed.width, sliceHeight);
            slice64.SetPixels(slicePixels);
            slice64.Apply();

            // Generate L and R variants for this slice
            foreach (bool alignLeft in new[] { true, false })
            {
                string alignSuffix = alignLeft ? "_L" : "_R";
                string sliceSuffix = $"_64_{sliceIdx}{alignSuffix}_B"; // _B = from Bottom

                Texture2D variant = CreateWallSideVariant(slice64, TILE_WIDTH, HEIGHT_TALL, alignLeft);

                if (variant == null || IsTextureEmpty(variant))
                {
                    if (variant != null) DestroyImmediate(variant);
                    continue;
                }

                SolidifyWallPixels(variant);
                ConvertTransparentToBlack(variant);
                SaveWallSideVariant(variant, angleKey, sliceSuffix, sliceItemId, rotationAngle);
                DestroyImmediate(variant);
                sliceItemId++;
                itemsGenerated++;
            }

            DestroyImmediate(slice64);
        }

        // Generate 64px height slices from TOP (slice 0 = top 64px, going down)
        Debug.Log($"[WallSide] Generating 64px slices from TOP...");
        for (int sliceIdx = 0; sliceIdx < numSlices64; sliceIdx++)
        {
            // Calculate from top: slice 0 is at top, going down
            int srcY = processed.height - ((sliceIdx + 1) * HEIGHT_TALL);
            int sliceHeight = HEIGHT_TALL;

            // Handle edge case where we might go below 0
            if (srcY < 0)
            {
                sliceHeight = HEIGHT_TALL + srcY; // Reduce height
                srcY = 0;
            }

            if (sliceHeight <= 0) continue;

            // Extract this horizontal slice from the source (from top)
            Texture2D slice64 = new Texture2D(processed.width, sliceHeight, TextureFormat.ARGB32, false);
            slice64.filterMode = FilterMode.Point;
            Color[] slicePixels = processed.GetPixels(0, srcY, processed.width, sliceHeight);
            slice64.SetPixels(slicePixels);
            slice64.Apply();

            // Generate L and R variants for this slice
            foreach (bool alignLeft in new[] { true, false })
            {
                string alignSuffix = alignLeft ? "_L" : "_R";
                string sliceSuffix = $"_64_{sliceIdx}{alignSuffix}_T"; // _T = from Top

                Texture2D variant = CreateWallSideVariant(slice64, TILE_WIDTH, HEIGHT_TALL, alignLeft);

                if (variant == null || IsTextureEmpty(variant))
                {
                    if (variant != null) DestroyImmediate(variant);
                    continue;
                }

                SolidifyWallPixels(variant);
                ConvertTransparentToBlack(variant);
                SaveWallSideVariant(variant, angleKey, sliceSuffix, sliceItemId, rotationAngle);
                DestroyImmediate(variant);
                sliceItemId++;
                itemsGenerated++;
            }

            DestroyImmediate(slice64);
        }

        // Restore original transform
        targetObject.transform.position = originalPos;
        targetObject.transform.rotation = originalRot;
        targetObject.transform.localScale = originalScale;

        // Cleanup
        DestroyImmediate(processed);

        Debug.Log($"[WallSide] Generated {itemsGenerated} variants for {angleSuffix}");
        return itemsGenerated;
    }

    /// <summary>
    /// Creates a wall side variant by positioning the 8px wide wall on a 32px canvas.
    /// </summary>
    /// <param name="source">The 8px wide source texture</param>
    /// <param name="canvasWidth">Target canvas width (32px)</param>
    /// <param name="canvasHeight">Target canvas height (32 or 64px)</param>
    /// <param name="alignLeft">If true, align wall to left edge; if false, align to right edge</param>
    /// <returns>The positioned variant texture</returns>
    Texture2D CreateWallSideVariant(Texture2D source, int canvasWidth, int canvasHeight, bool alignLeft)
    {
        Texture2D result = new Texture2D(canvasWidth, canvasHeight, TextureFormat.ARGB32, false);
        result.filterMode = FilterMode.Point;

        // Fill with transparent
        Color[] pixels = new Color[canvasWidth * canvasHeight];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.clear;
        result.SetPixels(pixels);

        // Determine source height to copy (crop if source is taller than canvas)
        int copyHeight = Mathf.Min(source.height, canvasHeight);

        // Get source pixels (bottom portion if source is taller)
        Color[] sourcePixels = source.GetPixels(0, 0, source.width, copyHeight);

        // Calculate X position for alignment
        int xPos = alignLeft ? 0 : (canvasWidth - source.width);

        // Place source at bottom of canvas (y=0), aligned left or right
        result.SetPixels(xPos, 0, source.width, copyHeight, sourcePixels);

        result.Apply();
        return result;
    }

    /// <summary>
    /// Helper to save a wall side variant (extracted to reduce code duplication)
    /// </summary>
    void SaveWallSideVariant(Texture2D variant, string angleKey, string sliceSuffix, int itemId, float rotationAngle)
    {
        string sliceItemKey = angleKey + sliceSuffix;
        string outputDir = GetItemOutputDirectory(itemId);
        Directory.CreateDirectory(outputDir);

        string pngPath = Path.Combine(outputDir, $"{sliceItemKey}.png");
        string jsonPath = Path.Combine(outputDir, $"{sliceItemKey}.json");

        byte[] pngBytes = variant.EncodeToPNG();
        File.WriteAllBytes(pngPath, pngBytes);

        // Generate metadata
        GenerateMetadata(variant, jsonPath, sliceItemKey, itemId, customOriginX, customOriginY, rotationAngle);

        // Update manifest
        string relativePathForManifest = GetManifestRelativePath(itemId, $"{sliceItemKey}.png");
        UpdateManifest(sliceItemKey, itemId, relativePathForManifest);

        Debug.Log($"[WallSide] Saved: {sliceItemKey} ({variant.width}x{variant.height}, ID: {itemId})");
    }

    /// <summary>
    /// Render multiple frames over time for animated items.
    /// Captures frames by manipulating shader time or simulating VFX.
    /// </summary>
    void RenderAnimatedItem()
    {
        if (targetObject == null)
        {
            Debug.LogError("No target object selected!");
            return;
        }

        if (renderCamera == null)
        {
            Debug.LogError("Render camera not set up. Click 'Setup Render Scene' first.");
            return;
        }

        Debug.Log($"\n=== Rendering Animated Item: {targetObject.name} ===");
        Debug.Log($"  Frames: {animFrameCount}, Duration: {animDuration}s, Source: {animSourceType}");

        // Store original transform
        Vector3 originalPos = targetObject.transform.position;
        Quaternion originalRot = targetObject.transform.rotation;
        targetObject.transform.position = Vector3.zero;
        targetObject.transform.rotation = Quaternion.identity;

        // Auto-calculate height if not manually overridden
        if (tiledata_height == 0 && targetObject != null)
            tiledata_height = ComputeGameZHeight(targetObject);

        // Create output directory for this animated item
        string animOutputDir = Path.Combine(outputBasePath, $"animated_item_{itemId}");
        Directory.CreateDirectory(animOutputDir);

        // Collect all renderers to find materials for time manipulation
        Renderer[] renderers = targetObject.GetComponentsInChildren<Renderer>();
        ParticleSystem[] particleSystems = targetObject.GetComponentsInChildren<ParticleSystem>();

        // Store original material properties (for restoration)
        Dictionary<Material, Vector4> originalTimeValues = new Dictionary<Material, Vector4>();

        // Generate frame offsets for animdata
        int[] frameOffsets = GenerateAnimFrameOffsets();

        // List to track saved frames
        List<string> savedFramePaths = new List<string>();
        List<string> pngFramePaths = new List<string>();  // Keep track for GIF generation
        int baseItemId = itemId;

        try
        {
            // ============================================================
            // PASS 1: Render all frames and calculate unified content bounds
            // ============================================================
            Debug.Log("  [Pass 1] Rendering frames and calculating unified bounds...");

            List<Texture2D> rawFrames = new List<Texture2D>();
            List<Texture2D> rawNormalFrames = new List<Texture2D>();
            List<Texture2D> rawHeightFrames = new List<Texture2D>();
            bool captureNormals = SpriteGeneration.Rendering.NormalCaptureHelper.Initialize();
            if (!captureNormals)
                Debug.LogWarning("NormalCaptureHelper failed to initialize.");
            bool captureHeights = SpriteGeneration.Rendering.HeightCaptureHelper.Initialize();
            if (!captureHeights)
                Debug.LogWarning("HeightCaptureHelper failed to initialize.");

            Rect unifiedBounds = new Rect(float.MaxValue, float.MaxValue, 0, 0);
            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;

            // Hide shadow mask meshes from all non-shadow render passes
            var shadowMeshRenderers = new List<(Renderer r, bool wasEnabled)>();
            if (targetObject != null)
            {
                foreach (var mask in targetObject.GetComponentsInChildren<SpriteGeneration.Rendering.ShadowMaskMesh>(true))
                {
                    var r = mask.GetComponent<Renderer>();
                    if (r != null)
                    {
                        shadowMeshRenderers.Add((r, r.enabled));
                        r.enabled = false;
                    }
                }
            }

            for (int frameIndex = 0; frameIndex < animFrameCount; frameIndex++)
            {
                float frameTime = animStartDelay + (frameIndex * (animDuration / animFrameCount));

                // Apply time/animation state based on source type
                switch (animSourceType)
                {
                    case AnimationSettings.AnimationSourceType.TimeBased:
                        ApplyShaderTime(renderers, frameTime, originalTimeValues);
                        break;

                    case AnimationSettings.AnimationSourceType.VFXPlayback:
                        SimulateParticleSystems(particleSystems, frameTime);
                        break;

                    case AnimationSettings.AnimationSourceType.Animator:
                        Debug.LogWarning("Animator source type not yet implemented");
                        break;

                    case AnimationSettings.AnimationSourceType.CustomShader:
                        Debug.LogWarning("CustomShader source type not yet implemented");
                        break;
                }

                // Render the frame using CommandBuffer to ensure shader time is applied
                renderCamera.targetTexture = renderTexture;

                // Use a CommandBuffer to set shader globals right before rendering
                var cmd = new UnityEngine.Rendering.CommandBuffer();
                cmd.name = "AnimatedStaticRender";

                // Set time values in the command buffer (these execute right before drawing)
                Vector4 timeVec = new Vector4(frameTime / 20f, frameTime, frameTime * 2f, frameTime * 3f);
                Vector4 sinTimeVec = new Vector4(
                    Mathf.Sin(frameTime / 8f), Mathf.Sin(frameTime / 4f),
                    Mathf.Sin(frameTime / 2f), Mathf.Sin(frameTime));
                Vector4 cosTimeVec = new Vector4(
                    Mathf.Cos(frameTime / 8f), Mathf.Cos(frameTime / 4f),
                    Mathf.Cos(frameTime / 2f), Mathf.Cos(frameTime));

                cmd.SetGlobalVector("_Time", timeVec);
                cmd.SetGlobalVector("_SinTime", sinTimeVec);
                cmd.SetGlobalVector("_CosTime", cosTimeVec);

                renderCamera.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque, cmd);
                renderCamera.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardAlpha, cmd);

                renderCamera.Render();

                // Clean up command buffer
                renderCamera.RemoveCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque, cmd);
                renderCamera.RemoveCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardAlpha, cmd);
                cmd.Dispose();

                // Read pixels
                int resolution = CalculatedRenderResolution;
                RenderTexture.active = renderTexture;
                Texture2D renderedFrame = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
                renderedFrame.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
                renderedFrame.Apply();
                RenderTexture.active = null;

                // Normal map capture (same pose, same shader time)
                Texture2D normalFrame = null;
                if (captureNormals)
                {
                    var savedMats = SpriteGeneration.Rendering.NormalCaptureHelper.SwapMaterials();
                    Color savedClearColor = renderCamera.backgroundColor;
                    renderCamera.backgroundColor = new Color(0.5f, 0.5f, 1.0f, 0f);

                    renderCamera.Render();

                    RenderTexture.active = renderTexture;
                    normalFrame = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
                    normalFrame.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
                    normalFrame.Apply();
                    RenderTexture.active = null;

                    renderCamera.backgroundColor = savedClearColor;
                    SpriteGeneration.Rendering.NormalCaptureHelper.RestoreMaterials(savedMats);
                }

                // Height map capture (same pose, same shader time) — grayscale surface height
                Texture2D heightFrame = null;
                if (captureHeights)
                {
                    var savedMats = SpriteGeneration.Rendering.HeightCaptureHelper.SwapMaterials();
                    Color savedClearColor = renderCamera.backgroundColor;
                    renderCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);

                    renderCamera.Render();

                    RenderTexture.active = renderTexture;
                    heightFrame = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
                    heightFrame.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
                    heightFrame.Apply();
                    RenderTexture.active = null;

                    renderCamera.backgroundColor = savedClearColor;
                    SpriteGeneration.Rendering.HeightCaptureHelper.RestoreMaterials(savedMats);
                }

                renderCamera.targetTexture = null;

                // Get content bounds for this frame
                Rect frameBounds = GetContentBounds(renderedFrame);

                if (frameBounds.width > 0 && frameBounds.height > 0)
                {
                    // Expand unified bounds to include this frame
                    minX = Mathf.Min(minX, frameBounds.xMin);
                    minY = Mathf.Min(minY, frameBounds.yMin);
                    maxX = Mathf.Max(maxX, frameBounds.xMax);
                    maxY = Mathf.Max(maxY, frameBounds.yMax);

                    rawFrames.Add(renderedFrame);
                    if (normalFrame != null)
                        rawNormalFrames.Add(normalFrame);
                    if (heightFrame != null)
                        rawHeightFrames.Add(heightFrame);
                    Debug.Log($"    [Frame {frameIndex}] Bounds: ({frameBounds.x}, {frameBounds.y}) - {frameBounds.width}x{frameBounds.height}");
                }
                else
                {
                    Debug.LogWarning($"    [Frame {frameIndex}] Empty frame, skipping");
                    DestroyImmediate(renderedFrame);
                    if (normalFrame != null) DestroyImmediate(normalFrame);
                }
            }

            if (rawFrames.Count == 0)
            {
                Debug.LogError("  No valid frames were rendered!");
                return;
            }

            // Calculate unified bounds
            unifiedBounds = new Rect(minX, minY, maxX - minX, maxY - minY);
            Debug.Log($"  [Pass 1] Unified bounds: ({unifiedBounds.x}, {unifiedBounds.y}) - {unifiedBounds.width}x{unifiedBounds.height}");
            Debug.Log($"  [Pass 1] Rendered {rawFrames.Count} frames");

            // ============================================================
            // PASS 2: Crop all frames to unified bounds, chunk, and save
            // ============================================================
            Debug.Log("  [Pass 2] Processing frames with unified bounds...");

            for (int frameIndex = 0; frameIndex < rawFrames.Count; frameIndex++)
            {
                Texture2D rawFrame = rawFrames[frameIndex];

                // Crop to unified bounds (same for all frames!)
                Texture2D cropped = CropTexture(rawFrame, unifiedBounds);
                DestroyImmediate(rawFrame);

                if (cropped == null)
                {
                    Debug.LogWarning($"    [Frame {frameIndex}] Crop failed, skipping");
                    continue;
                }

                // Apply chunking
                Texture2D processedFrame = ApplyChunking(cropped, targetChunkSize);
                if (cropped != processedFrame)
                    DestroyImmediate(cropped);

                if (processedFrame == null)
                {
                    Debug.LogWarning($"    [Frame {frameIndex}] Chunking failed, skipping");
                    continue;
                }

                // Convert transparent to black
                ConvertTransparentToBlack(processedFrame);

                // Process normal map: same unified crop bounds, no chunking
                Texture2D processedNormal = null;
                if (captureNormals && frameIndex < rawNormalFrames.Count)
                {
                    processedNormal = CropTexture(rawNormalFrames[frameIndex], unifiedBounds);
                    DestroyImmediate(rawNormalFrames[frameIndex]);
                    rawNormalFrames[frameIndex] = null;

                    if (processedNormal != null)
                    {
                        Texture2D alphaTransferred = SpriteGeneration.Rendering.NormalCaptureHelper.TransferAlpha(processedNormal, processedFrame);
                        DestroyImmediate(processedNormal);
                        processedNormal = alphaTransferred;
                    }
                }

                // Process height map: same unified crop bounds, no chunking
                Texture2D processedHeight = null;
                if (captureHeights && frameIndex < rawHeightFrames.Count)
                {
                    processedHeight = CropTexture(rawHeightFrames[frameIndex], unifiedBounds);
                    DestroyImmediate(rawHeightFrames[frameIndex]);
                    rawHeightFrames[frameIndex] = null;

                    if (processedHeight != null)
                    {
                        Texture2D alphaTransferred = SpriteGeneration.Rendering.HeightCaptureHelper.TransferAlpha(processedHeight, processedFrame);
                        DestroyImmediate(processedHeight);
                        processedHeight = alphaTransferred;
                    }
                }

                // Save frame - use item_ID format so each frame has explicit item ID
                int frameItemId = baseItemId + frameIndex;
                string frameDir = Path.Combine(animOutputDir, $"item_{frameItemId}");
                Directory.CreateDirectory(frameDir);

                string frameKey = $"{itemKey}_{frameIndex}";
                string pngPath = Path.Combine(frameDir, $"{frameKey}.png");
                string jsonPath = Path.Combine(frameDir, $"{frameKey}.json");

                byte[] pngBytes = processedFrame.EncodeToPNG();
                File.WriteAllBytes(pngPath, pngBytes);
                pngFramePaths.Add(pngPath);

                // Save normal map PNG
                if (processedNormal != null)
                {
                    string normalPngPath = Path.Combine(frameDir, $"{frameKey}_normal.png");
                    byte[] normalPngBytes = processedNormal.EncodeToPNG();
                    File.WriteAllBytes(normalPngPath, normalPngBytes);
                    DestroyImmediate(processedNormal);
                }

                // Save height map PNG
                if (processedHeight != null)
                {
                    string heightPngPath = Path.Combine(frameDir, $"{frameKey}_height.png");
                    byte[] heightPngBytes = processedHeight.EncodeToPNG();
                    File.WriteAllBytes(heightPngPath, heightPngBytes);
                    DestroyImmediate(processedHeight);
                }

                // Only generate JSON for base frame - other frames are art-only
                if (frameIndex == 0)
                {
                    GenerateAnimatedFrameMetadata(processedFrame, jsonPath, frameKey, frameItemId,
                        customOriginX, customOriginY, animFrameCount, animFrameInterval, frameOffsets);
                }

                savedFramePaths.Add(pngPath);

                Debug.Log($"    [Frame {frameIndex}] Saved: {frameKey} (ID: {frameItemId}) - {processedFrame.width}x{processedFrame.height}");

                DestroyImmediate(processedFrame);
            }

            // Clean up any remaining normal frames not consumed in Pass 2
            foreach (var nf in rawNormalFrames)
            {
                if (nf != null) DestroyImmediate(nf);
            }
            rawNormalFrames.Clear();

            // Clean up any remaining height frames not consumed in Pass 2
            foreach (var hf in rawHeightFrames)
            {
                if (hf != null) DestroyImmediate(hf);
            }
            rawHeightFrames.Clear();

            // Restore shadow mask mesh renderers
            foreach (var (r, wasEnabled) in shadowMeshRenderers)
            {
                if (r != null) r.enabled = wasEnabled;
            }

            // Generate animated GIF preview from PNG frames
            // The GIF should show the animation as it will appear in-game (respecting PingPong etc.)
            if (pngFramePaths.Count > 0)
            {
                string gifPath = Path.Combine(animOutputDir, $"{itemKey}_preview.gif");
                int frameDelayMs = animFrameInterval * 50;  // animFrameInterval is in 50ms units
                if (frameDelayMs < 20) frameDelayMs = 100;  // Minimum 20ms, default to 100ms

                // Reorder frames according to frameOffsets (handles PingPong, etc.)
                List<string> orderedPngPaths = new List<string>();
                for (int i = 0; i < frameOffsets.Length && i < pngFramePaths.Count; i++)
                {
                    int frameIdx = frameOffsets[i];
                    if (frameIdx >= 0 && frameIdx < pngFramePaths.Count)
                    {
                        orderedPngPaths.Add(pngFramePaths[frameIdx]);
                    }
                }

                if (orderedPngPaths.Count > 0)
                {
                    GenerateAnimatedGif(orderedPngPaths, gifPath, frameDelayMs);
                }
                else
                {
                    // Fallback to sequential if something went wrong
                    GenerateAnimatedGif(pngFramePaths, gifPath, frameDelayMs);
                }
            }

            // Generate animdata JSON
            GenerateAnimDataJson(animOutputDir, baseItemId, frameOffsets);

            Debug.Log($"=== Animation render complete: {savedFramePaths.Count} frames (IDs {baseItemId} to {baseItemId + savedFramePaths.Count - 1}) ===");

            // === COMPONENT INTEGRATION: Save settings and mark as rendered ===
            var config = targetObject.GetComponent<StaticItemRenderConfig>();
            if (config != null)
            {
                // Save current settings to component
                SaveToComponent(config);

                // Mark as rendered with metadata
                config.MarkRendered(animOutputDir, savedFramePaths.Count);

                EditorUtility.SetDirty(config);
                Debug.Log($"[StaticItemRenderer] Saved render settings to component");
            }
        }
        finally
        {
            // Restore original transform
            targetObject.transform.position = originalPos;
            targetObject.transform.rotation = originalRot;

            // Restore original shader time values
            RestoreShaderTime(originalTimeValues);
        }
    }

    /// <summary>
    /// Apply shader time to all materials on the object.
    /// Sets all Unity built-in time variables to ensure shader animations sample correctly.
    /// </summary>
    void ApplyShaderTime(Renderer[] renderers, float time, Dictionary<Material, Vector4> originalValues)
    {
        // Unity's built-in time vectors:
        // _Time = (t/20, t, t*2, t*3)
        // _SinTime = (sin(t/8), sin(t/4), sin(t/2), sin(t))
        // _CosTime = (cos(t/8), cos(t/4), cos(t/2), cos(t))
        // _DeltaTime = (dt, 1/dt, smoothDt, 1/smoothDt) - we fake this
        Vector4 timeVector = new Vector4(time / 20f, time, time * 2f, time * 3f);
        Vector4 sinTimeVector = new Vector4(
            Mathf.Sin(time / 8f),
            Mathf.Sin(time / 4f),
            Mathf.Sin(time / 2f),
            Mathf.Sin(time)
        );
        Vector4 cosTimeVector = new Vector4(
            Mathf.Cos(time / 8f),
            Mathf.Cos(time / 4f),
            Mathf.Cos(time / 2f),
            Mathf.Cos(time)
        );
        // Fake delta time - use a small constant since we're doing snapshots
        Vector4 deltaTimeVector = new Vector4(0.016f, 60f, 0.016f, 60f);

        // Set all global shader time variables
        Shader.SetGlobalVector("_Time", timeVector);
        Shader.SetGlobalVector("_SinTime", sinTimeVector);
        Shader.SetGlobalVector("_CosTime", cosTimeVector);
        Shader.SetGlobalVector("_DeltaTime", deltaTimeVector);

        // Common custom time property names used by various shaders
        string[] customTimeProperties = new string[]
        {
            "_TimeParameters",      // URP/HDRP
            "_WindTime",            // Common wind shaders
            "_AnimationTime",       // Generic animation
            "_GlobalTime",          // Some custom shaders
            "_ShaderTime",          // Some custom shaders
        };

        foreach (var renderer in renderers)
        {
            foreach (var mat in renderer.sharedMaterials)
            {
                if (mat == null) continue;

                // Try to set time on various property names
                foreach (var propName in customTimeProperties)
                {
                    if (mat.HasProperty(propName))
                    {
                        mat.SetVector(propName, timeVector);
                    }
                }

                // For float-based time properties
                if (mat.HasProperty("_TimeOffset"))
                    mat.SetFloat("_TimeOffset", time);
            }
        }

        Debug.Log($"    [Shader Time] Set t={time:F3}s - _Time.y={timeVector.y:F3}, sin(t)={sinTimeVector.w:F3}");
    }

    /// <summary>
    /// Restore original shader time values
    /// </summary>
    void RestoreShaderTime(Dictionary<Material, Vector4> originalValues)
    {
        foreach (var kvp in originalValues)
        {
            if (kvp.Key != null && kvp.Key.HasProperty("_Time"))
            {
                kvp.Key.SetVector("_Time", kvp.Value);
            }
        }
    }

    /// <summary>
    /// Simulate particle systems to a specific time
    /// </summary>
    void SimulateParticleSystems(ParticleSystem[] particleSystems, float time)
    {
        foreach (var ps in particleSystems)
        {
            if (ps == null) continue;

            ps.Clear();
            ps.Simulate(time, withChildren: true, restart: true);
            ps.Pause();
        }
    }

    /// <summary>
    /// Generate frame offsets based on sequence type
    /// </summary>
    int[] GenerateAnimFrameOffsets()
    {
        int[] offsets = new int[animFrameCount];

        switch (animFrameSequence)
        {
            case AnimationSettings.FrameSequenceType.Sequential:
                for (int i = 0; i < animFrameCount; i++)
                    offsets[i] = i;
                break;

            case AnimationSettings.FrameSequenceType.PingPong:
                int forwardCount = animFrameCount / 2 + 1;
                int backwardCount = animFrameCount - forwardCount;
                for (int i = 0; i < forwardCount; i++)
                    offsets[i] = i;
                for (int i = 0; i < backwardCount; i++)
                    offsets[forwardCount + i] = forwardCount - 2 - i;
                break;

            case AnimationSettings.FrameSequenceType.Custom:
                for (int i = 0; i < animFrameCount; i++)
                    offsets[i] = i;
                break;
        }

        return offsets;
    }

    /// <summary>
    /// Generate metadata for the base frame of an animated item.
    /// Only called for frame 0 - subsequent frames are art-only (no JSON).
    /// </summary>
    void GenerateAnimatedFrameMetadata(Texture2D texture, string jsonPath, string frameKey, int frameItemId,
        int offsetX, int offsetY, int totalFrames, int interval, int[] frameData)
    {
        // Helper function to convert bool to lowercase string
        string Bool(bool value) => value ? "true" : "false";

        List<string> flags = new List<string>();
        if (flag_Foliage) flags.Add("Foliage");
        if (flag_ArtUsed) flags.Add("ArtUsed");
        flags.Add("Animation");  // Base frame always has Animation flag
        if (flag_LightSource) flags.Add("LightSource");
        if (flag_Impassable) flags.Add("Impassable");
        if (flag_WindAffected) flags.Add("WindAffected");

        string flagsJson = string.Join(",\n                  ", flags.Select(f => $"\"{f}\""));

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine($"    \"flags\": [");
        sb.AppendLine($"                  {flagsJson}");
        sb.AppendLine($"              ],");
        sb.AppendLine($"    \"name\": \"{itemKey}\",");
        sb.AppendLine($"    \"itemId\": \"0x{frameItemId:X4}\",");
        sb.AppendLine($"    \"offsetX\": {offsetX},");
        sb.AppendLine($"    \"offsetY\": {offsetY},");
        sb.AppendLine($"    \"weight\": {tiledata_weight},");
        sb.AppendLine($"    \"height\": {tiledata_height},");
        sb.AppendLine($"    \"lightIndex\": {tiledata_lightIndex},");
        sb.AppendLine($"    \"animID\": 0,");
        sb.AppendLine($"    \"hue\": {tiledata_hue},");
        sb.AppendLine($"    \"layer\": {tiledata_layer},");
        sb.AppendLine($"    \"count\": {tiledata_count},");
        // Full properties object - required for collision and other tile behaviors
        sb.AppendLine($"    \"properties\": {{");
        sb.AppendLine($"                       \"hoverOver\": {Bool(prop_hoverOver)},");
        sb.AppendLine($"                       \"unused28\": false,");
        sb.AppendLine($"                       \"wet\": {Bool(prop_wet)},");
        sb.AppendLine($"                       \"partialHue\": {Bool(prop_partialHue)},");
        sb.AppendLine($"                       \"weapon\": {Bool(prop_weapon)},");
        sb.AppendLine($"                       \"unused32\": false,");
        sb.AppendLine($"                       \"unused29\": false,");
        sb.AppendLine($"                       \"roof\": {Bool(prop_roof)},");
        sb.AppendLine($"                       \"impassable\": {Bool(prop_impassable)},");
        sb.AppendLine($"                       \"unused16\": false,");
        sb.AppendLine($"                       \"armor\": {Bool(prop_armor)},");
        sb.AppendLine($"                       \"unused31\": false,");
        sb.AppendLine($"                       \"unused25\": false,");
        sb.AppendLine($"                       \"unused11\": false,");
        sb.AppendLine($"                       \"window\": {Bool(prop_window)},");
        sb.AppendLine($"                       \"unused21\": false,");
        sb.AppendLine($"                       \"artUsed\": {Bool(prop_artUsed)},");
        sb.AppendLine($"                       \"unknown1\": {Bool(prop_unknown1)},");
        sb.AppendLine($"                       \"unused8\": false,");
        sb.AppendLine($"                       \"articleA\": {Bool(prop_articleA)},");
        sb.AppendLine($"                       \"background\": {Bool(prop_background)},");
        sb.AppendLine($"                       \"unused24\": false,");
        sb.AppendLine($"                       \"useNewArt\": {Bool(prop_useNewArt)},");
        sb.AppendLine($"                       \"wall\": {Bool(prop_wall)},");
        sb.AppendLine($"                       \"unused17\": false,");
        sb.AppendLine($"                       \"unused10\": false,");
        sb.AppendLine($"                       \"unused26\": false,");
        sb.AppendLine($"                       \"stairRight\": {Bool(prop_stairRight)},");
        sb.AppendLine($"                       \"unused12\": false,");
        sb.AppendLine($"                       \"playAnimOnce\": {Bool(prop_playAnimOnce)},");
        sb.AppendLine($"                       \"unused19\": false,");
        sb.AppendLine($"                       \"articleThe\": {Bool(prop_articleThe)},");
        sb.AppendLine($"                       \"container\": {Bool(prop_container)},");
        sb.AppendLine($"                       \"lightSource\": {Bool(prop_lightSource)},");
        sb.AppendLine($"                       \"noDiagonal\": {Bool(prop_noDiagonal)},");
        sb.AppendLine($"                       \"surface\": {Bool(prop_surface)},");
        sb.AppendLine($"                       \"articleAn\": {Bool(prop_articleAn)},");
        sb.AppendLine($"                       \"unused13\": false,");
        sb.AppendLine($"                       \"unused14\": false,");
        sb.AppendLine($"                       \"multiMovable\": {Bool(prop_multiMovable)},");
        sb.AppendLine($"                       \"windAffected\": {Bool(prop_windAffected)},");
        sb.AppendLine($"                       \"pixelBleed\": {Bool(prop_pixelBleed)},");
        sb.AppendLine($"                       \"unused27\": false,");
        sb.AppendLine($"                       \"animation\": true,");  // Always true for animated items
        sb.AppendLine($"                       \"transparent\": {Bool(prop_transparent)},");
        sb.AppendLine($"                       \"door\": {Bool(prop_door)},");
        sb.AppendLine($"                       \"wearable\": {Bool(prop_wearable)},");
        sb.AppendLine($"                       \"unused22\": false,");
        sb.AppendLine($"                       \"foliage\": {Bool(prop_foliage)},");
        sb.AppendLine($"                       \"unused18\": false,");
        sb.AppendLine($"                       \"noShadow\": {Bool(prop_noShadow)},");
        sb.AppendLine($"                       \"generic\": {Bool(prop_generic)},");
        sb.AppendLine($"                       \"stairBack\": {Bool(prop_stairBack)},");
        sb.AppendLine($"                       \"unused20\": false,");
        sb.AppendLine($"                       \"alphaBlend\": {Bool(prop_alphaBlend)},");
        sb.AppendLine($"                       \"bridge\": {Bool(prop_bridge)},");
        sb.AppendLine($"                       \"unused15\": false,");
        sb.AppendLine($"                       \"unused30\": false,");
        sb.AppendLine($"                       \"translucent\": {Bool(prop_translucent)},");
        sb.AppendLine($"                       \"unused23\": false,");
        sb.AppendLine($"                       \"damaging\": {Bool(prop_damaging)},");
        sb.AppendLine($"                       \"noShoot\": {Bool(prop_noShoot)},");
        sb.AppendLine($"                       \"noHouse\": {Bool(prop_noHouse)},");
        sb.AppendLine($"                       \"map\": {Bool(prop_map)}");
        sb.AppendLine($"                   }},");
        sb.AppendLine($"    \"isAnimated\": true,");
        sb.AppendLine("    \"animationInfo\": {");
        sb.AppendLine($"        \"frameCount\": {totalFrames},");
        sb.AppendLine($"        \"frameInterval\": {interval},");
        sb.AppendLine("        \"frameStart\": 0,");
        sb.AppendLine($"        \"frameData\": [{string.Join(", ", frameData)}]");
        sb.AppendLine("    }");
        sb.AppendLine("}");

        File.WriteAllText(jsonPath, sb.ToString());
    }

    /// <summary>
    /// Generate animdata JSON file for the animation
    /// </summary>
    void GenerateAnimDataJson(string outputDir, int baseItemId, int[] frameOffsets)
    {
        string animDataPath = Path.Combine(outputDir, $"{itemKey}_animdata.json");

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine($"    \"itemKey\": \"{itemKey}\",");
        sb.AppendLine($"    \"baseItemId\": {baseItemId},");
        sb.AppendLine($"    \"baseGraphicId\": \"0x{baseItemId:X4}\",");
        sb.AppendLine("    \"animation\": {");
        sb.AppendLine($"        \"frameCount\": {animFrameCount},");
        sb.AppendLine($"        \"frameInterval\": {animFrameInterval},");
        sb.AppendLine("        \"frameStart\": 0,");
        sb.AppendLine($"        \"frameData\": [{string.Join(", ", frameOffsets)}],");
        float totalMs = animFrameCount * animFrameInterval * 50f;
        sb.AppendLine($"        \"totalDuration\": \"{totalMs}ms\",");
        sb.AppendLine("        \"looping\": true");
        sb.AppendLine("    },");
        sb.AppendLine("    \"frames\": [");

        for (int i = 0; i < animFrameCount; i++)
        {
            int frameId = baseItemId + i;
            string comma = (i < animFrameCount - 1) ? "," : "";
            sb.AppendLine($"        {{ \"index\": {i}, \"itemId\": {frameId}, \"graphicId\": \"0x{frameId:X4}\", \"offset\": {frameOffsets[i]} }}{comma}");
        }

        sb.AppendLine("    ],");
        sb.AppendLine("    \"renderSettings\": {");
        sb.AppendLine($"        \"animationSource\": \"{animSourceType}\",");
        sb.AppendLine($"        \"animationDuration\": {animDuration},");
        sb.AppendLine($"        \"capturedAt\": \"{System.DateTime.Now:yyyy-MM-dd HH:mm:ss}\"");
        sb.AppendLine("    }");
        sb.AppendLine("}");

        File.WriteAllText(animDataPath, sb.ToString());
        Debug.Log($"[AnimData] Generated: {animDataPath}");
    }

 Texture2D ProcessImage(Texture2D source)
    {
        Debug.Log("[ProcessImage] Starting image processing...");
        Debug.Log($"[ProcessImage] Source texture: {source.width}x{source.height}");

        // 1. Crop to content bounds
        Debug.Log("[ProcessImage] Getting content bounds...");
        Rect bounds = GetContentBounds(source);
        Debug.Log($"[ProcessImage] Content bounds result: x={bounds.x}, y={bounds.y}, width={bounds.width}, height={bounds.height}");

        if (bounds.width <= 0 || bounds.height <= 0)
        {
            Debug.LogError("[ProcessImage] Image is completely transparent! Returning null.");
            return null;
        }

        Debug.Log($"[ProcessImage] Content bounds valid: {bounds}");

        Debug.Log("[ProcessImage] Cropping texture...");
        Texture2D cropped = CropTexture(source, bounds);

        if (cropped == null)
        {
            Debug.LogError("[ProcessImage] CropTexture returned null!");
            return null;
        }

        Debug.Log($"[ProcessImage] Cropped texture created: {cropped.width}x{cropped.height}");

        // 2. Apply chunking (creates blocky pixels)
        Debug.Log($"[ProcessImage] Applying {targetChunkSize}x chunking...");
        Texture2D chunked = ApplyChunking(cropped, targetChunkSize);

        if (chunked == null)
        {
            Debug.LogError("[ProcessImage] ApplyChunking returned null!");
            DestroyImmediate(cropped);
            return null;
        }

        Debug.Log($"[ProcessImage] Chunked texture created: {chunked.width}x{chunked.height}");
        Debug.Log($"[ProcessImage] Applied {targetChunkSize}x chunking");

        // NOTE: ConvertTransparentToBlack is now called per-slice in RenderSingleItem()
        // This allows us to slice BEFORE converting, maintaining proper transparency

        // Only destroy cropped if it's different from chunked (chunking creates a new texture)
        if (cropped != chunked)
        {
            Debug.Log("[ProcessImage] Cleaning up cropped texture (different from chunked)");
            DestroyImmediate(cropped);
        }
        else
        {
            Debug.Log("[ProcessImage] Skipping cropped cleanup (same as chunked texture)");
        }

        Debug.Log("[ProcessImage] Processing complete, returning chunked texture");
        return chunked;
    }

    Rect GetContentBounds(Texture2D texture)
    {
        int minX = texture.width;
        int minY = texture.height;
        int maxX = 0;
        int maxY = 0;

        Color[] pixels = texture.GetPixels();
        const float blackThreshold = 0.01f;

        for (int y = 0; y < texture.height; y++)
        {
            for (int x = 0; x < texture.width; x++)
            {
                Color pixel = pixels[y * texture.width + x];

                // Treat pure black (0,0,0) as transparent - used for volume plane occlusion
                bool isPureBlack = pixel.r < blackThreshold && pixel.g < blackThreshold && pixel.b < blackThreshold;

                if (pixel.a > 0.01f && !isPureBlack) // Non-transparent and not pure black
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        int width = maxX - minX + 1;
        int height = maxY - minY + 1;

        return new Rect(minX, minY, width, height);
    }

    Texture2D CropTexture(Texture2D source, Rect bounds)
    {
        int width = (int)bounds.width;
        int height = (int)bounds.height;

        Texture2D cropped = new Texture2D(width, height, TextureFormat.ARGB32, false);
        Color[] pixels = source.GetPixels((int)bounds.x, (int)bounds.y, width, height);
        cropped.SetPixels(pixels);
        cropped.Apply();

        return cropped;
    }

    /// <summary>
    /// Validates that stairs fill diagonal corners properly.
    /// Checks if opposite corners (BL+TR or BR+TL) have content.
    /// Returns which corners are occupied for debugging.
    /// </summary>
    void ValidateStairsCorners(Texture2D texture, float rotationAngle)
    {
        int w = texture.width;
        int h = texture.height;

        // Check corner regions (3x3 pixel areas at each corner)
        int cornerSize = 3;

        bool bottomLeftOccupied = false;
        bool bottomRightOccupied = false;
        bool topLeftOccupied = false;
        bool topRightOccupied = false;

        // Bottom-left corner
        for (int y = 0; y < cornerSize && !bottomLeftOccupied; y++)
        {
            for (int x = 0; x < cornerSize && !bottomLeftOccupied; x++)
            {
                if (texture.GetPixel(x, y).a > 0.1f) bottomLeftOccupied = true;
            }
        }

        // Bottom-right corner
        for (int y = 0; y < cornerSize && !bottomRightOccupied; y++)
        {
            for (int x = w - cornerSize; x < w && !bottomRightOccupied; x++)
            {
                if (texture.GetPixel(x, y).a > 0.1f) bottomRightOccupied = true;
            }
        }

        // Top-left corner
        for (int y = h - cornerSize; y < h && !topLeftOccupied; y++)
        {
            for (int x = 0; x < cornerSize && !topLeftOccupied; x++)
            {
                if (texture.GetPixel(x, y).a > 0.1f) topLeftOccupied = true;
            }
        }

        // Top-right corner
        for (int y = h - cornerSize; y < h && !topRightOccupied; y++)
        {
            for (int x = w - cornerSize; x < w && !topRightOccupied; x++)
            {
                if (texture.GetPixel(x, y).a > 0.1f) topRightOccupied = true;
            }
        }

        Debug.Log($"[STAIRS CORNERS @ {rotationAngle}°] BL={bottomLeftOccupied}, BR={bottomRightOccupied}, TL={topLeftOccupied}, TR={topRightOccupied}");

        // Check diagonal occupation
        bool diag1 = bottomLeftOccupied && topRightOccupied; // BL to TR diagonal
        bool diag2 = bottomRightOccupied && topLeftOccupied; // BR to TL diagonal

        if (diag1)
            Debug.Log($"[STAIRS CORNERS] OK: Bottom-Left to Top-Right diagonal filled");
        else if (diag2)
            Debug.Log($"[STAIRS CORNERS] OK: Bottom-Right to Top-Left diagonal filled");
        else
            Debug.LogWarning($"[STAIRS CORNERS] WARNING: No complete diagonal! Scaling may be incorrect.");

        // Also log the actual pixel positions of content edges
        int leftMostX = w, rightMostX = -1, bottomMostY = h, topMostY = -1;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (texture.GetPixel(x, y).a > 0.1f)
                {
                    if (x < leftMostX) leftMostX = x;
                    if (x > rightMostX) rightMostX = x;
                    if (y < bottomMostY) bottomMostY = y;
                    if (y > topMostY) topMostY = y;
                }
            }
        }
        Debug.Log($"[STAIRS BOUNDS] Content spans X:[{leftMostX}-{rightMostX}] Y:[{bottomMostY}-{topMostY}] in {w}x{h} texture");
    }

    /// <summary>
    /// Force resize texture to exact target dimensions.
    /// For stairs: uses special content-fill scaling.
    /// For walls: uses nearest-neighbor scaling to fill target.
    /// For others: uses crop/pad approach.
    /// </summary>
    Texture2D ForceResizeToTarget(Texture2D source, int targetWidth, int targetHeight)
    {
        Debug.Log($"[ForceResize] Source: {source.width}x{source.height}, Target: {targetWidth}x{targetHeight}");

        // For stairs: ALWAYS scale content to fill target, even if already 32x32
        // The bounding box might be correct but content doesn't fill corners
        if (pieceType == BuildingPieceType.Stairs)
        {
            Debug.Log($"[ForceResize] Scaling stairs content to fill {targetWidth}x{targetHeight}");
            return ScaleStairsContentToFill(source, targetWidth, targetHeight);
        }

        // For walls: Scale content to fill target dimensions
        if (pieceType == BuildingPieceType.Wall)
        {
            Debug.Log($"[ForceResize] Scaling wall from {source.width}x{source.height} to {targetWidth}x{targetHeight}");
            return ScaleTexture(source, targetWidth, targetHeight);
        }

        // For non-stairs/walls: early return if already at target size
        if (source.width == targetWidth && source.height == targetHeight)
        {
            Debug.Log($"[ForceResize] Already at target size {targetWidth}x{targetHeight}");
            return source;
        }

        Debug.Log($"[ForceResize] Resizing from {source.width}x{source.height} to {targetWidth}x{targetHeight}");

        // For other types, use crop/pad approach
        Texture2D result = new Texture2D(targetWidth, targetHeight, TextureFormat.ARGB32, false);
        result.filterMode = FilterMode.Point;

        // Fill with transparent
        Color[] clearPixels = new Color[targetWidth * targetHeight];
        for (int i = 0; i < clearPixels.Length; i++)
            clearPixels[i] = Color.clear;
        result.SetPixels(clearPixels);

        // Calculate copy region (crop if source is larger, use full source if smaller)
        int copyWidth = Mathf.Min(source.width, targetWidth);
        int copyHeight = Mathf.Min(source.height, targetHeight);

        // Source position: center crop horizontally, crop from bottom vertically
        int srcX = source.width > targetWidth ? (source.width - targetWidth) / 2 : 0;
        int srcY = source.height > targetHeight ? (source.height - targetHeight) : 0;

        // Destination position: center horizontally, align to top vertically
        int dstX = targetWidth > copyWidth ? (targetWidth - copyWidth) / 2 : 0;
        int dstY = targetHeight - copyHeight; // Align to top (Unity Y is bottom-up)

        // Copy pixels
        Color[] sourcePixels = source.GetPixels(srcX, srcY, copyWidth, copyHeight);
        result.SetPixels(dstX, dstY, copyWidth, copyHeight, sourcePixels);
        result.Apply();

        Debug.Log($"[ForceResize] Copied {copyWidth}x{copyHeight} region from ({srcX},{srcY}) to ({dstX},{dstY})");

        return result;
    }

    /// <summary>
    /// Scales a texture to exact target dimensions using nearest-neighbor sampling.
    /// Preserves pixel art appearance.
    /// </summary>
    Texture2D ScaleTexture(Texture2D source, int targetWidth, int targetHeight)
    {
        Texture2D result = new Texture2D(targetWidth, targetHeight, TextureFormat.ARGB32, false);
        result.filterMode = FilterMode.Point;

        float xRatio = (float)source.width / targetWidth;
        float yRatio = (float)source.height / targetHeight;

        for (int y = 0; y < targetHeight; y++)
        {
            for (int x = 0; x < targetWidth; x++)
            {
                // Nearest neighbor sampling
                int srcX = Mathf.FloorToInt(x * xRatio);
                int srcY = Mathf.FloorToInt(y * yRatio);
                srcX = Mathf.Clamp(srcX, 0, source.width - 1);
                srcY = Mathf.Clamp(srcY, 0, source.height - 1);

                result.SetPixel(x, y, source.GetPixel(srcX, srcY));
            }
        }

        result.Apply();
        Debug.Log($"[ScaleTexture] Scaled {source.width}x{source.height} to {targetWidth}x{targetHeight}");

        return result;
    }

    /// <summary>
    /// For stairs: Simply find any empty columns on left/right edges and stretch content to fill.
    /// Like selecting content in Paint and dragging to fill the canvas.
    /// </summary>
    Texture2D ScaleStairsContentToFill(Texture2D source, int targetWidth, int targetHeight)
    {
        // DEBUG: Save the source image so we can see exactly what we're working with
        string debugPath = System.IO.Path.Combine(Application.dataPath, "../DEBUG_stairs_source.png");
        byte[] debugPng = source.EncodeToPNG();
        System.IO.File.WriteAllBytes(debugPath, debugPng);
        Debug.Log($"[ScaleStairs] DEBUG: Saved source to {debugPath}");

        // SIMPLE approach: Find first and last column with ANY non-transparent pixel
        int firstCol = -1;
        int lastCol = -1;
        int firstRow = -1;
        int lastRow = -1;

        // Also dump actual alpha values at edges for debugging
        Debug.Log($"[ScaleStairs] Edge pixel alphas - Col 0: ");
        string col0Alphas = "";
        string col1Alphas = "";
        string col2Alphas = "";
        for (int y = 0; y < Mathf.Min(10, source.height); y++)
        {
            col0Alphas += $"{source.GetPixel(0, y).a:F2},";
            col1Alphas += $"{source.GetPixel(1, y).a:F2},";
            col2Alphas += $"{source.GetPixel(2, y).a:F2},";
        }
        Debug.Log($"[ScaleStairs] Col 0 alphas (first 10 rows): {col0Alphas}");
        Debug.Log($"[ScaleStairs] Col 1 alphas (first 10 rows): {col1Alphas}");
        Debug.Log($"[ScaleStairs] Col 2 alphas (first 10 rows): {col2Alphas}");

        // Scan every pixel to find true bounds
        // Use 0.9 threshold to ignore semi-transparent anti-aliasing pixels (like the 0.50 alpha edge pixels)
        const float ALPHA_THRESHOLD = 0.9f;
        for (int x = 0; x < source.width; x++)
        {
            for (int y = 0; y < source.height; y++)
            {
                if (source.GetPixel(x, y).a > ALPHA_THRESHOLD)
                {
                    if (firstCol < 0) firstCol = x;
                    lastCol = x;
                    if (firstRow < 0 || y < firstRow) firstRow = y;
                    if (y > lastRow) lastRow = y;
                }
            }
        }

        Debug.Log($"[ScaleStairs] === SIMPLE BOUNDS DETECTION ===");
        Debug.Log($"[ScaleStairs] Source size: {source.width}x{source.height}");
        Debug.Log($"[ScaleStairs] Content X: {firstCol} to {lastCol} (width {lastCol - firstCol + 1})");
        Debug.Log($"[ScaleStairs] Content Y: {firstRow} to {lastRow} (height {lastRow - firstRow + 1})");

        if (firstCol < 0)
        {
            Debug.LogWarning("[ScaleStairs] No content found!");
            return source;
        }

        // Calculate gaps
        int leftGap = firstCol;
        int rightGap = source.width - 1 - lastCol;
        int bottomGap = firstRow;
        int topGap = source.height - 1 - lastRow;

        Debug.Log($"[ScaleStairs] Gaps - Left:{leftGap} Right:{rightGap} Bottom:{bottomGap} Top:{topGap}");

        // If there's ANY gap, we need to stretch
        bool needsStretch = (leftGap > 0 || rightGap > 0 || bottomGap > 0 || topGap > 0);

        if (!needsStretch && source.width == targetWidth && source.height == targetHeight)
        {
            Debug.Log($"[ScaleStairs] Content fills source perfectly, no stretch needed");
            return source;
        }

        int contentWidth = lastCol - firstCol + 1;
        int contentHeight = lastRow - firstRow + 1;

        // Calculate stretch factors to fill target
        float stretchX = (float)targetWidth / contentWidth;
        float stretchY = (float)targetHeight / contentHeight;

        Debug.Log($"[ScaleStairs] Stretching {contentWidth}x{contentHeight} to {targetWidth}x{targetHeight}");
        Debug.Log($"[ScaleStairs] Stretch factors: X={stretchX:F4} Y={stretchY:F4}");

        // Create result texture
        Texture2D result = new Texture2D(targetWidth, targetHeight, TextureFormat.ARGB32, false);
        result.filterMode = FilterMode.Point;

        // Fill with transparent
        Color[] pixels = new Color[targetWidth * targetHeight];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.clear;
        result.SetPixels(pixels);

        // Stretch: map each destination pixel to source content region
        for (int destY = 0; destY < targetHeight; destY++)
        {
            for (int destX = 0; destX < targetWidth; destX++)
            {
                // Map destination to source content region
                float srcXf = firstCol + (destX / stretchX);
                float srcYf = firstRow + (destY / stretchY);

                int srcX = Mathf.Clamp(Mathf.FloorToInt(srcXf), 0, source.width - 1);
                int srcY = Mathf.Clamp(Mathf.FloorToInt(srcYf), 0, source.height - 1);

                result.SetPixel(destX, destY, source.GetPixel(srcX, srcY));
            }
        }

        result.Apply();

        // DEBUG: Save result too
        string debugResultPath = System.IO.Path.Combine(Application.dataPath, "../DEBUG_stairs_result.png");
        byte[] debugResultPng = result.EncodeToPNG();
        System.IO.File.WriteAllBytes(debugResultPath, debugResultPng);
        Debug.Log($"[ScaleStairs] DEBUG: Saved result to {debugResultPath}");

        Debug.Log($"[ScaleStairs] DONE - Stretched from [{firstCol},{firstRow}]-[{lastCol},{lastRow}] to fill {targetWidth}x{targetHeight}");

        return result;
    }

    /// <summary>
    /// Pre-renders the target object at current scale and measures the resulting dimensions.
    /// Used by auto-scale to determine the natural size before calculating optimal scale.
    /// </summary>
    /// <returns>Vector2Int with (width, height) of rendered content, or (-1, -1) on failure</returns>
    Vector2Int PreRenderAndMeasureDimensions()
    {
        if (targetObject == null || renderCamera == null)
        {
            Debug.LogError("[AutoScale] Cannot pre-render: target object or camera is null");
            return new Vector2Int(-1, -1);
        }

        Debug.Log("[AutoScale] Starting pre-render to measure dimensions...");

        // Save original transform
        Vector3 originalPos = targetObject.transform.position;
        Quaternion originalRot = targetObject.transform.rotation;

        // Position at origin for render
        targetObject.transform.position = Vector3.zero;
        targetObject.transform.rotation = Quaternion.identity;

        // Render
        renderCamera.targetTexture = renderTexture;
        renderCamera.Render();

        // Read pixels
        int resolution = CalculatedRenderResolution;
        RenderTexture.active = renderTexture;
        Texture2D renderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
        renderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
        renderedImage.Apply();
        RenderTexture.active = null;
        renderCamera.targetTexture = null;

        // Get content bounds to measure actual dimensions
        Rect bounds = GetContentBounds(renderedImage);

        // Cleanup
        DestroyImmediate(renderedImage);

        // Restore original transform
        targetObject.transform.position = originalPos;
        targetObject.transform.rotation = originalRot;

        if (bounds.width <= 0 || bounds.height <= 0)
        {
            Debug.LogError("[AutoScale] Pre-render returned empty image!");
            return new Vector2Int(-1, -1);
        }

        int measuredWidth = (int)bounds.width;
        int measuredHeight = (int)bounds.height;
        Debug.Log($"[AutoScale] Pre-render complete. Measured dimensions: {measuredWidth}x{measuredHeight}px");

        return new Vector2Int(measuredWidth, measuredHeight);
    }

    /// <summary>
    /// Legacy wrapper for code that only needs width measurement.
    /// </summary>
    int PreRenderAndMeasureWidth()
    {
        return PreRenderAndMeasureDimensions().x;
    }

    /// <summary>
    /// Pre-renders the target object at its CURRENT transform (position, rotation, scale)
    /// and measures the resulting dimensions. Unlike PreRenderAndMeasureDimensions(),
    /// this does NOT reset rotation to identity - it renders at the current rotation.
    /// Used for per-angle auto-scale calculation.
    /// </summary>
    /// <returns>Vector2Int with (width, height) of rendered content, or (-1, -1) on failure</returns>
    Vector2Int PreRenderAndMeasureDimensionsAtCurrentTransform()
    {
        if (targetObject == null || renderCamera == null)
        {
            Debug.LogError("[AutoScale] Cannot pre-render: target object or camera is null");
            return new Vector2Int(-1, -1);
        }

        Debug.Log($"[AutoScale] Pre-render at current transform (rot={targetObject.transform.rotation.eulerAngles})...");

        // Render at current transform (don't modify position/rotation/scale)
        renderCamera.targetTexture = renderTexture;
        renderCamera.Render();

        // Read pixels
        int resolution = CalculatedRenderResolution;
        RenderTexture.active = renderTexture;
        Texture2D renderedImage = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
        renderedImage.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
        renderedImage.Apply();
        RenderTexture.active = null;
        renderCamera.targetTexture = null;

        // Get content bounds to measure actual dimensions
        Rect bounds = GetContentBounds(renderedImage);

        // Cleanup
        DestroyImmediate(renderedImage);

        if (bounds.width <= 0 || bounds.height <= 0)
        {
            Debug.LogError("[AutoScale] Pre-render returned empty image!");
            return new Vector2Int(-1, -1);
        }

        int measuredWidth = (int)bounds.width;
        int measuredHeight = (int)bounds.height;
        Debug.Log($"[AutoScale] Pre-render complete. Measured: {measuredWidth}x{measuredHeight}px");

        return new Vector2Int(measuredWidth, measuredHeight);
    }

    /// <summary>
    /// Calculates non-uniform scale factors (X, Y, Z) to hit exact target dimensions.
    ///
    /// Target dimensions (64 Z per floor system):
    /// - Walls: 32px wide × 64px tall (32 base + 32 wall height)
    /// - Stairs: 32px × 32px (one tile, placed at varying Z)
    ///
    /// See Documentation/Building_Tile_Specifications.md for full details.
    /// </summary>
    /// <param name="currentDimensions">Current (width, height) in pixels at scale 1.0</param>
    /// <returns>Non-uniform scale factor as Vector3 (X=width, Y=height, Z=depth)</returns>
    Vector3 CalculateAutoScale(Vector2Int currentDimensions)
    {
        int currentWidth = currentDimensions.x;
        int currentHeight = currentDimensions.y;

        if (currentWidth <= 0 || currentHeight <= 0)
        {
            Debug.LogWarning("[AutoScale] Invalid dimensions, returning scale (1,1,1)");
            return Vector3.one;
        }

        float scaleX = 1.0f;  // Width (Unity X axis)
        float scaleY = 1.0f;  // Height (Unity Y axis)
        float scaleZ = 1.0f;  // Depth (Unity Z axis)

        if (pieceType == BuildingPieceType.Wall)
        {
            const int SLICE_SIZE = 32;
            const int TARGET_HEIGHT = 64; // 32 base + 32 wall (one floor)

            if (wallScaleMode == WallScaleMode.SingleTile)
            {
                // SingleTile: Scale entire wall to exactly 32×64 px
                scaleX = (float)SLICE_SIZE / (float)currentWidth;
                scaleY = (float)TARGET_HEIGHT / (float)currentHeight;
                scaleZ = (scaleX + scaleY) / 2f;

                Debug.Log($"[AutoScale] Wall SingleTile: Current {currentWidth}x{currentHeight}px -> Target {SLICE_SIZE}x{TARGET_HEIGHT}px");
                Debug.Log($"[AutoScale] Wall SingleTile: Scale X={scaleX:F4}, Y={scaleY:F4}, Z={scaleZ:F4}");
            }
            else if (wallScaleMode == WallScaleMode.SliceToGrid)
            {
                // SliceToGrid: Scale width to NEAREST 32px multiple, then slice
                // Round to nearest: 145→160 (5 tiles), 139→128 (4 tiles)
                int targetTiles = Mathf.RoundToInt((float)currentWidth / SLICE_SIZE);
                targetTiles = Mathf.Max(1, targetTiles); // At least 1 tile
                int targetWidth = targetTiles * SLICE_SIZE;

                // Scale uniformly based on width, height will be cropped to 64 later
                scaleX = (float)targetWidth / (float)currentWidth;
                scaleY = scaleX; // Uniform scale to preserve proportions
                scaleZ = scaleX;

                Debug.Log($"[AutoScale] Wall SliceToGrid: Current {currentWidth}px -> Nearest multiple: {targetWidth}px ({targetTiles} tiles)");
                Debug.Log($"[AutoScale] Wall SliceToGrid: Uniform scale = {scaleX:F4}");
            }
            else // SliceToGridFullHeight
            {
                // SliceToGridFullHeight: Scale width to NEAREST 32px multiple, keep full height
                // Round to nearest: 145→160 (5 tiles), 139→128 (4 tiles)
                int targetTiles = Mathf.RoundToInt((float)currentWidth / SLICE_SIZE);
                targetTiles = Mathf.Max(1, targetTiles); // At least 1 tile
                int targetWidth = targetTiles * SLICE_SIZE;

                // Scale uniformly based on width, height stays as-is (no cropping)
                scaleX = (float)targetWidth / (float)currentWidth;
                scaleY = scaleX; // Uniform scale to preserve proportions
                scaleZ = scaleX;

                Debug.Log($"[AutoScale] Wall SliceToGridFullHeight: Current {currentWidth}px -> Nearest multiple: {targetWidth}px ({targetTiles} tiles)");
                Debug.Log($"[AutoScale] Wall SliceToGridFullHeight: Uniform scale = {scaleX:F4} (full height preserved)");
            }
        }
        else if (pieceType == BuildingPieceType.Stairs)
        {
            // Stairs: Target = exactly 32×32 px
            // Stairs should fill the tile diagonally (bottom corner to opposite top corner)
            // Use non-uniform scaling to fit the target dimensions
            const int TARGET_WIDTH = 32;
            const int TARGET_HEIGHT = 32;

            scaleX = (float)TARGET_WIDTH / (float)currentWidth;
            scaleY = (float)TARGET_HEIGHT / (float)currentHeight;
            scaleZ = scaleX; // Use width scale for depth

            Debug.Log($"[AutoScale] Stairs: Current {currentWidth}x{currentHeight}px -> Target {TARGET_WIDTH}x{TARGET_HEIGHT}px");
            Debug.Log($"[AutoScale] Stairs: Scale X={scaleX:F4}, Y={scaleY:F4}, Z={scaleZ:F4}");
        }
        else
        {
            // Default: Round width to nearest 32px multiple, keep height uniform
            const int SLICE_SIZE = 32;
            int targetSlices = Mathf.Max(1, currentWidth / SLICE_SIZE);
            int targetWidth = targetSlices * SLICE_SIZE;
            scaleX = (float)targetWidth / (float)currentWidth;
            scaleY = scaleX;
            scaleZ = scaleX;

            Debug.Log($"[AutoScale] Default: Current {currentWidth}px -> Target {targetWidth}px, uniform scale = {scaleX:F4}");
        }

        Vector3 result = new Vector3(scaleX, scaleY, scaleZ);
        Debug.Log($"[AutoScale] Final scale: {result}");
        return result;
    }

    Texture2D ApplyChunking(Texture2D source, int chunkSize)
    {
        // If chunk size is 1, no chunking needed - return original
        if (chunkSize <= 1)
            return source;

        // Create output texture with same dimensions as input
        Texture2D chunked = new Texture2D(source.width, source.height, TextureFormat.ARGB32, false);
        chunked.filterMode = FilterMode.Point;

        Color[] pixels = new Color[source.width * source.height];

        // Process the image in chunkSize x chunkSize blocks
        // Each block samples ONE pixel and fills the entire block with that color
        for (int blockY = 0; blockY < source.height; blockY += chunkSize)
        {
            for (int blockX = 0; blockX < source.width; blockX += chunkSize)
            {
                // Sample the color from the top-left pixel of this block
                Color blockColor = source.GetPixel(blockX, blockY);

                // Fill the entire block with this color
                for (int py = 0; py < chunkSize && (blockY + py) < source.height; py++)
                {
                    for (int px = 0; px < chunkSize && (blockX + px) < source.width; px++)
                    {
                        int pixelIndex = (blockY + py) * source.width + (blockX + px);
                        pixels[pixelIndex] = blockColor;
                    }
                }
            }
        }

        chunked.SetPixels(pixels);
        chunked.Apply();

        return chunked;
    }

    void ConvertTransparentToBlack(Texture2D texture)
    {
        Color[] pixels = texture.GetPixels();

        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a < 1.0f) // Transparent or semi-transparent
            {
                pixels[i] = new Color(0, 0, 0, 0); // RGB(0,0,0) with alpha=0 (transparent)
            }
            else
            {
                // Keep RGB, set alpha to 1 (fully opaque)
                pixels[i].a = 1.0f;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
    }

    /// <summary>
    /// For walls: Make any semi-transparent pixels fully opaque.
    /// This ensures walls fill their entire expected space with visible pixels.
    /// Use a threshold to determine what counts as "has content".
    /// </summary>
    void SolidifyWallPixels(Texture2D texture, float alphaThreshold = 0.1f)
    {
        Color[] pixels = texture.GetPixels();

        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a >= alphaThreshold)
            {
                // Has some content - make fully opaque
                pixels[i].a = 1.0f;
            }
            else
            {
                // Below threshold - make fully transparent
                pixels[i] = new Color(0, 0, 0, 0);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
    }

    /// <summary>
    /// Intelligently crop edge columns that have transparency issues.
    /// Only crops columns that are mostly semi-transparent (3D modeled wall ends).
    /// </summary>
    /// <param name="source">Source texture</param>
    /// <param name="maxCropPixels">Maximum pixels to crop from each edge</param>
    /// <param name="transparencyThreshold">Alpha threshold below which a pixel is considered transparent (0-1)</param>
    /// <param name="columnThreshold">Percentage of column that must be transparent to crop (0-1)</param>
    /// <returns>Cropped texture (new texture, caller should destroy source if different)</returns>
    Texture2D CropEdgeColumns(Texture2D source, int maxCropPixels, float transparencyThreshold = 0.9f, float columnThreshold = 0.5f)
    {
        if (maxCropPixels <= 0 || source.width <= 4)
        {
            return source; // Nothing to crop or texture too small
        }

        Color[] allPixels = source.GetPixels();
        int width = source.width;
        int height = source.height;

        // Find how many columns to crop from left edge
        int cropLeft = 0;
        for (int x = 0; x < Mathf.Min(maxCropPixels, width / 2); x++)
        {
            int transparentCount = 0;
            int totalWithContent = 0;

            for (int y = 0; y < height; y++)
            {
                Color pixel = allPixels[y * width + x];
                if (pixel.a > 0.01f) // Has some content
                {
                    totalWithContent++;
                    if (pixel.a < transparencyThreshold) // Semi-transparent
                    {
                        transparentCount++;
                    }
                }
            }

            // If this column has content and most of it is semi-transparent, crop it
            if (totalWithContent > 0 && (float)transparentCount / totalWithContent >= columnThreshold)
            {
                cropLeft++;
            }
            else
            {
                break; // Hit solid content, stop cropping
            }
        }

        // Find how many columns to crop from right edge
        int cropRight = 0;
        for (int x = width - 1; x >= width - Mathf.Min(maxCropPixels, width / 2); x--)
        {
            int transparentCount = 0;
            int totalWithContent = 0;

            for (int y = 0; y < height; y++)
            {
                Color pixel = allPixels[y * width + x];
                if (pixel.a > 0.01f) // Has some content
                {
                    totalWithContent++;
                    if (pixel.a < transparencyThreshold) // Semi-transparent
                    {
                        transparentCount++;
                    }
                }
            }

            // If this column has content and most of it is semi-transparent, crop it
            if (totalWithContent > 0 && (float)transparentCount / totalWithContent >= columnThreshold)
            {
                cropRight++;
            }
            else
            {
                break; // Hit solid content, stop cropping
            }
        }

        // If nothing to crop, return original
        if (cropLeft == 0 && cropRight == 0)
        {
            Debug.Log($"[CropEdgeColumns] No semi-transparent edges detected, keeping original {width}x{height}");
            return source;
        }

        // Ensure we don't crop too much
        int newWidth = width - cropLeft - cropRight;
        if (newWidth < 4)
        {
            Debug.LogWarning($"[CropEdgeColumns] Would crop too much ({cropLeft}L + {cropRight}R), keeping original");
            return source;
        }

        Texture2D cropped = new Texture2D(newWidth, height, TextureFormat.ARGB32, false);
        cropped.filterMode = FilterMode.Point;

        // Copy pixels from the valid region
        Color[] croppedPixels = source.GetPixels(cropLeft, 0, newWidth, height);
        cropped.SetPixels(croppedPixels);
        cropped.Apply();

        Debug.Log($"[CropEdgeColumns] Cropped {cropLeft}px from left, {cropRight}px from right: {width}x{height} -> {cropped.width}x{cropped.height}");
        return cropped;
    }

    /// <summary>
    /// Fixed crop: Always crop exact number of pixels from both edges.
    /// </summary>
    Texture2D CropEdgeColumnsFixed(Texture2D source, int cropPixels)
    {
        if (cropPixels <= 0)
            return source;

        int newWidth = source.width - (cropPixels * 2);
        if (newWidth < 4)
        {
            Debug.LogWarning($"[CropEdgeColumnsFixed] Would crop too much ({cropPixels}px × 2 = {cropPixels * 2}px from {source.width}px width), keeping original");
            return source;
        }

        Texture2D cropped = new Texture2D(newWidth, source.height, TextureFormat.ARGB32, false);
        cropped.filterMode = FilterMode.Point;

        Color[] pixels = source.GetPixels(cropPixels, 0, newWidth, source.height);
        cropped.SetPixels(pixels);
        cropped.Apply();

        Debug.Log($"[CropEdgeColumnsFixed] Cropped {cropPixels}px from each edge: {source.width}x{source.height} -> {cropped.width}x{cropped.height}");
        return cropped;
    }

    /// <summary>
    /// Generate under-stairs wall variants (32x16, 32x32, 32x48) from a source wall texture.
    /// Returns the number of additional items generated.
    /// </summary>
    /// <param name="sourceTexture">The source wall texture (should be 32x64)</param>
    /// <param name="baseItemKey">Base item key for naming</param>
    /// <param name="startItemId">Starting item ID for the variants</param>
    /// <param name="offsetX">X offset for metadata</param>
    /// <param name="offsetY">Y offset for metadata</param>
    /// <returns>Number of variants generated (0-3)</returns>
    int GenerateUnderStairsVariants(Texture2D sourceTexture, string baseItemKey, int startItemId, int offsetX, int offsetY)
    {
        // Under-stairs pixel heights (for cropping): 16, 32, 48 pixels
        // Under-stairs tiledata heights (for Z collision): 5, 10, 15 Z units
        // Ratio: 3.2 pixels per Z unit (Z_SCREEN_FACTOR)
        int[] pixelHeights = { 16, 32, 48 };
        int[] tiledataHeights = { 5, 10, 15 };
        int variantsGenerated = 0;

        // Save original tiledata values - under-stairs walls need different properties
        bool savedFlagImpassable = flag_Impassable;
        bool savedPropImpassable = prop_impassable;
        int savedTiledataHeight = tiledata_height;

        // Under-stairs walls ARE impassable - they block ground as a competing surface
        // This forces players onto the stair surface instead of standing at ground level
        flag_Impassable = true;
        prop_impassable = true;

        for (int i = 0; i < pixelHeights.Length; i++)
        {
            int pixelHeight = pixelHeights[i];
            int zHeight = tiledataHeights[i];

            try
            {
                // Crop from TOP, keeping the BOTTOM portion of the wall
                // (Under stairs shows the bottom of the wall, not a scaled version)
                Texture2D variant = CropFromTop(sourceTexture, pixelHeight);

                if (variant == null)
                {
                    Debug.LogWarning($"[UnderStairs] Failed to crop to 32x{pixelHeight}");
                    continue;
                }

                // Apply wall processing
                SolidifyWallPixels(variant);
                ConvertTransparentToBlack(variant);

                // Generate unique name with PIXEL height suffix (for visual identification)
                string variantKey = $"{baseItemKey}_US{pixelHeight}";
                int variantItemId = startItemId + variantsGenerated;

                // Save the variant
                string outputDir = GetItemOutputDirectory(variantItemId);
                Directory.CreateDirectory(outputDir);

                string pngPath = Path.Combine(outputDir, $"{variantKey}.png");
                string jsonPath = Path.Combine(outputDir, $"{variantKey}.json");

                // Save PNG
                byte[] pngBytes = variant.EncodeToPNG();
                File.WriteAllBytes(pngPath, pngBytes);

                // Set tiledata height to Z units (NOT pixel height)
                // This controls collision/movement, not visual appearance
                tiledata_height = zHeight;

                // Generate metadata with under-stairs specific properties
                GenerateMetadata(variant, jsonPath, variantKey, variantItemId, offsetX, offsetY);

                // Update manifest
                string relativePathForManifest = GetManifestRelativePath(variantItemId, $"{variantKey}.png");
                UpdateManifest(variantKey, variantItemId, relativePathForManifest);

                Debug.Log($"[UnderStairs] Generated {variantKey} (32x{pixelHeight}px, ID: {variantItemId}, tiledataHeight={zHeight}Z, impassable)");

                DestroyImmediate(variant);
                variantsGenerated++;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[UnderStairs] Failed to generate 32x{pixelHeight} variant: {e.Message}");
            }
        }

        // Restore original tiledata values
        flag_Impassable = savedFlagImpassable;
        prop_impassable = savedPropImpassable;
        tiledata_height = savedTiledataHeight;

        return variantsGenerated;
    }

    /// <summary>
    /// Crop a texture from the top, keeping the bottom portion.
    /// Used for under-stairs walls where we want the bottom N pixels of a 64px wall.
    /// </summary>
    /// <param name="source">Source texture (typically 32x64)</param>
    /// <param name="targetHeight">Height to keep from bottom (16, 32, or 48)</param>
    /// <returns>New texture with only the bottom targetHeight pixels</returns>
    Texture2D CropFromTop(Texture2D source, int targetHeight)
    {
        if (source == null || targetHeight <= 0 || targetHeight > source.height)
        {
            Debug.LogWarning($"[CropFromTop] Invalid parameters: source={source != null}, targetHeight={targetHeight}, sourceHeight={source?.height}");
            return null;
        }

        // In Unity textures, Y=0 is at the BOTTOM
        // So to keep the bottom portion, we start at Y=0 and take targetHeight rows
        Texture2D cropped = new Texture2D(source.width, targetHeight, TextureFormat.ARGB32, false);
        cropped.filterMode = FilterMode.Point;

        Color[] bottomPixels = source.GetPixels(0, 0, source.width, targetHeight);
        cropped.SetPixels(bottomPixels);
        cropped.Apply();

        Debug.Log($"[CropFromTop] Cropped {source.width}x{source.height} -> {cropped.width}x{cropped.height} (kept bottom {targetHeight}px)");

        return cropped;
    }

    /// <summary>
    /// Check if a texture is 100% transparent (empty)
    /// </summary>
    bool IsTextureEmpty(Texture2D texture)
    {
        Color[] pixels = texture.GetPixels();

        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a > 0.01f) // Found at least one non-transparent pixel
            {
                return false;
            }
        }

        return true; // All pixels are transparent
    }

    /// <summary>
    /// Extract a rectangular region from source texture
    /// </summary>
    Texture2D ExtractSlice(Texture2D source, int x, int y, int width, int height)
    {
        Texture2D slice = new Texture2D(width, height, TextureFormat.ARGB32, false);
        slice.filterMode = FilterMode.Point;

        Color[] pixels = source.GetPixels(x, y, width, height);
        slice.SetPixels(pixels);
        slice.Apply();

        return slice;
    }

    /// <summary>
    /// Crop texture to target height, keeping either bottom or top portion
    /// </summary>
    /// <param name="source">Source texture</param>
    /// <param name="targetHeight">Target height in pixels</param>
    /// <param name="keepBottom">If true, keep bottom portion (crop top). If false, keep top portion (crop bottom).</param>
    Texture2D CropToHeight(Texture2D source, int targetHeight, bool keepBottom = true)
    {
        if (source.height == targetHeight)
            return source;

        Texture2D result = new Texture2D(source.width, targetHeight, TextureFormat.ARGB32, false);
        result.filterMode = FilterMode.Point;

        // Fill with transparent
        Color[] pixels = new Color[source.width * targetHeight];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.clear;

        if (source.height > targetHeight)
        {
            if (keepBottom)
            {
                // Crop from top: take bottom targetHeight rows (y starts at 0)
                Color[] sourcePixels = source.GetPixels(0, 0, source.width, targetHeight);
                result.SetPixels(sourcePixels);
            }
            else
            {
                // Crop from bottom: take top targetHeight rows
                int srcY = source.height - targetHeight;
                Color[] sourcePixels = source.GetPixels(0, srcY, source.width, targetHeight);
                result.SetPixels(sourcePixels);
            }
        }
        else
        {
            // Pad: put source at bottom, pad at top
            Color[] sourcePixels = source.GetPixels();
            result.SetPixels(0, 0, source.width, source.height, sourcePixels);
        }

        result.Apply();
        return result;
    }

    /// <summary>
    /// Pad texture to target size with transparent pixels
    /// </summary>
    Texture2D PadTexture(Texture2D source, int targetWidth, int targetHeight, PadMode mode)
    {
        Texture2D padded = new Texture2D(targetWidth, targetHeight, TextureFormat.ARGB32, false);
        padded.filterMode = FilterMode.Point;

        // Fill with transparent black
        Color[] pixels = new Color[targetWidth * targetHeight];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color(0, 0, 0, 0);
        }

        // Copy source pixels to appropriate position based on pad mode
        Color[] sourcePixels = source.GetPixels();

        int offsetX = 0;
        int offsetY = 0;

        // Calculate offset based on pad mode
        // Note: Unity textures have origin at bottom-left
        switch (mode)
        {
            case PadMode.Right:      // Content left, pad right
            case PadMode.RightTop:   // Content bottom-left
            case PadMode.RightBottom:// Content top-left
                offsetX = 0;
                break;
            case PadMode.Left:       // Content right, pad left
            case PadMode.LeftTop:    // Content bottom-right
            case PadMode.LeftBottom: // Content top-right
                offsetX = targetWidth - source.width;
                break;
        }

        switch (mode)
        {
            case PadMode.Top:        // Content bottom, pad top
            case PadMode.RightTop:   // Content bottom-left
            case PadMode.LeftTop:    // Content bottom-right
                offsetY = 0;
                break;
            case PadMode.Bottom:     // Content top, pad bottom
            case PadMode.RightBottom:// Content top-left
            case PadMode.LeftBottom: // Content top-right
                offsetY = targetHeight - source.height;
                break;
            case PadMode.Right:      // Keep vertical position (no vertical padding)
            case PadMode.Left:
                offsetY = 0;
                break;
        }

        // Copy source pixels
        for (int y = 0; y < source.height; y++)
        {
            for (int x = 0; x < source.width; x++)
            {
                int sourceIndex = y * source.width + x;
                int targetIndex = (y + offsetY) * targetWidth + (x + offsetX);
                if (targetIndex >= 0 && targetIndex < pixels.Length)
                {
                    pixels[targetIndex] = sourcePixels[sourceIndex];
                }
            }
        }

        padded.SetPixels(pixels);
        padded.Apply();

        return padded;
    }

    /// <summary>
    /// Slices a processed texture into 32px segments based on slice mode
    /// Returns a list of slice data (texture, name suffix, offset adjustments)
    /// For building pieces, generates multiple alignment variants for edge slices
    /// </summary>
    List<SliceData> SliceTexture(Texture2D source, SliceMode mode)
    {
        const int SLICE_SIZE = 32; // Fixed 32px slices

        List<SliceData> slices = new List<SliceData>();

        switch (mode)
        {
            case SliceMode.None:
                // No slicing - return original as single slice
                slices.Add(new SliceData
                {
                    texture = source,
                    nameSuffix = "",
                    sliceIndex = 0
                });
                break;

            case SliceMode.Vertical:
                if (isBuildingPiece)
                {
                    // For front-facing building pieces (0, 180 degree):
                    // Slice into 32-wide columns, keeping full height
                    // Generate left/right alignment variants for partial width columns
                    int numColsV = Mathf.CeilToInt((float)source.width / SLICE_SIZE);

                    for (int col = 0; col < numColsV; col++)
                    {
                        int sliceX = col * SLICE_SIZE;
                        int sliceWidth = Mathf.Min(SLICE_SIZE, source.width - sliceX);
                        bool isPartialWidth = sliceWidth < SLICE_SIZE;

                        Texture2D sliceTexture = ExtractSlice(source, sliceX, 0, sliceWidth, source.height);

                        if (isPartialWidth)
                        {
                            // Partial width column - generate left and right aligned versions
                            // Left aligned (pad on right)
                            Texture2D leftAligned = PadTexture(sliceTexture, SLICE_SIZE, source.height, PadMode.Right);
                            slices.Add(new SliceData
                            {
                                texture = leftAligned,
                                nameSuffix = $"_{col}_L",
                                sliceIndex = col
                            });

                            // Right aligned (pad on left)
                            Texture2D rightAligned = PadTexture(sliceTexture, SLICE_SIZE, source.height, PadMode.Left);
                            slices.Add(new SliceData
                            {
                                texture = rightAligned,
                                nameSuffix = $"_{col}_R",
                                sliceIndex = col
                            });

                            DestroyImmediate(sliceTexture);
                        }
                        else
                        {
                            // Full 32-wide column - just one version
                            slices.Add(new SliceData
                            {
                                texture = sliceTexture,
                                nameSuffix = $"_{col}",
                                sliceIndex = col
                            });
                        }
                    }
                }
                else
                {
                    // Non-building piece: standard vertical slicing into columns
                    int numVerticalSlices = Mathf.CeilToInt((float)source.width / SLICE_SIZE);

                    for (int i = 0; i < numVerticalSlices; i++)
                    {
                        int sliceX = i * SLICE_SIZE;
                        int sliceWidth = Mathf.Min(SLICE_SIZE, source.width - sliceX);
                        bool isPartialSlice = sliceWidth < SLICE_SIZE;

                        Texture2D sliceTexture = ExtractSlice(source, sliceX, 0, sliceWidth, source.height);

                        if (isPartialSlice)
                        {
                            Texture2D paddedTexture = PadTexture(sliceTexture, SLICE_SIZE, source.height, PadMode.Right);
                            DestroyImmediate(sliceTexture);
                            sliceTexture = paddedTexture;
                        }

                        slices.Add(new SliceData
                        {
                            texture = sliceTexture,
                            nameSuffix = $"_{i}",
                            sliceIndex = i
                        });
                    }
                }
                break;

            case SliceMode.Horizontal:
                if (isBuildingPiece)
                {
                    // For building pieces, slice into 32x32 tiles (grid-style)
                    // This ensures pieces can be aligned on both axes
                    int numColsH = Mathf.CeilToInt((float)source.width / SLICE_SIZE);
                    int numRowsH = Mathf.CeilToInt((float)source.height / SLICE_SIZE);
                    int tileIndex = 0;

                    for (int row = 0; row < numRowsH; row++)
                    {
                        for (int col = 0; col < numColsH; col++)
                        {
                            int sliceX = col * SLICE_SIZE;
                            int sliceY = row * SLICE_SIZE;
                            int sliceWidth = Mathf.Min(SLICE_SIZE, source.width - sliceX);
                            int sliceHeight = Mathf.Min(SLICE_SIZE, source.height - sliceY);

                            bool isPartialWidth = sliceWidth < SLICE_SIZE;
                            bool isPartialHeight = sliceHeight < SLICE_SIZE;
                            bool isFirstCol = (col == 0);
                            bool isLastCol = (col == numColsH - 1);
                            bool isFirstRow = (row == 0);
                            bool isLastRow = (row == numRowsH - 1);

                            Texture2D sliceTexture = ExtractSlice(source, sliceX, sliceY, sliceWidth, sliceHeight);

                            // Generate alignment variants based on position
                            List<(PadMode mode, string suffix)> variants = new List<(PadMode, string)>();

                            if (isPartialWidth && isPartialHeight)
                            {
                                // Corner partial tile - generate all 4 corner variants
                                variants.Add((PadMode.RightTop, "_LB"));   // Content at bottom-left
                                variants.Add((PadMode.LeftTop, "_RB"));    // Content at bottom-right
                                variants.Add((PadMode.RightBottom, "_LT")); // Content at top-left
                                variants.Add((PadMode.LeftBottom, "_RT")); // Content at top-right
                            }
                            else if (isPartialWidth)
                            {
                                // Edge column (partial width only)
                                variants.Add((PadMode.Right, "_L")); // Content at left
                                variants.Add((PadMode.Left, "_R"));  // Content at right
                            }
                            else if (isPartialHeight)
                            {
                                // Edge row (partial height only)
                                variants.Add((PadMode.Top, "_B"));    // Content at bottom
                                variants.Add((PadMode.Bottom, "_T")); // Content at top
                            }
                            else
                            {
                                // Full 32x32 tile - no padding needed, just one version
                                variants.Add((PadMode.RightTop, "")); // Dummy mode, won't actually pad
                            }

                            foreach (var (padMode, suffix) in variants)
                            {
                                Texture2D finalTexture;
                                if (sliceWidth == SLICE_SIZE && sliceHeight == SLICE_SIZE)
                                {
                                    // Full size - just duplicate
                                    finalTexture = DuplicateTexture(sliceTexture);
                                }
                                else
                                {
                                    // Needs padding
                                    finalTexture = PadTexture(sliceTexture, SLICE_SIZE, SLICE_SIZE, padMode);
                                }

                                slices.Add(new SliceData
                                {
                                    texture = finalTexture,
                                    nameSuffix = $"_{row}_{col}{suffix}",
                                    sliceIndex = tileIndex
                                });
                            }

                            DestroyImmediate(sliceTexture);
                            tileIndex++;
                        }
                    }
                }
                else
                {
                    // Non-building piece: standard horizontal slicing into rows
                    int numHorizontalSlices = Mathf.CeilToInt((float)source.height / SLICE_SIZE);

                    for (int i = 0; i < numHorizontalSlices; i++)
                    {
                        int sliceY = i * SLICE_SIZE;
                        int sliceHeight = Mathf.Min(SLICE_SIZE, source.height - sliceY);
                        bool isPartialSlice = sliceHeight < SLICE_SIZE;

                        Texture2D sliceTexture = ExtractSlice(source, 0, sliceY, source.width, sliceHeight);

                        if (isPartialSlice)
                        {
                            Texture2D paddedTexture = PadTexture(sliceTexture, source.width, SLICE_SIZE, PadMode.Top);
                            DestroyImmediate(sliceTexture);
                            sliceTexture = paddedTexture;
                        }

                        slices.Add(new SliceData
                        {
                            texture = sliceTexture,
                            nameSuffix = $"_{i}",
                            sliceIndex = i
                        });
                    }
                }
                break;

            case SliceMode.Grid:
                // Slice into 32x32 grid tiles
                int numCols = Mathf.CeilToInt((float)source.width / SLICE_SIZE);
                int numRows = Mathf.CeilToInt((float)source.height / SLICE_SIZE);

                int gridIndex = 0;

                for (int row = 0; row < numRows; row++)
                {
                    for (int col = 0; col < numCols; col++)
                    {
                        int sliceX = col * SLICE_SIZE;
                        int sliceY = row * SLICE_SIZE;
                        int sliceWidth = Mathf.Min(SLICE_SIZE, source.width - sliceX);
                        int sliceHeight = Mathf.Min(SLICE_SIZE, source.height - sliceY);

                        Texture2D sliceTexture = ExtractSlice(source, sliceX, sliceY, sliceWidth, sliceHeight);

                        // Pad to 32x32 if needed
                        if (sliceWidth < SLICE_SIZE || sliceHeight < SLICE_SIZE)
                        {
                            Texture2D paddedTexture = PadTexture(sliceTexture, SLICE_SIZE, SLICE_SIZE, PadMode.RightTop);
                            DestroyImmediate(sliceTexture);
                            sliceTexture = paddedTexture;
                        }

                        slices.Add(new SliceData
                        {
                            texture = sliceTexture,
                            nameSuffix = $"_{gridIndex}",
                            sliceIndex = gridIndex
                        });

                        gridIndex++;
                    }
                }
                break;

            case SliceMode.WallHorizontal:
                // For 90° wall pieces: generates BOTH 32px and 64px tall rows, FULL WIDTH
                // Width is padded to nearest 32px multiple with L/R alignment variants
                // 32px rows: suffix _32_0_L, _32_0_R, etc.
                // 64px rows: suffix _64_0_L, _64_0_R, etc.
                const int ROW_HEIGHT_SMALL = 32;
                const int ROW_HEIGHT_MED = 48;
                const int ROW_HEIGHT_LARGE = 64;
                const int HORIZONTAL_GRID = 32;

                int wallSliceIndex = 0;

                // Calculate padded width (round up to nearest 32px)
                int paddedWidth = Mathf.CeilToInt((float)source.width / HORIZONTAL_GRID) * HORIZONTAL_GRID;
                bool needsHorizontalPadding = source.width < paddedWidth;

                // === PASS 1: Generate full-width x 32px tall rows ===
                int numRows32 = Mathf.CeilToInt((float)source.height / ROW_HEIGHT_SMALL);

                for (int row = 0; row < numRows32; row++)
                {
                    int sliceY = row * ROW_HEIGHT_SMALL;
                    int sliceHeight = Mathf.Min(ROW_HEIGHT_SMALL, source.height - sliceY);
                    bool isPartialHeight = sliceHeight < ROW_HEIGHT_SMALL;

                    Texture2D sliceTexture = ExtractSlice(source, 0, sliceY, source.width, sliceHeight);

                    if (isBuildingPiece)
                    {
                        // Always generate L and R variants for horizontal alignment
                        // Combined with T and B variants if partial height
                        List<(PadMode hMode, string hSuffix)> hVariants = new List<(PadMode, string)>();
                        hVariants.Add((PadMode.Right, "_L")); // Content left, pad right
                        hVariants.Add((PadMode.Left, "_R"));  // Content right, pad left

                        List<(PadMode vMode, string vSuffix, int targetHeight)> vVariants = new List<(PadMode, string, int)>();
                        if (isPartialHeight)
                        {
                            vVariants.Add((PadMode.Top, "_B", ROW_HEIGHT_SMALL));    // Content bottom
                            vVariants.Add((PadMode.Bottom, "_T", ROW_HEIGHT_SMALL)); // Content top
                        }
                        else
                        {
                            vVariants.Add((PadMode.Top, "", ROW_HEIGHT_SMALL)); // No vertical padding needed
                        }

                        foreach (var (hMode, hSuffix) in hVariants)
                        {
                            foreach (var (vMode, vSuffix, targetHeight) in vVariants)
                            {
                                // Determine combined pad mode
                                PadMode combinedMode = GetCombinedPadMode(hMode, vMode);
                                Texture2D paddedTexture = PadTexture(sliceTexture, paddedWidth, targetHeight, combinedMode);
                                slices.Add(new SliceData
                                {
                                    texture = paddedTexture,
                                    nameSuffix = $"_32_{row}{hSuffix}{vSuffix}",
                                    sliceIndex = wallSliceIndex
                                });
                            }
                        }
                        DestroyImmediate(sliceTexture);
                    }
                    else
                    {
                        // Non-building piece: single version, pad if needed
                        if (isPartialHeight || needsHorizontalPadding)
                        {
                            Texture2D paddedTexture = PadTexture(sliceTexture, paddedWidth, ROW_HEIGHT_SMALL, PadMode.RightTop);
                            DestroyImmediate(sliceTexture);
                            sliceTexture = paddedTexture;
                        }

                        slices.Add(new SliceData
                        {
                            texture = sliceTexture,
                            nameSuffix = $"_32_{row}",
                            sliceIndex = wallSliceIndex
                        });
                    }
                    wallSliceIndex++;
                }

                // === PASS 2: Generate full-width x 48px tall rows ===
                int numRows48 = Mathf.CeilToInt((float)source.height / ROW_HEIGHT_MED);

                for (int row = 0; row < numRows48; row++)
                {
                    int sliceY = row * ROW_HEIGHT_MED;
                    int sliceHeight = Mathf.Min(ROW_HEIGHT_MED, source.height - sliceY);
                    bool isPartialHeight48 = sliceHeight < ROW_HEIGHT_MED;

                    Texture2D sliceTexture = ExtractSlice(source, 0, sliceY, source.width, sliceHeight);

                    if (isBuildingPiece)
                    {
                        List<(PadMode hMode, string hSuffix)> hVariants = new List<(PadMode, string)>();
                        hVariants.Add((PadMode.Right, "_L"));
                        hVariants.Add((PadMode.Left, "_R"));

                        List<(PadMode vMode, string vSuffix, int targetHeight)> vVariants = new List<(PadMode, string, int)>();
                        if (isPartialHeight48)
                        {
                            vVariants.Add((PadMode.Top, "_B", ROW_HEIGHT_MED));
                            vVariants.Add((PadMode.Bottom, "_T", ROW_HEIGHT_MED));
                        }
                        else
                        {
                            vVariants.Add((PadMode.Top, "", ROW_HEIGHT_MED));
                        }

                        foreach (var (hMode, hSuffix) in hVariants)
                        {
                            foreach (var (vMode, vSuffix, targetHeight) in vVariants)
                            {
                                PadMode combinedMode = GetCombinedPadMode(hMode, vMode);
                                Texture2D paddedTexture = PadTexture(sliceTexture, paddedWidth, targetHeight, combinedMode);
                                slices.Add(new SliceData
                                {
                                    texture = paddedTexture,
                                    nameSuffix = $"_48_{row}{hSuffix}{vSuffix}",
                                    sliceIndex = wallSliceIndex
                                });
                            }
                        }
                        DestroyImmediate(sliceTexture);
                    }
                    else
                    {
                        if (isPartialHeight48 || needsHorizontalPadding)
                        {
                            Texture2D paddedTexture = PadTexture(sliceTexture, paddedWidth, ROW_HEIGHT_MED, PadMode.RightTop);
                            DestroyImmediate(sliceTexture);
                            sliceTexture = paddedTexture;
                        }

                        slices.Add(new SliceData
                        {
                            texture = sliceTexture,
                            nameSuffix = $"_48_{row}",
                            sliceIndex = wallSliceIndex
                        });
                    }
                    wallSliceIndex++;
                }

                // === PASS 3: Generate full-width x 64px tall rows ===
                int numRows64 = Mathf.CeilToInt((float)source.height / ROW_HEIGHT_LARGE);

                for (int row = 0; row < numRows64; row++)
                {
                    int sliceY = row * ROW_HEIGHT_LARGE;
                    int sliceHeight = Mathf.Min(ROW_HEIGHT_LARGE, source.height - sliceY);
                    bool isPartialHeight64 = sliceHeight < ROW_HEIGHT_LARGE;

                    Texture2D sliceTexture = ExtractSlice(source, 0, sliceY, source.width, sliceHeight);

                    if (isBuildingPiece)
                    {
                        // Always generate L and R variants for horizontal alignment
                        List<(PadMode hMode, string hSuffix)> hVariants = new List<(PadMode, string)>();
                        hVariants.Add((PadMode.Right, "_L")); // Content left, pad right
                        hVariants.Add((PadMode.Left, "_R"));  // Content right, pad left

                        List<(PadMode vMode, string vSuffix, int targetHeight)> vVariants = new List<(PadMode, string, int)>();
                        if (isPartialHeight64)
                        {
                            vVariants.Add((PadMode.Top, "_B", ROW_HEIGHT_LARGE));    // Content bottom
                            vVariants.Add((PadMode.Bottom, "_T", ROW_HEIGHT_LARGE)); // Content top
                        }
                        else
                        {
                            vVariants.Add((PadMode.Top, "", ROW_HEIGHT_LARGE)); // No vertical padding needed
                        }

                        foreach (var (hMode, hSuffix) in hVariants)
                        {
                            foreach (var (vMode, vSuffix, targetHeight) in vVariants)
                            {
                                PadMode combinedMode = GetCombinedPadMode(hMode, vMode);
                                Texture2D paddedTexture = PadTexture(sliceTexture, paddedWidth, targetHeight, combinedMode);
                                slices.Add(new SliceData
                                {
                                    texture = paddedTexture,
                                    nameSuffix = $"_64_{row}{hSuffix}{vSuffix}",
                                    sliceIndex = wallSliceIndex
                                });
                            }
                        }
                        DestroyImmediate(sliceTexture);
                    }
                    else
                    {
                        // Non-building piece: single version
                        if (isPartialHeight64 || needsHorizontalPadding)
                        {
                            Texture2D paddedTexture = PadTexture(sliceTexture, paddedWidth, ROW_HEIGHT_LARGE, PadMode.RightTop);
                            DestroyImmediate(sliceTexture);
                            sliceTexture = paddedTexture;
                        }

                        slices.Add(new SliceData
                        {
                            texture = sliceTexture,
                            nameSuffix = $"_64_{row}",
                            sliceIndex = wallSliceIndex
                        });
                    }
                    wallSliceIndex++;
                }
                break;
        }

        return slices;
    }

    /// <summary>
    /// Creates a copy of a texture
    /// </summary>
    Texture2D DuplicateTexture(Texture2D source)
    {
        Texture2D copy = new Texture2D(source.width, source.height, source.format, false);
        copy.filterMode = FilterMode.Point;
        copy.SetPixels(source.GetPixels());
        copy.Apply();
        return copy;
    }

    /// <summary>
    /// Generate an animated GIF from a list of PNG frame paths
    /// </summary>
    void GenerateAnimatedGif(List<string> framePngPaths, string outputGifPath, int frameDelayMs)
    {
        if (framePngPaths == null || framePngPaths.Count == 0)
        {
            Debug.LogWarning("[GIF] No frames to convert to GIF");
            return;
        }

        try
        {
            // Build the Python script for GIF generation
            // Using PIL/Pillow which handles transparency and optimization well
            string pythonScript = $@"
import sys
from PIL import Image
import os

frame_paths = {PythonListFromPaths(framePngPaths)}
output_path = r'{outputGifPath.Replace("\\", "\\\\")}'
frame_delay = {frameDelayMs}  # milliseconds

try:
    frames = []
    for path in frame_paths:
        if os.path.exists(path):
            img = Image.open(path)
            # Convert to RGBA first, then to P (palette) mode for GIF
            # This preserves transparency better
            if img.mode != 'RGBA':
                img = img.convert('RGBA')
            frames.append(img)
        else:
            print(f'Warning: Frame not found: {{path}}')

    if len(frames) == 0:
        print('Error: No valid frames found')
        sys.exit(1)

    # Save as animated GIF
    # disposal=2 means restore to background (important for transparency)
    frames[0].save(
        output_path,
        format='GIF',
        append_images=frames[1:],
        save_all=True,
        duration=frame_delay,
        loop=0,  # 0 = loop forever
        disposal=2,
        transparency=0,
        optimize=False
    )

    print(f'Generated GIF with {{len(frames)}} frames: {{output_path}}')
except Exception as e:
    print(f'Error generating GIF: {{e}}')
    import traceback
    traceback.print_exc()
    sys.exit(1)
";

            // Write temporary Python script
            string scriptPath = Path.Combine(Path.GetTempPath(), "create_gif.py");
            File.WriteAllText(scriptPath, pythonScript);

            // Execute Python script
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "python",
                Arguments = $"\"{scriptPath}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var process = System.Diagnostics.Process.Start(startInfo))
            {
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit(30000); // 30 second timeout for GIF generation

                if (process.ExitCode == 0)
                {
                    Debug.Log($"[GIF] {output.Trim()}");
                    Debug.Log($"[GIF] Successfully created: {outputGifPath}");
                }
                else
                {
                    Debug.LogError($"[GIF] Generation failed: {error}");
                    if (!string.IsNullOrEmpty(output))
                        Debug.LogError($"[GIF] Output: {output}");
                }
            }

            // Cleanup temp script
            if (File.Exists(scriptPath))
                File.Delete(scriptPath);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[GIF] Could not generate GIF (Python/PIL not available): {e.Message}");
        }
    }

    /// <summary>
    /// Helper to convert C# path list to Python list literal
    /// </summary>
    string PythonListFromPaths(List<string> paths)
    {
        var escaped = paths.Select(p => $"r'{p.Replace("\\", "\\\\")}'");
        return "[" + string.Join(", ", escaped) + "]";
    }

    /// <summary>
    /// Overload for multi-angle rendering that includes rotation angle in metadata.
    /// </summary>
    void GenerateMetadata(Texture2D texture, string outputPath, string sliceItemKey, int sliceItemId, int sliceOffsetX, int sliceOffsetY, float rotationAngle)
    {
        GenerateMetadataInternal(texture, outputPath, sliceItemKey, sliceItemId, sliceOffsetX, sliceOffsetY, rotationAngle);
    }

    void GenerateMetadata(Texture2D texture, string outputPath, string sliceItemKey, int sliceItemId, int sliceOffsetX, int sliceOffsetY)
    {
        GenerateMetadataInternal(texture, outputPath, sliceItemKey, sliceItemId, sliceOffsetX, sliceOffsetY, -1f);
    }

    void GenerateMetadataInternal(Texture2D texture, string outputPath, string sliceItemKey, int sliceItemId, int sliceOffsetX, int sliceOffsetY, float rotationAngle)
    {
        string hexItemId = $"0x{sliceItemId:X4}";

        // Build flags array from checked flags (in proper order)
        List<string> flagsList = new List<string>();

        // Core Flags (Bits 0-31)
        if (flag_Background) flagsList.Add("Background");
        if (flag_Weapon) flagsList.Add("Weapon");
        if (flag_Transparent) flagsList.Add("Transparent");
        if (flag_Translucent) flagsList.Add("Translucent");
        if (flag_Wall) flagsList.Add("Wall");
        if (flag_Damaging) flagsList.Add("Damaging");
        if (flag_Impassable) flagsList.Add("Impassable");
        if (flag_Wet) flagsList.Add("Wet");
        if (flag_Unknown1) flagsList.Add("Unknown1");
        if (flag_Surface) flagsList.Add("Surface");
        if (flag_Bridge) flagsList.Add("Bridge");
        if (flag_Generic) flagsList.Add("Generic");
        if (flag_Window) flagsList.Add("Window");
        if (flag_NoShoot) flagsList.Add("NoShoot");
        if (flag_ArticleA) flagsList.Add("ArticleA");
        if (flag_ArticleAn) flagsList.Add("ArticleAn");
        if (flag_Internal) flagsList.Add("Internal");
        if (flag_Foliage) flagsList.Add("Foliage");
        if (flag_PartialHue) flagsList.Add("PartialHue");
        if (flag_NoHouse) flagsList.Add("NoHouse");
        if (flag_Map) flagsList.Add("Map");
        if (flag_Container) flagsList.Add("Container");
        if (flag_Wearable) flagsList.Add("Wearable");
        if (flag_LightSource) flagsList.Add("LightSource");
        if (flag_Animation) flagsList.Add("Animation");
        if (flag_NoDiagonal) flagsList.Add("NoDiagonal");
        if (flag_Unknown2) flagsList.Add("Unknown2");
        if (flag_Armor) flagsList.Add("Armor");
        if (flag_Roof) flagsList.Add("Roof");
        if (flag_Door) flagsList.Add("Door");
        if (flag_StairBack) flagsList.Add("StairBack");
        if (flag_StairRight) flagsList.Add("StairRight");

        // Extended Flags (Bits 32-40)
        if (flag_AlphaBlend) flagsList.Add("AlphaBlend");
        if (flag_UseNewArt) flagsList.Add("UseNewArt");
        if (flag_ArtUsed) flagsList.Add("ArtUsed");
        if (flag_WindAffected) flagsList.Add("WindAffected");
        if (flag_NoShadow) flagsList.Add("NoShadow");
        if (flag_PixelBleed) flagsList.Add("PixelBleed");
        if (flag_PlayAnimOnce) flagsList.Add("PlayAnimOnce");
        if (flag_MultiMovable) flagsList.Add("MultiMovable");

        string flagsJson = string.Join(",\n                  ", flagsList.Select(f => $"\"{f}\""));

        // Helper function to convert bool to lowercase string
        string Bool(bool value) => value ? "true" : "false";

        string json = @"{
    ""flags"":  [
                  " + flagsJson + @"
              ],
    ""name"":  """ + sliceItemKey + @""",
    ""itemId"":  """ + hexItemId + @""",
    ""offsetX"":  " + sliceOffsetX + @",
    ""offsetY"":  " + sliceOffsetY + @",
    ""weight"":  " + tiledata_weight + @",
    ""height"":  " + tiledata_height + @",
    ""lightIndex"":  " + tiledata_lightIndex + @",
    ""animID"":  " + tiledata_animID + @",
    ""hue"":  " + tiledata_hue + @",
    ""layer"":  " + tiledata_layer + @",
    ""count"":  " + tiledata_count + @",
    ""properties"":  {
                       ""hoverOver"":  " + Bool(prop_hoverOver) + @",
                       ""unused28"":  false,
                       ""wet"":  " + Bool(prop_wet) + @",
                       ""partialHue"":  " + Bool(prop_partialHue) + @",
                       ""weapon"":  " + Bool(prop_weapon) + @",
                       ""unused32"":  false,
                       ""unused29"":  false,
                       ""roof"":  " + Bool(prop_roof) + @",
                       ""impassable"":  " + Bool(prop_impassable) + @",
                       ""unused16"":  false,
                       ""armor"":  " + Bool(prop_armor) + @",
                       ""unused31"":  false,
                       ""unused25"":  false,
                       ""unused11"":  false,
                       ""window"":  " + Bool(prop_window) + @",
                       ""unused21"":  false,
                       ""artUsed"":  " + Bool(prop_artUsed) + @",
                       ""unknown1"":  " + Bool(prop_unknown1) + @",
                       ""unused8"":  false,
                       ""articleA"":  " + Bool(prop_articleA) + @",
                       ""background"":  " + Bool(prop_background) + @",
                       ""unused24"":  false,
                       ""useNewArt"":  " + Bool(prop_useNewArt) + @",
                       ""wall"":  " + Bool(prop_wall) + @",
                       ""unused17"":  false,
                       ""unused10"":  false,
                       ""unused26"":  false,
                       ""stairRight"":  " + Bool(prop_stairRight) + @",
                       ""unused12"":  false,
                       ""playAnimOnce"":  " + Bool(prop_playAnimOnce) + @",
                       ""unused19"":  false,
                       ""articleThe"":  " + Bool(prop_articleThe) + @",
                       ""container"":  " + Bool(prop_container) + @",
                       ""lightSource"":  " + Bool(prop_lightSource) + @",
                       ""noDiagonal"":  " + Bool(prop_noDiagonal) + @",
                       ""surface"":  " + Bool(prop_surface) + @",
                       ""articleAn"":  " + Bool(prop_articleAn) + @",
                       ""unused13"":  false,
                       ""unused14"":  false,
                       ""multiMovable"":  " + Bool(prop_multiMovable) + @",
                       ""windAffected"":  " + Bool(prop_windAffected) + @",
                       ""pixelBleed"":  " + Bool(prop_pixelBleed) + @",
                       ""animation"":  " + Bool(prop_animation) + @",
                       ""transparent"":  " + Bool(prop_transparent) + @",
                       ""door"":  " + Bool(prop_door) + @",
                       ""wearable"":  " + Bool(prop_wearable) + @",
                       ""unused22"":  false,
                       ""foliage"":  " + Bool(prop_foliage) + @",
                       ""unused18"":  false,
                       ""noShadow"":  " + Bool(prop_noShadow) + @",
                       ""generic"":  " + Bool(prop_generic) + @",
                       ""stairBack"":  " + Bool(prop_stairBack) + @",
                       ""unused20"":  false,
                       ""alphaBlend"":  " + Bool(prop_alphaBlend) + @",
                       ""bridge"":  " + Bool(prop_bridge) + @",
                       ""unused15"":  false,
                       ""unused30"":  false,
                       ""translucent"":  " + Bool(prop_translucent) + @",
                       ""unused23"":  false,
                       ""damaging"":  " + Bool(prop_damaging) + @",
                       ""noShoot"":  " + Bool(prop_noShoot) + @",
                       ""noHouse"":  " + Bool(prop_noHouse) + @",
                       ""map"":  " + Bool(prop_map) + @"
                   },
    ""type"":  """ + itemType + @""",
    ""description"":  """ + itemDescription + @"""" +
    // Add building piece metadata if applicable
    (isBuildingPiece ? @",
    ""buildingPiece"":  {
                           ""pieceType"":  """ + pieceType.ToString() + @""",
                           ""materialType"":  """ + materialType + @"""" +
        (rotationAngle >= 0 ? @",
                           ""rotationAngle"":  " + rotationAngle : "") +
        (computedAutoScale != Vector3.one ? @",
                           ""autoScale"":  { ""x"": " + computedAutoScale.x.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) +
                           @", ""y"": " + computedAutoScale.y.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) +
                           @", ""z"": " + computedAutoScale.z.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) + " }" : "") + @"
                       }" : "") + @"
}";

        File.WriteAllText(outputPath, json);
        Debug.Log($"[OK] Saved metadata: {outputPath}");
    }

    void UpdateManifest(string sliceItemKey, int sliceItemId, string relativePath)
    {
        if (string.IsNullOrEmpty(manifestPath) || !File.Exists(manifestPath))
        {
            Debug.LogWarning($"Manifest file not found at: {manifestPath}");
            return;
        }

        try
        {
            // Read existing manifest
            string manifestJson = File.ReadAllText(manifestPath);

            // Parse JSON manually (simple approach without JSON library)
            // Find the "items" section
            int itemsStart = manifestJson.IndexOf("\"items\":");
            if (itemsStart == -1)
            {
                Debug.LogError("Could not find 'items' section in manifest");
                return;
            }

            // Find the opening brace after "items":
            int itemsObjectStart = manifestJson.IndexOf('{', itemsStart + 8);
            if (itemsObjectStart == -1)
            {
                Debug.LogError("Malformed manifest - no opening brace for items");
                return;
            }

            // Check if this item already exists in manifest
            string itemPattern = $"\"{sliceItemKey}\":";
            int existingItemIndex = manifestJson.IndexOf(itemPattern, itemsObjectStart);

            if (existingItemIndex != -1)
            {
                Debug.Log($"Item '{sliceItemKey}' already exists in manifest - skipping update");
                return;
            }

            // Build new item entry
            string newEntry = $"    \"{sliceItemKey}\": {{\n" +
                            $"      \"itemId\": {sliceItemId},\n" +
                            $"      \"name\": \"{itemDescription}\",\n" +
                            $"      \"sourcePath\": \"{relativePath}\"\n" +
                            $"    }}";

            // Find where to insert (after the last item, before closing brace)
            // Search backwards from end of file for the items closing brace
            int itemsEnd = manifestJson.LastIndexOf('}');
            int manifestEnd = manifestJson.LastIndexOf('}');

            // The items section ends at the second-to-last closing brace
            if (itemsEnd == manifestEnd)
            {
                // Find previous closing brace
                itemsEnd = manifestJson.LastIndexOf('}', itemsEnd - 1);
            }

            // Check if there's already content in items (look for comma before closing brace)
            string beforeClosing = manifestJson.Substring(itemsObjectStart, itemsEnd - itemsObjectStart).TrimEnd();
            bool hasExistingItems = beforeClosing.Length > 1; // More than just "{"

            // Insert with proper comma handling
            string insertion;
            if (hasExistingItems)
            {
                insertion = ",\n" + newEntry + "\n  ";
            }
            else
            {
                insertion = "\n" + newEntry + "\n  ";
            }

            // Insert before the items closing brace
            string updatedManifest = manifestJson.Insert(itemsEnd, insertion);

            // Write back to file
            File.WriteAllText(manifestPath, updatedManifest);
            Debug.Log($"[OK] Updated manifest with: {sliceItemKey} (ID: {sliceItemId})");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Failed to update manifest: {e.Message}");
        }
    }

    void BatchRenderFromPending()
    {
        // Find the Pending folder
        GameObject archiveRoot = GameObject.Find("StaticItemArchive");
        if (archiveRoot == null)
        {
            EditorUtility.DisplayDialog("Batch Render",
                "No StaticItemArchive found in scene. Create the archive structure first.", "OK");
            return;
        }

        Transform pendingFolder = archiveRoot.transform.Find("Pending");
        if (pendingFolder == null)
        {
            EditorUtility.DisplayDialog("Batch Render",
                "No Pending folder found. Nothing to render.", "OK");
            return;
        }

        // Collect all items to render (direct children only)
        List<GameObject> itemsToRender = new List<GameObject>();
        for (int i = 0; i < pendingFolder.childCount; i++)
        {
            GameObject child = pendingFolder.GetChild(i).gameObject;
            // Only include items that have the config component
            if (child.GetComponent<StaticItemRenderConfig>() != null)
            {
                itemsToRender.Add(child);
            }
        }

        if (itemsToRender.Count == 0)
        {
            EditorUtility.DisplayDialog("Batch Render",
                "No items with StaticItemRenderConfig found in Pending folder.", "OK");
            return;
        }

        // Confirm with user
        if (!EditorUtility.DisplayDialog("Batch Render",
            $"Ready to render {itemsToRender.Count} items from Pending folder.\n\n" +
            "Each item's settings will be loaded from its StaticItemRenderConfig component.\n" +
            "Items with isAnimated=true will be rendered as animated.\n\n" +
            "Continue?", "Render All", "Cancel"))
        {
            return;
        }

        // Setup render scene once
        SetupRenderScene();
        if (renderCamera == null)
        {
            EditorUtility.DisplayDialog("Batch Render Error",
                "Failed to setup render scene. Check console for errors.", "OK");
            return;
        }

        // Store original visibility states
        Dictionary<GameObject, bool> originalActiveStates = new Dictionary<GameObject, bool>();
        foreach (var item in itemsToRender)
        {
            originalActiveStates[item] = item.activeSelf;
            item.SetActive(false);
        }

        int successCount = 0;
        int failCount = 0;
        List<string> failedItems = new List<string>();

        try
        {
            for (int i = 0; i < itemsToRender.Count; i++)
            {
                GameObject item = itemsToRender[i];

                // Show progress
                float progress = (float)i / itemsToRender.Count;
                if (EditorUtility.DisplayCancelableProgressBar(
                    "Batch Rendering",
                    $"Rendering {item.name} ({i + 1}/{itemsToRender.Count})",
                    progress))
                {
                    Debug.LogWarning("[BatchRender] Cancelled by user");
                    break;
                }

                // Enable this item for rendering
                item.SetActive(true);

                // Set as target
                targetObject = item;

                // Load settings from component
                StaticItemRenderConfig config = item.GetComponent<StaticItemRenderConfig>();
                LoadFromComponent(config);

                // Auto-assign ID if needed
                if (autoAssignId)
                {
                    // Reserve contiguous block of IDs based on expected tile count from component
                    int startFrom = testModeIds ? SpriteGeneration.Editor.IdAutoAllocator.TEST_MODE_START : -1;
                    itemId = SpriteGeneration.Editor.IdAutoAllocator.GetNextStaticItemId(expectedTileCount, startFrom);
                    if (itemId < 0)
                    {
                        Debug.LogError($"[BatchRender] Cannot find {expectedTileCount} contiguous IDs for {item.name}");
                        failedItems.Add($"{item.name} (Cannot find {expectedTileCount} contiguous IDs)");
                        failCount++;
                        item.SetActive(false);
                        continue;
                    }
                    Debug.Log($"[BatchRender] Auto-assigned ID: {itemId} (reserved {expectedTileCount} contiguous IDs){(testModeIds ? " [TEST MODE]" : "")}");
                    // Save the assigned ID back to component
                    config.itemId = itemId;
                    EditorUtility.SetDirty(config);
                }

                Debug.Log($"\n[BatchRender] === Processing: {item.name} (ID: {itemId}, Animated: {isAnimated}) ===");

                try
                {
                    // Dispatch to appropriate render method based on settings
                    if (isAnimated)
                    {
                        RenderAnimatedItem();
                    }
                    else if (isBuildingPiece && renderMultipleAngles)
                    {
                        RenderMultipleAngles();
                    }
                    else
                    {
                        RenderSingleItem();
                    }

                    // Move to Rendered archive
                    MoveToRenderedArchive(item);
                    successCount++;
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[BatchRender] Failed to render {item.name}: {e.Message}");
                    failedItems.Add($"{item.name} ({e.Message})");
                    failCount++;
                }

                // Disable item after rendering
                item.SetActive(false);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();

            // Restore original visibility states for any items still in Pending
            foreach (var kvp in originalActiveStates)
            {
                if (kvp.Key != null && kvp.Key.transform.parent == pendingFolder)
                {
                    kvp.Key.SetActive(kvp.Value);
                }
            }
        }

        // Show results
        string message = $"Batch rendering complete.\n\n" +
                         $"Successful: {successCount}\n" +
                         $"Failed: {failCount}";

        if (failedItems.Count > 0)
        {
            message += "\n\nFailed items:\n" + string.Join("\n", failedItems.Take(10));
            if (failedItems.Count > 10)
            {
                message += $"\n... and {failedItems.Count - 10} more";
            }
        }

        EditorUtility.DisplayDialog("Batch Render Complete", message, "OK");
        Debug.Log($"[BatchRender] Complete - Success: {successCount}, Failed: {failCount}");
    }

    void CleanupRenderScene()
    {
        if (renderTexture != null)
        {
            renderTexture.Release();
            renderTexture = null;
        }

        GameObject camObj = GameObject.Find("StaticItemRenderCamera");
        if (camObj != null)
        {
            DestroyImmediate(camObj);
        }

        GameObject lightObj = GameObject.Find("StaticItemRenderLight");
        if (lightObj != null)
        {
            DestroyImmediate(lightObj);
        }

        Debug.Log("[OK] Render scene cleaned up");
    }

    /// <summary>
    /// Generates a CentrED-compatible blueprint XML file from a list of tiles.
    /// The blueprint combines all slices into a single placeable structure.
    /// </summary>
    /// <param name="tiles">List of tiles with their IDs and positions</param>
    /// <param name="blueprintName">Name for the blueprint entry</param>
    void GenerateBlueprintXml(List<BlueprintTileData> tiles, string blueprintName)
    {
        if (tiles == null || tiles.Count == 0)
        {
            Debug.LogWarning("[Blueprint] No tiles to generate blueprint from");
            return;
        }

        // Create Blueprints directory if it doesn't exist
        string blueprintsDir = Path.Combine(projectRoot, "Art", "Source", "Blueprints");
        if (!Directory.Exists(blueprintsDir))
        {
            Directory.CreateDirectory(blueprintsDir);
            Debug.Log($"[Blueprint] Created directory: {blueprintsDir}");
        }

        string blueprintPath = Path.Combine(blueprintsDir, $"{blueprintName}.xml");

        // Build XML using CentrED TilesEntry format
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        sb.AppendLine("<TilesEntry>");
        sb.AppendLine($"  <Entry Name=\"{blueprintName}\">");

        foreach (var tile in tiles)
        {
            // Format: <Item Name="..." X="..." Y="..." Z="..." ID="0x..." Hue="0x0"/>
            sb.AppendLine($"    <Item Name=\"{tile.itemName}\" X=\"{tile.x}\" Y=\"{tile.y}\" Z=\"{tile.z}\" ID=\"0x{tile.itemId:X}\" Hue=\"0x0\"/>");
        }

        sb.AppendLine("  </Entry>");
        sb.AppendLine("</TilesEntry>");

        // Write the file
        File.WriteAllText(blueprintPath, sb.ToString());
        Debug.Log($"[Blueprint] Generated: {blueprintPath} with {tiles.Count} tiles");
    }

    /// <summary>
    /// Calculates tile X/Y offsets based on slice mode and index.
    /// For vertical slicing: each slice is 32px = 1 tile wide in X
    /// For horizontal slicing: each slice is 32px = 1 tile tall in Y
    /// For grid: slice index encodes both X and Y position
    /// </summary>
    (short x, short y) CalculateBlueprintTileOffset(SliceMode mode, int sliceIndex, int gridWidth = 1)
    {
        switch (mode)
        {
            case SliceMode.Vertical:
            case SliceMode.WallHorizontal:
                // Vertical slicing: slices go left to right along X axis
                return ((short)sliceIndex, (short)0);

            case SliceMode.Horizontal:
                // Horizontal slicing: slices go bottom to top along Y axis
                return ((short)0, (short)sliceIndex);

            case SliceMode.Grid:
                // Grid slicing: row-major ordering
                short x = (short)(sliceIndex % gridWidth);
                short y = (short)(sliceIndex / gridWidth);
                return (x, y);

            default:
                return (0, 0);
        }
    }

    void OnDestroy()
    {
        if (renderTexture != null)
        {
            renderTexture.Release();
        }
    }
}
