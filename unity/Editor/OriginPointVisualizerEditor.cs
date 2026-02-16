using UnityEngine;
using UnityEditor;

/// <summary>
/// Custom editor for OriginPointVisualizer
/// Adds convenient buttons and better display of calculated offsets
/// </summary>
[CustomEditor(typeof(OriginPointVisualizer))]
public class OriginPointVisualizerEditor : Editor
{
    private SerializedProperty originPointProp;
    private SerializedProperty customOriginXProp;
    private SerializedProperty customOriginYProp;
    private SerializedProperty showTileGridProp;
    private SerializedProperty showCameraPositionProp;
    private SerializedProperty showTileFootprintProp;
    private SerializedProperty gridSizeProp;
    private SerializedProperty autoCalculateOffsetsProp;
    private SerializedProperty calculatedOffsetXProp;
    private SerializedProperty calculatedOffsetYProp;

    private void OnEnable()
    {
        originPointProp = serializedObject.FindProperty("originPoint");
        customOriginXProp = serializedObject.FindProperty("customOriginX");
        customOriginYProp = serializedObject.FindProperty("customOriginY");
        showTileGridProp = serializedObject.FindProperty("showTileGrid");
        showCameraPositionProp = serializedObject.FindProperty("showCameraPosition");
        showTileFootprintProp = serializedObject.FindProperty("showTileFootprint");
        gridSizeProp = serializedObject.FindProperty("gridSize");
        autoCalculateOffsetsProp = serializedObject.FindProperty("autoCalculateOffsets");
        calculatedOffsetXProp = serializedObject.FindProperty("calculatedOffsetX");
        calculatedOffsetYProp = serializedObject.FindProperty("calculatedOffsetY");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        OriginPointVisualizer visualizer = (OriginPointVisualizer)target;

        // Header
        EditorGUILayout.LabelField("Origin Point Visualizer", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        // Origin Point Configuration
        EditorGUILayout.LabelField("Origin Point Configuration", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(originPointProp);

        if (originPointProp.enumValueIndex == (int)OriginPointVisualizer.OriginPoint.Custom)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(customOriginXProp);
            EditorGUILayout.PropertyField(customOriginYProp);
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space();

        // Visualization Settings
        EditorGUILayout.LabelField("Visualization Settings", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(showTileGridProp);
        EditorGUILayout.PropertyField(showCameraPositionProp);
        EditorGUILayout.PropertyField(showTileFootprintProp);
        EditorGUILayout.PropertyField(gridSizeProp);

        EditorGUILayout.Space();

        // Auto-Calculate Offsets Section
        EditorGUILayout.LabelField("Auto-Calculate Offsets from Position", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Enable this to automatically calculate sprite offsets based on where you position the object in Unity. " +
            "Move the object to align it visually, then use the calculated offsets in StaticItemRenderer!",
            MessageType.Info
        );

        EditorGUILayout.PropertyField(autoCalculateOffsetsProp);

        if (autoCalculateOffsetsProp.boolValue)
        {
            EditorGUILayout.Space();

            // Show current position
            Vector3 pos = visualizer.transform.position;
            EditorGUILayout.LabelField("Current Position:", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField($"X: {pos.x:F3}   Y: {pos.y:F3}   Z: {pos.z:F3}");
            EditorGUI.indentLevel--;

            EditorGUILayout.Space();

            // Show calculated offsets in a highlighted box
            GUI.backgroundColor = new Color(0.8f, 0.5f, 1.0f); // Purple tint
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUI.backgroundColor = Color.white;

            EditorGUILayout.LabelField("Calculated Sprite Offsets:", EditorStyles.boldLabel);

            EditorGUI.indentLevel++;

            // Display the calculated values (read-only)
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Offset X:", GUILayout.Width(80));
            EditorGUILayout.SelectableLabel(calculatedOffsetXProp.intValue.ToString(), EditorStyles.textField, GUILayout.Height(18));
            EditorGUILayout.LabelField("pixels", GUILayout.Width(50));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Offset Y:", GUILayout.Width(80));
            EditorGUILayout.SelectableLabel(calculatedOffsetYProp.intValue.ToString(), EditorStyles.textField, GUILayout.Height(18));
            EditorGUILayout.LabelField("pixels", GUILayout.Width(50));
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;

            EditorGUILayout.Space();

            // Copy button
            if (GUILayout.Button("Copy Offsets to Clipboard", GUILayout.Height(30)))
            {
                string offsetText = $"X: {calculatedOffsetXProp.intValue}, Y: {calculatedOffsetYProp.intValue}";
                GUIUtility.systemCopyBuffer = offsetText;
                Debug.Log($"[OriginPointVisualizer] Copied offsets to clipboard: {offsetText}");
                EditorUtility.DisplayDialog("Offsets Copied",
                    $"Sprite offsets copied to clipboard:\n\nOffset X: {calculatedOffsetXProp.intValue}\nOffset Y: {calculatedOffsetYProp.intValue}\n\n" +
                    "Paste these values into StaticItemRenderer's Custom Origin fields!",
                    "OK");
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space();

            // Instructions
            EditorGUILayout.HelpBox(
                "HOW TO USE:\n" +
                "1. Move this object in the Scene view to position it where you want\n" +
                "2. Offsets are calculated automatically as you move\n" +
                "3. Click 'Copy Offsets to Clipboard' above\n" +
                "4. In StaticItemRenderer, set Origin Point to 'Custom'\n" +
                "5. Paste the X and Y offset values\n" +
                "6. Render your sprite!",
                MessageType.None
            );

            EditorGUILayout.Space();

            // Reset to origin button
            if (GUILayout.Button("Reset Position to Origin (0,0,0)"))
            {
                Undo.RecordObject(visualizer.transform, "Reset Position");
                visualizer.transform.position = Vector3.zero;
                EditorUtility.SetDirty(visualizer.transform);
                SceneView.RepaintAll();
            }
        }

        serializedObject.ApplyModifiedProperties();

        // Force scene view repaint when inspector changes
        if (GUI.changed)
        {
            SceneView.RepaintAll();
        }
    }
}
