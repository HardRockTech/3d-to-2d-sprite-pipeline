using UnityEngine;
using UnityEditor;

/// <summary>
/// Editor menu items for adding the OriginPointVisualizer component
/// </summary>
public static class OriginPointVisualizerMenu
{
    [MenuItem("GameObject/Arena Teleport/Add Origin Point Visualizer", false, 0)]
    private static void AddVisualizerToSelected()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected != null)
        {
            if (selected.GetComponent<OriginPointVisualizer>() == null)
            {
                selected.AddComponent<OriginPointVisualizer>();
                Debug.Log($"Added OriginPointVisualizer to {selected.name}");
            }
            else
            {
                Debug.LogWarning($"{selected.name} already has an OriginPointVisualizer component");
            }
        }
        else
        {
            Debug.LogWarning("Please select a GameObject first");
        }
    }

    [MenuItem("GameObject/Arena Teleport/Add Origin Point Visualizer", true)]
    private static bool ValidateAddVisualizer()
    {
        return Selection.activeGameObject != null;
    }
}
