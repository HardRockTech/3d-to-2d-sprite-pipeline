using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;

/// <summary>
/// Ground Tile Renderer for Arena Teleport
/// Creates a single Unity Terrain with 2 texture layers for UO-style terrain transitions
/// Mimics the Blender TileGridSetup.py + GroundTileGenerator2.0.py workflow
/// </summary>
public class GroundTileRenderer : EditorWindow
{
    // === CONFIGURATION ===
    private const int GRID_ROWS = 3;
    private const int GRID_COLS = 3;
    private const int TERRAIN_SIZE = 30; // Terrain size in world units (30m x 30m = 10m per tile)
    private const int TERRAIN_HEIGHT = 1; // Max terrain height (flat terrain)
    private const int HEIGHTMAP_RESOLUTION = 33; // Minimum for terrain
    private const int ALPHAMAP_RESOLUTION = 512; // Higher resolution for better painting detail
    private const float CAMERA_HEIGHT = 50.0f;
    private const int FINAL_TILE_SIZE = 32; // Final output size (UO tiles are always 32x32)

    // Rendering settings (configurable via UI, mirrors StaticItemRenderer)
    private float targetPixelDensity = 12.8f; // pixels per world unit (12.8 * 10m per-tile = 128px default)
    private int targetChunkSize = 4; // size of each "chunky pixel" in final output (1 = crisp, 4 = 4x4 blocks)

    // Calculated render resolution per tile (ortho covers TERRAIN_SIZE/GRID_ROWS per tile)
    private int CalculatedRenderResolution
    {
        get { return Mathf.RoundToInt((float)TERRAIN_SIZE / GRID_ROWS * targetPixelDensity); }
    }

    // Lighting settings
    private float lightRotationX = 45f;
    private float lightRotationY = 45f;
    private float lightRotationZ = 0f;
    private bool useUnlitRendering = true;
    private float unlitAmbientIntensity = 1.0f;

    // === PATHS ===
    private string outputBasePath = GetDefaultOutputPath();
    private string manifestPath = GetDefaultManifestPath();

    private static string GetDefaultOutputPath()
    {
        // Get the project root by searching upward for Arena root markers
        string assetsPath = Application.dataPath;
        Debug.Log($"[Path Calculation] Assets path: {assetsPath}");

        // Search upward from Assets directory to find the Arena root
        string arenaRoot = FindArenaRoot(assetsPath);
        Debug.Log($"[Path Calculation] Arena root: {arenaRoot}");

        string outputPath = Path.Combine(arenaRoot, "Art", "Source", "Terrain").Replace("\\", "/");
        Debug.Log($"[Path Calculation] Final output path: {outputPath}");

        return outputPath;
    }

    private static string FindArenaRoot(string startPath)
    {
        DirectoryInfo current = new DirectoryInfo(startPath);

        // Search upward for directory named "Arena" that contains expected subdirectories
        while (current != null)
        {
            Debug.Log($"[FindArenaRoot] Checking: {current.FullName}");

            // Check if this is the Arena root by looking for marker directories/files
            if (current.Name == "Arena")
            {
                // Verify it has the expected structure
                string artPath = Path.Combine(current.FullName, "Art");
                string sourcePathCheck = Path.Combine(artPath, "Source");

                if (Directory.Exists(artPath) && Directory.Exists(sourcePathCheck))
                {
                    Debug.Log($"[FindArenaRoot] Found Arena root at: {current.FullName}");
                    return current.FullName;
                }
            }

            current = current.Parent;
        }

        // Fallback: assume we're 3 levels deep from Arena (Assets -> Sprite Generation -> Art -> Arena)
        Debug.LogWarning("[FindArenaRoot] Could not find Arena root by markers, using fallback calculation");
        DirectoryInfo fallback = new DirectoryInfo(startPath);
        fallback = fallback.Parent?.Parent?.Parent; // Assets -> Sprite Generation -> Art -> Arena
        return fallback?.FullName ?? startPath;
    }

    private static string GetDefaultManifestPath()
    {
        string assetsPath = Application.dataPath;
        string arenaRoot = FindArenaRoot(assetsPath);
        return Path.Combine(arenaRoot, "Art", "Source", "_Registry", "MANIFEST.json").Replace("\\", "/");
    }

    // === MODE TOGGLE ===
    private enum TileMode { Terrain, Mesh }
    private TileMode currentMode = TileMode.Terrain;

    // === OUTPUT ASSET TYPE (Terrain vs Item) ===
    private enum OutputAssetType { Terrain, Item }
    private OutputAssetType outputAssetType = OutputAssetType.Terrain;

    /// <summary>
    /// Gets the output subfolder name based on asset type (Terrain or Items)
    /// </summary>
    private string GetOutputSubfolder()
    {
        return outputAssetType == OutputAssetType.Terrain ? "Terrain" : "Items";
    }

    /// <summary>
    /// Gets the folder prefix for asset directories (tile_ for terrain, item_ for items)
    /// </summary>
    private string GetAssetFolderPrefix()
    {
        return outputAssetType == OutputAssetType.Terrain ? "tile_" : "item_";
    }

    /// <summary>
    /// Updates the output path based on the current asset type selection
    /// </summary>
    private void UpdateOutputPathForAssetType()
    {
        string assetsPath = Application.dataPath;
        string arenaRoot = FindArenaRoot(assetsPath);
        outputBasePath = Path.Combine(arenaRoot, "Art", "Source", GetOutputSubfolder()).Replace("\\", "/");
    }

    /// <summary>
    /// Gets the next available ID based on the current output asset type
    /// </summary>
    /// <param name="reserveCount">Number of consecutive IDs to reserve</param>
    /// <param name="useTestMode">If true, use test range (70000+ for terrain, 170000+ for static items)</param>
    private int GetNextAvailableId(int reserveCount = 1, bool useTestMode = false)
    {
        if (outputAssetType == OutputAssetType.Terrain)
        {
            int startFrom = useTestMode ? SpriteGeneration.Editor.IdAutoAllocator.TERRAIN_TEST_MODE_START : -1;
            return SpriteGeneration.Editor.IdAutoAllocator.GetNextTerrainTileId(reserveCount, startFrom);
        }
        else
        {
            int startFrom = useTestMode ? SpriteGeneration.Editor.IdAutoAllocator.TEST_MODE_START : -1;
            return SpriteGeneration.Editor.IdAutoAllocator.GetNextStaticItemId(reserveCount, startFrom);
        }
    }

    /// <summary>
    /// Validates an ID based on the current output asset type
    /// </summary>
    private (bool isValid, string warning) ValidateId(int id, int reserveCount = 1)
    {
        return outputAssetType == OutputAssetType.Terrain
            ? SpriteGeneration.Editor.IdAutoAllocator.ValidateTerrainTileId(id, reserveCount)
            : SpriteGeneration.Editor.IdAutoAllocator.ValidateStaticItemId(id, reserveCount);
    }

    /// <summary>
    /// Gets the valid ID range start based on the current output asset type
    /// </summary>
    private int GetIdRangeStart()
    {
        return outputAssetType == OutputAssetType.Terrain
            ? SpriteGeneration.Editor.IdAutoAllocator.TERRAIN_START
            : SpriteGeneration.Editor.IdAutoAllocator.STATIC_ITEM_START;
    }

    /// <summary>
    /// Gets the valid ID range end based on the current output asset type
    /// </summary>
    private int GetIdRangeEnd()
    {
        return outputAssetType == OutputAssetType.Terrain
            ? SpriteGeneration.Editor.IdAutoAllocator.TERRAIN_END
            : SpriteGeneration.Editor.IdAutoAllocator.STATIC_ITEM_END;
    }

    // === MESH MODE FIELDS ===
    private GameObject meshTileParent;  // Parent object containing all floor meshes
    private enum MeshOutputSize { Single32x32, Grid64x64_2x2, Grid96x96_3x3 }
    private MeshOutputSize meshOutputSize = MeshOutputSize.Single32x32;
    private const int MESH_RENDER_RESOLUTION = 256; // Higher res for mesh rendering before downscale
    private bool generateMeshRotations = true; // Generate 4 rotations (0°, 90°, 180°, 270°) per tile

    // === UI FIELDS ===
    private Texture2D baseTexture;      // Bottom layer (shows through) - e.g., dirt
    private Texture2D topTexture;       // Top layer (paintable) - e.g., grass
    private Texture2D baseNormalMap;    // Optional normal map for base
    private Texture2D topNormalMap;     // Optional normal map for top
    private Color baseTint = Color.white;  // Tint color for base texture (use darker to darken)
    private Color topTint = Color.white;   // Tint color for top texture

    private string tileKey = "Grass_Meadow_01";
    private int baseTileId = 0;
    private string tileType = "Terrain";
    private string tileDescription = "";
    private bool generateRotations = true; // Generate 4 rotations per tile

    // Auto ID assignment
    private bool autoAssignId = true;

    // ID Reservation settings
    private int expectedTileCount = 1;
    private bool autoCalculateTileCount = true;
    private bool testModeIds = false; // Use test range (70000+ for terrain, 170000+ for static items)

    // === TILEDATA CONFIGURATION ===
    private bool showTiledataConfig = false;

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
    private bool flag_Surface = true;
    private bool flag_Bridge = false;
    private bool flag_Generic = false;
    private bool flag_Window = false;
    private bool flag_NoShoot = false;
    private bool flag_ArticleA = false;
    private bool flag_ArticleAn = false;
    private bool flag_Internal = false;
    private bool flag_Foliage = false;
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
    private bool flag_NoShadow = true;
    private bool flag_PixelBleed = false;
    private bool flag_PlayAnimOnce = false;
    private bool flag_MultiMovable = false;

    // All properties (from actual tiledata files)
    private bool prop_surface = true;
    private bool prop_foliage = false;
    private bool prop_noShadow = true;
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
    private bool prop_hoverOver = false;
    private bool prop_partialHue = false;
    private bool prop_weapon = false;
    private bool prop_background = false;
    private bool prop_noHouse = false;
    private bool prop_unknown1 = false;

    // === RENDERING COMPONENTS ===
    private Camera renderCamera;
    private Light renderLight;
    private RenderTexture renderTexture;

    // Normal and height map generation (always-on)

    // === TERRAIN OBJECTS ===
    private GameObject terrainObject;
    private Terrain terrain;
    private TerrainData terrainData;
    private GameObject gridOverlay;

    // === UI STATE ===
    private Vector2 scrollPosition;

    // === BRUSH METADATA (for landbrush.json generation) ===
    private bool isInvertedRender = false;
    private string originalBaseBrushName = "";
    private string originalTopBrushName = "";

    [MenuItem("Arena Teleport/Ground Tile Renderer")]
    public static void ShowWindow()
    {
        GetWindow<GroundTileRenderer>("Ground Tile Renderer");
    }

    void OnGUI()
    {
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        GUILayout.Label("Ground Tile Renderer - UO Style", EditorStyles.boldLabel);
        GUILayout.Label("Dual-layer texture blending for terrain transitions", EditorStyles.miniLabel);
        GUILayout.Space(10);

        // === PATHS ===
        GUILayout.Label("Paths", EditorStyles.boldLabel);

        // Output Asset Type toggle
        EditorGUI.BeginChangeCheck();
        outputAssetType = (OutputAssetType)EditorGUILayout.EnumPopup("Output As:", outputAssetType);
        if (EditorGUI.EndChangeCheck())
        {
            UpdateOutputPathForAssetType();
        }
        EditorGUILayout.HelpBox(outputAssetType == OutputAssetType.Terrain
            ? "Terrain: Outputs to Art/Source/Terrain with tile_ prefix (for ground tiles)"
            : "Item: Outputs to Art/Source/Items with item_ prefix (for static items)",
            MessageType.None);

        outputBasePath = EditorGUILayout.TextField("Output Path:", outputBasePath);
        manifestPath = EditorGUILayout.TextField("Manifest Path:", manifestPath);
        GUILayout.Space(10);

        // === MODE TOGGLE ===
        GUILayout.Label("Tile Generation Mode", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        currentMode = (TileMode)EditorGUILayout.EnumPopup("Mode:", currentMode);
        if (EditorGUI.EndChangeCheck())
        {
            // Mode changed - could reset state here if needed
        }
        EditorGUILayout.HelpBox(currentMode == TileMode.Terrain
            ? "Terrain Mode: Paint texture transitions on a Unity terrain for outdoor ground tiles."
            : "Mesh Mode: Render floor meshes (dungeon floors, tiles, etc.) as ground tiles.",
            MessageType.Info);
        GUILayout.Space(10);

        // === MODE-SPECIFIC UI ===
        if (currentMode == TileMode.Mesh)
        {
            DrawMeshModeUI();
        }
        else
        {
            DrawTerrainModeUI();
        }

        EditorGUILayout.EndScrollView();
    }

    /// <summary>
    /// Draws the UI for Mesh mode (floor tile generation from 3D meshes)
    /// </summary>
    void DrawMeshModeUI()
    {
        // === MESH PARENT ===
        GUILayout.Label("Mesh Source", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Assign a parent GameObject containing floor meshes.\nEach child mesh will be rendered as a separate tile set.", MessageType.Info);
        meshTileParent = (GameObject)EditorGUILayout.ObjectField("Mesh Tile Parent:", meshTileParent, typeof(GameObject), true);

        if (meshTileParent != null)
        {
            int childCount = meshTileParent.transform.childCount;
            EditorGUILayout.LabelField("", $"Found {childCount} child object(s)", EditorStyles.miniLabel);
        }
        GUILayout.Space(10);

        // === OUTPUT SIZE ===
        GUILayout.Label("Output Size", EditorStyles.boldLabel);
        meshOutputSize = (MeshOutputSize)EditorGUILayout.EnumPopup("Size:", meshOutputSize);

        string sizeInfo = meshOutputSize switch
        {
            MeshOutputSize.Single32x32 => "Single 32x32 tile per mesh",
            MeshOutputSize.Grid64x64_2x2 => "64x64 render, cut into 4 tiles (2x2 grid of 32x32)",
            MeshOutputSize.Grid96x96_3x3 => "96x96 render, cut into 9 tiles (3x3 grid of 32x32)",
            _ => ""
        };
        EditorGUILayout.LabelField("", sizeInfo, EditorStyles.miniLabel);
        GUILayout.Space(10);

        // === TILE INFO ===
        GUILayout.Label("Tile Information", EditorStyles.boldLabel);

        // Base Tile ID with auto-assign option
        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginDisabledGroup(autoAssignId);
        baseTileId = EditorGUILayout.IntField("Base Tile ID:", baseTileId);
        EditorGUI.EndDisabledGroup();
        autoAssignId = EditorGUILayout.ToggleLeft("Auto", autoAssignId, GUILayout.Width(50));
        EditorGUILayout.EndHorizontal();

        // Show valid range info based on output asset type
        EditorGUILayout.LabelField("", $"Valid range: {GetIdRangeStart():N0} - {GetIdRangeEnd():N0}", EditorStyles.miniLabel);

        tileType = EditorGUILayout.TextField("Tile Type:", tileType);
        GUILayout.Space(10);

        // === ID RESERVATION ===
        GUILayout.Label("ID Reservation", EditorStyles.boldLabel);

        // Test mode toggle
        string testRange = outputAssetType == OutputAssetType.Terrain ? "70000+" : "170000+";
        testModeIds = EditorGUILayout.Toggle($"Test Mode ({testRange}):", testModeIds);
        if (testModeIds)
        {
            EditorGUILayout.HelpBox($"Test mode enabled - IDs will be allocated from {testRange} range.", MessageType.Warning);
        }

        // Calculate suggested count based on batch rendering: children × tiles per mesh × rotations
        int meshChildCount = (meshTileParent != null) ? meshTileParent.transform.childCount : 0;
        int baseTilesPerMeshForCalc = meshOutputSize switch
        {
            MeshOutputSize.Single32x32 => 1,
            MeshOutputSize.Grid64x64_2x2 => 4,
            MeshOutputSize.Grid96x96_3x3 => 9,
            _ => 1
        };
        int suggestedCount = meshChildCount * baseTilesPerMeshForCalc * (generateMeshRotations ? 4 : 1);
        suggestedCount = Mathf.Max(1, suggestedCount);

        // Auto-calculate toggle
        autoCalculateTileCount = EditorGUILayout.Toggle("Auto-Calculate:", autoCalculateTileCount);

        if (autoCalculateTileCount)
        {
            expectedTileCount = suggestedCount;
            GUI.enabled = false;
            EditorGUILayout.IntField("Expected Tile Count:", expectedTileCount);
            GUI.enabled = true;
        }
        else
        {
            expectedTileCount = EditorGUILayout.IntField("Expected Tile Count:", expectedTileCount);
            if (expectedTileCount < 1) expectedTileCount = 1;
            EditorGUILayout.LabelField($"(Suggested: ~{suggestedCount})", EditorStyles.miniLabel);
        }

        EditorGUILayout.HelpBox(
            $"Reserves {expectedTileCount} contiguous IDs to prevent conflicts with gaps.\n" +
            "Unused IDs won't be marked as used.",
            MessageType.Info);
        GUILayout.Space(10);

        // === TILEDATA CONFIG (reuse existing) ===
        showTiledataConfig = EditorGUILayout.Foldout(showTiledataConfig, "Tiledata Flags & Properties Configuration", true, EditorStyles.foldoutHeader);
        if (showTiledataConfig)
        {
            DrawTiledataConfigUI();
        }
        GUILayout.Space(10);

        // === RENDER SETTINGS ===
        GUILayout.Label("Render Settings", EditorStyles.boldLabel);

        DrawPixelationUI();

        GUILayout.Space(5);
        DrawLightingUI();

        GUILayout.Space(5);
        generateMeshRotations = EditorGUILayout.Toggle("Generate Rotations (4x)", generateMeshRotations);

        int baseTilesPerMesh = meshOutputSize switch
        {
            MeshOutputSize.Single32x32 => 1,
            MeshOutputSize.Grid64x64_2x2 => 4,
            MeshOutputSize.Grid96x96_3x3 => 9,
            _ => 1
        };
        int tilesPerMesh = baseTilesPerMesh * (generateMeshRotations ? 4 : 1);

        if (generateMeshRotations)
        {
            EditorGUILayout.HelpBox($"Output: {baseTilesPerMesh} tile(s) × 4 rotations = {tilesPerMesh} tiles per mesh\nIDs per mesh: {baseTileId} - {baseTileId + tilesPerMesh - 1}", MessageType.None);
        }
        else
        {
            EditorGUILayout.HelpBox($"Output: {tilesPerMesh} tile(s) per mesh at 32x32 each", MessageType.None);
        }
        GUILayout.Space(10);

        // === BUTTONS ===
        GUI.enabled = meshTileParent != null && meshTileParent.transform.childCount > 0;
        if (GUILayout.Button("Render All Mesh Tiles", GUILayout.Height(35)))
        {
            // Auto-assign ID if enabled
            if (autoAssignId)
            {
                baseTileId = GetNextAvailableId(expectedTileCount, testModeIds);
                if (baseTileId < 0)
                {
                    string assetTypeName = outputAssetType == OutputAssetType.Terrain ? "terrain tile" : "static item";
                    EditorUtility.DisplayDialog("ID Allocation Failed",
                        $"Cannot find {expectedTileCount} contiguous IDs in the {assetTypeName} range.\n" +
                        "Free up IDs, reduce expected tile count, or manually assign.", "OK");
                    return;
                }
                Debug.Log($"[GroundTileRenderer] Auto-assigned ID: {baseTileId} (reserved {expectedTileCount} contiguous IDs){(testModeIds ? " [TEST MODE]" : "")}");
            }
            RenderAllMeshTiles();
        }
        GUI.enabled = true;

        if (meshTileParent == null)
        {
            EditorGUILayout.HelpBox("Assign a Mesh Tile Parent to enable rendering.", MessageType.Warning);
        }
        else if (meshTileParent.transform.childCount == 0)
        {
            EditorGUILayout.HelpBox("The Mesh Tile Parent has no children. Add floor mesh objects as children.", MessageType.Warning);
        }
    }

    /// <summary>
    /// Draws the pixelation/density configuration UI (shared between modes, mirrors StaticItemRenderer)
    /// </summary>
    void DrawPixelationUI()
    {
        EditorGUILayout.HelpBox(
            "Pixel Density: Controls render detail (higher = more pixels per world unit)\n" +
            "Chunk Size: Controls 'chunkiness' independently (1 = crisp, 4 = blocky 4x4 pixels, etc.)\n" +
            "These work together: high density + high chunk size = detailed but chunky look",
            MessageType.Info
        );

        targetPixelDensity = EditorGUILayout.Slider("Pixel Density (detail):", targetPixelDensity, 5f, 50f);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Calculated Resolution:", EditorStyles.boldLabel, GUILayout.Width(150));
        EditorGUILayout.LabelField($"{CalculatedRenderResolution} x {CalculatedRenderResolution} px", GUILayout.Width(120));
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(5);
        targetChunkSize = EditorGUILayout.IntSlider("Chunk Size (chunkiness):", targetChunkSize, 1, 8);
        GUILayout.Label($"Render: {CalculatedRenderResolution}x{CalculatedRenderResolution}, {targetChunkSize}x chunk, final {FINAL_TILE_SIZE}x{FINAL_TILE_SIZE}", EditorStyles.miniLabel);
    }

    /// <summary>
    /// Draws the lighting configuration UI (shared between modes, mirrors StaticItemRenderer)
    /// </summary>
    void DrawLightingUI()
    {
        GUILayout.Label("Lighting (Flat Ambient)", EditorStyles.boldLabel);
        unlitAmbientIntensity = EditorGUILayout.Slider("Ambient Brightness:", unlitAmbientIntensity, 0f, 2f);
    }

    /// <summary>
    /// Draws the tiledata configuration UI (shared between modes)
    /// </summary>
    void DrawTiledataConfigUI()
    {
        EditorGUILayout.HelpBox("Configure flags and properties for JSON export.\nBased on complete Legacy UO TileData flag definitions.", MessageType.Info);

        GUILayout.Space(5);
        GUILayout.Label("Core Flags (Bits 0-31 - Original UO)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Terrain tiles typically use: Surface, ArtUsed, NoShadow", MessageType.None);

        // Row 1: Core terrain flags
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
        EditorGUILayout.HelpBox("Terrain tiles typically use: surface=true, artUsed=true, noShadow=true", MessageType.None);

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

        GUILayout.Space(5);
        if (GUILayout.Button("Reset to Terrain Defaults"))
        {
            ResetToTerrainDefaults();
        }
    }

    /// <summary>
    /// Draws the UI for Terrain mode (original functionality)
    /// </summary>
    void DrawTerrainModeUI()
    {
        // === TEXTURES ===
        GUILayout.Label("Textures (Drag & Drop)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Base Texture = Bottom layer (shows through, e.g., dirt)\n" +
                                "Top Texture = Top layer (paint away to reveal base, e.g., grass)",
                                MessageType.Info);

        EditorGUI.BeginChangeCheck();
        baseTexture = (Texture2D)EditorGUILayout.ObjectField("Base Texture (Bottom):", baseTexture, typeof(Texture2D), false);
        topTexture = (Texture2D)EditorGUILayout.ObjectField("Top Texture (Top):", topTexture, typeof(Texture2D), false);
        if (EditorGUI.EndChangeCheck())
        {
            // Auto-generate tileKey and description from texture names
            AutoGenerateTileInfo();
        }

        GUILayout.Space(5);
        GUILayout.Label("Normal Maps (Optional)", EditorStyles.miniLabel);
        baseNormalMap = (Texture2D)EditorGUILayout.ObjectField("Base Normal Map:", baseNormalMap, typeof(Texture2D), false);
        topNormalMap = (Texture2D)EditorGUILayout.ObjectField("Top Normal Map:", topNormalMap, typeof(Texture2D), false);

        GUILayout.Space(5);
        GUILayout.Label("Texture Tints (Optional)", EditorStyles.miniLabel);
        EditorGUILayout.HelpBox("Use darker colors to darken textures. White = no change.", MessageType.None);
        EditorGUI.BeginChangeCheck();
        baseTint = EditorGUILayout.ColorField("Base Tint:", baseTint);
        topTint = EditorGUILayout.ColorField("Top Tint:", topTint);
        if (EditorGUI.EndChangeCheck())
        {
            ApplyTintsToTerrain();
        }
        GUILayout.Space(10);

        // === TILE INFO ===
        GUILayout.Label("Tile Information", EditorStyles.boldLabel);

        // Show auto-generated values as disabled fields
        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.TextField("Tile Key (auto):", tileKey);
        EditorGUILayout.TextField("Description (auto):", tileDescription);
        EditorGUI.EndDisabledGroup();

        // Base Tile ID with auto-assign option
        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginDisabledGroup(autoAssignId);
        baseTileId = EditorGUILayout.IntField("Base Tile ID:", baseTileId);
        EditorGUI.EndDisabledGroup();
        autoAssignId = EditorGUILayout.ToggleLeft("Auto", autoAssignId, GUILayout.Width(50));
        EditorGUILayout.EndHorizontal();

        // Show valid range info based on output asset type
        EditorGUILayout.LabelField("", $"Valid range: {GetIdRangeStart():N0} - {GetIdRangeEnd():N0}", EditorStyles.miniLabel);

        // Validate ID and show warning if needed
        if (!autoAssignId)
        {
            var (isValid, warning) = ValidateId(baseTileId);
            if (!isValid && !string.IsNullOrEmpty(warning))
            {
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
            }
        }

        tileType = EditorGUILayout.TextField("Tile Type:", tileType);

        GUILayout.Space(5);
        generateRotations = EditorGUILayout.Toggle("Generate Rotations (4x)", generateRotations);

        if (generateRotations)
        {
            EditorGUILayout.HelpBox($"Will generate 36 tiles (9 tiles × 4 rotations)\nIDs: {baseTileId} - {baseTileId + 35}", MessageType.None);
        }
        else
        {
            EditorGUILayout.HelpBox($"Will generate 9 tiles with IDs: {baseTileId} - {baseTileId + 8}", MessageType.None);
        }
        GUILayout.Space(10);

        // === ID RESERVATION ===
        GUILayout.Label("ID Reservation", EditorStyles.boldLabel);

        // Test mode toggle
        string testRangeTerrain = outputAssetType == OutputAssetType.Terrain ? "70000+" : "170000+";
        testModeIds = EditorGUILayout.Toggle($"Test Mode ({testRangeTerrain}):", testModeIds);
        if (testModeIds)
        {
            EditorGUILayout.HelpBox($"Test mode enabled - IDs will be allocated from {testRangeTerrain} range.", MessageType.Warning);
        }

        // Calculate suggested count based on terrain settings (9 tiles × 4 rotations if enabled)
        int suggestedCountTerrain = 9 * (generateRotations ? 4 : 1);
        suggestedCountTerrain = Mathf.Max(1, suggestedCountTerrain);

        // Auto-calculate toggle
        autoCalculateTileCount = EditorGUILayout.Toggle("Auto-Calculate:", autoCalculateTileCount);

        if (autoCalculateTileCount)
        {
            expectedTileCount = suggestedCountTerrain;
            GUI.enabled = false;
            EditorGUILayout.IntField("Expected Tile Count:", expectedTileCount);
            GUI.enabled = true;
        }
        else
        {
            expectedTileCount = EditorGUILayout.IntField("Expected Tile Count:", expectedTileCount);
            if (expectedTileCount < 1) expectedTileCount = 1;
            EditorGUILayout.LabelField($"(Suggested: ~{suggestedCountTerrain})", EditorStyles.miniLabel);
        }

        EditorGUILayout.HelpBox(
            $"Reserves {expectedTileCount} contiguous IDs to prevent conflicts with gaps.\n" +
            "Unused IDs won't be marked as used.",
            MessageType.Info);
        GUILayout.Space(10);

        // === TILEDATA CONFIGURATION ===
        showTiledataConfig = EditorGUILayout.Foldout(showTiledataConfig, "Tiledata Flags & Properties Configuration", true, EditorStyles.foldoutHeader);
        if (showTiledataConfig)
        {
            DrawTiledataConfigUI();
        }
        GUILayout.Space(10);

        // === RENDER SETTINGS ===
        GUILayout.Label("Render Settings", EditorStyles.boldLabel);
        GUILayout.Label($"Grid: {GRID_ROWS}x{GRID_COLS} tiles", EditorStyles.miniLabel);

        DrawPixelationUI();

        GUILayout.Space(5);
        DrawLightingUI();
        GUILayout.Space(10);

        // === BUTTONS ===
        GUI.enabled = baseTexture != null && topTexture != null;
        if (GUILayout.Button("1. Setup Tile Grid Scene", GUILayout.Height(35)))
        {
            SetupTileGrid();
        }
        GUI.enabled = true;

        GUILayout.Space(5);

        // Connect to existing terrain
        if (GUILayout.Button("Connect to Existing 'GroundTileTerrain'", GUILayout.Height(30)))
        {
            ConnectToExistingTerrain();
        }

        GUILayout.Space(10);

        // Texture swapping (without resetting painted data)
        GUI.enabled = terrainObject != null && terrain != null && (baseTexture != null || topTexture != null);
        if (GUILayout.Button("Update Textures (Keep Painting)", GUILayout.Height(30)))
        {
            UpdateTerrainTextures();
            ApplyTintsToTerrain(); // Apply texture-based tinting with current tint values
        }
        GUI.enabled = true;

        EditorGUILayout.HelpBox("After setup:\n" +
                                "1. Select the 'GroundTileTerrain' in the scene\n" +
                                "2. Open terrain tools (right side toolbar)\n" +
                                "3. Use 'Paint Texture' tool to paint transitions\n" +
                                "4. Layer 0 = Base (dirt), Layer 1 = Top (grass)\n" +
                                "5. Paint the 8 outer regions with transitions\n" +
                                "6. Leave center region pure\n" +
                                "7. Use 'Update Textures' to swap textures without losing painting",
                                MessageType.Info);

        GUILayout.Space(10);

        GUI.enabled = terrainObject != null;
        if (GUILayout.Button("2. Render & Export Tiles", GUILayout.Height(35)))
        {
            // Auto-assign ID if enabled
            if (autoAssignId)
            {
                baseTileId = GetNextAvailableId(expectedTileCount, testModeIds);
                if (baseTileId < 0)
                {
                    string assetTypeName = outputAssetType == OutputAssetType.Terrain ? "terrain tile" : "static item";
                    EditorUtility.DisplayDialog("ID Allocation Failed",
                        $"Cannot find {expectedTileCount} contiguous IDs in the {assetTypeName} range.\n" +
                        "Free up IDs, reduce expected tile count, or manually assign.", "OK");
                    return;
                }
                Debug.Log($"[GroundTileRenderer] Auto-assigned ID: {baseTileId} (reserved {expectedTileCount} contiguous IDs){(testModeIds ? " [TEST MODE]" : "")}");
            }
            ApplyTintsToTerrain(); // Ensure texture-based tinting is applied
            RenderAndExportTiles();
        }

        GUILayout.Space(5);

        if (GUILayout.Button("2b. Render & Export Both (Normal + Inverted)", GUILayout.Height(35)))
        {
            // Auto-assign ID if enabled
            if (autoAssignId)
            {
                baseTileId = GetNextAvailableId(expectedTileCount, testModeIds);
                if (baseTileId < 0)
                {
                    string assetTypeName = outputAssetType == OutputAssetType.Terrain ? "terrain tile" : "static item";
                    EditorUtility.DisplayDialog("ID Allocation Failed",
                        $"Cannot find {expectedTileCount} contiguous IDs in the {assetTypeName} range.\n" +
                        "Free up IDs, reduce expected tile count, or manually assign.", "OK");
                    return;
                }
                Debug.Log($"[GroundTileRenderer] Auto-assigned ID: {baseTileId} (reserved {expectedTileCount} contiguous IDs){(testModeIds ? " [TEST MODE]" : "")}");
            }
            RenderAndExportBothVersions();
        }
        GUI.enabled = true;

        GUILayout.Space(10);

        if (GUILayout.Button("Cleanup Terrain Scene", GUILayout.Height(30)))
        {
            CleanupTerrain();
        }
    }

    /// <summary>
    /// Connects to an existing GroundTileTerrain in the scene (for archived terrains)
    /// </summary>
    void ConnectToExistingTerrain()
    {
        Debug.Log("=== Connecting to Existing Terrain ===");

        // Find existing terrain by name
        terrainObject = GameObject.Find("GroundTileTerrain");

        if (terrainObject == null)
        {
            Debug.LogError("No GameObject named 'GroundTileTerrain' found in scene!");
            Debug.LogError("Please rename your terrain to 'GroundTileTerrain' first.");
            return;
        }

        terrain = terrainObject.GetComponent<Terrain>();
        if (terrain == null)
        {
            Debug.LogError("GameObject 'GroundTileTerrain' does not have a Terrain component!");
            terrainObject = null;
            return;
        }

        terrainData = terrain.terrainData;
        if (terrainData == null)
        {
            Debug.LogError("Terrain has no TerrainData!");
            terrainObject = null;
            terrain = null;
            return;
        }

        Debug.Log($"✓ Connected to terrain: {terrainObject.name}");
        Debug.Log($"  Position: {terrainObject.transform.position}");
        Debug.Log($"  Size: {terrainData.size}");
        Debug.Log($"  Layers: {terrainData.terrainLayers?.Length ?? 0}");

        // Validate and fix terrain layers if needed
        ValidateAndFixTerrainLayers();

        // Find or create grid overlay
        gridOverlay = GameObject.Find("GridOverlay");
        if (gridOverlay == null)
        {
            Debug.Log("  No GridOverlay found, creating new one...");
            CreateGridOverlay();
        }
        else
        {
            Debug.Log($"✓ Found existing GridOverlay");
            // Ensure it's on layer 31
            SetLayerRecursively(gridOverlay, 31);
        }

        // Setup render scene (camera, lighting)
        SetupRenderScene();

        Debug.Log("=== Connection Complete ===");
        Debug.Log("You can now use 'Update Textures' or 'Render & Export Tiles'");
    }

    /// <summary>
    /// Validates terrain layers and recreates any that are null (can happen when connecting to archived terrain with missing layer assets)
    /// </summary>
    void ValidateAndFixTerrainLayers()
    {
        if (terrainData == null) return;

        TerrainLayer[] layers = terrainData.terrainLayers;

        // Check if we need to create the layers array
        if (layers == null || layers.Length < 2)
        {
            Debug.LogWarning("Terrain is missing layer array - creating 2 layers...");
            layers = new TerrainLayer[2];
        }

        bool needsUpdate = false;

        // Check and fix layer 0 (base layer)
        if (layers[0] == null)
        {
            Debug.LogWarning("Base layer (layer 0) is null - recreating...");
            layers[0] = CreateTerrainLayer(baseTexture, baseNormalMap, "BaseLayer", baseTint);
            needsUpdate = true;
        }

        // Check and fix layer 1 (top layer)
        if (layers[1] == null)
        {
            Debug.LogWarning("Top layer (layer 1) is null - recreating...");
            layers[1] = CreateTerrainLayer(topTexture, topNormalMap, "TopLayer", topTint);
            needsUpdate = true;
        }

        if (needsUpdate)
        {
            terrainData.terrainLayers = layers;
            Debug.Log("✓ Terrain layers validated and fixed");
        }
        else
        {
            Debug.Log("✓ Terrain layers are valid");
        }
    }

    /// <summary>
    /// Creates a single terrain with 2 texture layers for painting
    /// </summary>
    void SetupTileGrid()
    {
        Debug.Log("=== Setting up Ground Tile Terrain ===");

        // Clean up existing terrain if any
        CleanupTerrain();

        // Create terrain data
        terrainData = new TerrainData();
        terrainData.heightmapResolution = HEIGHTMAP_RESOLUTION;
        terrainData.alphamapResolution = ALPHAMAP_RESOLUTION;
        terrainData.size = new Vector3(TERRAIN_SIZE, TERRAIN_HEIGHT, TERRAIN_SIZE);

        // Create terrain layers (textures)
        TerrainLayer baseLayer = CreateTerrainLayer(baseTexture, baseNormalMap, "BaseLayer", baseTint);
        TerrainLayer topLayer = CreateTerrainLayer(topTexture, topNormalMap, "TopLayer", topTint);

        terrainData.terrainLayers = new TerrainLayer[] { baseLayer, topLayer };

        // Initialize alphamap to show only base layer (layer 0)
        InitializeAlphamap();

        Debug.Log("✓ Created terrain with 2 texture layers");

        // Create terrain GameObject
        terrainObject = Terrain.CreateTerrainGameObject(terrainData);
        terrainObject.name = "GroundTileTerrain";

        // Center the terrain at origin
        terrainObject.transform.position = new Vector3(-TERRAIN_SIZE / 2f, 0, -TERRAIN_SIZE / 2f);

        terrain = terrainObject.GetComponent<Terrain>();

        // Create and assign material for terrain
        Material terrainMat = CreateTerrainMaterial();
        terrain.materialTemplate = terrainMat;

        Debug.Log($"✓ Terrain positioned at {terrainObject.transform.position}");

        // Setup camera and lighting
        SetupRenderScene();

        // Create grid overlay
        CreateGridOverlay();

        Debug.Log("=== Terrain Setup Complete ===");
        Debug.Log("\nNext Steps:");
        Debug.Log("1. Select 'GroundTileTerrain' in the hierarchy");
        Debug.Log("2. Use Unity's terrain painting tools to paint transitions");
        Debug.Log("3. Layer 0 (base) is visible by default, paint Layer 1 (top) on top");
        Debug.Log("4. Green grid lines show tile boundaries (won't be rendered)");
        Debug.Log("5. When ready, click 'Render & Export Tiles'");
    }

    /// <summary>
    /// Resets all flags and properties to typical terrain defaults
    /// </summary>
    void ResetToTerrainDefaults()
    {
        Debug.Log("Resetting to terrain defaults...");

        // Core Flags - Terrain defaults
        flag_Background = false;
        flag_Weapon = false;
        flag_Transparent = false;
        flag_Translucent = false;
        flag_Wall = false;
        flag_Damaging = false;
        flag_Impassable = false;
        flag_Wet = false;
        flag_Unknown1 = false;
        flag_Surface = true; // TERRAIN DEFAULT
        flag_Bridge = false;
        flag_Generic = false;
        flag_Window = false;
        flag_NoShoot = false;
        flag_ArticleA = false;
        flag_ArticleAn = false;
        flag_Internal = false;
        flag_Foliage = false;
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

        // Extended Flags - Terrain defaults
        flag_AlphaBlend = false;
        flag_UseNewArt = false;
        flag_ArtUsed = true; // TERRAIN DEFAULT
        flag_WindAffected = false;
        flag_NoShadow = true; // TERRAIN DEFAULT
        flag_PixelBleed = false;
        flag_PlayAnimOnce = false;
        flag_MultiMovable = false;

        // Common terrain properties
        prop_surface = true;
        prop_foliage = false;
        prop_noShadow = true;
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

        Debug.Log("✓ Reset complete");
    }

    /// <summary>
    /// Recursively sets layer for GameObject and all children
    /// </summary>
    void SetLayerRecursively(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }

    /// <summary>
    /// Creates a visual grid overlay to show tile boundaries
    /// Uses a special layer so it can be excluded from rendering
    /// </summary>
    void CreateGridOverlay()
    {
        gridOverlay = new GameObject("GridOverlay");
        gridOverlay.transform.position = Vector3.zero;

        float tileSize = TERRAIN_SIZE / (float)GRID_COLS; // 10m per tile
        float gridHeight = 0.5f; // Slightly above terrain

        // Create material for grid lines
        Material gridMaterial = new Material(Shader.Find("Unlit/Color"));
        gridMaterial.color = new Color(0, 1, 0, 0.5f); // Semi-transparent green

        // Create vertical lines (4 lines for 3x3 grid)
        for (int i = 0; i <= GRID_COLS; i++)
        {
            float x = (i - GRID_COLS / 2f) * tileSize;
            GameObject line = CreateLine(
                new Vector3(x, gridHeight, -TERRAIN_SIZE / 2f),
                new Vector3(x, gridHeight, TERRAIN_SIZE / 2f),
                gridMaterial
            );
            line.name = $"GridLine_Vertical_{i}";
            line.transform.parent = gridOverlay.transform;
        }

        // Create horizontal lines (4 lines for 3x3 grid)
        for (int i = 0; i <= GRID_ROWS; i++)
        {
            float z = (i - GRID_ROWS / 2f) * tileSize;
            GameObject line = CreateLine(
                new Vector3(-TERRAIN_SIZE / 2f, gridHeight, z),
                new Vector3(TERRAIN_SIZE / 2f, gridHeight, z),
                gridMaterial
            );
            line.name = $"GridLine_Horizontal_{i}";
            line.transform.parent = gridOverlay.transform;
        }

        // Create center box overlay (3x3 inner tiles)
        CreateCenterBoxOverlay(tileSize, gridHeight);

        // Set entire hierarchy to layer 31 AFTER all children are created
        SetLayerRecursively(gridOverlay, 31);

        Debug.Log("✓ Created grid overlay on layer 31 (will be excluded from rendering)");
    }

    /// <summary>
    /// Creates a border overlay - white semi-transparent frame around the center 20x20 area
    /// </summary>
    void CreateCenterBoxOverlay(float tileSize, float gridHeight)
    {
        // Create material for border overlay
        Material borderMaterial = new Material(Shader.Find("Unlit/Color"));
        borderMaterial.color = new Color(1, 1, 1, 0.5f); // Semi-transparent white
        borderMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        borderMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        borderMaterial.SetInt("_ZWrite", 0);
        borderMaterial.renderQueue = 3000;

        float centerSize = 20f; // 20x20 center area
        float borderThickness = 0.1f; // Very thin border, just for visual indicator

        // Create 4 thin border lines (top, bottom, left, right)

        // Top border
        GameObject topBorder = CreateBorderPlane(
            new Vector3(0, gridHeight + 0.01f, -centerSize/2f),
            new Vector3(centerSize, borderThickness, 1),
            borderMaterial
        );
        topBorder.name = "BorderOverlay_Top";
        topBorder.transform.parent = gridOverlay.transform;

        // Bottom border
        GameObject bottomBorder = CreateBorderPlane(
            new Vector3(0, gridHeight + 0.01f, centerSize/2f),
            new Vector3(centerSize, borderThickness, 1),
            borderMaterial
        );
        bottomBorder.name = "BorderOverlay_Bottom";
        bottomBorder.transform.parent = gridOverlay.transform;

        // Left border
        GameObject leftBorder = CreateBorderPlane(
            new Vector3(-centerSize/2f, gridHeight + 0.01f, 0),
            new Vector3(borderThickness, centerSize, 1),
            borderMaterial
        );
        leftBorder.name = "BorderOverlay_Left";
        leftBorder.transform.parent = gridOverlay.transform;

        // Right border
        GameObject rightBorder = CreateBorderPlane(
            new Vector3(centerSize/2f, gridHeight + 0.01f, 0),
            new Vector3(borderThickness, centerSize, 1),
            borderMaterial
        );
        rightBorder.name = "BorderOverlay_Right";
        rightBorder.transform.parent = gridOverlay.transform;

        Debug.Log($"✓ Created border overlay (white frame around center {centerSize}x{centerSize}m area)");
    }

    /// <summary>
    /// Creates a border plane
    /// </summary>
    GameObject CreateBorderPlane(Vector3 position, Vector3 scale, Material material)
    {
        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
        plane.transform.position = position;
        plane.transform.localScale = scale;
        plane.transform.rotation = Quaternion.Euler(90, 0, 0); // Face up

        // Remove collider
        Collider collider = plane.GetComponent<Collider>();
        if (collider != null)
        {
            DestroyImmediate(collider);
        }

        // Apply material
        plane.GetComponent<MeshRenderer>().material = material;

        return plane;
    }

    /// <summary>
    /// Creates a line renderer between two points
    /// </summary>
    GameObject CreateLine(Vector3 start, Vector3 end, Material material)
    {
        GameObject lineObj = new GameObject("Line");
        LineRenderer lineRenderer = lineObj.AddComponent<LineRenderer>();

        lineRenderer.material = material;
        lineRenderer.startWidth = 0.1f;
        lineRenderer.endWidth = 0.1f;
        lineRenderer.positionCount = 2;
        lineRenderer.SetPosition(0, start);
        lineRenderer.SetPosition(1, end);
        lineRenderer.useWorldSpace = true;

        return lineObj;
    }

    /// <summary>
    /// Updates terrain textures without destroying painted alphamap data
    /// </summary>
    void UpdateTerrainTextures()
    {
        if (terrainData == null || terrain == null)
        {
            Debug.LogError("No terrain found! Setup the scene first.");
            return;
        }

        Debug.Log("=== Updating Terrain Textures ===");

        // Get existing terrain layers
        TerrainLayer[] existingLayers = terrainData.terrainLayers;

        if (existingLayers == null || existingLayers.Length < 2)
        {
            Debug.LogError("Terrain doesn't have the expected 2 layers!");
            return;
        }

        // Check if individual layers are null (can happen when connecting to archived terrain with missing layer assets)
        bool needsLayerRecreation = existingLayers[0] == null || existingLayers[1] == null;
        if (needsLayerRecreation)
        {
            Debug.LogWarning("Terrain layers are missing - recreating them...");

            // Create new layers to replace null ones
            if (existingLayers[0] == null)
            {
                existingLayers[0] = CreateTerrainLayer(baseTexture, baseNormalMap, "BaseLayer", baseTint);
                Debug.Log("  ✓ Recreated base layer");
            }
            if (existingLayers[1] == null)
            {
                existingLayers[1] = CreateTerrainLayer(topTexture, topNormalMap, "TopLayer", topTint);
                Debug.Log("  ✓ Recreated top layer");
            }

            // Reassign the layers array to terrain
            terrainData.terrainLayers = existingLayers;
            Debug.Log("  ✓ Terrain layers restored");
        }

        // Update base layer (Layer 0)
        if (baseTexture != null)
        {
            existingLayers[0].diffuseTexture = baseTexture;
            Debug.Log($"  ✓ Updated base layer texture: {baseTexture.name}");
        }

        if (baseNormalMap != null)
        {
            existingLayers[0].normalMapTexture = baseNormalMap;
            Debug.Log($"  ✓ Updated base layer normal map: {baseNormalMap.name}");
        }

        // Apply base tint
        existingLayers[0].diffuseRemapMin = Vector4.zero;
        existingLayers[0].diffuseRemapMax = new Vector4(baseTint.r, baseTint.g, baseTint.b, 1f);
        Debug.Log($"  ✓ Updated base layer tint: {baseTint}");

        // Update top layer (Layer 1)
        if (topTexture != null)
        {
            existingLayers[1].diffuseTexture = topTexture;
            Debug.Log($"  ✓ Updated top layer texture: {topTexture.name}");
        }

        if (topNormalMap != null)
        {
            existingLayers[1].normalMapTexture = topNormalMap;
            Debug.Log($"  ✓ Updated top layer normal map: {topNormalMap.name}");
        }

        // Apply top tint
        existingLayers[1].diffuseRemapMin = Vector4.zero;
        existingLayers[1].diffuseRemapMax = new Vector4(topTint.r, topTint.g, topTint.b, 1f);
        Debug.Log($"  ✓ Updated top layer tint: {topTint}");

        // Reassign layers to trigger update
        terrainData.terrainLayers = existingLayers;

        // Force terrain refresh
        terrain.Flush();

        Debug.Log("=== Texture Update Complete ===");
        Debug.Log("Your painted alphamap data has been preserved!");
    }

    /// <summary>
    /// Creates a terrain layer with texture, normal map, and optional tint color
    /// </summary>
    TerrainLayer CreateTerrainLayer(Texture2D diffuse, Texture2D normalMap, string layerName, Color tint)
    {
        TerrainLayer layer = new TerrainLayer();
        layer.diffuseTexture = diffuse;
        layer.normalMapTexture = normalMap;

        // Apply tint color using diffuseRemapMax (multiplies texture colors)
        // White (1,1,1,1) = no change, darker values = darker texture
        layer.diffuseRemapMin = Vector4.zero;
        layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);

        // Set tile size so texture repeats once per tile (10m per tile for 30m terrain)
        float tileSize = TERRAIN_SIZE / (float)GRID_COLS; // 10m per tile
        layer.tileSize = new Vector2(tileSize, tileSize); // Texture repeats 3x3 across terrain
        layer.tileOffset = Vector2.zero;
        layer.name = layerName;

        Debug.Log($"  Layer '{layerName}' tile size: {tileSize}m (will repeat {GRID_COLS}x{GRID_ROWS} times), tint: {tint}");

        // Save as asset (optional, for persistence)
        string path = $"Assets/TerrainLayers/{layerName}_{System.DateTime.Now.Ticks}.asset";
        System.IO.Directory.CreateDirectory("Assets/TerrainLayers");
        AssetDatabase.CreateAsset(layer, path);
        AssetDatabase.SaveAssets();

        return layer;
    }

    /// <summary>
    /// Applies tint colors to the terrain by creating tinted texture copies
    /// </summary>
    void ApplyTintsToTerrain()
    {
        Debug.Log("=== ApplyTintsToTerrain called ===");
        Debug.Log($"  baseTexture: {(baseTexture != null ? baseTexture.name : "NULL")}");
        Debug.Log($"  topTexture: {(topTexture != null ? topTexture.name : "NULL")}");
        Debug.Log($"  baseTint: {baseTint}");
        Debug.Log($"  topTint: {topTint}");

        // Find terrain if reference lost
        if (terrain == null)
        {
            Debug.Log("  terrain reference is null, searching...");
            var terrainObj = GameObject.Find("GroundTileTerrain");
            Debug.Log($"  Found terrainObj: {(terrainObj != null ? terrainObj.name : "NULL")}");
            if (terrainObj != null) terrain = terrainObj.GetComponent<Terrain>();
        }

        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogError("No terrain found! Run 'Setup Tile Grid Scene' first.");
            return;
        }

        Debug.Log($"  terrain found: {terrain.name}");

        var layers = terrain.terrainData.terrainLayers;
        if (layers == null || layers.Length < 2)
        {
            Debug.LogError($"Terrain doesn't have the expected 2 layers! layers={layers}, length={layers?.Length}");
            return;
        }

        Debug.Log($"  Found {layers.Length} layers");

        // Check if individual layers are null (can happen when connecting to archived terrain with missing layer assets)
        bool needsLayerRecreation = layers[0] == null || layers[1] == null;
        if (needsLayerRecreation)
        {
            Debug.LogWarning("Terrain layers are missing - recreating them...");

            // Create new layers to replace null ones
            if (layers[0] == null)
            {
                layers[0] = CreateTerrainLayer(baseTexture, baseNormalMap, "BaseLayer", baseTint);
                Debug.Log("  ✓ Recreated base layer");
            }
            if (layers[1] == null)
            {
                layers[1] = CreateTerrainLayer(topTexture, topNormalMap, "TopLayer", topTint);
                Debug.Log("  ✓ Recreated top layer");
            }

            // Reassign the layers array to terrain
            terrain.terrainData.terrainLayers = layers;
            Debug.Log("  ✓ Terrain layers restored");
        }

        Debug.Log("=== Applying Tints to Terrain ===");

        // Apply tint to base texture (layer 0)
        if (baseTexture != null && baseTint != Color.white)
        {
            Texture2D tintedBase = CreateTintedTexture(baseTexture, baseTint);
            layers[0].diffuseTexture = tintedBase;
            Debug.Log($"  ✓ Applied base tint: {baseTint}");
        }
        else if (baseTexture != null)
        {
            layers[0].diffuseTexture = baseTexture;
            Debug.Log("  ✓ Base texture (no tint)");
        }

        // Apply tint to top texture (layer 1)
        if (topTexture != null && topTint != Color.white)
        {
            Texture2D tintedTop = CreateTintedTexture(topTexture, topTint);
            layers[1].diffuseTexture = tintedTop;
            Debug.Log($"  ✓ Applied top tint: {topTint}");
        }
        else if (topTexture != null)
        {
            layers[1].diffuseTexture = topTexture;
            Debug.Log("  ✓ Top texture (no tint)");
        }

        // Mark layers as dirty so changes persist
        EditorUtility.SetDirty(layers[0]);
        EditorUtility.SetDirty(layers[1]);
        EditorUtility.SetDirty(terrain.terrainData);

        // Force terrain refresh
        terrain.terrainData.terrainLayers = layers;
        terrain.Flush();

        // Force scene repaint
        EditorApplication.QueuePlayerLoopUpdate();
        SceneView.RepaintAll();

        Debug.Log("=== Tints Applied ===");
    }

    /// <summary>
    /// Creates a tinted copy of a texture
    /// </summary>
    Texture2D CreateTintedTexture(Texture2D source, Color tint)
    {
        // Make sure source is readable
        RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(source, rt);

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;

        Texture2D readableTexture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        readableTexture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);

        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        // Apply tint to each pixel
        Color[] pixels = readableTexture.GetPixels();
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color(
                pixels[i].r * tint.r,
                pixels[i].g * tint.g,
                pixels[i].b * tint.b,
                pixels[i].a
            );
        }
        readableTexture.SetPixels(pixels);
        readableTexture.Apply();
        readableTexture.name = source.name + "_Tinted";

        return readableTexture;
    }

    /// <summary>
    /// Creates a material for the terrain (Built-in or URP/HDRP)
    /// </summary>
    Material CreateTerrainMaterial()
    {
        Material mat = null;

        // Try to find appropriate terrain shader based on render pipeline
        // Built-in Render Pipeline
        Shader terrainShader = Shader.Find("Nature/Terrain/Standard");

        if (terrainShader == null)
        {
            // Try URP shader
            terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        }

        if (terrainShader == null)
        {
            // Try HDRP shader
            terrainShader = Shader.Find("HDRP/TerrainLit");
        }

        if (terrainShader == null)
        {
            // Fallback to basic Standard shader
            terrainShader = Shader.Find("Standard");
            Debug.LogWarning("Could not find terrain shader, using Standard shader as fallback");
        }

        mat = new Material(terrainShader);
        mat.name = "GroundTileTerrain_Material";

        Debug.Log($"✓ Created terrain material with shader: {terrainShader.name}");

        return mat;
    }

    /// <summary>
    /// Initialize alphamap to show only base layer by default
    /// </summary>
    void InitializeAlphamap()
    {
        int width = terrainData.alphamapWidth;
        int height = terrainData.alphamapHeight;
        int layers = terrainData.alphamapLayers;

        float[,,] alphamap = new float[width, height, layers];

        // Set all to base layer (layer 0 = 1.0, layer 1 = 0.0)
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                alphamap[x, y, 0] = 1.0f; // Base layer fully visible
                alphamap[x, y, 1] = 0.0f; // Top layer fully transparent
            }
        }

        terrainData.SetAlphamaps(0, 0, alphamap);
        Debug.Log("✓ Initialized alphamap (base layer visible)");
    }

    /// <summary>
    /// Setup render camera and lighting for terrain
    /// </summary>
    void SetupRenderScene()
    {
        Debug.Log("Setting up render camera and lighting...");

        // === CAMERA ===
        GameObject camObj = GameObject.Find("GroundTileRenderCamera");
        if (camObj == null)
        {
            camObj = new GameObject("GroundTileRenderCamera");
        }

        renderCamera = camObj.GetComponent<Camera>();
        if (renderCamera == null)
        {
            renderCamera = camObj.AddComponent<Camera>();
        }

        // Position camera directly above terrain center, looking down
        camObj.transform.position = new Vector3(0, CAMERA_HEIGHT, 0);
        camObj.transform.rotation = Quaternion.Euler(90, 0, 0); // Look straight down

        // Configure orthographic camera to frame entire terrain
        renderCamera.orthographic = true;
        renderCamera.orthographicSize = TERRAIN_SIZE / 2f; // Half the terrain size
        renderCamera.clearFlags = CameraClearFlags.SolidColor;
        renderCamera.backgroundColor = new Color(0, 0, 0, 0); // Transparent
        renderCamera.nearClipPlane = 0.1f;
        renderCamera.farClipPlane = CAMERA_HEIGHT + 50f;

        // Exclude layer 31 (grid overlay) from rendering
        renderCamera.cullingMask = ~(1 << 31);

        Debug.Log($"✓ Camera positioned at {camObj.transform.position}");
        Debug.Log($"✓ Camera culling mask set to exclude layer 31: {renderCamera.cullingMask}");

        // === LIGHTING ===
        // Remove any existing light from the scene
        GameObject lightObj = GameObject.Find("GroundTileRenderLight");
        if (lightObj != null)
        {
            DestroyImmediate(lightObj);
        }
        renderLight = null;

        // Flat unlit rendering - no directional lights, pure ambient
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white * unlitAmbientIntensity;
        RenderSettings.ambientIntensity = unlitAmbientIntensity;
        Debug.Log($"✓ Unlit rendering configured (ambient intensity: {unlitAmbientIntensity})");

        // === RENDER TEXTURE ===
        int fullResolution = CalculatedRenderResolution * GRID_ROWS;
        if (renderTexture != null)
        {
            // Clear camera's targetTexture before releasing to avoid Unity warning
            if (renderCamera != null && renderCamera.targetTexture == renderTexture)
            {
                renderCamera.targetTexture = null;
            }
            renderTexture.Release();
        }

        renderTexture = new RenderTexture(fullResolution, fullResolution, 24);
        renderTexture.format = RenderTextureFormat.ARGB32;
        renderTexture.antiAliasing = 1;

        Debug.Log($"✓ Render texture created: {fullResolution}x{fullResolution}");
    }

    /// <summary>
    /// Swaps base and top textures/normal maps/tints
    /// </summary>
    void SwapTextures()
    {
        // Swap diffuse textures
        Texture2D tempTexture = baseTexture;
        baseTexture = topTexture;
        topTexture = tempTexture;

        // Swap normal maps
        Texture2D tempNormal = baseNormalMap;
        baseNormalMap = topNormalMap;
        topNormalMap = tempNormal;

        // Swap tint colors
        Color tempTint = baseTint;
        baseTint = topTint;
        topTint = tempTint;
    }

    /// <summary>
    /// Renders both normal and inverted versions (swapping base/top textures)
    /// </summary>
    void RenderAndExportBothVersions()
    {
        if (terrainObject == null)
        {
            Debug.LogError("No terrain found! Run 'Setup Tile Grid Scene' first.");
            return;
        }

        Debug.Log("\n=== Rendering Both Versions (Normal + Inverted) ===");

        // Store original tile key and ID for restoration
        string originalTileKey = tileKey;
        int originalBaseTileId = baseTileId;

        // Store original brush names for metadata (before any swapping)
        originalBaseBrushName = baseTexture != null ? SanitizeBrushName(baseTexture.name) : "Unknown";
        originalTopBrushName = topTexture != null ? SanitizeBrushName(topTexture.name) : "Unknown";
        Debug.Log($"Base brush: {originalBaseBrushName}, Top brush: {originalTopBrushName}");

        // === RENDER NORMAL VERSION ===
        Debug.Log("\n--- Rendering NORMAL version ---");
        isInvertedRender = false;
        ApplyTintsToTerrain(); // Ensure texture-based tinting is applied
        RenderAndExportTiles();

        // === SWAP TEXTURES ===
        Debug.Log("\n--- Swapping textures for INVERTED version ---");
        SwapTextures();
        UpdateTerrainTextures();
        ApplyTintsToTerrain(); // Reapply texture-based tinting after swap

        // Update tile key and base ID for inverted version
        // Swap the name order: "GrassGrassPine" becomes "GrassPineGrass"
        tileKey = originalTopBrushName + originalBaseBrushName;
        tileDescription = $"Terrain tile: {originalTopBrushName} to {originalBaseBrushName}";
        int totalTilesPerVersion = GRID_ROWS * GRID_COLS * (generateRotations ? 4 : 1);
        baseTileId = originalBaseTileId + totalTilesPerVersion;

        Debug.Log($"Inverted version will use tile key: {tileKey}");
        Debug.Log($"Inverted version will start at tile ID: {baseTileId}");

        // === RENDER INVERTED VERSION ===
        Debug.Log("\n--- Rendering INVERTED version ---");
        isInvertedRender = true;
        RenderAndExportTiles();

        // === RESTORE ORIGINAL STATE ===
        Debug.Log("\n--- Restoring original texture assignment ---");
        SwapTextures(); // Swap back to original
        UpdateTerrainTextures();
        ApplyTintsToTerrain(); // Restore texture-based tinting
        tileKey = originalTileKey;
        tileDescription = $"Terrain tile: {originalBaseBrushName} to {originalTopBrushName}";
        baseTileId = originalBaseTileId;
        isInvertedRender = false;

        Debug.Log("\n=== Both Versions Complete ===");
        Debug.Log($"Normal version: {originalBaseTileId} - {originalBaseTileId + totalTilesPerVersion - 1}");
        Debug.Log($"Inverted version: {originalBaseTileId + totalTilesPerVersion} - {originalBaseTileId + (totalTilesPerVersion * 2) - 1}");
    }

    /// <summary>
    /// Sanitizes a texture name for use as a brush name
    /// Removes common suffixes and prefixes, keeps alphanumeric and underscores
    /// </summary>
    string SanitizeBrushName(string textureName)
    {
        if (string.IsNullOrEmpty(textureName)) return "Unknown";

        // Remove common texture suffixes
        string[] suffixesToRemove = { "_diffuse", "_albedo", "_color", "_d", "_c", "_basecolor" };
        string result = textureName;
        foreach (var suffix in suffixesToRemove)
        {
            if (result.ToLower().EndsWith(suffix))
            {
                result = result.Substring(0, result.Length - suffix.Length);
            }
        }

        // Remove file extensions if present
        if (result.Contains("."))
        {
            result = Path.GetFileNameWithoutExtension(result);
        }

        return result;
    }

    /// <summary>
    /// Auto-generates tileKey and tileDescription from assigned textures
    /// </summary>
    void AutoGenerateTileInfo()
    {
        string baseName = baseTexture != null ? SanitizeBrushName(baseTexture.name) : "";
        string topName = topTexture != null ? SanitizeBrushName(topTexture.name) : "";

        if (!string.IsNullOrEmpty(baseName) && !string.IsNullOrEmpty(topName))
        {
            tileKey = $"{baseName}{topName}";
            tileDescription = $"Terrain tile: {baseName} to {topName}";
        }
        else if (!string.IsNullOrEmpty(baseName))
        {
            tileKey = baseName;
            tileDescription = $"Terrain tile: {baseName}";
        }
        else if (!string.IsNullOrEmpty(topName))
        {
            tileKey = topName;
            tileDescription = $"Terrain tile: {topName}";
        }
    }

    /// <summary>
    /// Calculates a tile ID that groups tiles by visual appearance rather than source position.
    /// This ensures all tiles that LOOK like top-left corners have consecutive IDs, etc.
    ///
    /// Visual categories (9 types, 4 variants each = 36 tiles):
    /// IDs 0-3:   Corner Top-Left (4 variants)
    /// IDs 4-7:   Corner Top-Right (4 variants)
    /// IDs 8-11:  Corner Bottom-Right (4 variants)
    /// IDs 12-15: Corner Bottom-Left (4 variants)
    /// IDs 16-19: Edge Top (4 variants)
    /// IDs 20-23: Edge Right (4 variants)
    /// IDs 24-27: Edge Bottom (4 variants)
    /// IDs 28-31: Edge Left (4 variants)
    /// IDs 32-35: Center (4 rotations)
    /// </summary>
    int GetVisualGroupedTileId(int row, int col, int rotation, int baseTileId)
    {
        // Determine position type from grid coordinates
        // Row 0 = Top, Row 1 = Middle, Row 2 = Bottom
        // Col 0 = Left, Col 1 = Center, Col 2 = Right
        int positionType = row * 3 + col; // 0-8: TL, TC, TR, ML, MC, MR, BL, BC, BR
        int rotationIndex = rotation / 90; // 0, 1, 2, 3

        // Visual category mapping: (positionType, rotationIndex) -> (visualCategory, variantIndex)
        // visualCategory: 0=TL, 1=TR, 2=BR, 3=BL, 4=Top, 5=Right, 6=Bottom, 7=Left, 8=Center
        // Each rotation shifts the visual appearance clockwise

        int visualCategory;
        int variantIndex;

        switch (positionType)
        {
            // Corners - rotation shifts which corner it looks like
            case 0: // TL source
                visualCategory = rotationIndex; // 0°=TL, 90°=TR, 180°=BR, 270°=BL
                variantIndex = 0;
                break;
            case 2: // TR source
                visualCategory = (1 + rotationIndex) % 4; // 0°=TR, 90°=BR, 180°=BL, 270°=TL
                variantIndex = 1;
                break;
            case 8: // BR source
                visualCategory = (2 + rotationIndex) % 4; // 0°=BR, 90°=BL, 180°=TL, 270°=TR
                variantIndex = 2;
                break;
            case 6: // BL source
                visualCategory = (3 + rotationIndex) % 4; // 0°=BL, 90°=TL, 180°=TR, 270°=BR
                variantIndex = 3;
                break;

            // Edges - rotation shifts which edge it looks like
            case 1: // TC (Top Center) source
                visualCategory = 4 + rotationIndex; // 0°=Top, 90°=Right, 180°=Bottom, 270°=Left
                variantIndex = 0;
                break;
            case 5: // MR (Middle Right) source
                visualCategory = 4 + ((1 + rotationIndex) % 4); // 0°=Right, 90°=Bottom, 180°=Left, 270°=Top
                variantIndex = 1;
                break;
            case 7: // BC (Bottom Center) source
                visualCategory = 4 + ((2 + rotationIndex) % 4); // 0°=Bottom, 90°=Left, 180°=Top, 270°=Right
                variantIndex = 2;
                break;
            case 3: // ML (Middle Left) source
                visualCategory = 4 + ((3 + rotationIndex) % 4); // 0°=Left, 90°=Top, 180°=Right, 270°=Bottom
                variantIndex = 3;
                break;

            // Center - all rotations stay visually "center"
            case 4: // MC (Middle Center) source
                visualCategory = 8;
                variantIndex = rotationIndex;
                break;

            default:
                Debug.LogError($"Invalid position type: {positionType}");
                visualCategory = 0;
                variantIndex = 0;
                break;
        }

        // Calculate final ID: base + (category * 4) + variant
        return baseTileId + (visualCategory * 4) + variantIndex;
    }

    /// <summary>
    /// Returns the VISUAL position name for a tile based on source position and rotation.
    /// This describes what the tile LOOKS like after rotation, not where it came from.
    /// </summary>
    string GetVisualPositionName(int row, int col, int rotation)
    {
        // Use same logic as GetVisualGroupedTileId to determine visual category
        int positionType = row * 3 + col;
        int rotationIndex = rotation / 90;

        int visualCategory;

        switch (positionType)
        {
            case 0: // TL source
                visualCategory = rotationIndex;
                break;
            case 2: // TR source
                visualCategory = (1 + rotationIndex) % 4;
                break;
            case 8: // BR source
                visualCategory = (2 + rotationIndex) % 4;
                break;
            case 6: // BL source
                visualCategory = (3 + rotationIndex) % 4;
                break;
            case 1: // TC source
                visualCategory = 4 + rotationIndex;
                break;
            case 5: // MR source
                visualCategory = 4 + ((1 + rotationIndex) % 4);
                break;
            case 7: // BC source
                visualCategory = 4 + ((2 + rotationIndex) % 4);
                break;
            case 3: // ML source
                visualCategory = 4 + ((3 + rotationIndex) % 4);
                break;
            case 4: // MC source (center)
                visualCategory = 8;
                break;
            default:
                return "unknown";
        }

        // Map visual category to position name
        // Categories are calculated assuming row 0 = top, but rendering has row 0 = bottom
        // So we need to flip top/bottom in the output names
        // Internal: 0=TL, 1=TR, 2=BR, 3=BL -> Visual: 0=BL, 1=BR, 2=TR, 3=TL
        // Internal: 4=Top, 5=Right, 6=Bottom, 7=Left -> Visual: 4=Bottom, 5=Right, 6=Top, 7=Left
        switch (visualCategory)
        {
            case 0: return "corner_bottomleft";   // was TL internally, visually BL
            case 1: return "corner_bottomright";  // was TR internally, visually BR
            case 2: return "corner_topright";     // was BR internally, visually TR
            case 3: return "corner_topleft";      // was BL internally, visually TL
            case 4: return "side_bottom";         // was Top internally, visually Bottom
            case 5: return "side_right";          // Right stays Right
            case 6: return "side_top";            // was Bottom internally, visually Top
            case 7: return "side_left";           // Left stays Left
            case 8: return "center";
            default: return "unknown";
        }
    }

    /// <summary>
    /// Renders the terrain 9 times (once per tile) and exports individual tiles
    /// </summary>
    void RenderAndExportTiles()
    {
        if (terrainObject == null)
        {
            Debug.LogError("No terrain found! Run 'Setup Tile Grid Scene' first.");
            return;
        }

        if (renderCamera == null)
        {
            Debug.LogError("Render camera not set up!");
            return;
        }

        Debug.Log("\n=== Rendering Ground Tile Terrain (9 individual tiles) ===");
        Debug.Log($"Output Path: {outputBasePath}");
        Debug.Log($"Full Output Path: {Path.GetFullPath(outputBasePath)}");
        Debug.Log("✓ Grid overlay excluded via camera culling mask");

        // Create single-tile render texture
        RenderTexture tileRenderTexture = new RenderTexture(CalculatedRenderResolution, CalculatedRenderResolution, 24);
        tileRenderTexture.format = RenderTextureFormat.ARGB32;
        tileRenderTexture.antiAliasing = 1;

        // Calculate tile size in world units
        float tileSize = TERRAIN_SIZE / (float)GRID_COLS; // 3m per tile

        int tileIndex = 0;
        for (int row = 0; row < GRID_ROWS; row++)
        {
            for (int col = 0; col < GRID_COLS; col++)
            {
                Debug.Log($"\nRendering tile R{row}C{col}...");

                // Calculate world position for this tile's center
                // Terrain is centered at origin, so calculate offset from center
                float xOffset = (col - (GRID_COLS / 2f) + 0.5f) * tileSize;
                float zOffset = (row - (GRID_ROWS / 2f) + 0.5f) * tileSize;

                // Position camera above this specific tile
                renderCamera.transform.position = new Vector3(xOffset, CAMERA_HEIGHT, zOffset);
                renderCamera.orthographicSize = tileSize / 2f; // Frame exactly one tile

                Debug.Log($"  Camera at ({xOffset:F2}, {CAMERA_HEIGHT}, {zOffset:F2}), ortho size: {tileSize / 2f:F2}");

                // Render this tile
                renderCamera.targetTexture = tileRenderTexture;
                renderCamera.Render();

                // Read pixels
                RenderTexture.active = tileRenderTexture;
                Texture2D tileTexture = new Texture2D(CalculatedRenderResolution, CalculatedRenderResolution, TextureFormat.ARGB32, false);
                tileTexture.ReadPixels(new Rect(0, 0, CalculatedRenderResolution, CalculatedRenderResolution), 0, 0);
                tileTexture.Apply();
                RenderTexture.active = null;

                // Derive normal map from diffuse texture detail (Sobel filter)
                // Geometric capture produces flat blue for flat terrain geometry;
                // Sobel filtering extracts surface detail from the diffuse texture instead.
                Texture2D tileNormal = SpriteGeneration.Processing.TextureNormalGenerator.GenerateNormalFromDiffuse(tileTexture, 2.0f);

                // No height map for terrain -- tiles are flat geometry, so height is uniform.
                // The shadow map system uses height for elevation-based occlusion, and
                // luminance-derived "height" would create phantom elevation differences.
                Texture2D tileHeight = null;

                // Process tile (pixelation)
                Texture2D processed = ProcessTile(tileTexture);

                // Process normal tile (same scaling, no pixelation)
                Texture2D processedNormal = null;
                if (tileNormal != null)
                {
                    processedNormal = DownscaleTexture(tileNormal, processed.width, processed.height);
                    DestroyImmediate(tileNormal);
                }

                // Process height tile (same scaling, no pixelation)
                Texture2D processedHeight = null;
                if (tileHeight != null)
                {
                    processedHeight = DownscaleTexture(tileHeight, processed.width, processed.height);
                    DestroyImmediate(tileHeight);
                }

                if (generateRotations)
                {
                    // Generate 4 rotations: 0°, 90°, 180°, 270°
                    int[] rotations = { 0, 90, 180, 270 };
                    for (int r = 0; r < rotations.Length; r++)
                    {
                        int rotation = rotations[r];

                        // Calculate tile ID using visual grouping (groups by visual appearance)
                        int currentTileId = GetVisualGroupedTileId(row, col, rotation, baseTileId);

                        // Rotate if needed
                        Texture2D rotated = RotateTexture(processed, rotation);

                        // Export with rotation suffix
                        ExportTile(rotated, currentTileId, row, col, rotation);

                        // Export normal map with same rotation
                        if (processedNormal != null)
                        {
                            Texture2D rotatedNormal = RotateTexture(processedNormal, rotation);
                            ExportNormalTile(rotatedNormal, currentTileId, row, col, rotation);
                            if (rotation != 0) DestroyImmediate(rotatedNormal);
                        }

                        // Export height map with same rotation
                        if (processedHeight != null)
                        {
                            Texture2D rotatedHeight = RotateTexture(processedHeight, rotation);
                            ExportHeightTile(rotatedHeight, currentTileId, row, col, rotation);
                            if (rotation != 0) DestroyImmediate(rotatedHeight);
                        }

                        // Cleanup rotated texture if it's different from original
                        if (rotation != 0)
                        {
                            DestroyImmediate(rotated);
                        }
                    }
                }
                else
                {
                    // No rotations - just export original
                    int currentTileId = baseTileId + tileIndex;
                    ExportTile(processed, currentTileId, row, col, 0);

                    // Export normal map
                    if (processedNormal != null)
                    {
                        ExportNormalTile(processedNormal, currentTileId, row, col, 0);
                    }

                    // Export height map
                    if (processedHeight != null)
                    {
                        ExportHeightTile(processedHeight, currentTileId, row, col, 0);
                    }
                }

                // Cleanup
                DestroyImmediate(tileTexture);
                DestroyImmediate(processed);
                if (processedNormal != null) DestroyImmediate(processedNormal);
                if (processedHeight != null) DestroyImmediate(processedHeight);

                tileIndex++;
            }
        }

        // Cleanup render texture
        // Clear camera's targetTexture before destroying the render texture
        renderCamera.targetTexture = null;
        tileRenderTexture.Release();
        DestroyImmediate(tileRenderTexture);

        Debug.Log("\n=== Tile Export Complete ===");

        if (generateRotations)
        {
            int totalTiles = GRID_ROWS * GRID_COLS * 4;
            Debug.Log($"Generated {GRID_ROWS * GRID_COLS} base tiles × 4 rotations = {totalTiles} total images");
            Debug.Log($"Tile IDs: {baseTileId} - {baseTileId + totalTiles - 1}");
            Debug.Log("Visual grouping layout:");
            Debug.Log($"  IDs {baseTileId + 0}-{baseTileId + 3}: Corner Top-Left (4 variants)");
            Debug.Log($"  IDs {baseTileId + 4}-{baseTileId + 7}: Corner Top-Right (4 variants)");
            Debug.Log($"  IDs {baseTileId + 8}-{baseTileId + 11}: Corner Bottom-Right (4 variants)");
            Debug.Log($"  IDs {baseTileId + 12}-{baseTileId + 15}: Corner Bottom-Left (4 variants)");
            Debug.Log($"  IDs {baseTileId + 16}-{baseTileId + 19}: Edge Top (4 variants)");
            Debug.Log($"  IDs {baseTileId + 20}-{baseTileId + 23}: Edge Right (4 variants)");
            Debug.Log($"  IDs {baseTileId + 24}-{baseTileId + 27}: Edge Bottom (4 variants)");
            Debug.Log($"  IDs {baseTileId + 28}-{baseTileId + 31}: Edge Left (4 variants)");
            Debug.Log($"  IDs {baseTileId + 32}-{baseTileId + 35}: Center (4 variants)");
        }
        else
        {
            Debug.Log($"Generated {GRID_ROWS * GRID_COLS} individual tiles");
            Debug.Log($"Tile IDs: {baseTileId} - {baseTileId + (GRID_ROWS * GRID_COLS) - 1}");
        }

        Debug.Log($"Output: {outputBasePath}");
    }

    /// <summary>
    /// Rotates a texture by 90, 180, or 270 degrees clockwise
    /// </summary>
    Texture2D RotateTexture(Texture2D source, int degrees)
    {
        if (degrees == 0) return source;

        int width = source.width;
        int height = source.height;
        Color[] sourcePixels = source.GetPixels();
        Color[] rotatedPixels = new Color[sourcePixels.Length];

        if (degrees == 90)
        {
            // 90° clockwise: (x,y) -> (height-1-y, x)
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int sourceIndex = y * width + x;
                    int targetX = height - 1 - y;
                    int targetY = x;
                    int targetIndex = targetY * height + targetX;
                    rotatedPixels[targetIndex] = sourcePixels[sourceIndex];
                }
            }
            Texture2D rotated = new Texture2D(height, width, TextureFormat.ARGB32, false);
            rotated.SetPixels(rotatedPixels);
            rotated.Apply();
            return rotated;
        }
        else if (degrees == 180)
        {
            // 180°: (x,y) -> (width-1-x, height-1-y)
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int sourceIndex = y * width + x;
                    int targetX = width - 1 - x;
                    int targetY = height - 1 - y;
                    int targetIndex = targetY * width + targetX;
                    rotatedPixels[targetIndex] = sourcePixels[sourceIndex];
                }
            }
            Texture2D rotated = new Texture2D(width, height, TextureFormat.ARGB32, false);
            rotated.SetPixels(rotatedPixels);
            rotated.Apply();
            return rotated;
        }
        else if (degrees == 270)
        {
            // 270° clockwise: (x,y) -> (y, width-1-x)
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int sourceIndex = y * width + x;
                    int targetX = y;
                    int targetY = width - 1 - x;
                    int targetIndex = targetY * height + targetX;
                    rotatedPixels[targetIndex] = sourcePixels[sourceIndex];
                }
            }
            Texture2D rotated = new Texture2D(height, width, TextureFormat.ARGB32, false);
            rotated.SetPixels(rotatedPixels);
            rotated.Apply();
            return rotated;
        }

        return source;
    }

    /// <summary>
    /// Process tile with pixelation and resize to final resolution
    /// Uses pure nearest-neighbor sampling for crisp pixel art look
    /// </summary>
    Texture2D ProcessTile(Texture2D source)
    {
        // NEW APPROACH:
        // Step 1: Apply pixelation at FULL RESOLUTION (128x128) to create chunky blocks
        // Step 2: Downscale the pixelated high-res image to final size (32x32)

        int sourceWidth = source.width;
        int sourceHeight = source.height;

        // Step 1: Create pixelated version at SAME resolution as source
        // This creates visible chunky pixel blocks in the high-res image
        Texture2D pixelatedHighRes = new Texture2D(sourceWidth, sourceHeight, TextureFormat.ARGB32, false);
        pixelatedHighRes.filterMode = FilterMode.Point;
        pixelatedHighRes.anisoLevel = 0;
        pixelatedHighRes.wrapMode = TextureWrapMode.Clamp;

        Color[] sourcePixels = source.GetPixels();
        Color[] pixelatedPixels = new Color[sourceWidth * sourceHeight];

        // For each pixel in the high-res output, figure out which "pixel block" it belongs to
        // and use that block's color
        for (int y = 0; y < sourceHeight; y++)
        {
            for (int x = 0; x < sourceWidth; x++)
            {
                // Determine which pixel block this belongs to
                int blockX = x / targetChunkSize;
                int blockY = y / targetChunkSize;

                // Sample from top-left of that block (matches StaticItemRenderer's ApplyChunking)
                int sampleX = blockX * targetChunkSize;
                int sampleY = blockY * targetChunkSize;

                // Clamp to valid range
                sampleX = Mathf.Clamp(sampleX, 0, sourceWidth - 1);
                sampleY = Mathf.Clamp(sampleY, 0, sourceHeight - 1);

                // All pixels in this block get the same color
                int sampleIndex = sampleY * sourceWidth + sampleX;
                pixelatedPixels[y * sourceWidth + x] = sourcePixels[sampleIndex];
            }
        }

        pixelatedHighRes.SetPixels(pixelatedPixels);
        pixelatedHighRes.Apply(false, false);

        // Step 2: Downscale the pixelated high-res image to final resolution
        Texture2D final = new Texture2D(FINAL_TILE_SIZE, FINAL_TILE_SIZE, TextureFormat.ARGB32, false);
        final.filterMode = FilterMode.Point;
        final.anisoLevel = 0;
        final.wrapMode = TextureWrapMode.Clamp;

        Color[] finalPixels = new Color[FINAL_TILE_SIZE * FINAL_TILE_SIZE];

        // Nearest-neighbor downscaling
        for (int y = 0; y < FINAL_TILE_SIZE; y++)
        {
            for (int x = 0; x < FINAL_TILE_SIZE; x++)
            {
                // Map to source pixel
                int srcX = (x * sourceWidth) / FINAL_TILE_SIZE;
                int srcY = (y * sourceHeight) / FINAL_TILE_SIZE;

                srcX = Mathf.Clamp(srcX, 0, sourceWidth - 1);
                srcY = Mathf.Clamp(srcY, 0, sourceHeight - 1);

                finalPixels[y * FINAL_TILE_SIZE + x] = pixelatedHighRes.GetPixel(srcX, srcY);
            }
        }

        final.SetPixels(finalPixels);
        final.Apply(false, false);

        DestroyImmediate(pixelatedHighRes);

        return final;
    }

    /// <summary>
    /// Converts PNG to TIFF using Python/PIL for proper transparency handling
    /// </summary>
    /// <summary>
    /// Gets position name for a tile based on 3x3 grid location
    /// Position name stays constant - rotation is indicated by suffix only
    /// </summary>
    string GetTilePositionName(int row, int col)
    {
        // Base position (0° rotation)
        // 3x3 grid naming (row 0 = bottom, row 2 = top in visual space):
        // corner_topleft    side_top       corner_topright     (row 2)
        // side_left         center         side_right          (row 1)
        // corner_bottomleft side_bottom    corner_bottomright  (row 0)

        // Get base position name (flipped: row 0 is bottom, row 2 is top)
        if (row == 2 && col == 0) return "corner_topleft";
        else if (row == 2 && col == 1) return "side_top";
        else if (row == 2 && col == 2) return "corner_topright";
        else if (row == 1 && col == 0) return "side_left";
        else if (row == 1 && col == 1) return "center";
        else if (row == 1 && col == 2) return "side_right";
        else if (row == 0 && col == 0) return "corner_bottomleft";
        else if (row == 0 && col == 1) return "side_bottom";
        else if (row == 0 && col == 2) return "corner_bottomright";
        else return $"R{row:D2}_C{col:D2}";
    }

    /// <summary>
    /// Export tile as TIFF and JSON metadata
    /// </summary>
    void ExportTile(Texture2D tile, int tileId, int row, int col, int rotation)
    {
        string tileOutputDir = Path.Combine(outputBasePath, $"{GetAssetFolderPrefix()}{tileId}");
        Debug.Log($"Creating directory: {Path.GetFullPath(tileOutputDir)}");
        Directory.CreateDirectory(tileOutputDir);

        // Use VISUAL position name (what it looks like after rotation)
        string visualPositionName = GetVisualPositionName(row, col, rotation);
        string tileFileName = $"{tileKey}_{visualPositionName}";
        string pngPath = Path.Combine(tileOutputDir, tileFileName + ".png");
        string jsonPath = Path.Combine(tileOutputDir, tileFileName + ".json");

        // Save as PNG
        byte[] pngBytes = tile.EncodeToPNG();
        Debug.Log($"Writing file: {Path.GetFullPath(pngPath)}");
        File.WriteAllBytes(pngPath, pngBytes);

        // Generate metadata with visual position (no rotation needed - it's baked into position name)
        string metadata = GenerateMetadata(tileId, tile.width, tile.height, visualPositionName);
        File.WriteAllText(jsonPath, metadata);

        Debug.Log($"  ✓ Tile {tileId} ({visualPositionName}) -> {tileOutputDir}");
    }

    /// <summary>
    /// Export a normal map tile alongside its diffuse counterpart.
    /// </summary>
    void ExportNormalTile(Texture2D normalTile, int tileId, int row, int col, int rotation)
    {
        string tileOutputDir = Path.Combine(outputBasePath, $"{GetAssetFolderPrefix()}{tileId}");
        Directory.CreateDirectory(tileOutputDir);

        string visualPositionName = GetVisualPositionName(row, col, rotation);
        string normalFileName = $"{tileKey}_{visualPositionName}_normal.png";
        string normalPath = Path.Combine(tileOutputDir, normalFileName);

        byte[] pngBytes = normalTile.EncodeToPNG();
        File.WriteAllBytes(normalPath, pngBytes);
        Debug.Log($"  ✓ Normal tile {tileId} ({visualPositionName}) -> {normalPath}");
    }

    /// <summary>
    /// Export a height map tile alongside its diffuse counterpart.
    /// </summary>
    void ExportHeightTile(Texture2D heightTile, int tileId, int row, int col, int rotation)
    {
        string tileOutputDir = Path.Combine(outputBasePath, $"{GetAssetFolderPrefix()}{tileId}");
        Directory.CreateDirectory(tileOutputDir);

        string visualPositionName = GetVisualPositionName(row, col, rotation);
        string heightFileName = $"{tileKey}_{visualPositionName}_height.png";
        string heightPath = Path.Combine(tileOutputDir, heightFileName);

        byte[] pngBytes = heightTile.EncodeToPNG();
        File.WriteAllBytes(heightPath, pngBytes);
        Debug.Log($"  ✓ Height tile {tileId} ({visualPositionName}) -> {heightPath}");
    }

    /// <summary>
    /// Generate JSON metadata for CAA pipeline (tiledata format)
    /// Format matches Art/assets/item-tiledata/tiledata/*.json structure
    /// Uses configured flags and properties from UI
    /// Includes brush metadata for landbrush.json generation
    /// Position is the VISUAL position (what the tile looks like), not source position
    /// </summary>
    string GenerateMetadata(int tileId, int width, int height, string position = "center")
    {
        string hexTileId = $"0x{tileId:X4}";

        // Get brush names (use stored originals if available, otherwise derive from current textures)
        string baseBrush = !string.IsNullOrEmpty(originalBaseBrushName) ? originalBaseBrushName
            : (baseTexture != null ? SanitizeBrushName(baseTexture.name) : "Unknown");
        string topBrush = !string.IsNullOrEmpty(originalTopBrushName) ? originalTopBrushName
            : (topTexture != null ? SanitizeBrushName(topTexture.name) : "Unknown");

        // Build flags array from checked flags (in proper order)
        System.Collections.Generic.List<string> flagsList = new System.Collections.Generic.List<string>();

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

        return @"{
    ""flags"":  [
                  " + flagsJson + @"
              ],
    ""name"":  """ + tileKey + @""",
    ""tileId"":  """ + hexTileId + @""",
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
                       ""pixelBleed"":  " + Bool(prop_pixelBleed) + @",
                       ""unused27"":  false,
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
    ""type"":  """ + tileType + @""",
    ""description"":  """ + tileDescription + @""",
    ""baseBrush"":  """ + baseBrush + @""",
    ""topBrush"":  """ + topBrush + @""",
    ""position"":  """ + position + @""",
    ""inverted"":  " + Bool(isInvertedRender) + @"
}";
    }

    /// <summary>
    /// Cleanup terrain and render objects (preserves "Archived Terrains" and its children)
    /// </summary>
    void CleanupTerrain()
    {
        // Clean up terrain (unless it's a child of Archived Terrains)
        if (terrainObject != null)
        {
            if (!IsUnderArchivedTerrains(terrainObject))
            {
                DestroyImmediate(terrainObject);
            }
            terrainObject = null;
            terrain = null;
        }

        if (terrainData != null)
        {
            // Note: TerrainData is an asset, clean up if needed
            terrainData = null;
        }

        // Clean up grid overlay (unless it's a child of Archived Terrains)
        if (gridOverlay != null)
        {
            if (!IsUnderArchivedTerrains(gridOverlay))
            {
                DestroyImmediate(gridOverlay);
            }
            gridOverlay = null;
        }

        // Clean up camera (unless it's a child of Archived Terrains)
        GameObject camObj = GameObject.Find("GroundTileRenderCamera");
        if (camObj != null && !IsUnderArchivedTerrains(camObj))
        {
            DestroyImmediate(camObj);
        }

        // Clean up light (unless it's a child of Archived Terrains)
        GameObject lightObj = GameObject.Find("GroundTileRenderLight");
        if (lightObj != null && !IsUnderArchivedTerrains(lightObj))
        {
            DestroyImmediate(lightObj);
        }

        if (renderTexture != null)
        {
            // Clear camera's targetTexture before releasing to avoid Unity warning
            if (renderCamera != null && renderCamera.targetTexture == renderTexture)
            {
                renderCamera.targetTexture = null;
            }
            renderTexture.Release();
            renderTexture = null;
        }

        Debug.Log("✓ Terrain cleaned up (preserved 'Archived Terrains')");
    }

    /// <summary>
    /// Check if a GameObject is under "Archived Terrains" hierarchy
    /// </summary>
    bool IsUnderArchivedTerrains(GameObject obj)
    {
        Transform current = obj.transform;
        while (current != null)
        {
            if (current.name == "Archived Terrains")
            {
                return true;
            }
            current = current.parent;
        }
        return false;
    }

    // ============================================================================
    // MESH MODE RENDERING
    // ============================================================================

    /// <summary>
    /// Renders all mesh tiles from children of meshTileParent
    /// </summary>
    void RenderAllMeshTiles()
    {
        if (meshTileParent == null)
        {
            Debug.LogError("No Mesh Tile Parent assigned!");
            return;
        }

        int childCount = meshTileParent.transform.childCount;
        if (childCount == 0)
        {
            Debug.LogError("Mesh Tile Parent has no children!");
            return;
        }

        Debug.Log($"\n=== Rendering {childCount} Mesh Tiles ===");
        Debug.Log($"Output Size Mode: {meshOutputSize}");
        Debug.Log($"Generate Rotations: {generateMeshRotations}");
        Debug.Log($"Output Path: {outputBasePath}");

        // Calculate tiles per mesh based on output size and rotations
        int baseTilesPerMesh = meshOutputSize switch
        {
            MeshOutputSize.Single32x32 => 1,
            MeshOutputSize.Grid64x64_2x2 => 4,
            MeshOutputSize.Grid96x96_3x3 => 9,
            _ => 1
        };
        int tilesPerMesh = baseTilesPerMesh * (generateMeshRotations ? 4 : 1);

        int currentTileId = baseTileId;

        // Setup render scene for mesh rendering
        SetupMeshRenderScene();

        // Store original active states and hide all meshes
        bool[] originalActiveStates = new bool[childCount];
        for (int i = 0; i < childCount; i++)
        {
            Transform child = meshTileParent.transform.GetChild(i);
            originalActiveStates[i] = child.gameObject.activeSelf;
            child.gameObject.SetActive(false); // Hide all initially
        }

        // Iterate through all children - show one at a time
        for (int i = 0; i < childCount; i++)
        {
            Transform child = meshTileParent.transform.GetChild(i);
            GameObject meshObj = child.gameObject;

            // Check if it has a mesh renderer
            MeshRenderer meshRenderer = meshObj.GetComponent<MeshRenderer>();
            MeshFilter meshFilter = meshObj.GetComponent<MeshFilter>();

            if (meshRenderer == null || meshFilter == null || meshFilter.sharedMesh == null)
            {
                Debug.LogWarning($"  Skipping '{meshObj.name}' - no valid mesh found");
                continue;
            }

            Debug.Log($"\n  Processing mesh: {meshObj.name}");

            // Toggle ON this mesh only
            meshObj.SetActive(true);

            // Render this mesh
            RenderSingleMeshTile(meshObj, currentTileId);

            // Toggle OFF this mesh
            meshObj.SetActive(false);

            // Advance tile ID
            currentTileId += tilesPerMesh;

            // Show progress
            EditorUtility.DisplayProgressBar("Rendering Mesh Tiles",
                $"Processing {meshObj.name} ({i + 1}/{childCount})",
                (float)(i + 1) / childCount);
        }

        // Restore original active states
        for (int i = 0; i < childCount; i++)
        {
            Transform child = meshTileParent.transform.GetChild(i);
            child.gameObject.SetActive(originalActiveStates[i]);
        }

        EditorUtility.ClearProgressBar();

        // Cleanup
        CleanupMeshRenderScene();

        Debug.Log($"\n=== Mesh Tile Rendering Complete ===");
        Debug.Log($"Rendered {childCount} mesh(es), IDs: {baseTileId} - {currentTileId - 1}");
    }

    /// <summary>
    /// Sets up the render scene for mesh tile rendering (orthographic top-down)
    /// </summary>
    void SetupMeshRenderScene()
    {
        Debug.Log("Setting up mesh render scene...");

        // === CAMERA ===
        GameObject camObj = GameObject.Find("MeshTileRenderCamera");
        if (camObj == null)
        {
            camObj = new GameObject("MeshTileRenderCamera");
        }

        renderCamera = camObj.GetComponent<Camera>();
        if (renderCamera == null)
        {
            renderCamera = camObj.AddComponent<Camera>();
        }

        // Position camera directly above origin, looking down
        camObj.transform.position = new Vector3(0, CAMERA_HEIGHT, 0);
        camObj.transform.rotation = Quaternion.Euler(90, 0, 0); // Look straight down

        // Configure orthographic camera
        renderCamera.orthographic = true;
        renderCamera.clearFlags = CameraClearFlags.SolidColor;
        renderCamera.backgroundColor = new Color(0, 0, 0, 0); // Transparent
        renderCamera.nearClipPlane = 0.1f;
        renderCamera.farClipPlane = CAMERA_HEIGHT + 50f;
        renderCamera.cullingMask = ~(1 << 31); // Exclude layer 31

        Debug.Log($"  Camera positioned at {camObj.transform.position}");

        // === LIGHTING ===
        // Remove any existing light from the scene
        GameObject lightObj = GameObject.Find("MeshTileRenderLight");
        if (lightObj != null)
        {
            DestroyImmediate(lightObj);
        }
        renderLight = null;

        // Flat unlit rendering - no directional lights, pure ambient
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white * unlitAmbientIntensity;
        RenderSettings.ambientIntensity = unlitAmbientIntensity;
        Debug.Log($"  Unlit rendering configured (ambient intensity: {unlitAmbientIntensity})");
    }

    /// <summary>
    /// Cleans up mesh render scene objects
    /// </summary>
    void CleanupMeshRenderScene()
    {
        GameObject camObj = GameObject.Find("MeshTileRenderCamera");
        if (camObj != null)
        {
            DestroyImmediate(camObj);
        }

        GameObject lightObj = GameObject.Find("MeshTileRenderLight");
        if (lightObj != null)
        {
            DestroyImmediate(lightObj);
        }

        renderCamera = null;
        renderLight = null;
    }

    /// <summary>
    /// Renders a single mesh and exports it as tile(s)
    /// </summary>
    void RenderSingleMeshTile(GameObject meshObj, int startTileId)
    {
        // Get mesh components
        MeshFilter meshFilter = meshObj.GetComponent<MeshFilter>();
        MeshRenderer meshRenderer = meshObj.GetComponent<MeshRenderer>();

        // Calculate render size based on output mode
        int gridSize = meshOutputSize switch
        {
            MeshOutputSize.Single32x32 => 1,
            MeshOutputSize.Grid64x64_2x2 => 2,
            MeshOutputSize.Grid96x96_3x3 => 3,
            _ => 1
        };

        int totalRenderSize = FINAL_TILE_SIZE * gridSize; // 32, 64, or 96

        // Store original transform
        Vector3 originalPosition = meshObj.transform.position;
        Quaternion originalRotation = meshObj.transform.rotation;
        Vector3 originalScale = meshObj.transform.localScale;

        // Step 1: Move mesh to origin to get clean bounds
        meshObj.transform.position = Vector3.zero;

        // Get bounds now that mesh is at origin
        Bounds bounds = meshRenderer.bounds;
        float meshSizeX = bounds.size.x;
        float meshSizeZ = bounds.size.z;
        float maxMeshSize = Mathf.Max(meshSizeX, meshSizeZ);

        if (maxMeshSize < 0.001f)
        {
            Debug.LogWarning($"    Mesh has zero or near-zero size, skipping");
            meshObj.transform.position = originalPosition;
            meshObj.transform.rotation = originalRotation;
            meshObj.transform.localScale = originalScale;
            return;
        }

        // Step 2: Set camera to use a fixed world size
        float worldSize = 10f; // Camera will capture 10x10 world units
        renderCamera.orthographicSize = worldSize / 2f;

        // Step 3: Scale mesh to fit the world size exactly
        float scaleFactor = worldSize / maxMeshSize;
        meshObj.transform.localScale = originalScale * scaleFactor;

        // Step 4: Recalculate bounds after scaling and center the mesh
        bounds = meshRenderer.bounds;

        // Offset so the XZ center of bounds is at origin (camera looks down Y axis)
        Vector3 centerOffset = new Vector3(bounds.center.x, 0, bounds.center.z);
        meshObj.transform.position = -centerOffset;

        // Debug: verify final bounds
        bounds = meshRenderer.bounds;
        Debug.Log($"    Original size: {meshSizeX:F2}x{meshSizeZ:F2}, scaled by {scaleFactor:F2}x");
        Debug.Log($"    Final bounds center: ({bounds.center.x:F2}, {bounds.center.y:F2}, {bounds.center.z:F2})");
        Debug.Log($"    Final bounds size: ({bounds.size.x:F2}, {bounds.size.y:F2}, {bounds.size.z:F2})");
        Debug.Log($"    Camera ortho size: {renderCamera.orthographicSize}, captures {worldSize}x{worldSize} units");

        // Create render texture at higher resolution for quality
        RenderTexture meshRenderTexture = new RenderTexture(MESH_RENDER_RESOLUTION, MESH_RENDER_RESOLUTION, 24);
        meshRenderTexture.format = RenderTextureFormat.ARGB32;
        meshRenderTexture.antiAliasing = 1;

        // Render
        renderCamera.targetTexture = meshRenderTexture;
        renderCamera.Render();

        // Read pixels
        RenderTexture.active = meshRenderTexture;
        Texture2D fullRender = new Texture2D(MESH_RENDER_RESOLUTION, MESH_RENDER_RESOLUTION, TextureFormat.ARGB32, false);
        fullRender.ReadPixels(new Rect(0, 0, MESH_RENDER_RESOLUTION, MESH_RENDER_RESOLUTION), 0, 0);
        fullRender.Apply();
        RenderTexture.active = null;

        // Normal map capture for mesh tile
        Texture2D fullNormalRender = null;
        if (SpriteGeneration.Rendering.NormalCaptureHelper.Initialize())
        {
            var savedMats = SpriteGeneration.Rendering.NormalCaptureHelper.SwapMaterials();
            Color savedClearColor = renderCamera.backgroundColor;
            renderCamera.backgroundColor = new Color(0.5f, 0.5f, 1.0f, 0f);

            renderCamera.targetTexture = meshRenderTexture;
            renderCamera.Render();

            RenderTexture.active = meshRenderTexture;
            fullNormalRender = new Texture2D(MESH_RENDER_RESOLUTION, MESH_RENDER_RESOLUTION, TextureFormat.ARGB32, false);
            fullNormalRender.ReadPixels(new Rect(0, 0, MESH_RENDER_RESOLUTION, MESH_RENDER_RESOLUTION), 0, 0);
            fullNormalRender.Apply();
            RenderTexture.active = null;

            renderCamera.backgroundColor = savedClearColor;
            SpriteGeneration.Rendering.NormalCaptureHelper.RestoreMaterials(savedMats);
        }

        // Height map capture for mesh tile — grayscale surface height
        Texture2D fullHeightRender = null;
        if (SpriteGeneration.Rendering.HeightCaptureHelper.Initialize())
        {
            var savedMats = SpriteGeneration.Rendering.HeightCaptureHelper.SwapMaterials();
            Color savedClearColor = renderCamera.backgroundColor;
            renderCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);

            renderCamera.targetTexture = meshRenderTexture;
            renderCamera.Render();

            RenderTexture.active = meshRenderTexture;
            fullHeightRender = new Texture2D(MESH_RENDER_RESOLUTION, MESH_RENDER_RESOLUTION, TextureFormat.ARGB32, false);
            fullHeightRender.ReadPixels(new Rect(0, 0, MESH_RENDER_RESOLUTION, MESH_RENDER_RESOLUTION), 0, 0);
            fullHeightRender.Apply();
            RenderTexture.active = null;

            renderCamera.backgroundColor = savedClearColor;
            SpriteGeneration.Rendering.HeightCaptureHelper.RestoreMaterials(savedMats);
        }

        // Downscale to target size
        Texture2D scaledRender = DownscaleTexture(fullRender, totalRenderSize, totalRenderSize);

        // Downscale normal map if captured
        Texture2D scaledNormal = null;
        if (fullNormalRender != null)
        {
            scaledNormal = DownscaleTexture(fullNormalRender, totalRenderSize, totalRenderSize);
            DestroyImmediate(fullNormalRender);
        }

        // Downscale height map if captured
        Texture2D scaledHeight = null;
        if (fullHeightRender != null)
        {
            scaledHeight = DownscaleTexture(fullHeightRender, totalRenderSize, totalRenderSize);
            DestroyImmediate(fullHeightRender);
        }

        // Export tiles (cut up if needed)
        ExportMeshTiles(scaledRender, meshObj.name, startTileId, gridSize);

        // Export normal map tiles if available
        if (scaledNormal != null)
        {
            ExportMeshNormalTiles(scaledNormal, meshObj.name, startTileId, gridSize);
            DestroyImmediate(scaledNormal);
        }

        // Export height map tiles if available
        if (scaledHeight != null)
        {
            ExportMeshHeightTiles(scaledHeight, meshObj.name, startTileId, gridSize);
            DestroyImmediate(scaledHeight);
        }

        // Cleanup
        renderCamera.targetTexture = null;
        meshRenderTexture.Release();
        DestroyImmediate(meshRenderTexture);
        DestroyImmediate(fullRender);
        DestroyImmediate(scaledRender);

        // Restore original transform
        meshObj.transform.position = originalPosition;
        meshObj.transform.rotation = originalRotation;
        meshObj.transform.localScale = originalScale;
    }

    /// <summary>
    /// Downscales a texture to target dimensions using nearest-neighbor sampling
    /// </summary>
    Texture2D DownscaleTexture(Texture2D source, int targetWidth, int targetHeight)
    {
        Texture2D result = new Texture2D(targetWidth, targetHeight, TextureFormat.ARGB32, false);
        result.filterMode = FilterMode.Point;

        Color[] sourcePixels = source.GetPixels();
        Color[] resultPixels = new Color[targetWidth * targetHeight];

        for (int y = 0; y < targetHeight; y++)
        {
            for (int x = 0; x < targetWidth; x++)
            {
                // Map to source coordinates
                int srcX = (x * source.width) / targetWidth;
                int srcY = (y * source.height) / targetHeight;

                srcX = Mathf.Clamp(srcX, 0, source.width - 1);
                srcY = Mathf.Clamp(srcY, 0, source.height - 1);

                resultPixels[y * targetWidth + x] = sourcePixels[srcY * source.width + srcX];
            }
        }

        result.SetPixels(resultPixels);
        result.Apply();
        return result;
    }

    /// <summary>
    /// Exports mesh render as tile(s), cutting into grid if needed, with optional rotations
    /// </summary>
    void ExportMeshTiles(Texture2D fullRender, string meshName, int startTileId, int gridSize)
    {
        string safeMeshName = SanitizeBrushName(meshName);
        int tileSize = FINAL_TILE_SIZE; // 32x32 per tile
        int[] rotations = generateMeshRotations ? new int[] { 0, 90, 180, 270 } : new int[] { 0 };
        int tilesPerGridPosition = rotations.Length;

        for (int row = 0; row < gridSize; row++)
        {
            for (int col = 0; col < gridSize; col++)
            {
                int tileIndex = row * gridSize + col;

                // Extract this tile's pixels
                // Note: row 0 is bottom in texture coordinates
                int startX = col * tileSize;
                int startY = row * tileSize;

                Texture2D tile = new Texture2D(tileSize, tileSize, TextureFormat.ARGB32, false);
                tile.filterMode = FilterMode.Point;

                Color[] tilePixels = fullRender.GetPixels(startX, startY, tileSize, tileSize);
                tile.SetPixels(tilePixels);
                tile.Apply();

                // Generate position name for grid
                string positionName = GetMeshTilePositionName(row, col, gridSize);

                // Export with rotations if enabled
                for (int r = 0; r < rotations.Length; r++)
                {
                    int rotation = rotations[r];
                    int currentTileId = startTileId + (tileIndex * tilesPerGridPosition) + r;

                    // Rotate the tile if needed
                    Texture2D rotatedTile = RotateTexture(tile, rotation);

                    // Add rotation suffix to position name
                    string rotationSuffix = generateMeshRotations ? $"_r{rotation}" : "";
                    string fullPositionName = positionName + rotationSuffix;

                    // Export this tile
                    ExportMeshTileFile(rotatedTile, safeMeshName, currentTileId, fullPositionName);

                    // Cleanup rotated texture if it's different from original
                    if (rotation != 0)
                    {
                        DestroyImmediate(rotatedTile);
                    }
                }

                DestroyImmediate(tile);
            }
        }
    }

    /// <summary>
    /// Export normal map tiles for mesh mode, matching the diffuse tile layout.
    /// </summary>
    void ExportMeshNormalTiles(Texture2D fullNormalRender, string meshName, int startTileId, int gridSize)
    {
        string safeMeshName = SanitizeBrushName(meshName);
        int tileSize = FINAL_TILE_SIZE;
        int[] rotations = generateMeshRotations ? new int[] { 0, 90, 180, 270 } : new int[] { 0 };
        int tilesPerGridPosition = rotations.Length;

        for (int row = 0; row < gridSize; row++)
        {
            for (int col = 0; col < gridSize; col++)
            {
                int tileIndex = row * gridSize + col;
                int startX = col * tileSize;
                int startY = row * tileSize;

                Texture2D tile = new Texture2D(tileSize, tileSize, TextureFormat.ARGB32, false);
                tile.filterMode = FilterMode.Point;

                Color[] tilePixels = fullNormalRender.GetPixels(startX, startY, tileSize, tileSize);
                tile.SetPixels(tilePixels);
                tile.Apply();

                string positionName = GetMeshTilePositionName(row, col, gridSize);

                for (int r = 0; r < rotations.Length; r++)
                {
                    int rotation = rotations[r];
                    int currentTileId = startTileId + (tileIndex * tilesPerGridPosition) + r;

                    Texture2D rotatedTile = RotateTexture(tile, rotation);
                    string rotationSuffix = generateMeshRotations ? $"_r{rotation}" : "";
                    string fullPositionName = positionName + rotationSuffix;

                    // Save normal PNG
                    string tileOutputDir = Path.Combine(outputBasePath, $"{GetAssetFolderPrefix()}{currentTileId}");
                    Directory.CreateDirectory(tileOutputDir);
                    string normalPath = Path.Combine(tileOutputDir, $"{safeMeshName}_{fullPositionName}_normal.png");
                    byte[] pngBytes = rotatedTile.EncodeToPNG();
                    File.WriteAllBytes(normalPath, pngBytes);

                    if (rotation != 0) DestroyImmediate(rotatedTile);
                }

                DestroyImmediate(tile);
            }
        }
    }

    /// <summary>
    /// Export height map tiles for mesh mode, matching the diffuse tile layout.
    /// </summary>
    void ExportMeshHeightTiles(Texture2D fullHeightRender, string meshName, int startTileId, int gridSize)
    {
        string safeMeshName = SanitizeBrushName(meshName);
        int tileSize = FINAL_TILE_SIZE;
        int[] rotations = generateMeshRotations ? new int[] { 0, 90, 180, 270 } : new int[] { 0 };
        int tilesPerGridPosition = rotations.Length;

        for (int row = 0; row < gridSize; row++)
        {
            for (int col = 0; col < gridSize; col++)
            {
                int tileIndex = row * gridSize + col;
                int startX = col * tileSize;
                int startY = row * tileSize;

                Texture2D tile = new Texture2D(tileSize, tileSize, TextureFormat.ARGB32, false);
                tile.filterMode = FilterMode.Point;

                Color[] tilePixels = fullHeightRender.GetPixels(startX, startY, tileSize, tileSize);
                tile.SetPixels(tilePixels);
                tile.Apply();

                string positionName = GetMeshTilePositionName(row, col, gridSize);

                for (int r = 0; r < rotations.Length; r++)
                {
                    int rotation = rotations[r];
                    int currentTileId = startTileId + (tileIndex * tilesPerGridPosition) + r;

                    Texture2D rotatedTile = RotateTexture(tile, rotation);
                    string rotationSuffix = generateMeshRotations ? $"_r{rotation}" : "";
                    string fullPositionName = positionName + rotationSuffix;

                    // Save height PNG
                    string tileOutputDir = Path.Combine(outputBasePath, $"{GetAssetFolderPrefix()}{currentTileId}");
                    Directory.CreateDirectory(tileOutputDir);
                    string heightPath = Path.Combine(tileOutputDir, $"{safeMeshName}_{fullPositionName}_height.png");
                    byte[] pngBytes = rotatedTile.EncodeToPNG();
                    File.WriteAllBytes(heightPath, pngBytes);

                    if (rotation != 0) DestroyImmediate(rotatedTile);
                }

                DestroyImmediate(tile);
            }
        }
    }

    /// <summary>
    /// Gets position name for mesh tile grid position
    /// </summary>
    string GetMeshTilePositionName(int row, int col, int gridSize)
    {
        if (gridSize == 1)
        {
            return "center";
        }
        else if (gridSize == 2)
        {
            // 2x2 grid: BL, BR, TL, TR
            if (row == 0 && col == 0) return "bottomleft";
            if (row == 0 && col == 1) return "bottomright";
            if (row == 1 && col == 0) return "topleft";
            if (row == 1 && col == 1) return "topright";
        }
        else if (gridSize == 3)
        {
            // 3x3 grid
            string rowName = row == 0 ? "bottom" : (row == 1 ? "middle" : "top");
            string colName = col == 0 ? "left" : (col == 1 ? "center" : "right");
            return $"{rowName}_{colName}";
        }

        return $"R{row}_C{col}";
    }

    /// <summary>
    /// Exports a single mesh tile file (TIFF + JSON)
    /// </summary>
    void ExportMeshTileFile(Texture2D tile, string meshName, int tileId, string positionName)
    {
        string tileOutputDir = Path.Combine(outputBasePath, $"{GetAssetFolderPrefix()}{tileId}");
        Directory.CreateDirectory(tileOutputDir);

        string tileFileName = $"{meshName}_{positionName}";
        string pngPath = Path.Combine(tileOutputDir, tileFileName + ".png");
        string jsonPath = Path.Combine(tileOutputDir, tileFileName + ".json");

        // Save as PNG
        byte[] pngBytes = tile.EncodeToPNG();
        File.WriteAllBytes(pngPath, pngBytes);

        // Generate metadata
        string metadata = GenerateMeshTileMetadata(tileId, meshName, positionName);
        File.WriteAllText(jsonPath, metadata);

        Debug.Log($"    ✓ Tile {tileId} ({positionName}) -> {tileOutputDir}");
    }

    /// <summary>
    /// Generates JSON metadata for a mesh tile
    /// </summary>
    string GenerateMeshTileMetadata(int tileId, string meshName, string position)
    {
        string hexTileId = $"0x{tileId:X4}";

        // Build flags array from checked flags
        System.Collections.Generic.List<string> flagsList = new System.Collections.Generic.List<string>();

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
        if (flag_AlphaBlend) flagsList.Add("AlphaBlend");
        if (flag_UseNewArt) flagsList.Add("UseNewArt");
        if (flag_ArtUsed) flagsList.Add("ArtUsed");
        if (flag_WindAffected) flagsList.Add("WindAffected");
        if (flag_NoShadow) flagsList.Add("NoShadow");
        if (flag_PixelBleed) flagsList.Add("PixelBleed");
        if (flag_PlayAnimOnce) flagsList.Add("PlayAnimOnce");
        if (flag_MultiMovable) flagsList.Add("MultiMovable");

        string flagsJson = string.Join(",\n                  ", flagsList.Select(f => $"\"{f}\""));
        string Bool(bool value) => value ? "true" : "false";

        return @"{
    ""flags"":  [
                  " + flagsJson + @"
              ],
    ""name"":  """ + meshName + @""",
    ""tileId"":  """ + hexTileId + @""",
    ""properties"":  {
                       ""hoverOver"":  " + Bool(prop_hoverOver) + @",
                       ""wet"":  " + Bool(prop_wet) + @",
                       ""partialHue"":  " + Bool(prop_partialHue) + @",
                       ""weapon"":  " + Bool(prop_weapon) + @",
                       ""roof"":  " + Bool(prop_roof) + @",
                       ""impassable"":  " + Bool(prop_impassable) + @",
                       ""armor"":  " + Bool(prop_armor) + @",
                       ""window"":  " + Bool(prop_window) + @",
                       ""artUsed"":  " + Bool(prop_artUsed) + @",
                       ""unknown1"":  " + Bool(prop_unknown1) + @",
                       ""articleA"":  " + Bool(prop_articleA) + @",
                       ""background"":  " + Bool(prop_background) + @",
                       ""useNewArt"":  " + Bool(prop_useNewArt) + @",
                       ""wall"":  " + Bool(prop_wall) + @",
                       ""stairRight"":  " + Bool(prop_stairRight) + @",
                       ""playAnimOnce"":  " + Bool(prop_playAnimOnce) + @",
                       ""articleThe"":  " + Bool(prop_articleThe) + @",
                       ""container"":  " + Bool(prop_container) + @",
                       ""lightSource"":  " + Bool(prop_lightSource) + @",
                       ""noDiagonal"":  " + Bool(prop_noDiagonal) + @",
                       ""surface"":  " + Bool(prop_surface) + @",
                       ""articleAn"":  " + Bool(prop_articleAn) + @",
                       ""multiMovable"":  " + Bool(prop_multiMovable) + @",
                       ""pixelBleed"":  " + Bool(prop_pixelBleed) + @",
                       ""animation"":  " + Bool(prop_animation) + @",
                       ""transparent"":  " + Bool(prop_transparent) + @",
                       ""door"":  " + Bool(prop_door) + @",
                       ""wearable"":  " + Bool(prop_wearable) + @",
                       ""foliage"":  " + Bool(prop_foliage) + @",
                       ""noShadow"":  " + Bool(prop_noShadow) + @",
                       ""generic"":  " + Bool(prop_generic) + @",
                       ""stairBack"":  " + Bool(prop_stairBack) + @",
                       ""alphaBlend"":  " + Bool(prop_alphaBlend) + @",
                       ""bridge"":  " + Bool(prop_bridge) + @",
                       ""translucent"":  " + Bool(prop_translucent) + @",
                       ""damaging"":  " + Bool(prop_damaging) + @",
                       ""noShoot"":  " + Bool(prop_noShoot) + @",
                       ""noHouse"":  " + Bool(prop_noHouse) + @",
                       ""map"":  " + Bool(prop_map) + @"
                   },
    ""type"":  """ + tileType + @""",
    ""description"":  ""Floor tile: " + meshName + @""",
    ""position"":  """ + position + @""",
    ""meshSource"":  """ + meshName + @"""
}";
    }

    void OnDestroy()
    {
        if (renderTexture != null)
        {
            // Clear camera's targetTexture before releasing to avoid Unity warning
            if (renderCamera != null && renderCamera.targetTexture == renderTexture)
            {
                renderCamera.targetTexture = null;
            }
            renderTexture.Release();
        }
    }
}
