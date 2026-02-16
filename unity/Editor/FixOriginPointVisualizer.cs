using UnityEngine;
using UnityEditor;

/// <summary>
/// Helper to fix and properly add OriginPointVisualizer component
/// </summary>
public static class FixOriginPointVisualizer
{
    [MenuItem("Arena Teleport/Fix: Remove and Re-add Visualizer")]
    private static void FixVisualizer()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog("No Object Selected",
                "Please select an object in the Hierarchy first!",
                "OK");
            return;
        }

        // Remove any existing broken components
        var existing = selected.GetComponent<OriginPointVisualizer>();
        if (existing != null)
        {
            Object.DestroyImmediate(existing);
            Debug.Log($"Removed existing OriginPointVisualizer from {selected.name}");
        }

        // Force Unity to recompile scripts
        AssetDatabase.Refresh();

        // Wait a moment for compilation
        EditorApplication.delayCall += () =>
        {
            // Re-add the component fresh
            if (selected != null) // Check still exists after delay
            {
                var newComponent = selected.AddComponent<OriginPointVisualizer>();
                if (newComponent != null)
                {
                    Debug.Log($"✓ Successfully added OriginPointVisualizer to {selected.name}");
                    EditorUtility.DisplayDialog("Success!",
                        $"OriginPointVisualizer successfully added to {selected.name}\n\n" +
                        "Check the Inspector - it should now show all settings!",
                        "OK");

                    // Force inspector refresh
                    EditorUtility.SetDirty(selected);
                    Selection.activeGameObject = null;
                    Selection.activeGameObject = selected;
                }
                else
                {
                    Debug.LogError("Failed to add OriginPointVisualizer component");
                    EditorUtility.DisplayDialog("Error",
                        "Failed to add component. Check Console for errors.",
                        "OK");
                }
            }
        };
    }

    [MenuItem("Arena Teleport/Fix: Force Recompile All Scripts")]
    private static void ForceRecompile()
    {
        Debug.Log("Forcing Unity to recompile all scripts...");
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        EditorUtility.DisplayDialog("Recompiling",
            "Unity is recompiling all scripts.\n\n" +
            "Wait for compilation to finish (watch bottom-right of Unity), " +
            "then try adding the OriginPointVisualizer component again.",
            "OK");
    }

    [MenuItem("Arena Teleport/Debug: Check Component Status")]
    private static void CheckComponentStatus()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog("No Object Selected",
                "Please select an object in the Hierarchy first!",
                "OK");
            return;
        }

        var component = selected.GetComponent<OriginPointVisualizer>();
        if (component == null)
        {
            Debug.Log($"❌ {selected.name} does NOT have OriginPointVisualizer component");
            EditorUtility.DisplayDialog("Component Not Found",
                $"{selected.name} does not have OriginPointVisualizer.\n\n" +
                "Use: Arena Teleport → Fix: Remove and Re-add Visualizer",
                "OK");
        }
        else
        {
            Debug.Log($"✓ {selected.name} HAS OriginPointVisualizer component");

            // Check if it's working
            SerializedObject so = new SerializedObject(component);
            SerializedProperty prop = so.FindProperty("originPoint");

            if (prop != null)
            {
                Debug.Log("✓ Component properties are accessible");
                EditorUtility.DisplayDialog("Component OK!",
                    $"{selected.name} has a working OriginPointVisualizer!\n\n" +
                    "If Inspector shows (Script) as blank, try:\n" +
                    "Arena Teleport → Fix: Remove and Re-add Visualizer",
                    "OK");
            }
            else
            {
                Debug.LogWarning("⚠ Component exists but properties not accessible");
                EditorUtility.DisplayDialog("Component Issue",
                    "Component exists but may be broken.\n\n" +
                    "Try: Arena Teleport → Fix: Remove and Re-add Visualizer",
                    "OK");
            }
        }
    }
}
