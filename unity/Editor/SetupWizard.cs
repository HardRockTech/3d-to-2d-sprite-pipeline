using UnityEngine;
using UnityEditor;
using SpriteGeneration.Core;
using SpriteGeneration.Configuration;
using SpriteGeneration.Utilities;
using SpriteGeneration.Rendering;
using SpriteGeneration.Processing;
using System.Collections.Generic;
using System.Linq;

namespace SpriteGeneration.Editor
{
    /// <summary>
    /// Setup wizard to help users prepare their scene for sprite generation
    /// </summary>
    public class SetupWizard : EditorWindow
    {
        private enum WizardStep
        {
            Welcome,
            CharacterSetup,
            PartGroupOrganization,
            MaskCreation,
            ConfigurationSetup,
            Validation,
            Complete
        }

        private WizardStep currentStep = WizardStep.Welcome;
        private GameObject mainCharacter;
        private GameObject nakedCharacter;  // Base character used ONLY for mask creation
        private GameObject maskCharacter;
        private GameObject partGroupsRoot;
        private GameObject characterArchive;  // Container for archived armor sets
        private Dictionary<string, List<Transform>> organizedParts;
        private Vector2 scrollPosition;

        [MenuItem("Tools/Sprite Generation/Setup Wizard")]
        public static void ShowWizard()
        {
            var window = GetWindow<SetupWizard>("Sprite Setup Wizard");
            window.minSize = new Vector2(600, 500);
            window.Show();
        }

        private void OnEnable()
        {
            organizedParts = new Dictionary<string, List<Transform>>();
            AutoDetectCharacters();
        }

        /// <summary>
        /// Automatically detect and assign characters based on known naming conventions
        /// </summary>
        private void AutoDetectCharacters()
        {
            // Auto-detect Naked Character
            if (nakedCharacter == null)
            {
                nakedCharacter = GameObject.Find("Naked Character");
                if (nakedCharacter != null)
                {
                    Debug.Log($"Auto-detected Naked Character: {nakedCharacter.name}");
                }
            }

            // Auto-detect Main Character (renamed or original Synty name)
            if (mainCharacter == null)
            {
                mainCharacter = GameObject.Find("SpriteGen_Character") ?? GameObject.Find("Combined Character");
                if (mainCharacter != null)
                {
                    Debug.Log($"Auto-detected Main Character: {mainCharacter.name}");

                    // Also try to find existing PartGroups under the main character
                    foreach (Transform child in mainCharacter.transform)
                    {
                        if (child.name == "PartGroups")
                        {
                            partGroupsRoot = child.gameObject;
                            Debug.Log($"Auto-detected PartGroups under {mainCharacter.name}");
                            break;
                        }
                    }
                }
            }

            // Auto-detect Character Archive
            if (characterArchive == null)
            {
                characterArchive = GameObject.Find("CharacterArchive");
            }

            // Auto-detect Mask Character
            if (maskCharacter == null)
            {
                maskCharacter = GameObject.Find("MaskCharacter");
            }
        }

        private void OnGUI()
        {
            DrawHeader();

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            switch (currentStep)
            {
                case WizardStep.Welcome:
                    DrawWelcomeStep();
                    break;
                case WizardStep.CharacterSetup:
                    DrawCharacterSetupStep();
                    break;
                case WizardStep.PartGroupOrganization:
                    DrawPartGroupOrganizationStep();
                    break;
                case WizardStep.MaskCreation:
                    DrawMaskCreationStep();
                    break;
                case WizardStep.ConfigurationSetup:
                    DrawConfigurationSetupStep();
                    break;
                case WizardStep.Validation:
                    DrawValidationStep();
                    break;
                case WizardStep.Complete:
                    DrawCompleteStep();
                    break;
            }

            EditorGUILayout.EndScrollView();

            DrawNavigationButtons();
        }

        private void DrawHeader()
        {
            EditorGUILayout.Space(10);

            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel);
            titleStyle.fontSize = 18;
            titleStyle.alignment = TextAnchor.MiddleCenter;

            EditorGUILayout.LabelField("Sprite Generation Setup Wizard", titleStyle, GUILayout.Height(30));

            EditorGUILayout.Space(5);

            // Progress bar
            float progress = (float)currentStep / (float)System.Enum.GetValues(typeof(WizardStep)).Length;
            EditorGUI.ProgressBar(
                EditorGUILayout.GetControlRect(GUILayout.Height(20)),
                progress,
                $"Step {(int)currentStep + 1} of 7: {currentStep}"
            );

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
            EditorGUILayout.Space(10);
        }

        private void DrawWelcomeStep()
        {
            EditorGUILayout.LabelField("Welcome to the Sprite Generation Setup Wizard!", EditorStyles.boldLabel);
            EditorGUILayout.Space(10);

            EditorGUILayout.HelpBox(
                "This wizard will guide you through setting up your Unity scene for sprite generation. " +
                "Before starting, make sure you have:\n\n" +
                "• A Synty Sidekick character imported and customized\n" +
                "• The character loaded into your scene\n" +
                "• All desired armor/clothing variations applied\n\n" +
                "The setup process will take about 5-10 minutes.",
                MessageType.Info
            );

            EditorGUILayout.Space(20);

            EditorGUILayout.LabelField("Setup Steps:", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("1. Select your main character");
            EditorGUILayout.LabelField("2. Organize parts into groups");
            EditorGUILayout.LabelField("3. Create mask character");
            EditorGUILayout.LabelField("4. Configure settings");
            EditorGUILayout.LabelField("5. Validate setup");
            EditorGUILayout.LabelField("6. Ready to generate!");
        }

        private void DrawCharacterSetupStep()
        {
            EditorGUILayout.LabelField("Step 1: Character Setup", EditorStyles.boldLabel);
            EditorGUILayout.Space(10);

            EditorGUILayout.HelpBox(
                "Configure your character references:\n\n" +
                "• Naked Character: Your base/naked character (used for mask creation, never modified)\n" +
                "• Main Character: The current armor set you want to generate sprites for\n" +
                "• Character Archive: Container for previously completed armor sets",
                MessageType.Info
            );

            EditorGUILayout.Space(10);

            // Find/create character archive
            if (characterArchive == null)
            {
                characterArchive = GameObject.Find("CharacterArchive");
            }

            // Naked Character selection (for mask creation)
            EditorGUILayout.LabelField("Base Character (for Mask)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Naked Character:", GUILayout.Width(120));
            nakedCharacter = (GameObject)EditorGUILayout.ObjectField(nakedCharacter, typeof(GameObject), true);
            EditorGUILayout.EndHorizontal();

            if (nakedCharacter != null)
            {
                EditorGUILayout.HelpBox("✓ Naked character set. This will be used as the base for all mask characters.", MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox("Please assign your naked/base character. This is used for mask creation and should never change.", MessageType.Warning);
            }

            EditorGUILayout.Space(10);

            // Main Character selection (current armor set)
            EditorGUILayout.LabelField("Current Armor Set", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Main Character:", GUILayout.Width(120));
            mainCharacter = (GameObject)EditorGUILayout.ObjectField(mainCharacter, typeof(GameObject), true);
            EditorGUILayout.EndHorizontal();

            if (mainCharacter != null)
            {
                // Validate character
                bool hasAnimator = mainCharacter.GetComponent<Animator>() != null;
                bool hasRenderers = mainCharacter.GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0;

                if (!hasAnimator)
                {
                    EditorGUILayout.HelpBox("Character missing Animator component!", MessageType.Error);
                }

                if (!hasRenderers)
                {
                    EditorGUILayout.HelpBox("Character has no SkinnedMeshRenderer components!", MessageType.Error);
                }

                if (hasAnimator && hasRenderers)
                {
                    EditorGUILayout.HelpBox("✓ Character setup looks good!", MessageType.Info);

                    // Show character info
                    var renderers = mainCharacter.GetComponentsInChildren<SkinnedMeshRenderer>();
                    EditorGUILayout.LabelField($"Found {renderers.Length} mesh renderers");

                    // List SK parts
                    var skParts = mainCharacter.GetComponentsInChildren<Transform>()
                        .Where(t => t.name.StartsWith("SK_")).ToList();
                    EditorGUILayout.LabelField($"Found {skParts.Count} SK parts to organize");
                }
            }

            EditorGUILayout.Space(15);

            // Character Archive section
            EditorGUILayout.LabelField("Character Archive", EditorStyles.boldLabel);

            if (characterArchive == null)
            {
                if (GUILayout.Button("Create Character Archive"))
                {
                    CreateCharacterArchive();
                }
            }
            else
            {
                EditorGUILayout.LabelField($"Archive: {characterArchive.name} ({characterArchive.transform.childCount} archived sets)");

                // List archived characters
                if (characterArchive.transform.childCount > 0)
                {
                    EditorGUI.indentLevel++;
                    foreach (Transform child in characterArchive.transform)
                    {
                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.LabelField($"• {child.name}");
                        if (GUILayout.Button("Restore", GUILayout.Width(60)))
                        {
                            RestoreCharacterFromArchive(child.gameObject);
                        }
                        EditorGUILayout.EndHorizontal();
                    }
                    EditorGUI.indentLevel--;
                }
            }

            EditorGUILayout.Space(10);

            // New armor set creation
            EditorGUILayout.LabelField("Create New Armor Set", EditorStyles.boldLabel);

            EditorGUI.BeginDisabledGroup(nakedCharacter == null);
            if (GUILayout.Button("Create New Armor Set from Naked Character", GUILayout.Height(30)))
            {
                CreateNewArmorSet();
            }
            EditorGUI.EndDisabledGroup();

            if (nakedCharacter == null)
            {
                EditorGUILayout.HelpBox("Assign a Naked Character first to create new armor sets.", MessageType.Info);
            }

            // Archive current character
            EditorGUILayout.Space(5);
            EditorGUI.BeginDisabledGroup(mainCharacter == null);
            if (GUILayout.Button("Archive Current Character"))
            {
                ArchiveCurrentCharacter();
            }
            EditorGUI.EndDisabledGroup();
        }

        private void DrawPartGroupOrganizationStep()
        {
            EditorGUILayout.LabelField("Step 2: Organize Parts into Groups", EditorStyles.boldLabel);
            EditorGUILayout.Space(10);

            EditorGUILayout.HelpBox(
                "Now we'll organize the SK_... parts into logical groups (Head, Chest, Gloves, etc.). " +
                "This step is crucial for proper sprite layering.\n\n" +
                "Part Groups are created UNDER the Main Character to keep armor sets self-contained.",
                MessageType.Info
            );

            if (mainCharacter == null)
            {
                EditorGUILayout.HelpBox("Please select a character first!", MessageType.Error);
                return;
            }

            // Look for PartGroups under the MainCharacter specifically
            if (partGroupsRoot == null || !IsChildOf(partGroupsRoot.transform, mainCharacter.transform))
            {
                // Try to find existing PartGroups under mainCharacter
                partGroupsRoot = null;
                foreach (Transform child in mainCharacter.transform)
                {
                    if (child.name == "PartGroups")
                    {
                        partGroupsRoot = child.gameObject;
                        break;
                    }
                }

                if (partGroupsRoot == null)
                {
                    EditorGUILayout.HelpBox($"No PartGroups found under {mainCharacter.name}.", MessageType.Warning);
                    if (GUILayout.Button("Create Part Groups Structure"))
                    {
                        CreatePartGroupsStructure();
                    }
                }
            }

            if (partGroupsRoot != null)
            {
                EditorGUILayout.HelpBox($"✓ Using PartGroups under: {mainCharacter.name}", MessageType.Info);

                EditorGUILayout.Space(10);
                EditorGUILayout.LabelField("Part Assignment:", EditorStyles.boldLabel);

                // Get all SK parts from mainCharacter (excluding those already in PartGroups)
                var skParts = mainCharacter.GetComponentsInChildren<Transform>()
                    .Where(t => t.name.StartsWith("SK_") && !IsChildOf(t, partGroupsRoot.transform))
                    .ToList();

                if (skParts.Count == 0)
                {
                    EditorGUILayout.HelpBox("All SK parts have been organized into groups!", MessageType.Info);
                }
                else
                {
                    EditorGUILayout.LabelField($"{skParts.Count} unassigned parts:");

                    // Auto-assign all button
                    EditorGUILayout.Space(5);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Auto-Assign All Parts", GUILayout.Height(30)))
                    {
                        AutoAssignAllParts(skParts);
                    }
                    if (GUILayout.Button("Preview Auto-Assignment", GUILayout.Height(30)))
                    {
                        PreviewAutoAssignment(skParts);
                    }
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.Space(10);

                    // Group assignment UI
                    string[] groupNames = { "Head", "Chest", "Gloves", "Legs", "Boots", "Shoulders", "Hair", "FacialHair", "Back" };

                    foreach (var part in skParts)
                    {
                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.LabelField(part.name, GUILayout.Width(250));

                        // Determine suggested group based on name
                        string suggestedGroup = SuggestGroupForPart(part.name);
                        int selectedIndex = System.Array.IndexOf(groupNames, suggestedGroup);
                        if (selectedIndex < 0) selectedIndex = 0;

                        selectedIndex = EditorGUILayout.Popup(selectedIndex, groupNames, GUILayout.Width(100));
                        string assignedGroup = groupNames[selectedIndex];

                        if (GUILayout.Button("Assign", GUILayout.Width(60)))
                        {
                            AssignPartToGroup(part, assignedGroup);
                        }

                        EditorGUILayout.EndHorizontal();
                    }
                }

                // Show current organization
                EditorGUILayout.Space(10);
                EditorGUILayout.LabelField("Current Organization:", EditorStyles.boldLabel);
                foreach (Transform group in partGroupsRoot.transform)
                {
                    int childCount = group.childCount;
                    EditorGUILayout.LabelField($"{group.name}: {childCount} parts");
                }
            }
        }

        /// <summary>
        /// Check if a transform is a child (or descendant) of a parent
        /// </summary>
        private bool IsChildOf(Transform child, Transform parent)
        {
            if (child == null || parent == null) return false;
            Transform current = child;
            while (current != null)
            {
                if (current == parent) return true;
                current = current.parent;
            }
            return false;
        }

        private void DrawMaskCreationStep()
        {
            EditorGUILayout.LabelField("Step 3: Create Mask Character", EditorStyles.boldLabel);
            EditorGUILayout.Space(10);

            EditorGUILayout.HelpBox(
                "The mask character is a duplicate of your NAKED character with all black materials. " +
                "It's used to properly occlude parts during animation.\n\n" +
                "IMPORTANT: The mask is always created from the Naked Character (not the armor set) " +
                "so it remains consistent across all armor generations.",
                MessageType.Info
            );

            if (nakedCharacter == null)
            {
                EditorGUILayout.HelpBox("Please assign a Naked Character in Step 1 first!", MessageType.Error);
                return;
            }

            // Show which character the mask will be based on
            EditorGUILayout.LabelField($"Mask will be based on: {nakedCharacter.name}", EditorStyles.boldLabel);

            if (maskCharacter == null)
            {
                maskCharacter = GameObject.Find("MaskCharacter");
            }

            if (maskCharacter == null)
            {
                if (GUILayout.Button("Create Mask Character from Naked Character", GUILayout.Height(40)))
                {
                    CreateMaskCharacter();
                }
            }
            else
            {
                EditorGUILayout.HelpBox("✓ Mask character exists!", MessageType.Info);

                // Verify mask materials
                var renderers = maskCharacter.GetComponentsInChildren<SkinnedMeshRenderer>();
                bool allBlack = true;

                foreach (var renderer in renderers)
                {
                    foreach (var mat in renderer.sharedMaterials)
                    {
                        if (mat != null && mat.color != Color.black)
                        {
                            allBlack = false;
                            break;
                        }
                    }
                }

                if (!allBlack)
                {
                    EditorGUILayout.HelpBox("Some materials are not black!", MessageType.Warning);
                    if (GUILayout.Button("Fix Materials"))
                    {
                        ApplyBlackMaterialsToMask();
                    }
                }
                else
                {
                    EditorGUILayout.LabelField("✓ All materials are black");
                }

                EditorGUILayout.Space(10);

                // Option to recreate from naked character
                if (GUILayout.Button("Recreate Mask from Naked Character"))
                {
                    if (EditorUtility.DisplayDialog("Recreate Mask?",
                        "This will delete the current mask and create a new one from the Naked Character. Continue?",
                        "Yes", "Cancel"))
                    {
                        DestroyImmediate(maskCharacter);
                        maskCharacter = null;
                        CreateMaskCharacter();
                    }
                }
            }
        }

        private void DrawConfigurationSetupStep()
        {
            EditorGUILayout.LabelField("Step 4: Configuration", EditorStyles.boldLabel);
            EditorGUILayout.Space(10);

            EditorGUILayout.HelpBox(
                "Set up the configuration for sprite generation including output paths and settings.",
                MessageType.Info
            );

            // Check for existing config
            string[] guids = AssetDatabase.FindAssets("t:SpriteGenConfig");
            Configuration.SpriteGenConfig config = null;

            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                config = AssetDatabase.LoadAssetAtPath<Configuration.SpriteGenConfig>(path);
                EditorGUILayout.ObjectField("Config Asset:", config, typeof(Configuration.SpriteGenConfig), false);
            }
            else
            {
                if (GUILayout.Button("Create Default Configuration"))
                {
                    CreateDefaultConfiguration();
                }
            }

            if (config != null)
            {
                EditorGUILayout.Space(10);
                EditorGUILayout.LabelField("Key Settings:", EditorStyles.boldLabel);
                EditorGUILayout.LabelField($"Output Path: {config.Output.BasePath}");
                EditorGUILayout.LabelField($"Resolution: {config.Rendering.Resolution}");
                int animCount = config.AnimationLibrary != null ? config.AnimationLibrary.GetEnabledCount() : 0;
                EditorGUILayout.LabelField($"Animations: {animCount} enabled");
            }

            // Create pipeline components
            var pipeline = FindObjectOfType<SpriteGenerationPipeline>();
            if (pipeline == null)
            {
                EditorGUILayout.Space(10);
                if (GUILayout.Button("Create Pipeline Components"))
                {
                    CreatePipelineComponents();
                }
            }
            else
            {
                EditorGUILayout.HelpBox("✓ Pipeline components ready!", MessageType.Info);
            }
        }

        private void DrawValidationStep()
        {
            EditorGUILayout.LabelField("Step 5: Validation", EditorStyles.boldLabel);
            EditorGUILayout.Space(10);

            if (GUILayout.Button("Run Full Validation", GUILayout.Height(40)))
            {
                RunValidation();
            }

            // Show validation results
            var validator = FindObjectOfType<Utilities.SetupValidator>();
            if (validator != null)
            {
                var maskRenderer = FindObjectOfType<MaskRenderController>();
                var animSync = FindObjectOfType<AnimationSynchronizer>();

                string[] guids = AssetDatabase.FindAssets("t:SpriteGenConfig");
                Configuration.SpriteGenConfig config = null;
                if (guids.Length > 0)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    config = AssetDatabase.LoadAssetAtPath<Configuration.SpriteGenConfig>(path);
                }

                if (maskRenderer != null && config != null)
                {
                    var result = validator.ValidateSetup(maskRenderer, animSync, config);

                    if (result.IsValid)
                    {
                        EditorGUILayout.HelpBox("✓ All validation checks passed!", MessageType.Info);
                    }
                    else
                    {
                        EditorGUILayout.HelpBox($"Validation failed with {result.Errors.Count} errors",
                            MessageType.Error);

                        foreach (var error in result.Errors)
                        {
                            EditorGUILayout.LabelField($"• {error}", EditorStyles.wordWrappedLabel);
                        }
                    }

                    if (result.Warnings.Count > 0)
                    {
                        EditorGUILayout.Space(10);
                        EditorGUILayout.LabelField("Warnings:", EditorStyles.boldLabel);
                        foreach (var warning in result.Warnings)
                        {
                            EditorGUILayout.LabelField($"• {warning}", EditorStyles.wordWrappedMiniLabel);
                        }
                    }
                }
            }
        }

        private void DrawCompleteStep()
        {
            EditorGUILayout.LabelField("Setup Complete!", EditorStyles.boldLabel);
            EditorGUILayout.Space(10);

            EditorGUILayout.HelpBox(
                "Congratulations! Your scene is now ready for sprite generation.\n\n" +
                "You can now:\n" +
                "• Open the Sprite Generator window (Tools > Sprite Generation > Open Generator Window)\n" +
                "• Click 'Start Generation' to begin creating sprites\n" +
                "• Monitor progress in the generator window",
                MessageType.Info
            );

            EditorGUILayout.Space(20);

            if (GUILayout.Button("Open Sprite Generator", GUILayout.Height(40)))
            {
                SpriteGenerationWindow.ShowWindow();
                Close();
            }
        }

        private void DrawNavigationButtons()
        {
            EditorGUILayout.Space(20);
            EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
            EditorGUILayout.Space(10);

            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginDisabledGroup(currentStep == WizardStep.Welcome);
            if (GUILayout.Button("← Previous", GUILayout.Height(30)))
            {
                currentStep--;
            }
            EditorGUI.EndDisabledGroup();

            GUILayout.FlexibleSpace();

            if (currentStep == WizardStep.Complete)
            {
                if (GUILayout.Button("Finish", GUILayout.Height(30)))
                {
                    Close();
                }
            }
            else
            {
                if (GUILayout.Button("Next →", GUILayout.Height(30)))
                {
                    currentStep++;
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        private void CreatePartGroupsStructure()
        {
            if (mainCharacter == null)
            {
                Debug.LogError("Cannot create PartGroups: No MainCharacter selected!");
                return;
            }

            // Create PartGroups as a child of the MainCharacter
            partGroupsRoot = new GameObject("PartGroups");
            partGroupsRoot.transform.SetParent(mainCharacter.transform);
            partGroupsRoot.transform.localPosition = Vector3.zero;
            partGroupsRoot.transform.localRotation = Quaternion.identity;

            string[] groupNames = { "Head_Parts", "Chest_Parts", "Gloves_Parts", "Legs_Parts",
                                  "Boots_Parts", "Shoulders_Parts", "Hair_Parts", "FacialHair_Parts", "Back_Parts" };

            foreach (var groupName in groupNames)
            {
                GameObject group = new GameObject(groupName);
                group.transform.SetParent(partGroupsRoot.transform);
            }

            Debug.Log($"Created part groups structure under {mainCharacter.name}");
        }

        /// <summary>
        /// Mapping of Synty body part codes to part groups.
        /// Codes are extracted from the second-to-last segment of part names (e.g., "01HEAD" -> "HEAD")
        /// </summary>
        private static readonly Dictionary<string, string> BodyPartCodeToGroup = new Dictionary<string, string>
        {
            // Head Parts
            { "HEAD", "Head" },
            { "EYEL", "Head" },
            { "EYER", "Head" },
            { "EARL", "Head" },
            { "EARR", "Head" },
            { "NOSE", "Head" },
            { "TETH", "Head" },
            { "TONG", "Head" },
            { "AFAC", "Head" },  // Armor face
            { "AHED", "Head" },  // Armor head

            // Chest Parts - torso and arms
            { "TORS", "Chest" },
            { "AUPL", "Chest" },  // Armor upper arm left
            { "AUPR", "Chest" },  // Armor upper arm right
            { "ALWL", "Chest" },  // Armor lower arm/wrist left
            { "ALWR", "Chest" },  // Armor lower arm/wrist right

            // Gloves Parts
            { "HNDL", "Gloves" },  // Hand left
            { "HNDR", "Gloves" },  // Hand right

            // Legs Parts
            { "AKNL", "Legs" },  // Armor knee left
            { "AKNR", "Legs" },  // Armor knee right
            { "AHPL", "Legs" },  // Armor hip left
            { "AHPR", "Legs" },  // Armor hip right
            { "AHPF", "Legs" },  // Armor hip front
            { "AHPB", "Legs" },  // Armor hip back
            { "HIPS", "Legs" },

            // Boots Parts
            { "LEGL", "Boots" },  // Leg left (lower)
            { "LEGR", "Boots" },  // Leg right (lower)
            { "FOTL", "Boots" },  // Foot left
            { "FOTR", "Boots" },  // Foot right

            // Shoulders Parts
            { "ASHR", "Shoulders" },  // Armor shoulder right

            // Hair Parts
            { "EBRL", "Hair" },  // Eyebrow left
            { "EBRR", "Hair" },  // Eyebrow right
            { "HAIR", "Hair" },

            // Facial Hair Parts
            { "FCHR", "FacialHair" },

            // Back Parts
            { "ABAC", "Back" },
        };

        /// <summary>
        /// Extract the 4-letter body part code from a Synty part name.
        /// Format: SK_<RACE>_<TYPE>_<##>_<##CODE>_<VARIANT>
        /// Example: SK_HUMN_BASE_01_01HEAD_HU01 -> HEAD
        /// </summary>
        private string ExtractBodyPartCode(string partName)
        {
            if (string.IsNullOrEmpty(partName)) return null;

            // Split by underscore
            string[] segments = partName.Split('_');

            // Need at least 5 segments: SK, RACE, TYPE, NUM, PARTCODE, VARIANT
            if (segments.Length < 5) return null;

            // The body part code is in the second-to-last segment
            // Format is typically "##CODE" where ## is a 2-digit number and CODE is 4 letters
            string partCodeSegment = segments[segments.Length - 2];

            // Remove leading digits to get just the code
            // Could be "01HEAD", "10TORS", "27AHPL", etc.
            string code = "";
            bool foundLetter = false;
            foreach (char c in partCodeSegment)
            {
                if (char.IsLetter(c))
                {
                    foundLetter = true;
                    code += c;
                }
                else if (foundLetter)
                {
                    // Stop if we hit a non-letter after finding letters
                    break;
                }
            }

            return code.ToUpper();
        }

        private string SuggestGroupForPart(string partName)
        {
            // First try to extract the body part code from the Synty naming convention
            string bodyPartCode = ExtractBodyPartCode(partName);

            if (!string.IsNullOrEmpty(bodyPartCode) && BodyPartCodeToGroup.TryGetValue(bodyPartCode, out string group))
            {
                return group;
            }

            // Fallback to keyword-based matching for non-standard names
            string upperName = partName.ToUpper();

            if (upperName.Contains("HEAD") || upperName.Contains("FACE") || upperName.Contains("EYE") ||
                upperName.Contains("MOUTH") || upperName.Contains("TEETH") || upperName.Contains("EAR"))
                return "Head";

            if (upperName.Contains("HAIR") && !upperName.Contains("FACIAL"))
                return "Hair";

            if (upperName.Contains("BEARD") || upperName.Contains("MUSTACHE") || upperName.Contains("FACIAL"))
                return "FacialHair";

            if (upperName.Contains("CHEST") || upperName.Contains("TORSO") || upperName.Contains("BODY") ||
                upperName.Contains("ARM") && !upperName.Contains("ARMOR"))
                return "Chest";

            if (upperName.Contains("HAND") || upperName.Contains("GLOVE") || upperName.Contains("GAUNTLET"))
                return "Gloves";

            if (upperName.Contains("LEG") || upperName.Contains("THIGH") || upperName.Contains("PANT"))
                return "Legs";

            if (upperName.Contains("FOOT") || upperName.Contains("BOOT") || upperName.Contains("SHOE"))
                return "Boots";

            if (upperName.Contains("SHOULDER") || upperName.Contains("PAULDRON"))
                return "Shoulders";

            if (upperName.Contains("CAPE") || upperName.Contains("CLOAK") || upperName.Contains("BACK"))
                return "Back";

            return "Chest"; // Default
        }

        private void AssignPartToGroup(Transform part, string groupName)
        {
            if (partGroupsRoot == null) return;

            Transform group = partGroupsRoot.transform.Find($"{groupName}_Parts");
            if (group == null)
            {
                group = new GameObject($"{groupName}_Parts").transform;
                group.SetParent(partGroupsRoot.transform);
            }

            part.SetParent(group);
            Debug.Log($"Assigned {part.name} to {groupName}");
        }

        /// <summary>
        /// Automatically assign all unassigned SK parts to their appropriate groups based on naming convention
        /// </summary>
        private void AutoAssignAllParts(List<Transform> skParts)
        {
            if (partGroupsRoot == null)
            {
                Debug.LogError("PartGroups root not found!");
                return;
            }

            int assignedCount = 0;
            int failedCount = 0;
            var assignments = new Dictionary<string, List<string>>();

            foreach (var part in skParts)
            {
                string suggestedGroup = SuggestGroupForPart(part.name);
                string bodyPartCode = ExtractBodyPartCode(part.name);

                // Track assignments for logging
                if (!assignments.ContainsKey(suggestedGroup))
                    assignments[suggestedGroup] = new List<string>();
                assignments[suggestedGroup].Add($"{part.name} ({bodyPartCode ?? "keyword match"})");

                // Assign the part
                Transform group = partGroupsRoot.transform.Find($"{suggestedGroup}_Parts");
                if (group == null)
                {
                    group = new GameObject($"{suggestedGroup}_Parts").transform;
                    group.SetParent(partGroupsRoot.transform);
                }

                part.SetParent(group);
                assignedCount++;
            }

            // Log summary
            Debug.Log($"=== Auto-Assignment Complete ===");
            Debug.Log($"Assigned {assignedCount} parts, {failedCount} failed");
            foreach (var kvp in assignments)
            {
                Debug.Log($"{kvp.Key}_Parts: {kvp.Value.Count} parts");
                foreach (var partInfo in kvp.Value)
                {
                    Debug.Log($"  - {partInfo}");
                }
            }

            // Mark scene dirty for save
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        /// <summary>
        /// Preview what the auto-assignment would do without actually assigning parts
        /// </summary>
        private void PreviewAutoAssignment(List<Transform> skParts)
        {
            var assignments = new Dictionary<string, List<string>>();

            foreach (var part in skParts)
            {
                string suggestedGroup = SuggestGroupForPart(part.name);
                string bodyPartCode = ExtractBodyPartCode(part.name);

                if (!assignments.ContainsKey(suggestedGroup))
                    assignments[suggestedGroup] = new List<string>();

                string codeInfo = bodyPartCode != null ? $"code: {bodyPartCode}" : "keyword match";
                assignments[suggestedGroup].Add($"{part.name} ({codeInfo})");
            }

            // Show preview dialog
            string preview = "=== Auto-Assignment Preview ===\n\n";
            foreach (var kvp in assignments.OrderBy(x => x.Key))
            {
                preview += $"{kvp.Key}_Parts ({kvp.Value.Count} parts):\n";
                foreach (var partInfo in kvp.Value)
                {
                    preview += $"  • {partInfo}\n";
                }
                preview += "\n";
            }

            EditorUtility.DisplayDialog("Auto-Assignment Preview", preview, "OK");
            Debug.Log(preview);
        }

        private void CreateMaskCharacter()
        {
            // IMPORTANT: Mask is always created from NakedCharacter, not MainCharacter
            if (nakedCharacter == null)
            {
                Debug.LogError("Cannot create mask: NakedCharacter is not assigned!");
                return;
            }

            maskCharacter = Instantiate(nakedCharacter);
            maskCharacter.name = "MaskCharacter";
            maskCharacter.transform.position = nakedCharacter.transform.position;
            maskCharacter.transform.rotation = nakedCharacter.transform.rotation;

            ApplyBlackMaterialsToMask();

            Debug.Log($"Created MaskCharacter from {nakedCharacter.name}");
        }

        private void ApplyBlackMaterialsToMask()
        {
            if (maskCharacter == null) return;

            Material blackMaterial = new Material(Shader.Find("Unlit/Color"));
            blackMaterial.color = Color.black;

            foreach (var renderer in maskCharacter.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Material[] materials = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = blackMaterial;
                }
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Debug.Log("Applied black materials to mask character");
        }

        private void CreateDefaultConfiguration()
        {
            string path = "Assets/SpriteGenConfig.asset";
            var config = ScriptableObject.CreateInstance<Configuration.SpriteGenConfig>();
            config.LoadDefaults();
            AssetDatabase.CreateAsset(config, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Created configuration at {path}");
        }

        private void CreatePipelineComponents()
        {
            GameObject pipelineObj = new GameObject("SpriteGenerationPipeline");

            pipelineObj.AddComponent<SpriteGenerationPipeline>();
            pipelineObj.AddComponent<MaskRenderController>();
            pipelineObj.AddComponent<AnimationSynchronizer>();
            pipelineObj.AddComponent<CameraController>();
            pipelineObj.AddComponent<LightingController>();
            pipelineObj.AddComponent<RenderCapture>();
            pipelineObj.AddComponent<ImageProcessor>();
            pipelineObj.AddComponent<UOTiffConverter>();
            pipelineObj.AddComponent<MetadataGenerator>();
            pipelineObj.AddComponent<MemoryManager>();
            pipelineObj.AddComponent<ErrorRecovery>();
            pipelineObj.AddComponent<Utilities.SetupValidator>();

            Debug.Log("Created pipeline components");
        }

        private void RunValidation()
        {
            var validator = FindObjectOfType<Utilities.SetupValidator>();
            if (validator == null)
            {
                validator = new GameObject("TempValidator").AddComponent<Utilities.SetupValidator>();
            }

            validator.QuickValidate();
        }

        #region Character Archive Workflow

        /// <summary>
        /// Create the character archive container
        /// </summary>
        private void CreateCharacterArchive()
        {
            characterArchive = new GameObject("CharacterArchive");
            // Disable the archive so archived characters don't render
            characterArchive.SetActive(false);
            Debug.Log("Created CharacterArchive container");
        }

        /// <summary>
        /// Archive the current main character and optionally create a new one
        /// </summary>
        private void ArchiveCurrentCharacter()
        {
            if (mainCharacter == null)
            {
                Debug.LogWarning("No main character to archive!");
                return;
            }

            // Ensure archive exists
            if (characterArchive == null)
            {
                characterArchive = GameObject.Find("CharacterArchive");
                if (characterArchive == null)
                {
                    CreateCharacterArchive();
                }
            }

            // Prompt for archive name
            string archiveName = mainCharacter.name;
            if (archiveName == "MainCharacter")
            {
                archiveName = $"ArmorSet_{System.DateTime.Now:yyyyMMdd_HHmmss}";
            }

            // Move to archive
            mainCharacter.transform.SetParent(characterArchive.transform);
            mainCharacter.name = archiveName;

            Debug.Log($"Archived character as: {archiveName}");

            // Clear the reference
            mainCharacter = null;
            partGroupsRoot = null;
        }

        /// <summary>
        /// Create a new armor set character from the naked character
        /// </summary>
        private void CreateNewArmorSet()
        {
            if (nakedCharacter == null)
            {
                Debug.LogError("Cannot create new armor set: NakedCharacter not assigned!");
                return;
            }

            // If there's a current main character, offer to archive it first
            if (mainCharacter != null)
            {
                if (EditorUtility.DisplayDialog("Archive Current Character?",
                    $"You have a current character '{mainCharacter.name}'. Would you like to archive it first?",
                    "Archive", "Replace Without Archiving"))
                {
                    ArchiveCurrentCharacter();
                }
                else
                {
                    // Just clear reference without archiving
                    mainCharacter = null;
                    partGroupsRoot = null;
                }
            }

            // Create new character from naked base
            mainCharacter = Instantiate(nakedCharacter);
            mainCharacter.name = "MainCharacter";
            mainCharacter.transform.position = nakedCharacter.transform.position;
            mainCharacter.transform.rotation = nakedCharacter.transform.rotation;

            // Create PartGroups structure under the new character
            CreatePartGroupsStructure();

            Debug.Log($"Created new armor set character from {nakedCharacter.name}");
            EditorUtility.DisplayDialog("New Armor Set Created",
                "A new MainCharacter has been created from your naked character.\n\n" +
                "Next steps:\n" +
                "1. Add armor pieces to your character\n" +
                "2. Organize parts into the PartGroups\n" +
                "3. Generate sprites!",
                "OK");
        }

        /// <summary>
        /// Restore an archived character as the main character
        /// </summary>
        private void RestoreCharacterFromArchive(GameObject archivedCharacter)
        {
            if (archivedCharacter == null) return;

            // Offer to archive current if exists
            if (mainCharacter != null)
            {
                if (EditorUtility.DisplayDialog("Archive Current Character?",
                    $"You have a current character '{mainCharacter.name}'. Would you like to archive it first?",
                    "Archive", "Replace Without Archiving"))
                {
                    ArchiveCurrentCharacter();
                }
            }

            // Move out of archive
            archivedCharacter.transform.SetParent(null);
            mainCharacter = archivedCharacter;

            // Find existing PartGroups under this character
            partGroupsRoot = null;
            foreach (Transform child in mainCharacter.transform)
            {
                if (child.name == "PartGroups")
                {
                    partGroupsRoot = child.gameObject;
                    break;
                }
            }

            Debug.Log($"Restored character: {mainCharacter.name}");
        }

        #endregion
    }
}