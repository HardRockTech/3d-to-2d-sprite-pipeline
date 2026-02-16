using UnityEngine;
using UnityEditor;

namespace ArenaTeleport
{
    /// <summary>
    /// Simple test to verify the tile grid is working
    /// </summary>
    public class TileGridTest : EditorWindow
    {
        [MenuItem("Arena Teleport/Test: Draw Test Cube at Origin")]
        private static void DrawTestCube()
        {
            // Create a test cube at origin
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "TEST_TILE_REFERENCE";
            cube.transform.position = Vector3.zero;
            cube.transform.localScale = new Vector3(1f, 1f, 1f); // 1x1x1 = 1 tile

            // Add a material so it's visible
            Material mat = new Material(Shader.Find("Standard"));
            mat.color = Color.red;
            cube.GetComponent<Renderer>().material = mat;

            // Select it and frame it in the scene view
            Selection.activeGameObject = cube;
            SceneView.lastActiveSceneView.FrameSelected();

            Debug.Log("*** TEST CUBE CREATED ***");
            Debug.Log("A red 1x1x1 cube (= 1 tile) has been created at origin (0,0,0)");
            Debug.Log("If the grid is working, you should see it aligned with one grid cell");
            Debug.Log("Each cyan grid square should match the size of this cube");
        }

        [MenuItem("Arena Teleport/Test: Show Grid Status")]
        private static void ShowGridStatus()
        {
            Debug.Log("=== TILE GRID VISUALIZER STATUS ===");
            Debug.Log("Looking for cyan grid lines at origin (0,0,0)");
            Debug.Log("Make sure:");
            Debug.Log("  1. You're viewing the SCENE window (not Game window)");
            Debug.Log("  2. Navigate to origin (0,0,0) - press F to frame selected object");
            Debug.Log("  3. The grid is enabled: Arena Teleport > Toggle Tile Grid Visualizer");
            Debug.Log("===================================");

            // Force scene view to origin
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.pivot = Vector3.zero;
                SceneView.lastActiveSceneView.size = 10f;
                SceneView.lastActiveSceneView.Repaint();
                Debug.Log("Scene view moved to origin!");
            }
        }
    }
}
