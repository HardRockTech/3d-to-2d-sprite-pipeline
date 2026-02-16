using UnityEngine;
using UnityEditor;
using System.IO;

namespace SpriteGeneration.Editor
{
    /// <summary>
    /// Converts a naked character into a mask character prefab with cloned meshes and black material.
    /// Workflow: Naked Character -> Mask Character Prefab
    /// Preserves animation capability by keeping Animator, Avatar, and bone hierarchy intact.
    /// </summary>
    public class MaskCharacterBaker : EditorWindow
    {
        private GameObject nakedCharacter;
        private string characterName = "Human";
        private string outputFolder = "Assets/SpriteGeneration/MaskCharacters";
        private Material blackMaterial;

        [MenuItem("Tools/Sprite Generation/Create Mask Character from Naked")]
        public static void ShowWindow()
        {
            var window = GetWindow<MaskCharacterBaker>("Mask Character Creator");
            window.minSize = new Vector2(450, 320);
            window.Show();
        }

        private void OnEnable()
        {
            // Try to find or create the black material
            FindOrCreateBlackMaterial();
        }

        private void FindOrCreateBlackMaterial()
        {
            // Check if we already created one
            string blackMatPath = "Assets/SpriteGeneration/Materials/M_BlackMask.mat";
            blackMaterial = AssetDatabase.LoadAssetAtPath<Material>(blackMatPath);
            if (blackMaterial != null) return;

            // Look for existing Unlit/Color black material
            string[] guids = AssetDatabase.FindAssets("t:Material");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null && mat.shader != null && mat.shader.name == "Unlit/Color" && mat.color == Color.black)
                {
                    blackMaterial = mat;
                    return;
                }
            }

            // Will create on bake if needed
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(10);

            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel);
            titleStyle.fontSize = 16;
            EditorGUILayout.LabelField("Naked -> Mask Character Creator", titleStyle);

            EditorGUILayout.Space(10);

            EditorGUILayout.HelpBox(
                "Converts a naked character into a mask character prefab.\n\n" +
                "The mask character will have:\n" +
                "• Cloned meshes (won't affect source assets)\n" +
                "• Black Unlit/Color material on all renderers\n" +
                "• Animator & Avatar preserved for animations\n" +
                "• Bone hierarchy intact for proper skinning\n\n" +
                "Use this for each race/monster type you need to generate sprites for.",
                MessageType.Info);

            EditorGUILayout.Space(10);

            // Source naked character
            EditorGUILayout.LabelField("Input", EditorStyles.boldLabel);
            nakedCharacter = (GameObject)EditorGUILayout.ObjectField(
                "Naked Character:", nakedCharacter, typeof(GameObject), true);

            if (nakedCharacter != null)
            {
                var renderers = nakedCharacter.GetComponentsInChildren<SkinnedMeshRenderer>();
                var animator = nakedCharacter.GetComponent<Animator>();
                int validMeshes = 0;
                foreach (var r in renderers)
                {
                    if (r.sharedMesh != null) validMeshes++;
                }

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField($"Renderers: {renderers.Length} ({validMeshes} with meshes)");
                EditorGUILayout.LabelField($"Animator: {(animator != null ? "Found" : "MISSING")}");
                if (animator != null)
                {
                    EditorGUILayout.LabelField($"Avatar: {(animator.avatar != null ? animator.avatar.name : "MISSING")}");
                    EditorGUILayout.LabelField($"Controller: {(animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "None")}");
                }
                EditorGUILayout.EndVertical();

                if (validMeshes == 0)
                {
                    EditorGUILayout.HelpBox("No valid meshes found! Make sure the character is fully loaded.", MessageType.Error);
                }
                if (animator == null)
                {
                    EditorGUILayout.HelpBox("No Animator found! The mask won't animate.", MessageType.Warning);
                }
            }

            EditorGUILayout.Space(10);

            // Output settings
            EditorGUILayout.LabelField("Output Settings", EditorStyles.boldLabel);

            characterName = EditorGUILayout.TextField("Character/Race Name:", characterName);
            EditorGUILayout.LabelField($"Output Prefab: Mask_{characterName}", EditorStyles.miniLabel);

            EditorGUILayout.Space(5);
            outputFolder = EditorGUILayout.TextField("Output Folder:", outputFolder);

            // Material (usually auto-created)
            EditorGUILayout.Space(5);
            blackMaterial = (Material)EditorGUILayout.ObjectField(
                "Black Material:", blackMaterial, typeof(Material), false);
            if (blackMaterial == null)
            {
                EditorGUILayout.LabelField("(Will be auto-created)", EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(20);

            // Bake button
            bool canBake = nakedCharacter != null && !string.IsNullOrWhiteSpace(characterName);
            EditorGUI.BeginDisabledGroup(!canBake);
            GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
            if (GUILayout.Button($"Create Mask_{characterName} Prefab", GUILayout.Height(40)))
            {
                BakeMaskCharacter();
            }
            GUI.backgroundColor = Color.white;
            EditorGUI.EndDisabledGroup();

            if (!canBake && nakedCharacter != null)
            {
                EditorGUILayout.HelpBox("Please enter a character/race name.", MessageType.Warning);
            }
        }

        private void BakeMaskCharacter()
        {
            if (nakedCharacter == null)
            {
                EditorUtility.DisplayDialog("Error", "Please select a naked character!", "OK");
                return;
            }

            string prefabName = $"Mask_{characterName}";

            try
            {
                EditorUtility.DisplayProgressBar("Creating Mask Character", "Setting up folders...", 0f);

                // Create output folders
                string meshFolder = $"{outputFolder}/{prefabName}_Meshes";
                EnsureFolderExists(outputFolder);
                EnsureFolderExists(meshFolder);
                EnsureFolderExists("Assets/SpriteGeneration/Materials");

                // Create or get black material
                if (blackMaterial == null)
                {
                    blackMaterial = CreateBlackMaterial();
                }

                EditorUtility.DisplayProgressBar("Creating Mask Character", "Duplicating character...", 0.1f);

                // Duplicate the character (this preserves the entire hierarchy including bones)
                GameObject maskCharacter = Instantiate(nakedCharacter);
                maskCharacter.name = prefabName;

                // Preserve Animator settings for animation
                Animator sourceAnimator = nakedCharacter.GetComponent<Animator>();
                Animator maskAnimator = maskCharacter.GetComponent<Animator>();

                if (sourceAnimator != null && maskAnimator != null)
                {
                    // Ensure avatar and controller are preserved
                    maskAnimator.avatar = sourceAnimator.avatar;
                    maskAnimator.runtimeAnimatorController = sourceAnimator.runtimeAnimatorController;
                    maskAnimator.applyRootMotion = sourceAnimator.applyRootMotion;
                    maskAnimator.updateMode = sourceAnimator.updateMode;
                    maskAnimator.cullingMode = sourceAnimator.cullingMode;
                    Debug.Log($"Preserved Animator: Avatar={maskAnimator.avatar?.name}, Controller={maskAnimator.runtimeAnimatorController?.name}");
                }

                // Process all skinned mesh renderers
                var renderers = maskCharacter.GetComponentsInChildren<SkinnedMeshRenderer>();
                int totalRenderers = renderers.Length;
                int processed = 0;
                int meshesCloned = 0;

                foreach (var renderer in renderers)
                {
                    processed++;
                    float progress = 0.1f + (0.7f * processed / totalRenderers);
                    EditorUtility.DisplayProgressBar("Creating Mask Character",
                        $"Processing {renderer.name}...", progress);

                    if (renderer.sharedMesh != null)
                    {
                        // Clone the mesh so we don't affect the source
                        Mesh clonedMesh = Instantiate(renderer.sharedMesh);
                        clonedMesh.name = $"{characterName}_{renderer.sharedMesh.name}_Mask";

                        // Save mesh as asset
                        string meshPath = $"{meshFolder}/{clonedMesh.name}.asset";
                        meshPath = AssetDatabase.GenerateUniqueAssetPath(meshPath);
                        AssetDatabase.CreateAsset(clonedMesh, meshPath);

                        // Assign the saved mesh asset
                        renderer.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                        meshesCloned++;
                    }

                    // Apply black material to all material slots
                    Material[] materials = new Material[renderer.sharedMaterials.Length];
                    for (int i = 0; i < materials.Length; i++)
                    {
                        materials[i] = blackMaterial;
                    }
                    renderer.sharedMaterials = materials;

                    // Disable shadows for mask (we don't want shadows from the mask)
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                EditorUtility.DisplayProgressBar("Creating Mask Character", "Saving prefab...", 0.9f);

                // Save as prefab
                string prefabPath = $"{outputFolder}/{prefabName}.prefab";

                // Check if prefab already exists
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
                {
                    if (!EditorUtility.DisplayDialog("Prefab Exists",
                        $"A prefab named '{prefabName}' already exists.\nOverwrite it?",
                        "Overwrite", "Cancel"))
                    {
                        DestroyImmediate(maskCharacter);
                        EditorUtility.ClearProgressBar();
                        return;
                    }
                }

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(maskCharacter, prefabPath);

                // Clean up scene instance
                DestroyImmediate(maskCharacter);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                EditorUtility.ClearProgressBar();

                // Select the created prefab
                Selection.activeObject = savedPrefab;
                EditorGUIUtility.PingObject(savedPrefab);

                EditorUtility.DisplayDialog("Success",
                    $"Mask character prefab created!\n\n" +
                    $"Location: {prefabPath}\n" +
                    $"Renderers processed: {processed}\n" +
                    $"Meshes cloned: {meshesCloned}\n\n" +
                    $"The mask character will animate identically to the source.",
                    "OK");

                Debug.Log($"Mask Character Creator: Created '{prefabName}' at {prefabPath} with {meshesCloned} baked meshes");
            }
            catch (System.Exception e)
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Error", $"Failed to create mask character:\n{e.Message}", "OK");
                Debug.LogError($"Mask Character Creator failed: {e}");
            }
        }

        private Material CreateBlackMaterial()
        {
            string matPath = "Assets/SpriteGeneration/Materials/M_BlackMask.mat";
            EnsureFolderExists("Assets/SpriteGeneration/Materials");

            // Check if already exists
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null) return existing;

            // Create new black unlit material
            Material mat = new Material(Shader.Find("Unlit/Color"));
            mat.color = Color.black;
            mat.name = "M_BlackMask";

            AssetDatabase.CreateAsset(mat, matPath);
            Debug.Log($"Created black mask material at {matPath}");

            return AssetDatabase.LoadAssetAtPath<Material>(matPath);
        }

        private void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;

            string[] parts = folderPath.Split('/');
            string currentPath = parts[0]; // "Assets"

            for (int i = 1; i < parts.Length; i++)
            {
                string newPath = currentPath + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(newPath))
                {
                    AssetDatabase.CreateFolder(currentPath, parts[i]);
                }
                currentPath = newPath;
            }
        }
    }
}
