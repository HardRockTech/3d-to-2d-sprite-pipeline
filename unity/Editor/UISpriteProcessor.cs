using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using SpriteGeneration.Processing;

/// <summary>
/// Unity Editor tool for processing Synty UI sprites with dark aesthetic effects
/// and generating gump metadata for gumps.caa packaging.
/// </summary>
public class UISpriteProcessor : EditorWindow
{
    /// <summary>
    /// Determines how gump IDs are assigned during processing
    /// </summary>
    private enum GumpIdMode
    {
        /// <summary>Start at ID 0 and overwrite existing gumps</summary>
        OverwriteExisting,
        /// <summary>Detect highest existing ID and create new gumps after it</summary>
        CreateNew,
        /// <summary>User specifies the starting ID manually</summary>
        ManualStartId
    }

    // Gump ID assignment mode
    private GumpIdMode gumpIdMode = GumpIdMode.CreateNew;
    private string[] gumpIdModeNames = { "Overwrite Existing (start at 0)", "Create New (auto-detect next ID)", "Manual Starting ID" };
    private int detectedNextGumpId = 0;

    // Source/Output paths
    private string sourceFolder = "";
    private string outputFolder = "";
    private DefaultAsset sourceFolderAsset;

    // Processing settings - always editable working preset
    private int selectedPresetIndex = 1; // Default to Heavy Pixel
    private string[] presetNames = { "Dark Souls", "Heavy Pixel", "Subtle" };

    // Exposed effect parameters (always editable)
    private int colorLevels = 16;
    private float desaturation = 0.30f;
    private float blackCrush = 0.05f;
    private float darkTintStrength = 0.6f;
    private Color darkTint = new Color(0.10f, 0.08f, 0.06f);
    private int chunkSize = 2;
    private bool enableDithering = true;

    // Density-based chunking (like StaticItemRenderer's pixel density)
    // DISABLED by default - use fixed 2x2 chunk size for consistency across all assets
    private bool useDensityBasedChunking = false;
    private float targetPixelDensity = 64f; // Target "chunky pixels" across the image (only used if density-based enabled)
    private int calculatedChunkSize = 2; // Auto-calculated from density

    // Shadow removal settings
    private bool enableShadowRemoval = true;
    private float alphaThreshold = 0.9f; // Pixels with alpha below this become fully transparent

    // Exclusion list for IDs that should preserve transparency (e.g., glass bottles)
    private string transparencyExclusionList = "";
    private HashSet<int> excludedGumpIds = new HashSet<int>();

    // Category settings
    private string categoryName = "ui";
    private int startingGumpId = 0;
    private string[] tags = new string[] { "synty", "dark_fantasy" };
    private string tagsString = "synty, dark_fantasy";

    // Preview
    private Texture2D previewOriginal;
    private Texture2D previewProcessed;
    private Texture2D previewComparison;
    private string previewFilePath = "";
    private Vector2 previewScrollPos;

    // Batch processing
    private List<string> pendingFiles = new List<string>();
    private int processedCount = 0;
    private bool isProcessing = false;
    private Vector2 fileListScrollPos;

    // UI state
    private Vector2 scrollPos;
    private bool showFileList = false;

    [MenuItem("Arena Teleport/UI Sprite Processor")]
    public static void ShowWindow()
    {
        var window = GetWindow<UISpriteProcessor>("UI Sprite Processor");
        window.minSize = new Vector2(500, 800);
    }

    private void OnEnable()
    {
        // Load Heavy Pixel preset by default
        LoadPreset(1);

        // Set default output folder
        string artSourcePath = Path.Combine(Application.dataPath, "..", "..", "Source", "Gumps");
        if (!Directory.Exists(artSourcePath))
        {
            artSourcePath = Path.Combine(Application.dataPath, "..", "..", "..", "Art", "Source", "Gumps");
        }
        outputFolder = Path.GetFullPath(artSourcePath);

        // Detect next available gump ID for CreateNew mode
        if (gumpIdMode == GumpIdMode.CreateNew)
        {
            DetectNextAvailableGumpId();
        }
    }

    private void LoadPreset(int presetIndex)
    {
        DarkAestheticProcessor.AestheticPreset preset;
        switch (presetIndex)
        {
            case 0: preset = DarkAestheticProcessor.DarkSoulsPreset; break;
            case 1: preset = DarkAestheticProcessor.HeavyPixelPreset; break;
            case 2: preset = DarkAestheticProcessor.SubtlePreset; break;
            default: preset = DarkAestheticProcessor.HeavyPixelPreset; break;
        }

        colorLevels = preset.ColorLevels;
        desaturation = preset.Desaturation;
        blackCrush = preset.BlackCrush;
        darkTintStrength = preset.DarkTintStrength;
        darkTint = preset.DarkTint;
        chunkSize = preset.ChunkSize;
        enableDithering = preset.EnableDithering;
        enableShadowRemoval = preset.EnableShadowRemoval;
        alphaThreshold = preset.AlphaThreshold;
    }

    private DarkAestheticProcessor.AestheticPreset GetCurrentPreset(bool preserveTransparency = false)
    {
        return new DarkAestheticProcessor.AestheticPreset
        {
            Name = "Custom",
            ColorLevels = colorLevels,
            Desaturation = desaturation,
            BlackCrush = blackCrush,
            DarkTintStrength = darkTintStrength,
            DarkTint = darkTint,
            ChunkSize = GetEffectiveChunkSize(previewOriginal),
            EnableDithering = enableDithering,
            EnableShadowRemoval = enableShadowRemoval && !preserveTransparency,
            AlphaThreshold = alphaThreshold
        };
    }

    /// <summary>
    /// Get effective chunk size - either fixed or calculated from density
    /// </summary>
    private int GetEffectiveChunkSize(Texture2D texture)
    {
        if (!useDensityBasedChunking || texture == null)
        {
            return chunkSize;
        }
        return CalculateChunkSizeFromDensity(texture.width, texture.height, targetPixelDensity);
    }

    /// <summary>
    /// Calculate chunk size from target pixel density
    /// Similar to StaticItemRenderer's pixel density concept but for 2D sprites
    /// </summary>
    private int CalculateChunkSizeFromDensity(int width, int height, float density)
    {
        // Use the larger dimension to calculate chunk size
        int maxDimension = Mathf.Max(width, height);

        // chunk size = image size / target chunky pixels
        // e.g., 256px image with density 64 = chunk size 4
        float rawChunkSize = maxDimension / density;

        // Clamp to valid range and round
        int calculatedSize = Mathf.Clamp(Mathf.RoundToInt(rawChunkSize), 1, 16);

        return calculatedSize;
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        DrawHeader();
        DrawFolderSelection();
        DrawEffectParameters();
        DrawCategorySettings();
        DrawPreview();
        DrawBatchProcessing();

        EditorGUILayout.EndScrollView();
    }

    private void DrawHeader()
    {
        EditorGUILayout.Space(10);
        GUILayout.Label("UI Sprite Processor", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Process Synty UI sprites with Dark Souls aesthetic effects.\nAdjust parameters below and use Preview to see the result.",
            MessageType.Info);
        EditorGUILayout.Space(5);
    }

    private void DrawFolderSelection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("Folders", EditorStyles.boldLabel);

        // Source folder
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Source Folder:", GUILayout.Width(100));
        sourceFolderAsset = (DefaultAsset)EditorGUILayout.ObjectField(
            sourceFolderAsset, typeof(DefaultAsset), false);
        if (sourceFolderAsset != null)
        {
            sourceFolder = AssetDatabase.GetAssetPath(sourceFolderAsset);
        }
        if (GUILayout.Button("Browse...", GUILayout.Width(70)))
        {
            string path = EditorUtility.OpenFolderPanel("Select Source Folder", Application.dataPath, "");
            if (!string.IsNullOrEmpty(path))
            {
                sourceFolder = path;
                string relativePath = "Assets" + path.Replace(Application.dataPath, "");
                sourceFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(relativePath);
            }
        }
        EditorGUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(sourceFolder))
        {
            EditorGUILayout.LabelField("Path: " + sourceFolder, EditorStyles.miniLabel);
        }

        EditorGUILayout.Space(5);

        // Output folder
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Output Folder:", GUILayout.Width(100));
        EditorGUILayout.TextField(outputFolder);
        if (GUILayout.Button("Browse...", GUILayout.Width(70)))
        {
            string path = EditorUtility.OpenFolderPanel("Select Output Folder", outputFolder, "");
            if (!string.IsNullOrEmpty(path))
            {
                outputFolder = path;
                // Refresh detected ID when output folder changes
                if (gumpIdMode == GumpIdMode.CreateNew)
                {
                    DetectNextAvailableGumpId();
                }
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void DrawEffectParameters()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("Post-Processing Effects", EditorStyles.boldLabel);

        // Preset loader
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Load Preset:", GUILayout.Width(100));
        int newPresetIndex = EditorGUILayout.Popup(selectedPresetIndex, presetNames);
        if (newPresetIndex != selectedPresetIndex)
        {
            selectedPresetIndex = newPresetIndex;
            LoadPreset(selectedPresetIndex);
            UpdatePreview();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(10);

        // Always-visible effect parameters
        EditorGUI.BeginChangeCheck();

        // Color effects
        GUILayout.Label("Color Effects", EditorStyles.miniBoldLabel);
        colorLevels = EditorGUILayout.IntSlider(
            new GUIContent("Color Levels", "Lower = more posterization/banding. 8-16 for heavy pixel look."),
            colorLevels, 4, 64);
        desaturation = EditorGUILayout.Slider(
            new GUIContent("Desaturation", "0 = full color, 1 = grayscale. 0.2-0.4 for muted look."),
            desaturation, 0f, 1f);
        blackCrush = EditorGUILayout.Slider(
            new GUIContent("Black Crush", "Darkens dark areas. Higher = grittier. 0.03-0.1 typical."),
            blackCrush, 0f, 0.2f);

        EditorGUILayout.Space(5);

        // Tint
        GUILayout.Label("Dark Tint", EditorStyles.miniBoldLabel);
        darkTintStrength = EditorGUILayout.Slider(
            new GUIContent("Tint Strength", "How much tint to apply in shadow areas."),
            darkTintStrength, 0f, 1f);
        darkTint = EditorGUILayout.ColorField(
            new GUIContent("Tint Color", "Warm brown-gray gives Dark Souls feel."),
            darkTint);

        EditorGUILayout.Space(5);

        // Pixelation
        GUILayout.Label("Pixelation", EditorStyles.miniBoldLabel);

        // Density-based vs Fixed chunk size toggle
        useDensityBasedChunking = EditorGUILayout.Toggle(
            new GUIContent("Density-Based Chunking", "Auto-calculate chunk size based on image dimensions for consistent look across different sprite sizes."),
            useDensityBasedChunking);

        if (useDensityBasedChunking)
        {
            targetPixelDensity = EditorGUILayout.Slider(
                new GUIContent("Target Pixel Density", "Target 'chunky pixels' across the image. Lower = chunkier. 32-64 typical for pixel art."),
                targetPixelDensity, 16f, 256f);

            // Show calculated chunk size for preview image
            if (previewOriginal != null)
            {
                calculatedChunkSize = CalculateChunkSizeFromDensity(previewOriginal.width, previewOriginal.height, targetPixelDensity);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Calculated Chunk Size:", GUILayout.Width(150));
                EditorGUILayout.LabelField($"{calculatedChunkSize}px (for {previewOriginal.width}x{previewOriginal.height} image)", EditorStyles.boldLabel);
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.HelpBox(
                "Density-based chunking ensures consistent visual 'chunkiness' regardless of source image size.\n" +
                "Example at density 64:\n" +
                "  64x64 sprite → chunk size 1 (no chunking)\n" +
                "  128x128 sprite → chunk size 2\n" +
                "  256x256 sprite → chunk size 4\n" +
                "  512x512 sprite → chunk size 8",
                MessageType.Info);
        }
        else
        {
            chunkSize = EditorGUILayout.IntSlider(
                new GUIContent("Chunk Size", "Fixed chunk size. 1 = no pixelation, 4-8 = chunky pixels."),
                chunkSize, 1, 16);
        }

        enableDithering = EditorGUILayout.Toggle(
            new GUIContent("Enable Dithering", "Bayer dithering for smoother gradients with limited palette."),
            enableDithering);

        EditorGUILayout.Space(5);

        // Shadow Removal
        GUILayout.Label("Shadow Removal", EditorStyles.miniBoldLabel);
        enableShadowRemoval = EditorGUILayout.Toggle(
            new GUIContent("Remove Shadows", "Make semi-transparent pixels (like drop shadows) fully transparent."),
            enableShadowRemoval);

        if (enableShadowRemoval)
        {
            alphaThreshold = EditorGUILayout.Slider(
                new GUIContent("Alpha Threshold", "Pixels with alpha below this value become fully transparent. Higher = more aggressive shadow removal."),
                alphaThreshold, 0.1f, 0.99f);

            EditorGUILayout.HelpBox(
                "Removes soft shadows, drop shadows, and glows by making semi-transparent pixels fully transparent.\n" +
                "0.5 = moderate (removes soft edges)\n" +
                "0.9 = aggressive (removes almost all transparency)",
                MessageType.Info);
        }

        if (EditorGUI.EndChangeCheck())
        {
            UpdatePreview();
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawCategorySettings()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("Gump Settings", EditorStyles.boldLabel);

        categoryName = EditorGUILayout.TextField("Category:", categoryName);

        // Gump ID Mode dropdown
        EditorGUILayout.Space(5);
        GUILayout.Label("ID Assignment", EditorStyles.miniBoldLabel);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Mode:", GUILayout.Width(100));
        int newModeIndex = EditorGUILayout.Popup((int)gumpIdMode, gumpIdModeNames);
        if (newModeIndex != (int)gumpIdMode)
        {
            gumpIdMode = (GumpIdMode)newModeIndex;
            if (gumpIdMode == GumpIdMode.CreateNew)
            {
                DetectNextAvailableGumpId();
            }
        }
        EditorGUILayout.EndHorizontal();

        // Show appropriate UI based on mode
        switch (gumpIdMode)
        {
            case GumpIdMode.OverwriteExisting:
                EditorGUILayout.HelpBox("Gump IDs will start at 0 and overwrite any existing gumps.", MessageType.Warning);
                break;

            case GumpIdMode.CreateNew:
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Next Available ID:", GUILayout.Width(120));
                EditorGUILayout.LabelField(detectedNextGumpId.ToString(), EditorStyles.boldLabel);
                if (GUILayout.Button("Refresh", GUILayout.Width(60)))
                {
                    DetectNextAvailableGumpId();
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.HelpBox("New gumps will be created starting from the detected next available ID.", MessageType.Info);
                break;

            case GumpIdMode.ManualStartId:
                startingGumpId = EditorGUILayout.IntField("Starting Gump ID:", startingGumpId);
                EditorGUILayout.HelpBox("Gumps will be created/overwritten starting from the specified ID.", MessageType.Info);
                break;
        }

        EditorGUILayout.Space(5);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Tags:", GUILayout.Width(100));
        tagsString = EditorGUILayout.TextField(tagsString);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.HelpBox("Comma-separated tags (e.g., 'synty, dark_fantasy, button')", MessageType.None);

        // Transparency Exclusion List
        if (enableShadowRemoval)
        {
            EditorGUILayout.Space(10);
            GUILayout.Label("Transparency Preservation", EditorStyles.miniBoldLabel);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Exclude IDs:", GUILayout.Width(100));
            string newExclusionList = EditorGUILayout.TextField(transparencyExclusionList);
            if (newExclusionList != transparencyExclusionList)
            {
                transparencyExclusionList = newExclusionList;
                ParseExclusionList();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(
                "Gump IDs that should KEEP transparency (e.g., glass bottles, translucent effects).\n" +
                "Format: comma-separated IDs or ranges. Examples:\n" +
                "  5, 10, 15 (specific IDs)\n" +
                "  100-110 (range of IDs)\n" +
                "  5, 100-110, 200 (mixed)",
                MessageType.None);

            if (excludedGumpIds.Count > 0)
            {
                EditorGUILayout.LabelField($"Excluded IDs: {excludedGumpIds.Count} total", EditorStyles.miniLabel);
            }
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawPreview()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("Preview", EditorStyles.boldLabel);

        // Preview file selection
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Select Preview File"))
        {
            string startPath = !string.IsNullOrEmpty(sourceFolder) ? sourceFolder : Application.dataPath;
            string path = EditorUtility.OpenFilePanel("Select PNG to Preview", startPath, "png");
            if (!string.IsNullOrEmpty(path))
            {
                previewFilePath = path;
                LoadPreviewTexture(path);
            }
        }
        if (GUILayout.Button("Refresh Preview"))
        {
            UpdatePreview();
        }
        EditorGUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(previewFilePath))
        {
            EditorGUILayout.LabelField("File: " + Path.GetFileName(previewFilePath), EditorStyles.miniLabel);
            if (previewOriginal != null)
            {
                EditorGUILayout.LabelField($"Size: {previewOriginal.width} x {previewOriginal.height}", EditorStyles.miniLabel);
            }
        }

        // Preview display
        if (previewComparison != null)
        {
            EditorGUILayout.Space(5);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label("Original", EditorStyles.centeredGreyMiniLabel);
            GUILayout.Space(20);
            GUILayout.Label("Processed", EditorStyles.centeredGreyMiniLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            previewScrollPos = EditorGUILayout.BeginScrollView(previewScrollPos, GUILayout.Height(250));

            float maxWidth = position.width - 40;
            float scale = Mathf.Min(2f, maxWidth / previewComparison.width); // Allow 2x zoom
            float displayWidth = previewComparison.width * scale;
            float displayHeight = previewComparison.height * scale;

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label(previewComparison, GUILayout.Width(displayWidth), GUILayout.Height(displayHeight));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            EditorGUILayout.EndScrollView();
        }
        else
        {
            EditorGUILayout.HelpBox("Select a PNG file to preview the effect. Changes to parameters update preview automatically.", MessageType.None);
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawBatchProcessing()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("Batch Processing", EditorStyles.boldLabel);

        // Scan for files button
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Scan Source Folder"))
        {
            ScanSourceFolder();
        }
        if (pendingFiles.Count > 0)
        {
            GUILayout.Label($"{pendingFiles.Count} PNG files found", EditorStyles.miniLabel);
        }
        EditorGUILayout.EndHorizontal();

        // File list toggle
        if (pendingFiles.Count > 0)
        {
            showFileList = EditorGUILayout.Foldout(showFileList, $"File List ({pendingFiles.Count} files)");
            if (showFileList)
            {
                fileListScrollPos = EditorGUILayout.BeginScrollView(fileListScrollPos, GUILayout.Height(150));
                foreach (var file in pendingFiles)
                {
                    EditorGUILayout.LabelField(Path.GetFileName(file), EditorStyles.miniLabel);
                }
                EditorGUILayout.EndScrollView();
            }
        }

        EditorGUILayout.Space(10);

        // Process button
        EditorGUI.BeginDisabledGroup(pendingFiles.Count == 0 || isProcessing || string.IsNullOrEmpty(outputFolder));
        if (GUILayout.Button("Process All Files", GUILayout.Height(30)))
        {
            ProcessAllFiles();
        }
        EditorGUI.EndDisabledGroup();

        // Progress
        if (isProcessing)
        {
            float progress = (float)processedCount / pendingFiles.Count;
            EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(GUILayout.Height(20)),
                progress, $"Processing: {processedCount}/{pendingFiles.Count}");
        }

        // Single file process
        EditorGUILayout.Space(5);
        if (GUILayout.Button("Process Single File..."))
        {
            string path = EditorUtility.OpenFilePanel("Select PNG to Process", sourceFolder, "png");
            if (!string.IsNullOrEmpty(path))
            {
                int singleFileGumpId = GetEffectiveStartingGumpId();
                ProcessSingleFile(path, singleFileGumpId);
                EditorUtility.DisplayDialog("Complete", $"Processed to gump_{singleFileGumpId}", "OK");
            }
        }

        EditorGUILayout.EndVertical();
    }

    private void LoadPreviewTexture(string path)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            previewOriginal = new Texture2D(2, 2);
            previewOriginal.LoadImage(bytes);
            previewOriginal.filterMode = FilterMode.Point;
            UpdatePreview();
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to load preview texture: {e.Message}");
            previewOriginal = null;
            previewProcessed = null;
            previewComparison = null;
        }
    }

    private void UpdatePreview()
    {
        if (previewOriginal == null) return;

        var preset = GetCurrentPreset();
        previewProcessed = DarkAestheticProcessor.ApplyDarkAesthetic(previewOriginal, preset);
        previewComparison = DarkAestheticProcessor.CreateComparisonTexture(previewOriginal, previewProcessed);
        Repaint();
    }

    private void ScanSourceFolder()
    {
        pendingFiles.Clear();

        if (string.IsNullOrEmpty(sourceFolder) || !Directory.Exists(sourceFolder))
        {
            EditorUtility.DisplayDialog("Error", "Please select a valid source folder.", "OK");
            return;
        }

        // Recursively find all PNG files
        string[] files = Directory.GetFiles(sourceFolder, "*.png", SearchOption.AllDirectories);
        foreach (var file in files)
        {
            if (!file.EndsWith(".meta"))
            {
                pendingFiles.Add(file);
            }
        }

        Debug.Log($"[UISpriteProcessor] Found {pendingFiles.Count} PNG files in {sourceFolder}");
    }

    /// <summary>
    /// Scans the output folder to find the highest existing gump ID and sets detectedNextGumpId
    /// </summary>
    private void DetectNextAvailableGumpId()
    {
        detectedNextGumpId = 0;

        if (string.IsNullOrEmpty(outputFolder) || !Directory.Exists(outputFolder))
        {
            Debug.Log("[UISpriteProcessor] Output folder doesn't exist yet, starting at ID 0");
            return;
        }

        try
        {
            // Look for folders matching pattern "gump_###"
            string[] gumpFolders = Directory.GetDirectories(outputFolder, "gump_*");
            int highestId = -1;

            foreach (string folder in gumpFolders)
            {
                string folderName = Path.GetFileName(folder);
                if (folderName.StartsWith("gump_"))
                {
                    string idPart = folderName.Substring(5); // Remove "gump_" prefix
                    if (int.TryParse(idPart, out int gumpId))
                    {
                        if (gumpId > highestId)
                        {
                            highestId = gumpId;
                        }
                    }
                }
            }

            detectedNextGumpId = highestId + 1;
            Debug.Log($"[UISpriteProcessor] Detected {gumpFolders.Length} existing gump folders. Highest ID: {highestId}. Next available: {detectedNextGumpId}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[UISpriteProcessor] Failed to scan output folder: {e.Message}");
            detectedNextGumpId = 0;
        }
    }

    /// <summary>
    /// Gets the effective starting gump ID based on the selected mode
    /// </summary>
    private int GetEffectiveStartingGumpId()
    {
        switch (gumpIdMode)
        {
            case GumpIdMode.OverwriteExisting:
                return 0;

            case GumpIdMode.CreateNew:
                DetectNextAvailableGumpId();
                return detectedNextGumpId;

            case GumpIdMode.ManualStartId:
                return startingGumpId;

            default:
                return 0;
        }
    }

    private void ProcessAllFiles()
    {
        if (pendingFiles.Count == 0) return;

        isProcessing = true;
        processedCount = 0;

        tags = ParseTags(tagsString);

        if (!Directory.Exists(outputFolder))
        {
            Directory.CreateDirectory(outputFolder);
        }

        int effectiveStartId = GetEffectiveStartingGumpId();
        int currentId = effectiveStartId;

        try
        {
            for (int i = 0; i < pendingFiles.Count; i++)
            {
                string filePath = pendingFiles[i];

                EditorUtility.DisplayProgressBar("Processing UI Sprites",
                    $"Processing {Path.GetFileName(filePath)} ({i + 1}/{pendingFiles.Count})",
                    (float)i / pendingFiles.Count);

                ProcessSingleFile(filePath, currentId);
                currentId++;
                processedCount++;
            }

            int lastId = currentId - 1;
            EditorUtility.DisplayDialog("Complete",
                $"Successfully processed {processedCount} sprites.\n\nGump IDs: {effectiveStartId} - {lastId}\nOutput folder: {outputFolder}",
                "OK");
        }
        catch (Exception e)
        {
            EditorUtility.DisplayDialog("Error", $"Processing failed: {e.Message}", "OK");
            Debug.LogError(e);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            isProcessing = false;
        }

        Debug.Log($"[UISpriteProcessor] Batch processing complete. {processedCount} files processed.");
    }

    private void ProcessSingleFile(string inputPath, int gumpId)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(inputPath);
            Texture2D sourceTexture = new Texture2D(2, 2);
            sourceTexture.LoadImage(bytes);
            sourceTexture.filterMode = FilterMode.Point;

            // Check if this gump ID should preserve transparency (e.g., glass bottles)
            bool preserveTransparency = ShouldPreserveTransparency(gumpId);

            // Create preset with chunk size calculated for THIS specific image
            var preset = new DarkAestheticProcessor.AestheticPreset
            {
                Name = "Custom",
                ColorLevels = colorLevels,
                Desaturation = desaturation,
                BlackCrush = blackCrush,
                DarkTintStrength = darkTintStrength,
                DarkTint = darkTint,
                ChunkSize = GetEffectiveChunkSize(sourceTexture),
                EnableDithering = enableDithering,
                EnableShadowRemoval = enableShadowRemoval && !preserveTransparency,
                AlphaThreshold = alphaThreshold
            };
            Texture2D processedTexture = DarkAestheticProcessor.ApplyDarkAesthetic(sourceTexture, preset);

            NineSliceData nineSlice = ParseNineSliceFromMeta(inputPath + ".meta");

            string gumpFolder = Path.Combine(outputFolder, $"gump_{gumpId}");
            if (!Directory.Exists(gumpFolder))
            {
                Directory.CreateDirectory(gumpFolder);
            }

            string outputImagePath = Path.Combine(gumpFolder, "image.png");
            byte[] pngBytes = processedTexture.EncodeToPNG();
            File.WriteAllBytes(outputImagePath, pngBytes);

            string fileName = Path.GetFileNameWithoutExtension(inputPath);
            string relativePath = inputPath.Replace("\\", "/");

            int assetsIndex = relativePath.IndexOf("Assets/");
            if (assetsIndex >= 0)
            {
                relativePath = relativePath.Substring(assetsIndex);
            }

            GumpMetadata metadata = new GumpMetadata
            {
                name = fileName,
                gumpId = gumpId,
                category = categoryName,
                sourcePath = relativePath,
                width = processedTexture.width,
                height = processedTexture.height,
                nineSlice = nineSlice,
                tags = tags
            };

            string jsonPath = Path.Combine(gumpFolder, "gump.json");
            string json = JsonUtility.ToJson(metadata, true);
            File.WriteAllText(jsonPath, json);

            DestroyImmediate(sourceTexture);
            DestroyImmediate(processedTexture);

            string chunkInfo = useDensityBasedChunking
                ? $"chunk={preset.ChunkSize} (density-based)"
                : $"chunk={preset.ChunkSize} (fixed)";
            string transparencyInfo = preserveTransparency ? " [TRANSPARENCY PRESERVED]" : "";
            Debug.Log($"[UISpriteProcessor] Processed: {fileName} ({metadata.width}x{metadata.height}) -> gump_{gumpId} [{chunkInfo}]{transparencyInfo}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[UISpriteProcessor] Failed to process {inputPath}: {e.Message}");
            throw;
        }
    }

    private NineSliceData ParseNineSliceFromMeta(string metaPath)
    {
        NineSliceData result = new NineSliceData();

        if (!File.Exists(metaPath))
        {
            return result;
        }

        try
        {
            string metaContent = File.ReadAllText(metaPath);
            Match match = Regex.Match(metaContent, @"spriteBorder:\s*\{x:\s*([\d.]+),\s*y:\s*([\d.]+),\s*z:\s*([\d.]+),\s*w:\s*([\d.]+)\}");

            if (match.Success)
            {
                result.left = Mathf.RoundToInt(float.Parse(match.Groups[1].Value));
                result.bottom = Mathf.RoundToInt(float.Parse(match.Groups[2].Value));
                result.right = Mathf.RoundToInt(float.Parse(match.Groups[3].Value));
                result.top = Mathf.RoundToInt(float.Parse(match.Groups[4].Value));
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[UISpriteProcessor] Failed to parse .meta file: {e.Message}");
        }

        return result;
    }

    private string[] ParseTags(string tagsInput)
    {
        if (string.IsNullOrEmpty(tagsInput))
            return new string[0];

        string[] parsed = tagsInput.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parsed.Length; i++)
        {
            parsed[i] = parsed[i].Trim().ToLowerInvariant();
        }
        return parsed;
    }

    /// <summary>
    /// Parse the exclusion list string into a HashSet of gump IDs
    /// Supports individual IDs (5, 10, 15) and ranges (100-110)
    /// </summary>
    private void ParseExclusionList()
    {
        excludedGumpIds.Clear();

        if (string.IsNullOrEmpty(transparencyExclusionList))
            return;

        string[] parts = transparencyExclusionList.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);

        foreach (string part in parts)
        {
            string trimmed = part.Trim();

            // Check for range (e.g., "100-110")
            if (trimmed.Contains("-"))
            {
                string[] rangeParts = trimmed.Split('-');
                if (rangeParts.Length == 2 &&
                    int.TryParse(rangeParts[0].Trim(), out int start) &&
                    int.TryParse(rangeParts[1].Trim(), out int end))
                {
                    for (int id = start; id <= end; id++)
                    {
                        excludedGumpIds.Add(id);
                    }
                }
            }
            else
            {
                // Single ID
                if (int.TryParse(trimmed, out int id))
                {
                    excludedGumpIds.Add(id);
                }
            }
        }
    }

    /// <summary>
    /// Check if a gump ID should preserve transparency (skip shadow removal)
    /// </summary>
    private bool ShouldPreserveTransparency(int gumpId)
    {
        return excludedGumpIds.Contains(gumpId);
    }

    [Serializable]
    private class GumpMetadata
    {
        public string name;
        public int gumpId;
        public string category;
        public string sourcePath;
        public int width;
        public int height;
        public NineSliceData nineSlice;
        public string[] tags;
    }

    [Serializable]
    private class NineSliceData
    {
        public int left;
        public int right;
        public int top;
        public int bottom;
    }
}
