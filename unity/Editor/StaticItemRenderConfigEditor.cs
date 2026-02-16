using UnityEngine;
using UnityEditor;

/// <summary>
/// Custom inspector for StaticItemRenderConfig component.
/// Provides a cleaner UI with foldouts and action buttons.
/// </summary>
[CustomEditor(typeof(StaticItemRenderConfig))]
public class StaticItemRenderConfigEditor : Editor
{
    // Foldout states
    private bool showIdentity = true;
    private bool showRenderSettings = true;
    private bool showLighting = true;
    private bool showSlicing = false;
    private bool showShadowMask = false;
    private bool showOffset = false;
    private bool showTiledata = false;
    private bool showTiledataNumeric = false;
    private bool showTiledataFlags = false;
    private bool showTiledataProperties = false;
    private bool showMetadata = false;

    // Serialized properties
    private SerializedProperty itemKey;
    private SerializedProperty itemId;
    private SerializedProperty itemType;
    private SerializedProperty itemDescription;

    private SerializedProperty pixelDensity;
    private SerializedProperty chunkSize;
    private SerializedProperty cameraDistance;
    private SerializedProperty cameraRotation;
    private SerializedProperty orthoSize;

    private SerializedProperty useUnlitRendering;
    private SerializedProperty lightRotationX;
    private SerializedProperty lightRotationZ;
    private SerializedProperty unlitAmbientIntensity;

    private SerializedProperty sliceMode;
    private SerializedProperty offsetX;
    private SerializedProperty offsetY;

    private SerializedProperty tiledata;

    private SerializedProperty lastRenderedTime;
    private SerializedProperty lastOutputPath;
    private SerializedProperty lastSliceCount;

    void OnEnable()
    {
        // Cache serialized properties
        itemKey = serializedObject.FindProperty("itemKey");
        itemId = serializedObject.FindProperty("itemId");
        itemType = serializedObject.FindProperty("itemType");
        itemDescription = serializedObject.FindProperty("itemDescription");

        pixelDensity = serializedObject.FindProperty("pixelDensity");
        chunkSize = serializedObject.FindProperty("chunkSize");
        cameraDistance = serializedObject.FindProperty("cameraDistance");
        cameraRotation = serializedObject.FindProperty("cameraRotation");
        orthoSize = serializedObject.FindProperty("orthoSize");

        useUnlitRendering = serializedObject.FindProperty("useUnlitRendering");
        lightRotationX = serializedObject.FindProperty("lightRotationX");
        lightRotationZ = serializedObject.FindProperty("lightRotationZ");
        unlitAmbientIntensity = serializedObject.FindProperty("unlitAmbientIntensity");

        sliceMode = serializedObject.FindProperty("sliceMode");
        offsetX = serializedObject.FindProperty("offsetX");
        offsetY = serializedObject.FindProperty("offsetY");

        tiledata = serializedObject.FindProperty("tiledata");

        lastRenderedTime = serializedObject.FindProperty("lastRenderedTime");
        lastOutputPath = serializedObject.FindProperty("lastOutputPath");
        lastSliceCount = serializedObject.FindProperty("lastSliceCount");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        StaticItemRenderConfig config = (StaticItemRenderConfig)target;

        // Header
        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField("Static Item Render Configuration", EditorStyles.boldLabel);
        EditorGUILayout.Space(5);

        // Quick Actions
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Quick Actions", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Open Renderer Window", GUILayout.Height(25)))
        {
            EditorWindow.GetWindow<StaticItemRenderer>("Static Item Renderer");
        }

        if (GUILayout.Button("Reset to Defaults", GUILayout.Height(25)))
        {
            Undo.RecordObject(config, "Reset Config to Defaults");
            config.ResetToDefaults();
            EditorUtility.SetDirty(config);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Copy Settings from Selected", GUILayout.Height(25)))
        {
            CopyFromSelected(config);
        }

        GUI.enabled = !string.IsNullOrEmpty(config.lastOutputPath);
        if (GUILayout.Button("Open Output Folder", GUILayout.Height(25)))
        {
            if (System.IO.Directory.Exists(config.lastOutputPath))
            {
                EditorUtility.RevealInFinder(config.lastOutputPath);
            }
            else
            {
                Debug.LogWarning($"Output folder not found: {config.lastOutputPath}");
            }
        }
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // === IDENTITY ===
        showIdentity = EditorGUILayout.Foldout(showIdentity, "Item Identity", true, EditorStyles.foldoutHeader);
        if (showIdentity)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(itemKey);
            EditorGUILayout.PropertyField(itemId);
            EditorGUILayout.PropertyField(itemType);
            EditorGUILayout.PropertyField(itemDescription);

            // Show calculated resolution
            int calcRes = config.CalculatedResolution;
            EditorGUILayout.LabelField("Calculated Resolution", $"{calcRes} x {calcRes} px");
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // === RENDER SETTINGS ===
        showRenderSettings = EditorGUILayout.Foldout(showRenderSettings, "Render Settings", true, EditorStyles.foldoutHeader);
        if (showRenderSettings)
        {
            EditorGUI.indentLevel++;

            EditorGUILayout.PropertyField(pixelDensity, new GUIContent("Pixel Density", "Pixels per world unit"));
            EditorGUILayout.PropertyField(chunkSize, new GUIContent("Chunk Size", "Pixelation factor (1 = no chunking)"));
            EditorGUILayout.PropertyField(cameraDistance);
            EditorGUILayout.PropertyField(cameraRotation, new GUIContent("Camera Rotation", "X=Pitch, Y=Yaw, Z=Roll"));
            EditorGUILayout.PropertyField(orthoSize);

            // Camera presets
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Presets:", GUILayout.Width(60));
            if (GUILayout.Button("Isometric", EditorStyles.miniButton))
            {
                cameraRotation.vector3Value = new Vector3(45f, 45f, 0f);
            }
            if (GUILayout.Button("Top-Down", EditorStyles.miniButton))
            {
                cameraRotation.vector3Value = new Vector3(90f, 0f, 0f);
            }
            if (GUILayout.Button("Front", EditorStyles.miniButton))
            {
                cameraRotation.vector3Value = new Vector3(0f, 0f, 0f);
            }
            if (GUILayout.Button("Side", EditorStyles.miniButton))
            {
                cameraRotation.vector3Value = new Vector3(0f, 90f, 0f);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // === LIGHTING ===
        showLighting = EditorGUILayout.Foldout(showLighting, "Lighting", true, EditorStyles.foldoutHeader);
        if (showLighting)
        {
            EditorGUI.indentLevel++;

            EditorGUILayout.PropertyField(useUnlitRendering, new GUIContent("Unlit/Fullbright"));

            if (config.useUnlitRendering)
            {
                EditorGUILayout.PropertyField(unlitAmbientIntensity, new GUIContent("Unlit Brightness"));
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Light Y rotation is auto-calculated from Camera Y.\n" +
                    "Shadows always fall to the northeast.",
                    MessageType.Info
                );

                EditorGUILayout.PropertyField(lightRotationX, new GUIContent("Light Pitch (X)"));

                // Show calculated Y as read-only
                float calculatedY = config.cameraRotation.y - 45f;
                GUI.enabled = false;
                EditorGUILayout.FloatField(new GUIContent("Light Yaw (Y) - Auto", "Calculated: Camera Y - 45°"), calculatedY);
                GUI.enabled = true;

                EditorGUILayout.PropertyField(lightRotationZ, new GUIContent("Light Roll (Z)"));
            }

            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // === SLICING ===
        showSlicing = EditorGUILayout.Foldout(showSlicing, "Slicing", true, EditorStyles.foldoutHeader);
        if (showSlicing)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(sliceMode);

            if (config.sliceMode != StaticItemRenderConfig.SliceMode.None)
            {
                EditorGUILayout.HelpBox(
                    "Slicing will create multiple items with sequential IDs.\n" +
                    "Edge slices smaller than 32px will be padded with transparency.",
                    MessageType.Info
                );
            }
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // === SHADOW MASK ===
        showShadowMask = EditorGUILayout.Foldout(showShadowMask, "Shadow Mask", true, EditorStyles.foldoutHeader);
        if (showShadowMask)
        {
            EditorGUI.indentLevel++;

            EditorGUILayout.HelpBox(
                "Shadow masks define which parts cast point light shadows.\n" +
                "Creates a clipped mesh from the bottom portion of the object.",
                MessageType.Info);

            GameObject obj = config.gameObject;
            var existingMasks = obj.GetComponentsInChildren<SpriteGeneration.Rendering.ShadowMaskMesh>(true);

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
                        Undo.DestroyObjectImmediate(mask.gameObject);
                        GUIUtility.ExitGUI();
                    }
                    EditorGUILayout.EndHorizontal();
                }

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Regenerate All", GUILayout.Height(22)))
                {
                    float clip = existingMasks[0].clipPercent;
                    foreach (var mask in existingMasks)
                        Undo.DestroyObjectImmediate(mask.gameObject);
                    var created = SpriteGeneration.Rendering.ShadowMaskGenerator.CreateFromClippedMesh(obj, clip);
                    if (created != null)
                        Undo.RegisterCreatedObjectUndo(created, "Regenerate Shadow Mask");
                }
                if (GUILayout.Button("Remove All", GUILayout.Height(22)))
                {
                    foreach (var mask in existingMasks)
                        Undo.DestroyObjectImmediate(mask.gameObject);
                    GUIUtility.ExitGUI();
                }
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                if (GUILayout.Button("Create Shadow Mask", GUILayout.Height(25)))
                {
                    var created = SpriteGeneration.Rendering.ShadowMaskGenerator.CreateFromClippedMesh(obj, 0.10f);
                    if (created != null)
                        Undo.RegisterCreatedObjectUndo(created, "Create Shadow Mask");
                }
            }

            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // === OFFSET ===
        showOffset = EditorGUILayout.Foldout(showOffset, "Sprite Offset", true, EditorStyles.foldoutHeader);
        if (showOffset)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(offsetX, new GUIContent("Offset X (pixels)"));
            EditorGUILayout.PropertyField(offsetY, new GUIContent("Offset Y (pixels)"));
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // === TILEDATA ===
        showTiledata = EditorGUILayout.Foldout(showTiledata, "Tiledata Configuration", true, EditorStyles.foldoutHeader);
        if (showTiledata)
        {
            EditorGUI.indentLevel++;

            // Reset button
            if (GUILayout.Button("Reset Tiledata to Defaults"))
            {
                Undo.RecordObject(config, "Reset Tiledata");
                config.tiledata.ResetToDefaults();
                EditorUtility.SetDirty(config);
            }

            EditorGUILayout.Space(5);

            // Numeric fields
            showTiledataNumeric = EditorGUILayout.Foldout(showTiledataNumeric, "Numeric Fields", true);
            if (showTiledataNumeric)
            {
                EditorGUI.indentLevel++;
                var td = tiledata;
                EditorGUILayout.PropertyField(td.FindPropertyRelative("weight"));
                EditorGUILayout.PropertyField(td.FindPropertyRelative("height"));
                EditorGUILayout.PropertyField(td.FindPropertyRelative("lightIndex"));
                EditorGUILayout.PropertyField(td.FindPropertyRelative("animID"));
                EditorGUILayout.PropertyField(td.FindPropertyRelative("hue"));
                EditorGUILayout.PropertyField(td.FindPropertyRelative("layer"));
                EditorGUILayout.PropertyField(td.FindPropertyRelative("count"));
                EditorGUI.indentLevel--;
            }

            // Flags
            showTiledataFlags = EditorGUILayout.Foldout(showTiledataFlags, "Flags", true);
            if (showTiledataFlags)
            {
                EditorGUI.indentLevel++;
                DrawFlagsSection(tiledata);
                EditorGUI.indentLevel--;
            }

            // Properties
            showTiledataProperties = EditorGUILayout.Foldout(showTiledataProperties, "Properties", true);
            if (showTiledataProperties)
            {
                EditorGUI.indentLevel++;
                DrawPropertiesSection(tiledata);
                EditorGUI.indentLevel--;
            }

            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // === RENDER METADATA ===
        showMetadata = EditorGUILayout.Foldout(showMetadata, "Render Metadata", true, EditorStyles.foldoutHeader);
        if (showMetadata)
        {
            EditorGUI.indentLevel++;

            GUI.enabled = false;
            EditorGUILayout.PropertyField(lastRenderedTime, new GUIContent("Last Rendered"));
            EditorGUILayout.PropertyField(lastOutputPath, new GUIContent("Output Path"));
            EditorGUILayout.PropertyField(lastSliceCount, new GUIContent("Slice Count"));
            GUI.enabled = true;

            if (!string.IsNullOrEmpty(config.lastRenderedTime))
            {
                EditorGUILayout.HelpBox(
                    $"Last rendered: {config.lastRenderedTime}\n" +
                    $"Slices created: {config.lastSliceCount}",
                    MessageType.Info
                );
            }
            else
            {
                EditorGUILayout.HelpBox("This item has not been rendered yet.", MessageType.None);
            }

            EditorGUI.indentLevel--;
        }

        serializedObject.ApplyModifiedProperties();
    }

    void DrawFlagsSection(SerializedProperty td)
    {
        // Core flags - organized by category
        EditorGUILayout.LabelField("Terrain", EditorStyles.miniLabel);
        DrawFlagRow(td, "flag_Surface", "flag_Wet", "flag_Bridge");
        DrawFlagRow(td, "flag_Impassable", "flag_Damaging", "flag_Background");

        EditorGUILayout.Space(3);
        EditorGUILayout.LabelField("Structure", EditorStyles.miniLabel);
        DrawFlagRow(td, "flag_Wall", "flag_Roof", "flag_Door");
        DrawFlagRow(td, "flag_Window", "flag_StairBack", "flag_StairRight");
        DrawFlagRow(td, "flag_NoShoot", "flag_NoDiagonal", "flag_NoHouse");

        EditorGUILayout.Space(3);
        EditorGUILayout.LabelField("Visual", EditorStyles.miniLabel);
        DrawFlagRow(td, "flag_Transparent", "flag_Translucent", "flag_Foliage");
        DrawFlagRow(td, "flag_PartialHue", "flag_LightSource", "flag_Animation");

        EditorGUILayout.Space(3);
        EditorGUILayout.LabelField("Item/Object", EditorStyles.miniLabel);
        DrawFlagRow(td, "flag_Container", "flag_Wearable", "flag_Generic");
        DrawFlagRow(td, "flag_Weapon", "flag_Armor", "flag_Map");

        EditorGUILayout.Space(3);
        EditorGUILayout.LabelField("Extended (High Seas)", EditorStyles.miniLabel);
        DrawFlagRow(td, "flag_AlphaBlend", "flag_UseNewArt", "flag_ArtUsed");
        DrawFlagRow(td, "flag_NoShadow", "flag_PixelBleed", "flag_PlayAnimOnce");
        DrawFlagRow(td, "flag_MultiMovable", "flag_WindAffected", null);
    }

    void DrawPropertiesSection(SerializedProperty td)
    {
        EditorGUILayout.LabelField("Core", EditorStyles.miniLabel);
        DrawFlagRow(td, "prop_surface", "prop_foliage", "prop_noShadow");
        DrawFlagRow(td, "prop_artUsed", "prop_wet", "prop_impassable");

        EditorGUILayout.Space(3);
        EditorGUILayout.LabelField("Structure", EditorStyles.miniLabel);
        DrawFlagRow(td, "prop_wall", "prop_roof", "prop_door");
        DrawFlagRow(td, "prop_window", "prop_bridge", "prop_stairBack");
        DrawFlagRow(td, "prop_stairRight", "prop_noShoot", "prop_noDiagonal");

        EditorGUILayout.Space(3);
        EditorGUILayout.LabelField("Visual", EditorStyles.miniLabel);
        DrawFlagRow(td, "prop_transparent", "prop_translucent", "prop_alphaBlend");
        DrawFlagRow(td, "prop_lightSource", "prop_animation", "prop_pixelBleed");
        DrawFlagRow(td, "prop_partialHue", "prop_playAnimOnce", "prop_useNewArt");

        EditorGUILayout.Space(3);
        EditorGUILayout.LabelField("Item", EditorStyles.miniLabel);
        DrawFlagRow(td, "prop_container", "prop_wearable", "prop_weapon");
        DrawFlagRow(td, "prop_armor", "prop_generic", "prop_map");
        DrawFlagRow(td, "prop_multiMovable", "prop_hoverOver", "prop_background");
    }

    void DrawFlagRow(SerializedProperty parent, string prop1, string prop2, string prop3)
    {
        EditorGUILayout.BeginHorizontal();

        if (!string.IsNullOrEmpty(prop1))
        {
            var p1 = parent.FindPropertyRelative(prop1);
            if (p1 != null)
            {
                p1.boolValue = EditorGUILayout.ToggleLeft(FormatFlagName(prop1), p1.boolValue, GUILayout.Width(110));
            }
        }

        if (!string.IsNullOrEmpty(prop2))
        {
            var p2 = parent.FindPropertyRelative(prop2);
            if (p2 != null)
            {
                p2.boolValue = EditorGUILayout.ToggleLeft(FormatFlagName(prop2), p2.boolValue, GUILayout.Width(110));
            }
        }

        if (!string.IsNullOrEmpty(prop3))
        {
            var p3 = parent.FindPropertyRelative(prop3);
            if (p3 != null)
            {
                p3.boolValue = EditorGUILayout.ToggleLeft(FormatFlagName(prop3), p3.boolValue, GUILayout.Width(110));
            }
        }

        EditorGUILayout.EndHorizontal();
    }

    string FormatFlagName(string fieldName)
    {
        // Remove flag_ or prop_ prefix
        if (fieldName.StartsWith("flag_"))
            return fieldName.Substring(5);
        if (fieldName.StartsWith("prop_"))
            return fieldName.Substring(5);
        return fieldName;
    }

    void CopyFromSelected(StaticItemRenderConfig target)
    {
        // Get all selected objects except this one
        GameObject[] selected = Selection.gameObjects;
        StaticItemRenderConfig source = null;

        foreach (var go in selected)
        {
            if (go != target.gameObject)
            {
                var config = go.GetComponent<StaticItemRenderConfig>();
                if (config != null)
                {
                    source = config;
                    break;
                }
            }
        }

        if (source != null)
        {
            Undo.RecordObject(target, "Copy Settings from Selected");
            target.CopyFrom(source);
            EditorUtility.SetDirty(target);
            Debug.Log($"Copied settings from {source.gameObject.name} to {target.gameObject.name}");
        }
        else
        {
            Debug.LogWarning("No other object with StaticItemRenderConfig selected to copy from.");
        }
    }
}
