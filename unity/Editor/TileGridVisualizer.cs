using UnityEngine;
using UnityEditor;

namespace ArenaTeleport
{
    /// <summary>
    /// Draws a reference grid in the Unity Scene view that represents game tile scale.
    /// Each grid cell = 1x1 Unity unit = 32x32 pixels in the game client.
    /// This helps visualize how many tiles a sprite will occupy when placed in CentrED.
    /// </summary>
    [InitializeOnLoad]
    public class TileGridVisualizer
    {
        // Grid settings
        private const float TILE_SIZE = 1.0f; // 1 Unity unit = 32 pixels in game
        private const int GRID_EXTENT = 10; // Show 10 tiles in each direction from center

        // Visual settings
        private static bool isEnabled = false; // Disabled by default - toggle via Arena Teleport menu
        private static Color gridColor = new Color(0.0f, 1.0f, 1.0f, 1.0f); // Bright Cyan
        private static Color centerLineColor = new Color(1.0f, 0.5f, 0.0f, 1.0f); // Orange
        private static Color originColor = new Color(1.0f, 1.0f, 0.0f, 1.0f); // Yellow
        internal static float gridAlpha = 1.0f; // Full opacity to start (internal for settings window)
        internal static float gridDepthOffset = 0f; // How far behind objects (positive = behind, negative = in front)

        static TileGridVisualizer()
        {
            // Subscribe to Scene view drawing
            SceneView.duringSceneGui += OnSceneGUI;

            // Force immediate scene view repaint
            EditorApplication.delayCall += () =>
            {
                Debug.Log("[TileGridVisualizer] *** INITIALIZED *** Grid should now be visible in Scene view!");
                Debug.Log("[TileGridVisualizer] If you don't see a cyan grid, make sure:");
                Debug.Log("[TileGridVisualizer]   1. You're looking at SCENE view (not Game view)");
                Debug.Log("[TileGridVisualizer]   2. Your camera is near the origin (0,0,0)");
                Debug.Log("[TileGridVisualizer]   3. Toggle it: Menu > Arena Teleport > Toggle Tile Grid Visualizer");
                SceneView.RepaintAll();
            };
        }

        [MenuItem("Arena Teleport/Toggle Tile Grid Visualizer", false, 100)]
        private static void ToggleGrid()
        {
            isEnabled = !isEnabled;
            string status = isEnabled ? "ENABLED ✓" : "DISABLED ✗";
            Debug.Log($"[TileGridVisualizer] Grid {status}");
            SceneView.RepaintAll();
        }

        [MenuItem("Arena Teleport/Toggle Tile Grid Visualizer", true)]
        private static bool ToggleGridValidate()
        {
            Menu.SetChecked("Arena Teleport/Toggle Tile Grid Visualizer", isEnabled);
            return true;
        }

        [MenuItem("Arena Teleport/Tile Grid Settings")]
        private static void OpenSettings()
        {
            TileGridSettingsWindow.ShowWindow();
        }

        private static void OnSceneGUI(SceneView sceneView)
        {
            if (!isEnabled) return;

            // Ensure we're in the Repaint phase for drawing
            if (Event.current.type == EventType.Repaint)
            {
                // Draw the grid at world origin (where sprites are placed)
                DrawTileGrid();
            }
        }

        private static void DrawTileGrid()
        {
            Handles.BeginGUI();
            Handles.EndGUI();

            // Set up colors
            Color mainGridColor = new Color(gridColor.r, gridColor.g, gridColor.b, gridColor.a * gridAlpha);

            // Draw grid on the ground plane (XZ plane, Y=0)
            // This is the plane where objects sit and tiles are positioned
            DrawGroundPlaneGrid(mainGridColor);

            // Draw vertical reference at origin
            DrawOriginMarker();
        }

        private static void DrawGroundPlaneGrid(Color color)
        {
            // Get the Scene view camera to orient grid perpendicular to view
            SceneView sceneView = SceneView.lastActiveSceneView;
            if (sceneView == null) return;

            // Calculate grid orientation perpendicular to camera view
            // For isometric camera at 45 degrees, we want the grid to face the camera
            Vector3 cameraForward = sceneView.camera.transform.forward;
            Vector3 cameraUp = sceneView.camera.transform.up;
            Vector3 cameraRight = sceneView.camera.transform.right;

            // Grid center at origin, offset along camera forward to position it behind/in front of objects
            Vector3 gridCenter = Vector3.zero;
            float gridDepth = gridDepthOffset; // Use the static depth offset setting

            Handles.color = color;

            float minX = -GRID_EXTENT * TILE_SIZE;
            float maxX = GRID_EXTENT * TILE_SIZE;
            float minY = -GRID_EXTENT * TILE_SIZE;
            float maxY = GRID_EXTENT * TILE_SIZE;

            // Draw vertical lines (parallel to camera up)
            for (int i = -GRID_EXTENT; i <= GRID_EXTENT; i++)
            {
                float x = i * TILE_SIZE;

                // Calculate line endpoints in camera space
                Vector3 bottom = gridCenter + (cameraRight * x) + (cameraUp * minY) + (cameraForward * gridDepth);
                Vector3 top = gridCenter + (cameraRight * x) + (cameraUp * maxY) + (cameraForward * gridDepth);

                // Use thicker/brighter line for center axes
                if (i == 0)
                {
                    Handles.color = centerLineColor;
                    Handles.DrawLine(bottom, top, 3f);
                    Handles.color = color;
                }
                else
                {
                    Handles.DrawLine(bottom, top, 1f);
                }
            }

            // Draw horizontal lines (parallel to camera right)
            for (int i = -GRID_EXTENT; i <= GRID_EXTENT; i++)
            {
                float y = i * TILE_SIZE;

                // Calculate line endpoints in camera space
                Vector3 left = gridCenter + (cameraRight * minX) + (cameraUp * y) + (cameraForward * gridDepth);
                Vector3 right = gridCenter + (cameraRight * maxX) + (cameraUp * y) + (cameraForward * gridDepth);

                // Use thicker/brighter line for center axes
                if (i == 0)
                {
                    Handles.color = centerLineColor;
                    Handles.DrawLine(left, right, 3f);
                    Handles.color = color;
                }
                else
                {
                    Handles.DrawLine(left, right, 1f);
                }
            }

            // Draw tile size labels at key positions
            DrawTileLabels(cameraRight, cameraUp, cameraForward, gridCenter, gridDepth);
        }

        private static void DrawOriginMarker()
        {
            SceneView sceneView = SceneView.lastActiveSceneView;
            if (sceneView == null) return;

            Vector3 cameraUp = sceneView.camera.transform.up;

            // Draw a line at world origin to show where sprites are positioned
            // This goes "up" in camera space
            Handles.color = originColor;
            Vector3 origin = Vector3.zero;
            Vector3 markerOffset = cameraUp * 3f; // Extend 3 units in camera up direction

            Handles.DrawLine(origin - markerOffset * 0.5f, origin + markerOffset * 0.5f, 4f);

            // Draw a sphere at the center
            Handles.SphereHandleCap(0, origin, Quaternion.identity, 0.2f, EventType.Repaint);

            // Label it
            Handles.Label(origin + (cameraUp * 0.5f), "Tile Origin (0,0)", EditorStyles.whiteBoldLabel);
        }

        private static void DrawTileLabels(Vector3 cameraRight, Vector3 cameraUp, Vector3 cameraForward, Vector3 gridCenter, float gridDepth)
        {
            // Draw labels showing tile coordinates at grid intersections
            GUIStyle labelStyle = new GUIStyle(EditorStyles.miniLabel);
            labelStyle.normal.textColor = Color.white;
            labelStyle.fontSize = 9;

            // Label every other tile to avoid clutter
            for (int x = -GRID_EXTENT; x <= GRID_EXTENT; x += 2)
            {
                for (int y = -GRID_EXTENT; y <= GRID_EXTENT; y += 2)
                {
                    if (x == 0 && y == 0) continue; // Skip origin (already labeled)

                    // Position in camera-facing grid space
                    Vector3 pos = gridCenter + (cameraRight * x * TILE_SIZE) + (cameraUp * y * TILE_SIZE) + (cameraForward * gridDepth);
                    Handles.Label(pos + (cameraRight * 0.1f), $"({x},{y})", labelStyle);
                }
            }

            // Draw scale reference at corner
            Vector3 scalePos = gridCenter + (cameraRight * GRID_EXTENT * TILE_SIZE) + (cameraUp * -GRID_EXTENT * TILE_SIZE) + (cameraForward * gridDepth);
            Handles.Label(scalePos + (cameraUp * 0.5f),
                $"Scale: 1 grid unit = 1 Unity unit = 32px tile",
                EditorStyles.whiteBoldLabel);
        }

        /// <summary>
        /// Public API to get tile coordinates from Unity world position
        /// </summary>
        public static Vector2Int WorldToTileCoords(Vector3 worldPos)
        {
            return new Vector2Int(
                Mathf.RoundToInt(worldPos.x / TILE_SIZE),
                Mathf.RoundToInt(worldPos.z / TILE_SIZE)
            );
        }

        /// <summary>
        /// Public API to get how many tiles an object occupies
        /// </summary>
        public static Vector2Int GetTileFootprint(Bounds bounds)
        {
            // Project bounds onto XZ plane
            float width = bounds.size.x;
            float depth = bounds.size.z;

            return new Vector2Int(
                Mathf.CeilToInt(width / TILE_SIZE),
                Mathf.CeilToInt(depth / TILE_SIZE)
            );
        }
    }

    /// <summary>
    /// Settings window for the tile grid visualizer
    /// </summary>
    public class TileGridSettingsWindow : EditorWindow
    {
        private static TileGridSettingsWindow window;

        // Local copies of settings for editing
        private static float tempGridAlpha;
        private static float tempDepthOffset;

        public static void ShowWindow()
        {
            window = GetWindow<TileGridSettingsWindow>("Tile Grid Settings");
            window.minSize = new Vector2(350, 300);
            window.Show();

            // Initialize temp values
            tempGridAlpha = TileGridVisualizer.gridAlpha;
            tempDepthOffset = TileGridVisualizer.gridDepthOffset;
        }

        private void OnGUI()
        {
            GUILayout.Label("Tile Grid Visualizer Settings", EditorStyles.boldLabel);
            GUILayout.Space(10);

            EditorGUILayout.HelpBox(
                "The grid is camera-facing and shows game tile scale in Unity. Each grid cell represents one 32x32 pixel tile in CentrED/client.\n\n" +
                "Scale: 1 Unity unit = 32 game pixels\n" +
                "Grid origin (0,0) = where sprites are placed for rendering",
                MessageType.Info
            );

            GUILayout.Space(10);

            GUILayout.Label("Grid Appearance:", EditorStyles.boldLabel);

            // Grid Alpha slider
            tempGridAlpha = EditorGUILayout.Slider("Grid Opacity", tempGridAlpha, 0.1f, 1.0f);
            if (tempGridAlpha != TileGridVisualizer.gridAlpha)
            {
                TileGridVisualizer.gridAlpha = tempGridAlpha;
                SceneView.RepaintAll();
            }

            // Grid Depth Offset slider
            tempDepthOffset = EditorGUILayout.Slider("Grid Depth Offset", tempDepthOffset, -5f, 5f);
            EditorGUILayout.HelpBox("Positive = behind objects, Negative = in front, 0 = at origin", MessageType.None);
            if (tempDepthOffset != TileGridVisualizer.gridDepthOffset)
            {
                TileGridVisualizer.gridDepthOffset = tempDepthOffset;
                SceneView.RepaintAll();
            }

            GUILayout.Space(10);

            GUILayout.Label("Quick Reference:", EditorStyles.boldLabel);
            GUILayout.Label("• Yellow marker = Tile origin (0,0)");
            GUILayout.Label("• Orange lines = Center axes");
            GUILayout.Label("• Cyan grid = Tile boundaries (camera-facing)");
            GUILayout.Label("• Labels = Tile coordinates");
            GUILayout.Label("• Grid orientation = Perpendicular to camera view");

            GUILayout.Space(10);

            if (GUILayout.Button("Reset to Defaults"))
            {
                TileGridVisualizer.gridAlpha = 1.0f;
                TileGridVisualizer.gridDepthOffset = 0f;
                tempGridAlpha = 1.0f;
                tempDepthOffset = 0f;
                SceneView.RepaintAll();
            }

            GUILayout.Space(5);

            if (GUILayout.Button("Close"))
            {
                Close();
            }
        }
    }
}
