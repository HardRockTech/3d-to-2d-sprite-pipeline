using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Visualizes the sprite origin point in the Unity Scene view
/// Attach this to your render target object to see where the anchor point will be
///
/// Usage:
/// 1. Select your object in the hierarchy
/// 2. Right-click → Arena Teleport → Add Origin Point Visualizer
/// 3. Configure the origin point to match your StaticItemRenderer settings
/// 4. See the visualization in the Scene view
/// </summary>
[ExecuteInEditMode]
public class OriginPointVisualizer : MonoBehaviour
{
    // Origin point enum (matches StaticItemRenderer.OriginPoint)
    public enum OriginPoint
    {
        BottomCenter,  // Default - sprite bottom aligns with tile, centered horizontally
        BottomLeft,    // Bottom-left corner of sprite at tile position
        BottomRight,   // Bottom-right corner of sprite at tile position
        Center,        // Sprite center at tile position
        TopCenter,     // Top-center of sprite at tile position
        Custom         // User-defined pixel offset
    }

    [Header("Origin Point Configuration")]
    [Tooltip("Match this with the StaticItemRenderer origin point setting")]
    public OriginPoint originPoint = OriginPoint.BottomCenter;

    [Tooltip("Custom offset X (only used when Origin Point is Custom)")]
    public int customOriginX = 0;

    [Tooltip("Custom offset Y (only used when Origin Point is Custom)")]
    public int customOriginY = 0;

    [Header("Visualization Settings")]
    [Tooltip("Show the tile grid at the origin")]
    public bool showTileGrid = true;

    [Tooltip("Show the render camera position")]
    public bool showCameraPosition = true;

    [Tooltip("Show tile footprint overlay")]
    public bool showTileFootprint = true;

    [Tooltip("Size of the visualization grid")]
    public float gridSize = 5f;

    [Header("Auto-Calculate Offsets from Position")]
    [Tooltip("Calculate sprite offsets based on object's position in Unity")]
    public bool autoCalculateOffsets = true;

    [Tooltip("Calculated pixel offset X (read-only, copy to StaticItemRenderer)")]
    [SerializeField] private int calculatedOffsetX = 0;

    [Tooltip("Calculated pixel offset Y (read-only, copy to StaticItemRenderer)")]
    [SerializeField] private int calculatedOffsetY = 0;

    // Constants matching the rendering system
    private const float TILE_SIZE = 1.0f; // 1 Unity unit = 32 pixels in game
    private const float ORTHO_SIZE = 8.0f; // Camera orthographic size
    private const int RENDER_SIZE = 512; // Render texture size in pixels
    private const float CAMERA_ANGLE = 45f; // Camera angle in degrees
    // Therefore: 32 pixels = (32/512) * 16 = 1 Unity unit

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        DrawOriginPointVisualization();
    }

    private void OnDrawGizmosSelected()
    {
        DrawOriginPointVisualization();
    }

    private void DrawOriginPointVisualization()
    {
        if (!enabled) return;

        // Calculate offsets from position if enabled
        if (autoCalculateOffsets)
        {
            CalculateOffsetsFromPosition();
        }

        // Draw tile position (at world origin)
        Vector3 tilePos = Vector3.zero;

        // Draw tile grid
        if (showTileGrid)
        {
            Gizmos.color = new Color(0.5f, 0.5f, 0.5f, 0.3f);
            DrawGrid(tilePos, gridSize);
        }

        // Draw tile position marker
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(tilePos, 0.1f);
        Handles.Label(tilePos + Vector3.up * 0.2f, "Tile Position", EditorStyles.whiteBoldLabel);

        // Calculate and draw origin point based on configuration
        Vector3 originPos = CalculateOriginPoint();

        // Draw origin point marker
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(originPos, 0.15f);
        Gizmos.DrawLine(tilePos, originPos);

        // Draw label
        string label = $"Origin: {originPoint}";
        if (originPoint == OriginPoint.Custom)
        {
            label += $"\n({customOriginX}, {customOriginY})";
        }
        Handles.Label(originPos + Vector3.up * 0.3f, label, EditorStyles.whiteBoldLabel);

        // Draw object bounds preview
        DrawBoundsPreview();

        // Draw tile footprint overlay
        if (showTileFootprint)
        {
            DrawTileFootprintOverlay();
        }

        // Draw camera position if enabled
        if (showCameraPosition)
        {
            DrawCameraPosition();
        }
    }

    private Vector3 CalculateOriginPoint()
    {
        // Get the renderer bounds of the object
        Renderer renderer = GetComponent<Renderer>();
        if (renderer == null)
        {
            renderer = GetComponentInChildren<Renderer>();
        }

        if (renderer == null)
        {
            return Vector3.zero;
        }

        Bounds bounds = renderer.bounds;

        // Calculate origin point based on configuration
        Vector3 origin = Vector3.zero;

        switch (originPoint)
        {
            case OriginPoint.BottomCenter:
                // Bottom-center of bounds
                origin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                break;

            case OriginPoint.BottomLeft:
                // Bottom-left corner
                origin = new Vector3(bounds.min.x, bounds.min.y, bounds.max.z);
                break;

            case OriginPoint.BottomRight:
                // Bottom-right corner
                origin = new Vector3(bounds.max.x, bounds.min.y, bounds.min.z);
                break;

            case OriginPoint.Center:
                // Center of bounds
                origin = bounds.center;
                break;

            case OriginPoint.TopCenter:
                // Top-center
                origin = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                break;

            case OriginPoint.Custom:
                // Custom offset from world origin
                // Note: In Unity 3D space, we approximate the 2D pixel offsets
                float scale = 0.1f; // Scale factor for visualization
                origin = new Vector3(customOriginX * scale, customOriginY * scale, 0);
                break;
        }

        return origin;
    }

    private void DrawTileFootprintOverlay()
    {
        Renderer renderer = GetComponent<Renderer>();
        if (renderer == null)
        {
            renderer = GetComponentInChildren<Renderer>();
        }

        if (renderer == null) return;

        Bounds bounds = renderer.bounds;

        // Calculate tile footprint in game tiles (32x32 pixels each = 1x1 Unity units)
        float widthInTiles = bounds.size.x / TILE_SIZE;
        float depthInTiles = bounds.size.z / TILE_SIZE;
        float heightInTiles = bounds.size.y / TILE_SIZE;

        // Round up to get tile coverage
        int tilesX = Mathf.CeilToInt(Mathf.Abs(widthInTiles));
        int tilesZ = Mathf.CeilToInt(Mathf.Abs(depthInTiles));
        int tilesY = Mathf.CeilToInt(Mathf.Abs(heightInTiles));

        // Draw footprint rectangles at ground level showing tile coverage
        Vector3 footprintCenter = new Vector3(bounds.center.x, 0.01f, bounds.center.z); // Slightly above ground
        Vector3 footprintSize = new Vector3(tilesX * TILE_SIZE, 0.01f, tilesZ * TILE_SIZE);

        // Draw semi-transparent footprint overlay
        Handles.color = new Color(1f, 0.5f, 0f, 0.3f); // Orange with transparency

        // Draw filled rectangle at ground level
        Vector3[] footprintCorners = new Vector3[4]
        {
            footprintCenter + new Vector3(-footprintSize.x/2, 0, -footprintSize.z/2),
            footprintCenter + new Vector3(footprintSize.x/2, 0, -footprintSize.z/2),
            footprintCenter + new Vector3(footprintSize.x/2, 0, footprintSize.z/2),
            footprintCenter + new Vector3(-footprintSize.x/2, 0, footprintSize.z/2)
        };

        Handles.DrawSolidRectangleWithOutline(footprintCorners,
            new Color(1f, 0.5f, 0f, 0.2f), // Fill color
            new Color(1f, 0.5f, 0f, 0.8f)  // Outline color
        );

        // Draw tile grid overlay on the footprint
        Handles.color = new Color(1f, 0.7f, 0f, 0.6f);

        // Vertical lines
        for (int i = 0; i <= tilesX; i++)
        {
            float x = footprintCorners[0].x + (i * TILE_SIZE);
            Handles.DrawLine(
                new Vector3(x, 0.01f, footprintCorners[0].z),
                new Vector3(x, 0.01f, footprintCorners[2].z),
                2f
            );
        }

        // Horizontal lines
        for (int i = 0; i <= tilesZ; i++)
        {
            float z = footprintCorners[0].z + (i * TILE_SIZE);
            Handles.DrawLine(
                new Vector3(footprintCorners[0].x, 0.01f, z),
                new Vector3(footprintCorners[1].x, 0.01f, z),
                2f
            );
        }

        // Draw measurement info
        GUIStyle labelStyle = new GUIStyle(EditorStyles.whiteBoldLabel);
        labelStyle.fontSize = 11;
        labelStyle.normal.background = MakeTex(2, 2, new Color(0, 0, 0, 0.7f));
        labelStyle.padding = new RectOffset(4, 4, 2, 2);

        Vector3 labelPos = footprintCenter + new Vector3(0, 0.1f, footprintSize.z/2 + 0.3f);

        string footprintText = $"Tile Footprint: {tilesX} x {tilesZ} tiles\n" +
                              $"Size: {widthInTiles:F2} x {depthInTiles:F2} x {heightInTiles:F2} tiles\n" +
                              $"Unity: {bounds.size.x:F2} x {bounds.size.z:F2} x {bounds.size.y:F2} units\n" +
                              $"Pixels: {widthInTiles*32:F0} x {depthInTiles*32:F0} x {heightInTiles*32:F0} px";

        Handles.Label(labelPos, footprintText, labelStyle);

        // Draw height indicator
        if (bounds.max.y > 0.2f)
        {
            Handles.color = new Color(1f, 0.5f, 0f, 0.5f);
            Handles.DrawLine(
                new Vector3(bounds.center.x, 0, bounds.center.z),
                new Vector3(bounds.center.x, bounds.max.y, bounds.center.z),
                2f
            );

            Handles.Label(
                new Vector3(bounds.center.x + 0.2f, bounds.max.y / 2, bounds.center.z),
                $"Height: {tilesY} tiles\n({heightInTiles:F2} tiles)\n({bounds.size.y:F2} units)",
                labelStyle
            );
        }
    }

    private Texture2D MakeTex(int width, int height, Color color)
    {
        Color[] pixels = new Color[width * height];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = color;
        }

        Texture2D texture = new Texture2D(width, height);
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private void DrawBoundsPreview()
    {
        Renderer renderer = GetComponent<Renderer>();
        if (renderer == null)
        {
            renderer = GetComponentInChildren<Renderer>();
        }

        if (renderer != null)
        {
            Bounds bounds = renderer.bounds;

            // Draw bounds wireframe
            Gizmos.color = new Color(0, 1, 0, 0.3f);
            Gizmos.DrawWireCube(bounds.center, bounds.size);

            // Draw corner markers
            Gizmos.color = Color.green;
            float markerSize = 0.05f;

            // Bottom corners
            Gizmos.DrawWireSphere(new Vector3(bounds.min.x, bounds.min.y, bounds.min.z), markerSize);
            Gizmos.DrawWireSphere(new Vector3(bounds.max.x, bounds.min.y, bounds.min.z), markerSize);
            Gizmos.DrawWireSphere(new Vector3(bounds.min.x, bounds.min.y, bounds.max.z), markerSize);
            Gizmos.DrawWireSphere(new Vector3(bounds.max.x, bounds.min.y, bounds.max.z), markerSize);
        }
    }

    private void DrawCameraPosition()
    {
        // Draw where the isometric camera would be positioned
        float cameraDistance = 15f;
        float cameraAngle = 45f;

        float angleRad = cameraAngle * Mathf.Deg2Rad;
        float camX = 0f;
        float camY = cameraDistance * Mathf.Sin(angleRad);
        float camZ = -cameraDistance * Mathf.Cos(angleRad);

        Vector3 cameraPos = new Vector3(camX, camY, camZ);

        // Draw camera position and view direction
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(cameraPos, 0.3f);
        Gizmos.DrawLine(cameraPos, Vector3.zero);

        Handles.Label(cameraPos + Vector3.up * 0.5f, "Camera Position", EditorStyles.whiteBoldLabel);

        // Draw camera frustum outline
        Gizmos.color = new Color(0, 1, 1, 0.2f);
        DrawCameraFrustum(cameraPos);
    }

    private void DrawCameraFrustum(Vector3 cameraPos)
    {
        // Simple frustum visualization
        float orthoSize = 8f;
        float aspect = 1f; // Square render texture

        Vector3 topLeft = new Vector3(-orthoSize * aspect, orthoSize, 0);
        Vector3 topRight = new Vector3(orthoSize * aspect, orthoSize, 0);
        Vector3 bottomLeft = new Vector3(-orthoSize * aspect, -orthoSize, 0);
        Vector3 bottomRight = new Vector3(orthoSize * aspect, -orthoSize, 0);

        // Draw frustum edges
        Gizmos.DrawLine(cameraPos, topLeft);
        Gizmos.DrawLine(cameraPos, topRight);
        Gizmos.DrawLine(cameraPos, bottomLeft);
        Gizmos.DrawLine(cameraPos, bottomRight);

        // Draw view plane
        Gizmos.DrawLine(topLeft, topRight);
        Gizmos.DrawLine(topRight, bottomRight);
        Gizmos.DrawLine(bottomRight, bottomLeft);
        Gizmos.DrawLine(bottomLeft, topLeft);
    }

    private void DrawGrid(Vector3 center, float size)
    {
        int gridLines = 10;
        float step = size / gridLines;

        for (int i = -gridLines; i <= gridLines; i++)
        {
            // X-axis lines
            Gizmos.DrawLine(
                new Vector3(center.x + i * step, center.y, center.z - size),
                new Vector3(center.x + i * step, center.y, center.z + size)
            );

            // Z-axis lines
            Gizmos.DrawLine(
                new Vector3(center.x - size, center.y, center.z + i * step),
                new Vector3(center.x + size, center.y, center.z + i * step)
            );
        }
    }

    /// <summary>
    /// Public method to get the current calculated offsets
    /// Forces a fresh calculation and returns the values
    /// </summary>
    public void GetCalculatedOffsets(out int offsetX, out int offsetY)
    {
        if (autoCalculateOffsets)
        {
            CalculateOffsetsFromPositionInternal();
        }
        offsetX = calculatedOffsetX;
        offsetY = calculatedOffsetY;
    }

    /// <summary>
    /// Calculates sprite pixel offsets based on object's position in Unity scene
    /// This version includes visualization (Gizmos and Handles) for Scene view
    /// </summary>
    private void CalculateOffsetsFromPosition()
    {
        // Do the actual calculation
        CalculateOffsetsFromPositionInternal();

        // Get object's position for visualization
        Vector3 worldPos = transform.position;

#if UNITY_EDITOR
        // Draw visualization (only works in OnDrawGizmos context)
        // Draw a line from origin to object position to show the offset visually
        Gizmos.color = new Color(1f, 0f, 1f, 0.5f); // Magenta
        Gizmos.DrawLine(Vector3.zero, worldPos);

        // Draw label showing calculated offsets
        GUIStyle offsetStyle = new GUIStyle(EditorStyles.whiteBoldLabel);
        offsetStyle.fontSize = 12;
        offsetStyle.normal.background = MakeTex(2, 2, new Color(0.5f, 0f, 0.5f, 0.8f)); // Purple background
        offsetStyle.padding = new RectOffset(6, 6, 4, 4);

        string offsetText = $"AUTO OFFSET\n" +
                           $"Position: ({worldPos.x:F2}, {worldPos.y:F2}, {worldPos.z:F2})\n" +
                           $"Sprite Offset: ({calculatedOffsetX}, {calculatedOffsetY}) px\n" +
                           $"Use these values in StaticItemRenderer!";

        Vector3 labelPos = worldPos + Vector3.up * 1f;
        Handles.Label(labelPos, offsetText, offsetStyle);

        // Also draw at a fixed position in scene for easy reading
        Handles.Label(Vector3.up * 6f,
            $"CALCULATED OFFSETS:\nX: {calculatedOffsetX}px  Y: {calculatedOffsetY}px",
            offsetStyle);
#endif
    }

    /// <summary>
    /// Internal calculation method without any visualization
    /// Safe to call from anywhere, not just OnDrawGizmos
    /// </summary>
    private void CalculateOffsetsFromPositionInternal()
    {
        // Get object's position relative to origin (tile 0,0)
        Vector3 worldPos = transform.position;

        // Convert Unity world position to 2D sprite render offset
        // The camera is at 45 degrees, orthographic projection
        // 1 Unity unit = 32 pixels in the render

        // For isometric 45-degree camera:
        // - X movement in Unity moves horizontally in render
        // - Z movement in Unity moves horizontally in render (opposite direction)
        // - Y movement in Unity moves vertically in render

        // Calculate isometric projection
        // At 45 degrees: X and Z combine for horizontal screen position
        float angleRad = CAMERA_ANGLE * Mathf.Deg2Rad;

        // Isometric projection formulas
        // screenX = (worldX - worldZ) * cos(45°)
        // screenY = worldY - (worldX + worldZ) * sin(45°)

        // Simplified for 45 degrees (cos(45°) = sin(45°) ≈ 0.707):
        float screenX = (worldPos.x - worldPos.z) * Mathf.Cos(angleRad);
        float screenY = worldPos.y - (worldPos.x + worldPos.z) * Mathf.Sin(angleRad) * 0.5f;

        // Convert to pixels (1 Unity unit = 32 pixels)
        float pixelsPerUnit = 32f; // This matches TILE_SIZE = 1 Unity unit = 32 pixels

        calculatedOffsetX = Mathf.RoundToInt(screenX * pixelsPerUnit);
        calculatedOffsetY = Mathf.RoundToInt(screenY * pixelsPerUnit);
    }
#endif
}
