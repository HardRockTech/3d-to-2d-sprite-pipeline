using UnityEngine;
using UnityEditor;
using System.IO;

/// <summary>
/// Debug tool to visualize and verify sprite offset calculations
/// Helps identify where the breakdown occurs in the pipeline
/// </summary>
public class OffsetDebugger : EditorWindow
{
    private GameObject testObject;
    private Texture2D debugTexture;
    private string lastJsonPath = "";
    private int jsonOffsetX = 0;
    private int jsonOffsetY = 0;

    private static string GetDefaultItemsPath()
    {
        // Project is at Arena/Art/Sprite Generation, go up to Arena root
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        return Path.Combine(projectRoot, "Art", "Source", "Items");
    }

    [MenuItem("Arena Teleport/Debug: Offset Debugger")]
    private static void ShowWindow()
    {
        var window = GetWindow<OffsetDebugger>("Offset Debugger");
        window.minSize = new Vector2(600, 700);
        window.Show();
    }

    private void OnGUI()
    {
        GUILayout.Label("Sprite Offset Debugging Tool", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "This tool helps you understand what's happening at each stage of the offset calculation pipeline.",
            MessageType.Info
        );

        GUILayout.Space(10);

        // Step 1: Unity Object Position
        DrawSectionHeader("STEP 1: Unity Object Position");
        testObject = (GameObject)EditorGUILayout.ObjectField("Test Object:", testObject, typeof(GameObject), true);

        if (testObject != null)
        {
            Vector3 pos = testObject.transform.position;
            EditorGUILayout.LabelField("Unity Position:", $"X: {pos.x:F3}, Y: {pos.y:F3}, Z: {pos.z:F3}");

            // Check if it has visualizer
            OriginPointVisualizer visualizer = testObject.GetComponent<OriginPointVisualizer>();
            if (visualizer != null)
            {
                int calcX, calcY;
                visualizer.GetCalculatedOffsets(out calcX, out calcY);

                GUI.backgroundColor = new Color(0.5f, 1f, 0.5f);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUI.backgroundColor = Color.white;

                EditorGUILayout.LabelField("✓ OriginPointVisualizer Present", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Calculated Offsets:");
                EditorGUILayout.LabelField($"  X: {calcX} pixels");
                EditorGUILayout.LabelField($"  Y: {calcY} pixels");

                EditorGUILayout.EndVertical();
            }
            else
            {
                EditorGUILayout.HelpBox("⚠ No OriginPointVisualizer component found", MessageType.Warning);
            }
        }

        GUILayout.Space(10);

        // Step 2: Isometric Projection Math
        DrawSectionHeader("STEP 2: Isometric Projection Math");
        if (testObject != null)
        {
            Vector3 pos = testObject.transform.position;
            float angleRad = 45f * Mathf.Deg2Rad;

            // Show the math
            float screenX = (pos.x - pos.z) * Mathf.Cos(angleRad);
            float screenY = pos.y - (pos.x + pos.z) * Mathf.Sin(angleRad) * 0.5f;

            EditorGUILayout.LabelField("Isometric Camera (45°):");
            EditorGUILayout.LabelField($"  screenX = (x - z) × cos(45°)");
            EditorGUILayout.LabelField($"         = ({pos.x:F3} - {pos.z:F3}) × 0.707");
            EditorGUILayout.LabelField($"         = {screenX:F3} Unity units");
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField($"  screenY = y - (x + z) × sin(45°) × 0.5");
            EditorGUILayout.LabelField($"         = {pos.y:F3} - ({pos.x:F3} + {pos.z:F3}) × 0.354");
            EditorGUILayout.LabelField($"         = {screenY:F3} Unity units");

            EditorGUILayout.Space(5);

            // Convert to pixels
            float pixelX = screenX * 32f;
            float pixelY = screenY * 32f;

            EditorGUILayout.LabelField("Convert to Pixels (× 32):");
            EditorGUILayout.LabelField($"  Pixel Offset X: {pixelX:F1} → {Mathf.RoundToInt(pixelX)} px");
            EditorGUILayout.LabelField($"  Pixel Offset Y: {pixelY:F1} → {Mathf.RoundToInt(pixelY)} px");
        }

        GUILayout.Space(10);

        // Step 3: JSON Metadata
        DrawSectionHeader("STEP 3: JSON Metadata (After Render)");

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Last Rendered JSON:", GUILayout.Width(150));
        if (GUILayout.Button("Load JSON", GUILayout.Width(100)))
        {
            string path = EditorUtility.OpenFilePanel("Select JSON File", GetDefaultItemsPath(), "json");
            if (!string.IsNullOrEmpty(path))
            {
                LoadJsonFile(path);
            }
        }
        EditorGUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(lastJsonPath))
        {
            EditorGUILayout.LabelField($"File: {Path.GetFileName(lastJsonPath)}");
            EditorGUILayout.LabelField($"Offset X: {jsonOffsetX} pixels");
            EditorGUILayout.LabelField($"Offset Y: {jsonOffsetY} pixels");

            // Compare with Unity calculation
            if (testObject != null)
            {
                OriginPointVisualizer visualizer = testObject.GetComponent<OriginPointVisualizer>();
                if (visualizer != null)
                {
                    int calcX, calcY;
                    visualizer.GetCalculatedOffsets(out calcX, out calcY);

                    if (calcX == jsonOffsetX && calcY == jsonOffsetY)
                    {
                        EditorGUILayout.HelpBox("✓ JSON matches Unity calculation!", MessageType.Info);
                    }
                    else
                    {
                        EditorGUILayout.HelpBox(
                            $"✗ MISMATCH!\nUnity: ({calcX}, {calcY})\nJSON: ({jsonOffsetX}, {jsonOffsetY})",
                            MessageType.Error
                        );
                    }
                }
            }
        }

        GUILayout.Space(10);

        // Step 4: Understanding Offsets
        DrawSectionHeader("STEP 4: How Offsets Work in CentrED/Client");

        EditorGUILayout.HelpBox(
            "OFFSET COORDINATE SYSTEM:\n\n" +
            "• Offset (0, 0) = Sprite renders at exact tile position\n" +
            "• Positive X = Shift sprite RIGHT\n" +
            "• Negative X = Shift sprite LEFT\n" +
            "• Positive Y = Shift sprite DOWN\n" +
            "• Negative Y = Shift sprite UP\n\n" +
            "TILE POSITION:\n" +
            "When you place a static at tile (X, Y) in CentrED, the client:\n" +
            "1. Calculates the pixel position of that tile\n" +
            "2. Adds the sprite's offsetX and offsetY\n" +
            "3. Renders the sprite at that final position",
            MessageType.None
        );

        GUILayout.Space(10);

        // Step 5: Visual Debug
        DrawSectionHeader("STEP 5: Visual Reference");

        if (GUILayout.Button("Create Test Marker at Origin", GUILayout.Height(30)))
        {
            CreateTestMarker();
        }

        EditorGUILayout.HelpBox(
            "DEBUGGING CHECKLIST:\n\n" +
            "1. Is Unity object at the position you expect?\n" +
            "   → Check 'Unity Position' above\n\n" +
            "2. Are the calculated offsets correct for that position?\n" +
            "   → Check 'Isometric Projection Math' above\n\n" +
            "3. Does the JSON file contain those offsets?\n" +
            "   → Load the JSON and verify\n\n" +
            "4. Is CentrED reading the CAA file correctly?\n" +
            "   → Check CentrED's static item properties\n\n" +
            "5. Where is the tile grid in CentrED?\n" +
            "   → The grid you see might not match tile boundaries",
            MessageType.Info
        );

        GUILayout.Space(10);

        // Expected Results
        DrawSectionHeader("EXPECTED BEHAVIOR");

        EditorGUILayout.LabelField("Object at Unity (0, 0, 0):", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("  → Offsets should be: (0, 0)");
        EditorGUILayout.LabelField("  → In CentrED: Sprite bottom-center at tile position");
        EditorGUILayout.Space(5);

        EditorGUILayout.LabelField("Object at Unity (1, 0, 0):", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("  → Offsets should be: (23, 0) approximately");
        EditorGUILayout.LabelField("  → In CentrED: Sprite shifted 23px right");
        EditorGUILayout.Space(5);

        EditorGUILayout.LabelField("Object at Unity (0, 1, 0):", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("  → Offsets should be: (0, 32) approximately");
        EditorGUILayout.LabelField("  → In CentrED: Sprite shifted 32px down");
    }

    private void DrawSectionHeader(string title)
    {
        GUILayout.Space(5);
        GUI.backgroundColor = new Color(0.3f, 0.3f, 0.3f);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUI.backgroundColor = Color.white;
        EditorGUILayout.LabelField(title, EditorStyles.whiteLargeLabel);
        EditorGUILayout.EndVertical();
        GUILayout.Space(5);
    }

    private void LoadJsonFile(string path)
    {
        lastJsonPath = path;

        try
        {
            string json = File.ReadAllText(path);

            // Simple parsing (looking for "offsetX": and "offsetY":)
            string[] lines = json.Split('\n');
            foreach (string line in lines)
            {
                if (line.Contains("\"offsetX\":"))
                {
                    string numStr = line.Split(':')[1].Trim().TrimEnd(',');
                    jsonOffsetX = int.Parse(numStr);
                }
                else if (line.Contains("\"offsetY\":"))
                {
                    string numStr = line.Split(':')[1].Trim().TrimEnd(',');
                    jsonOffsetY = int.Parse(numStr);
                }
            }

            Debug.Log($"[OffsetDebugger] Loaded JSON: offsetX={jsonOffsetX}, offsetY={jsonOffsetY}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[OffsetDebugger] Failed to load JSON: {e.Message}");
        }
    }

    private void CreateTestMarker()
    {
        // Create a small sphere at origin for visual reference
        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        marker.name = "TEST_ORIGIN_MARKER";
        marker.transform.position = Vector3.zero;
        marker.transform.localScale = Vector3.one * 0.2f;

        Material mat = new Material(Shader.Find("Standard"));
        mat.color = Color.cyan;
        marker.GetComponent<Renderer>().material = mat;

        Selection.activeGameObject = marker;
        SceneView.lastActiveSceneView.FrameSelected();

        Debug.Log("[OffsetDebugger] Created test marker at origin (0,0,0)");
    }
}
