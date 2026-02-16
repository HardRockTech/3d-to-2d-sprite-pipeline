using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Multi Definition Exporter for Arena Teleport
/// Exports multi-tile object definitions from Unity scene to CentrED blueprint format
/// </summary>
public class MultiDefinitionExporter : EditorWindow
{
    // === CONFIGURATION ===
    private const int DEFAULT_GRID_SIZE = 4; // 4x4 grid for multi preview
    private const float GRID_CELL_SIZE = 1.0f; // 1 meter per cell

    // === PATHS ===
    private string outputPath = "";

    private static string GetDefaultOutputPath()
    {
        // Project is at Arena/Art/Sprite Generation, go up to Arena root
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        return Path.Combine(projectRoot, "Art", "centredsharp", "output", "Blueprints", "Custom");
    }

    // === MULTI CONFIGURATION ===
    private GameObject multiRoot;
    private int multiId = 2000;
    private string multiName = "CustomMulti";
    private string multiDescription = "";

    // === CHILD DETECTION ===
    private bool autoDetectChildren = true;
    private List<GameObject> manualChildren = new List<GameObject>();

    // === SCENE SETUP ===
    private GameObject gridOverlay;
    private int gridSize = DEFAULT_GRID_SIZE;
    private bool showGridLines = true;
    private bool showOriginMarker = true;
    private bool showComponentBounds = true;

    // === UI STATE ===
    private Vector2 scrollPosition;
    private bool showSceneSetup = true;
    private bool showValidation = true;

    [MenuItem("Arena Teleport/Multi Definition Exporter")]
    public static void ShowWindow()
    {
        GetWindow<MultiDefinitionExporter>("Multi Definition Exporter");
    }

    void OnEnable()
    {
        // Initialize portable path
        if (string.IsNullOrEmpty(outputPath))
        {
            outputPath = GetDefaultOutputPath();
        }
    }

    void OnGUI()
    {
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        GUILayout.Label("Multi Definition Exporter", EditorStyles.boldLabel);
        GUILayout.Label("Export multi-tile objects to CentrED blueprints", EditorStyles.miniLabel);
        GUILayout.Space(10);

        // === QUICK START ===
        EditorGUILayout.HelpBox(
            "Quick Start:\n" +
            "1. Click 'Setup Multi Scene' to create grid helpers\n" +
            "2. Position child objects on integer grid coordinates\n" +
            "3. Name children: ObjectName_ItemID (e.g., Table_TopLeft_5000)\n" +
            "4. Click 'Export Multi Blueprint'",
            MessageType.Info
        );
        GUILayout.Space(10);

        // === SCENE SETUP SECTION ===
        showSceneSetup = EditorGUILayout.Foldout(showSceneSetup, "Scene Setup & Helpers", true, EditorStyles.foldoutHeader);
        if (showSceneSetup)
        {
            EditorGUI.indentLevel++;

            gridSize = EditorGUILayout.IntSlider("Grid Size:", gridSize, 2, 10);
            showGridLines = EditorGUILayout.Toggle("Show Grid Lines:", showGridLines);
            showOriginMarker = EditorGUILayout.Toggle("Show Origin Marker:", showOriginMarker);
            showComponentBounds = EditorGUILayout.Toggle("Show Component Bounds:", showComponentBounds);

            GUILayout.Space(5);

            if (GUILayout.Button("1. Setup Multi Scene", GUILayout.Height(35)))
            {
                SetupMultiScene();
            }

            if (gridOverlay != null)
            {
                EditorGUILayout.HelpBox("✓ Grid overlay active", MessageType.None);

                if (GUILayout.Button("Update Grid Visualization", GUILayout.Height(25)))
                {
                    UpdateGridVisualization();
                }

                if (GUILayout.Button("Cleanup Scene Helpers", GUILayout.Height(25)))
                {
                    CleanupSceneHelpers();
                }
            }

            GUILayout.Space(5);

            if (GUILayout.Button("Connect to Existing 'MultiGrid'", GUILayout.Height(25)))
            {
                ConnectToExistingGrid();
            }

            EditorGUI.indentLevel--;
        }
        GUILayout.Space(10);

        // === MULTI CONFIGURATION ===
        GUILayout.Label("Multi Configuration", EditorStyles.boldLabel);
        outputPath = EditorGUILayout.TextField("Output Path:", outputPath);
        multiRoot = (GameObject)EditorGUILayout.ObjectField("Multi Root Object:", multiRoot, typeof(GameObject), true);
        multiId = EditorGUILayout.IntField("Multi ID:", multiId);
        multiName = EditorGUILayout.TextField("Multi Name:", multiName);
        multiDescription = EditorGUILayout.TextField("Description:", multiDescription);

        if (string.IsNullOrEmpty(multiDescription))
        {
            multiDescription = $"Multi-tile object: {multiName}";
        }

        GUILayout.Space(10);

        // === CHILD DETECTION ===
        autoDetectChildren = EditorGUILayout.Toggle("Auto-Detect Children:", autoDetectChildren);

        if (!autoDetectChildren)
        {
            GUILayout.Label("Manual Component List", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Add GameObjects manually if auto-detection doesn't work", MessageType.Info);

            if (GUILayout.Button("Add Component Slot"))
            {
                manualChildren.Add(null);
            }

            for (int i = 0; i < manualChildren.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                manualChildren[i] = (GameObject)EditorGUILayout.ObjectField($"Component {i}:", manualChildren[i], typeof(GameObject), true);
                if (GUILayout.Button("Remove", GUILayout.Width(60)))
                {
                    manualChildren.RemoveAt(i);
                    i--;
                }
                EditorGUILayout.EndHorizontal();
            }
        }
        GUILayout.Space(10);

        // === COMPONENT PREVIEW & VALIDATION ===
        showValidation = EditorGUILayout.Foldout(showValidation, "Component Preview & Validation", true, EditorStyles.foldoutHeader);
        if (showValidation && multiRoot != null)
        {
            EditorGUI.indentLevel++;

            List<GameObject> components = GetMultiComponents();

            GUILayout.Label($"Detected Components: {components.Count}", EditorStyles.boldLabel);

            if (components.Count > 0)
            {
                // Validation checks
                ValidateComponents(components);

                // Component list
                EditorGUILayout.BeginVertical("box");
                foreach (var comp in components)
                {
                    int itemId = ExtractItemId(comp.name);
                    Vector3 pos = comp.transform.position;
                    Vector3 relPos = pos - multiRoot.transform.position;

                    // Convert to UO coordinates
                    int uoX = Mathf.RoundToInt(relPos.x);
                    int uoY = Mathf.RoundToInt(relPos.z);
                    int uoZ = Mathf.RoundToInt(relPos.y);

                    // Check if on grid
                    bool onGrid = Mathf.Approximately(relPos.x, uoX) &&
                                  Mathf.Approximately(relPos.z, uoY);
                    string gridStatus = onGrid ? "✓" : "⚠";

                    EditorGUILayout.LabelField($"{gridStatus} {comp.name} → ID:{itemId}, Grid:({uoX},{uoY},{uoZ})");
                }
                EditorGUILayout.EndVertical();

                // Bounds info
                Bounds bounds = CalculateMultiBounds(components);
                EditorGUILayout.HelpBox(
                    $"Multi Bounds:\n" +
                    $"  Size: {bounds.size.x:F1}×{bounds.size.z:F1} tiles\n" +
                    $"  Height: {bounds.size.y:F1} units\n" +
                    $"  Center: ({bounds.center.x:F1}, {bounds.center.y:F1}, {bounds.center.z:F1})",
                    MessageType.None
                );
            }
            else
            {
                EditorGUILayout.HelpBox("No components detected! Ensure children follow naming convention: Name_ItemID", MessageType.Warning);
            }

            EditorGUI.indentLevel--;
        }
        GUILayout.Space(10);

        // === EXPORT BUTTON ===
        GUI.enabled = multiRoot != null && GetMultiComponents().Count > 0;
        if (GUILayout.Button("2. Export Multi Blueprint (.txt)", GUILayout.Height(40)))
        {
            ExportMultiBlueprint();
        }
        GUI.enabled = true;

        GUILayout.Space(10);
        if (GUILayout.Button("Open Output Directory", GUILayout.Height(30)))
        {
            System.Diagnostics.Process.Start(outputPath);
        }

        EditorGUILayout.EndScrollView();
    }

    /// <summary>
    /// Sets up the multi scene with grid overlay and visual helpers
    /// </summary>
    void SetupMultiScene()
    {
        Debug.Log("=== Setting up Multi Scene ===");

        // Cleanup existing
        CleanupSceneHelpers();

        // Create grid overlay
        CreateGridOverlay();

        // Setup camera for 45° top-down view (matches StaticItemRenderer)
        // Camera positioned at 45° angle looking down, so grid appears as squares
        const float CAMERA_DISTANCE = 15f;
        const float CAMERA_ANGLE = 45f; // degrees from horizontal

        float angleRad = CAMERA_ANGLE * Mathf.Deg2Rad;
        float camX = 0f;
        float camY = -CAMERA_DISTANCE * Mathf.Cos(angleRad);
        float camZ = CAMERA_DISTANCE * Mathf.Sin(angleRad);

        Vector3 cameraPos = new Vector3(camX, camZ, camY); // Unity Y is up

        // Focus scene view on grid with proper 45° top-down angle
        SceneView.lastActiveSceneView?.LookAt(Vector3.zero, Quaternion.LookRotation(-cameraPos), gridSize * GRID_CELL_SIZE * 2f);

        Debug.Log("✓ Multi scene setup complete (45° top-down view)");
        Debug.Log("\nNext Steps:");
        Debug.Log("1. Create or select your multi root GameObject");
        Debug.Log("2. Add child objects at grid positions (0,0 / 1,0 / 0,1 / 1,1)");
        Debug.Log("3. Green grid shows tile boundaries (viewed as squares)");
        Debug.Log("4. When ready, select root and export blueprint");
    }

    /// <summary>
    /// Connects to an existing MultiGrid in the scene
    /// </summary>
    void ConnectToExistingGrid()
    {
        Debug.Log("=== Connecting to Existing Grid ===");

        gridOverlay = GameObject.Find("MultiGrid");

        if (gridOverlay == null)
        {
            Debug.LogError("No GameObject named 'MultiGrid' found in scene!");
            Debug.LogError("Please rename your grid to 'MultiGrid' or use 'Setup Multi Scene'.");
            return;
        }

        Debug.Log($"✓ Connected to grid: {gridOverlay.name}");

        // Ensure it's on layer 31
        SetLayerRecursively(gridOverlay, 31);

        Debug.Log("=== Connection Complete ===");
    }

    /// <summary>
    /// Creates visual grid overlay to show tile boundaries
    /// </summary>
    void CreateGridOverlay()
    {
        gridOverlay = new GameObject("MultiGrid");
        gridOverlay.transform.position = Vector3.zero;

        float gridExtent = gridSize * GRID_CELL_SIZE / 2f;

        // Create material for grid lines
        Material gridMaterial = new Material(Shader.Find("Unlit/Color"));
        gridMaterial.color = new Color(0, 1, 0, 0.7f); // Bright green

        // Vertical grid lines
        for (int i = 0; i <= gridSize; i++)
        {
            float x = (i - gridSize / 2f) * GRID_CELL_SIZE;
            GameObject line = CreateLine(
                new Vector3(x, 0, -gridExtent),
                new Vector3(x, 0, gridExtent),
                gridMaterial
            );
            line.name = $"GridLine_Vertical_{i}";
            line.transform.parent = gridOverlay.transform;
        }

        // Horizontal grid lines
        for (int i = 0; i <= gridSize; i++)
        {
            float z = (i - gridSize / 2f) * GRID_CELL_SIZE;
            GameObject line = CreateLine(
                new Vector3(-gridExtent, 0, z),
                new Vector3(gridExtent, 0, z),
                gridMaterial
            );
            line.name = $"GridLine_Horizontal_{i}";
            line.transform.parent = gridOverlay.transform;
        }

        // Create origin marker
        if (showOriginMarker)
        {
            CreateOriginMarker();
        }

        // Create axis indicators
        CreateAxisIndicators();

        // Set to layer 31 (culled from render)
        SetLayerRecursively(gridOverlay, 31);

        Debug.Log($"✓ Created {gridSize}x{gridSize} grid overlay on layer 31");
    }

    /// <summary>
    /// Creates origin marker (0,0,0) sphere
    /// </summary>
    void CreateOriginMarker()
    {
        GameObject originMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        originMarker.name = "OriginMarker";
        originMarker.transform.position = Vector3.zero;
        originMarker.transform.localScale = Vector3.one * 0.2f;
        originMarker.transform.parent = gridOverlay.transform;

        // Remove collider
        Collider collider = originMarker.GetComponent<Collider>();
        if (collider != null)
        {
            DestroyImmediate(collider);
        }

        // Yellow material
        Material originMat = new Material(Shader.Find("Unlit/Color"));
        originMat.color = Color.yellow;
        originMarker.GetComponent<MeshRenderer>().material = originMat;

        Debug.Log("✓ Created origin marker (0,0,0) - yellow sphere");
    }

    /// <summary>
    /// Creates axis indicators (X=red, Y=green, Z=blue)
    /// </summary>
    void CreateAxisIndicators()
    {
        // X axis (red) - right
        Material xMat = new Material(Shader.Find("Unlit/Color"));
        xMat.color = Color.red;
        GameObject xAxis = CreateLine(Vector3.zero, Vector3.right * 2f, xMat);
        xAxis.name = "Axis_X";
        xAxis.transform.parent = gridOverlay.transform;
        xAxis.GetComponent<LineRenderer>().startWidth = 0.05f;
        xAxis.GetComponent<LineRenderer>().endWidth = 0.05f;

        // Y axis (green) - up
        Material yMat = new Material(Shader.Find("Unlit/Color"));
        yMat.color = Color.green;
        GameObject yAxis = CreateLine(Vector3.zero, Vector3.up * 2f, yMat);
        yAxis.name = "Axis_Y";
        yAxis.transform.parent = gridOverlay.transform;
        yAxis.GetComponent<LineRenderer>().startWidth = 0.05f;
        yAxis.GetComponent<LineRenderer>().endWidth = 0.05f;

        // Z axis (blue) - forward
        Material zMat = new Material(Shader.Find("Unlit/Color"));
        zMat.color = Color.blue;
        GameObject zAxis = CreateLine(Vector3.zero, Vector3.forward * 2f, zMat);
        zAxis.name = "Axis_Z";
        zAxis.transform.parent = gridOverlay.transform;
        zAxis.GetComponent<LineRenderer>().startWidth = 0.05f;
        zAxis.GetComponent<LineRenderer>().endWidth = 0.05f;

        Debug.Log("✓ Created axis indicators (X=red, Y=green, Z=blue)");
    }

    /// <summary>
    /// Creates a line renderer between two points
    /// </summary>
    GameObject CreateLine(Vector3 start, Vector3 end, Material material)
    {
        GameObject lineObj = new GameObject("Line");
        LineRenderer lineRenderer = lineObj.AddComponent<LineRenderer>();

        lineRenderer.material = material;
        lineRenderer.startWidth = 0.02f;
        lineRenderer.endWidth = 0.02f;
        lineRenderer.positionCount = 2;
        lineRenderer.SetPosition(0, start);
        lineRenderer.SetPosition(1, end);
        lineRenderer.useWorldSpace = true;

        return lineObj;
    }

    /// <summary>
    /// Updates grid visualization based on current settings
    /// </summary>
    void UpdateGridVisualization()
    {
        if (gridOverlay == null)
        {
            Debug.LogWarning("No grid overlay to update. Use 'Setup Multi Scene' first.");
            return;
        }

        // Recreate grid
        DestroyImmediate(gridOverlay);
        CreateGridOverlay();

        Debug.Log("✓ Grid visualization updated");
    }

    /// <summary>
    /// Validates components for common issues
    /// </summary>
    void ValidateComponents(List<GameObject> components)
    {
        List<string> warnings = new List<string>();
        List<string> errors = new List<string>();

        // Check for off-grid positions
        int offGridCount = 0;
        foreach (var comp in components)
        {
            Vector3 relPos = comp.transform.position - multiRoot.transform.position;
            bool onGrid = Mathf.Approximately(relPos.x, Mathf.RoundToInt(relPos.x)) &&
                          Mathf.Approximately(relPos.z, Mathf.RoundToInt(relPos.z));
            if (!onGrid)
            {
                offGridCount++;
            }
        }

        if (offGridCount > 0)
        {
            warnings.Add($"{offGridCount} component(s) not on integer grid");
        }

        // Check for duplicate ItemIDs
        var itemIds = components.Select(c => ExtractItemId(c.name)).ToList();
        var duplicateIds = itemIds.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicateIds.Count > 0)
        {
            warnings.Add($"Duplicate ItemIDs found: {string.Join(", ", duplicateIds)}");
        }

        // Check for missing ItemIDs (fallback to 16384)
        int missingIdCount = components.Count(c => ExtractItemId(c.name) == 16384 && !c.name.Contains("16384"));
        if (missingIdCount > 0)
        {
            warnings.Add($"{missingIdCount} component(s) missing ItemID in name");
        }

        // Display warnings and errors
        if (errors.Count > 0)
        {
            EditorGUILayout.HelpBox("Errors:\n" + string.Join("\n", errors), MessageType.Error);
        }

        if (warnings.Count > 0)
        {
            EditorGUILayout.HelpBox("Warnings:\n" + string.Join("\n", warnings), MessageType.Warning);
        }

        if (errors.Count == 0 && warnings.Count == 0)
        {
            EditorGUILayout.HelpBox("✓ All validation checks passed!", MessageType.Info);
        }
    }

    /// <summary>
    /// Calculates combined bounds of all components
    /// </summary>
    Bounds CalculateMultiBounds(List<GameObject> components)
    {
        if (components.Count == 0)
            return new Bounds(Vector3.zero, Vector3.zero);

        Bounds bounds = new Bounds(components[0].transform.position, Vector3.zero);
        foreach (var comp in components)
        {
            bounds.Encapsulate(comp.transform.position);

            // Include renderer bounds if available
            Renderer renderer = comp.GetComponentInChildren<Renderer>();
            if (renderer != null)
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return bounds;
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
    /// Cleans up scene helpers
    /// </summary>
    void CleanupSceneHelpers()
    {
        if (gridOverlay != null)
        {
            DestroyImmediate(gridOverlay);
            gridOverlay = null;
            Debug.Log("✓ Cleaned up grid overlay");
        }

        // Also cleanup any orphaned grid objects
        GameObject orphanedGrid = GameObject.Find("MultiGrid");
        if (orphanedGrid != null)
        {
            DestroyImmediate(orphanedGrid);
        }
    }

    List<GameObject> GetMultiComponents()
    {
        if (multiRoot == null)
            return new List<GameObject>();

        if (autoDetectChildren)
        {
            List<GameObject> children = new List<GameObject>();
            for (int i = 0; i < multiRoot.transform.childCount; i++)
            {
                children.Add(multiRoot.transform.GetChild(i).gameObject);
            }
            return children;
        }
        else
        {
            return manualChildren.Where(c => c != null).ToList();
        }
    }

    int ExtractItemId(string name)
    {
        // Try to extract ItemID from name format: "ObjectName_5000"
        string[] parts = name.Split('_');
        if (parts.Length >= 2)
        {
            if (int.TryParse(parts[parts.Length - 1], out int id))
            {
                return id;
            }
        }

        // Fallback: generate sequential IDs starting from 16384 (0x4000)
        return 16384;
    }

    void ExportMultiBlueprint()
    {
        List<GameObject> components = GetMultiComponents();

        if (components.Count == 0)
        {
            Debug.LogError("No components to export!");
            return;
        }

        Debug.Log($"\n=== Exporting Multi Blueprint: {multiName} ===");

        // Create output directory
        Directory.CreateDirectory(outputPath);

        // Generate filename
        string filename = $"{multiName.Replace(" ", "_")}.txt";
        string fullPath = Path.Combine(outputPath, filename);

        // Build blueprint content
        List<string> lines = new List<string>();

        // Header
        lines.Add("6 version");
        lines.Add($"{multiId} template ID");
        lines.Add("0 item version");
        lines.Add($"{components.Count} num components");

        // Components
        // Get root position for relative calculations
        Vector3 rootPos = multiRoot.transform.position;

        foreach (var comp in components)
        {
            int itemId = ExtractItemId(comp.name);

            // Calculate relative position from root
            Vector3 relPos = comp.transform.position - rootPos;

            // Convert Unity coordinates to UO grid coordinates
            // Unity: X=right, Y=up, Z=forward
            // UO: X=right, Y=forward, Z=up
            int x = Mathf.RoundToInt(relPos.x);
            int y = Mathf.RoundToInt(relPos.z); // Unity Z → UO Y
            int z = Mathf.RoundToInt(relPos.y); // Unity Y → UO Z

            int flags = 1; // TileFlag.Generic = 1 (visible)

            lines.Add($"{itemId} {x} {y} {z} {flags}");

            Debug.Log($"  Component: {comp.name} → ID:{itemId}, Offset:({x},{y},{z})");
        }

        // Write file
        File.WriteAllLines(fullPath, lines);

        Debug.Log($"✓ Exported multi blueprint: {fullPath}");
        Debug.Log($"✓ Multi ID: {multiId}");
        Debug.Log($"✓ Components: {components.Count}");

        // Also create a companion Multi.mul.txt entry
        CreateMultiNameEntry();

        Debug.Log("=== Export Complete ===\n");

        EditorUtility.DisplayDialog(
            "Export Complete",
            $"Multi blueprint exported successfully!\n\n" +
            $"File: {filename}\n" +
            $"Multi ID: {multiId}\n" +
            $"Components: {components.Count}\n\n" +
            $"Output: {outputPath}\n\n" +
            $"The blueprint is ready to use in CentrED!",
            "OK"
        );
    }

    void CreateMultiNameEntry()
    {
        string namesPath = Path.Combine(outputPath, "Multi.mul.txt");
        string entry = $"{multiId},{multiName}";

        // Read existing file if it exists
        List<string> existingLines = new List<string>();
        if (File.Exists(namesPath))
        {
            existingLines = File.ReadAllLines(namesPath).ToList();

            // Check if this multi ID already exists
            for (int i = 0; i < existingLines.Count; i++)
            {
                if (existingLines[i].StartsWith($"{multiId},"))
                {
                    existingLines[i] = entry; // Update existing entry
                    File.WriteAllLines(namesPath, existingLines);
                    Debug.Log($"✓ Updated multi name entry in {namesPath}");
                    return;
                }
            }
        }
        else
        {
            existingLines.Add("#This file contains names for multis from Multi.mul file");
        }

        // Add new entry
        existingLines.Add(entry);
        File.WriteAllLines(namesPath, existingLines);
        Debug.Log($"✓ Added multi name entry to {namesPath}");
    }

    void OnDestroy()
    {
        // Note: Don't auto-cleanup grid on window close - user might want to keep it
    }
}
