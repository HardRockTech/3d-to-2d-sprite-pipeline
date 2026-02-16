using UnityEngine;
using UnityEditor;
using System.IO;
using SpriteGeneration.SpellEffects;

namespace SpriteGeneration.Editor
{
    /// <summary>
    /// DEPRECATED: Use SpriteGenerationWindow with Mode = VFX instead.
    /// Editor window for rendering spell effect sprites from 3D VFX prefabs.
    /// </summary>
    [System.Obsolete("Use SpriteGenerationWindow with GenerationMode.VFX instead. This window will be removed in a future version.")]
    public class SpellEffectRendererWindow : EditorWindow
    {
        // Configuration
        private SpellEffectConfig config;
        private SerializedObject serializedConfig;

        // Pipeline reference
        private SpellEffectPipeline pipeline;

        // UI State
        private Vector2 scrollPosition;
        private bool showRenderSettings = true;
        private bool showCameraSettings = true;
        private bool showOutputSettings = true;
        private bool showActions = true;

        // Preview state
        private bool isPreviewing = false;

        [MenuItem("Arena Teleport/Spell Effect Renderer (DEPRECATED)")]
        public static void ShowWindow()
        {
            var window = GetWindow<SpellEffectRendererWindow>("Spell Effect Renderer");
            window.minSize = new Vector2(400, 600);
        }

        private void OnEnable()
        {
            // Try to find existing pipeline in scene
            FindPipeline();
        }

        private void OnDisable()
        {
            StopPreview();
        }

        private void FindPipeline()
        {
            pipeline = FindObjectOfType<SpellEffectPipeline>();
        }

        private void OnGUI()
        {
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            DrawHeader();
            EditorGUILayout.Space(10);

            DrawConfigurationSection();
            EditorGUILayout.Space(10);

            if (config != null)
            {
                DrawVFXSection();
                EditorGUILayout.Space(5);

                DrawActionsSection();
                EditorGUILayout.Space(5);

                DrawRenderSettingsSection();
                EditorGUILayout.Space(5);

                DrawCameraSettingsSection();
                EditorGUILayout.Space(5);

                DrawOutputSettingsSection();
                EditorGUILayout.Space(10);

                DrawPreviewSection();
                EditorGUILayout.Space(10);

                DrawRenderButtons();
            }

            EditorGUILayout.Space(20);
            DrawHelpSection();

            EditorGUILayout.EndScrollView();
        }

        private void DrawHeader()
        {
            EditorGUILayout.LabelField("Spell Effect Renderer", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Render 3D VFX prefabs to 2D sprite sequences", EditorStyles.miniLabel);
        }

        private void DrawConfigurationSection()
        {
            EditorGUILayout.LabelField("Configuration", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            config = (SpellEffectConfig)EditorGUILayout.ObjectField(
                "Effect Config",
                config,
                typeof(SpellEffectConfig),
                false
            );

            if (EditorGUI.EndChangeCheck() && config != null)
            {
                serializedConfig = new SerializedObject(config);
            }

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Create New Config", GUILayout.Width(150)))
            {
                CreateNewConfig();
            }

            if (config != null && GUILayout.Button("Duplicate Config", GUILayout.Width(150)))
            {
                DuplicateConfig();
            }

            EditorGUILayout.EndHorizontal();

            // Quick preset buttons
            if (config != null)
            {
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Load Preset:", EditorStyles.miniLabel);
                EditorGUILayout.BeginHorizontal();

                if (GUILayout.Button("Impact", GUILayout.Width(80)))
                {
                    Undo.RecordObject(config, "Load Impact Preset");
                    config.LoadImpactDefaults();
                    EditorUtility.SetDirty(config);
                }

                if (GUILayout.Button("Projectile", GUILayout.Width(80)))
                {
                    Undo.RecordObject(config, "Load Projectile Preset");
                    config.LoadProjectileDefaults();
                    EditorUtility.SetDirty(config);
                }

                if (GUILayout.Button("Sustained", GUILayout.Width(80)))
                {
                    Undo.RecordObject(config, "Load Sustained Preset");
                    config.LoadSustainedDefaults();
                    EditorUtility.SetDirty(config);
                }

                EditorGUILayout.EndHorizontal();
            }
        }

        private void DrawVFXSection()
        {
            EditorGUILayout.LabelField("Effect Settings", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            config.effectName = EditorGUILayout.TextField("Effect Name", config.effectName);
            config.bodyId = EditorGUILayout.IntSlider("Body ID", config.bodyId, 6001, 11006);
            config.category = EditorGUILayout.TextField("Category", config.category);

            EditorGUILayout.Space(5);

            config.vfxPrefab = (GameObject)EditorGUILayout.ObjectField(
                "VFX Prefab",
                config.vfxPrefab,
                typeof(GameObject),
                false
            );

            if (config.vfxPrefab == null)
            {
                EditorGUILayout.HelpBox("Assign a VFX prefab (ParticleSystem or VFX Graph)", MessageType.Warning);
            }

            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(config);
            }
        }

        private void DrawActionsSection()
        {
            showActions = EditorGUILayout.Foldout(showActions, "Actions", true, EditorStyles.foldoutHeader);

            if (!showActions) return;

            EditorGUI.indentLevel++;

            for (int i = 0; i < config.actions.Count; i++)
            {
                var action = config.actions[i];

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                EditorGUILayout.BeginHorizontal();
                action.enabled = EditorGUILayout.Toggle(action.enabled, GUILayout.Width(20));
                EditorGUILayout.LabelField($"Action {i}: {action.actionName}", EditorStyles.boldLabel);

                if (GUILayout.Button("X", GUILayout.Width(25)))
                {
                    Undo.RecordObject(config, "Remove Action");
                    config.actions.RemoveAt(i);
                    EditorUtility.SetDirty(config);
                    break;
                }
                EditorGUILayout.EndHorizontal();

                if (action.enabled)
                {
                    EditorGUI.indentLevel++;
                    action.actionName = EditorGUILayout.TextField("Name", action.actionName);
                    action.actionId = EditorGUILayout.IntField("Action ID", action.actionId);
                    action.frameCount = EditorGUILayout.IntSlider("Frame Count", action.frameCount, 1, 60);
                    action.effectDuration = EditorGUILayout.FloatField("Duration (sec)", action.effectDuration);
                    action.fps = EditorGUILayout.IntSlider("FPS", action.fps, 1, 60);
                    action.looping = EditorGUILayout.Toggle("Looping", action.looping);
                    action.startDelay = EditorGUILayout.FloatField("Start Delay", action.startDelay);
                    action.restartVFX = EditorGUILayout.Toggle("Restart VFX", action.restartVFX);
                    EditorGUI.indentLevel--;
                }

                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(2);
            }

            if (GUILayout.Button("+ Add Action"))
            {
                Undo.RecordObject(config, "Add Action");
                config.actions.Add(new SpellActionConfig
                {
                    actionName = $"action_{config.actions.Count}",
                    actionId = config.actions.Count,
                    frameCount = 10,
                    effectDuration = 0.5f,
                    fps = 15
                });
                EditorUtility.SetDirty(config);
            }

            EditorGUI.indentLevel--;
        }

        private void DrawRenderSettingsSection()
        {
            showRenderSettings = EditorGUILayout.Foldout(showRenderSettings, "Render Settings", true, EditorStyles.foldoutHeader);

            if (!showRenderSettings) return;

            EditorGUI.indentLevel++;
            EditorGUI.BeginChangeCheck();

            config.resolution = EditorGUILayout.IntPopup("Resolution",
                config.resolution,
                new string[] { "128", "256", "512", "1024" },
                new int[] { 128, 256, 512, 1024 }
            );

            config.orthographicSize = EditorGUILayout.FloatField("Ortho Size", config.orthographicSize);
            config.renderDirections = EditorGUILayout.Toggle("Render Directions", config.renderDirections);

            if (config.renderDirections)
            {
                config.directionCount = EditorGUILayout.IntSlider("Direction Count", config.directionCount, 1, 16);
            }

            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(config);
            }

            EditorGUI.indentLevel--;
        }

        private void DrawCameraSettingsSection()
        {
            showCameraSettings = EditorGUILayout.Foldout(showCameraSettings, "Camera Settings", true, EditorStyles.foldoutHeader);

            if (!showCameraSettings) return;

            EditorGUI.indentLevel++;
            EditorGUI.BeginChangeCheck();

            config.useIsometricView = EditorGUILayout.Toggle("Use Isometric View", config.useIsometricView);

            if (config.useIsometricView)
            {
                EditorGUILayout.HelpBox("Isometric view matches character sprite perspective", MessageType.Info);
                config.isometricCameraPosition = EditorGUILayout.Vector3Field("Position", config.isometricCameraPosition);
                config.isometricCameraRotation = EditorGUILayout.Vector3Field("Rotation", config.isometricCameraRotation);
            }
            else
            {
                config.cameraPosition = EditorGUILayout.Vector3Field("Position", config.cameraPosition);
                config.cameraRotation = EditorGUILayout.Vector3Field("Rotation", config.cameraRotation);
            }

            config.backgroundColor = EditorGUILayout.ColorField("Background", config.backgroundColor);

            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(config);
            }

            EditorGUI.indentLevel--;
        }

        private void DrawOutputSettingsSection()
        {
            showOutputSettings = EditorGUILayout.Foldout(showOutputSettings, "Output Settings", true, EditorStyles.foldoutHeader);

            if (!showOutputSettings) return;

            EditorGUI.indentLevel++;
            EditorGUI.BeginChangeCheck();

            EditorGUILayout.BeginHorizontal();
            config.outputBasePath = EditorGUILayout.TextField("Output Path", config.outputBasePath);
            if (GUILayout.Button("...", GUILayout.Width(30)))
            {
                string path = EditorUtility.OpenFolderPanel("Select Output Folder", config.outputBasePath, "");
                if (!string.IsNullOrEmpty(path))
                {
                    config.outputBasePath = path;
                }
            }
            EditorGUILayout.EndHorizontal();

            config.generateTIFF = EditorGUILayout.Toggle("Generate TIFF", config.generateTIFF);
            config.generatePNG = EditorGUILayout.Toggle("Generate PNG", config.generatePNG);
            config.generateGIF = EditorGUILayout.Toggle("Generate GIF", config.generateGIF);

            // Show output preview
            string outputDir = config.GetOutputDirectory();
            EditorGUILayout.LabelField("Output Directory:", EditorStyles.miniLabel);
            EditorGUILayout.SelectableLabel(outputDir, EditorStyles.textField, GUILayout.Height(18));

            int totalFrames = config.GetTotalFrameCount();
            EditorGUILayout.LabelField($"Total frames to render: {totalFrames}");

            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(config);
            }

            EditorGUI.indentLevel--;
        }

        private void DrawPreviewSection()
        {
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();

            GUI.enabled = config.vfxPrefab != null;

            if (!isPreviewing)
            {
                if (GUILayout.Button("Start Preview", GUILayout.Height(30)))
                {
                    StartPreview();
                }
            }
            else
            {
                if (GUILayout.Button("Stop Preview", GUILayout.Height(30)))
                {
                    StopPreview();
                }
            }

            GUI.enabled = true;

            EditorGUILayout.EndHorizontal();

            if (isPreviewing)
            {
                EditorGUILayout.HelpBox("Preview active - VFX is playing in scene", MessageType.Info);
            }
        }

        private void DrawRenderButtons()
        {
            EditorGUILayout.LabelField("Render", EditorStyles.boldLabel);

            // Validation
            if (!config.Validate(out string error))
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                GUI.enabled = false;
            }

            bool isProcessing = pipeline != null && pipeline.IsProcessing;

            if (isProcessing)
            {
                // Show progress
                EditorGUILayout.LabelField($"Status: {pipeline.CurrentStatus}");
                EditorGUI.ProgressBar(
                    EditorGUILayout.GetControlRect(GUILayout.Height(20)),
                    pipeline.Progress / 100f,
                    $"{pipeline.Progress:F1}%"
                );

                if (GUILayout.Button("Cancel", GUILayout.Height(30)))
                {
                    pipeline.StopGeneration();
                }
            }
            else
            {
                if (GUILayout.Button("Render Effect", GUILayout.Height(40)))
                {
                    RenderEffect();
                }
            }

            GUI.enabled = true;

            // Open output folder button
            if (Directory.Exists(config.GetOutputDirectory()))
            {
                if (GUILayout.Button("Open Output Folder"))
                {
                    EditorUtility.RevealInFinder(config.GetOutputDirectory());
                }
            }
        }

        private void DrawHelpSection()
        {
            EditorGUILayout.LabelField("Help", EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(
                "Spell Effect Renderer captures 3D VFX as 2D sprite sequences.\n\n" +
                "1. Create or assign a SpellEffectConfig\n" +
                "2. Assign a VFX prefab (ParticleSystem or VFX Graph)\n" +
                "3. Configure actions (launch, travel, impact)\n" +
                "4. Set render resolution and camera settings\n" +
                "5. Click 'Render Effect' to generate sprites\n\n" +
                "Output is saved as TIFF files with JSON metadata,\n" +
                "ready for CAA archive integration.",
                MessageType.Info
            );
        }

        private void CreateNewConfig()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Spell Effect Config",
                "NewSpellEffect",
                "asset",
                "Create a new spell effect configuration"
            );

            if (string.IsNullOrEmpty(path)) return;

            var newConfig = CreateInstance<SpellEffectConfig>();
            newConfig.effectName = Path.GetFileNameWithoutExtension(path);
            newConfig.LoadImpactDefaults(); // Start with impact preset

            AssetDatabase.CreateAsset(newConfig, path);
            AssetDatabase.SaveAssets();

            config = newConfig;
            serializedConfig = new SerializedObject(config);

            Selection.activeObject = config;
        }

        private void DuplicateConfig()
        {
            string originalPath = AssetDatabase.GetAssetPath(config);
            string directory = Path.GetDirectoryName(originalPath);
            string filename = Path.GetFileNameWithoutExtension(originalPath);

            string newPath = AssetDatabase.GenerateUniqueAssetPath(
                Path.Combine(directory, filename + "_Copy.asset")
            );

            AssetDatabase.CopyAsset(originalPath, newPath);
            AssetDatabase.SaveAssets();

            config = AssetDatabase.LoadAssetAtPath<SpellEffectConfig>(newPath);
            serializedConfig = new SerializedObject(config);

            Selection.activeObject = config;
        }

        private void StartPreview()
        {
            EnsurePipelineExists();

            if (pipeline != null && config != null)
            {
                pipeline.Config = config;
                pipeline.PreviewEffect();
                isPreviewing = true;
            }
        }

        private void StopPreview()
        {
            if (pipeline != null)
            {
                pipeline.StopPreview();
            }
            isPreviewing = false;
        }

        private void RenderEffect()
        {
            StopPreview();
            EnsurePipelineExists();

            if (pipeline != null && config != null)
            {
                pipeline.Config = config;
                pipeline.StartGeneration();
            }
        }

        private void EnsurePipelineExists()
        {
            if (pipeline == null)
            {
                FindPipeline();
            }

            if (pipeline == null)
            {
                // Create pipeline GameObject
                GameObject pipelineObj = new GameObject("SpellEffectPipeline");
                pipeline = pipelineObj.AddComponent<SpellEffectPipeline>();
                pipeline.InitializeComponents();

                Debug.Log("SpellEffectRendererWindow: Created new SpellEffectPipeline in scene");
            }
        }

        private void Update()
        {
            // Repaint during processing to show progress
            if (pipeline != null && pipeline.IsProcessing)
            {
                Repaint();
            }
        }
    }
}
