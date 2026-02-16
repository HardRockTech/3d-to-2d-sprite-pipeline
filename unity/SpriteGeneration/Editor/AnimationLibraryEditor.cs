using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.Editor
{
    /// <summary>
    /// Custom editor for AnimationLibrary with bulk selection tools.
    /// Provides quick enable/disable by category, stance, and individual entry.
    /// </summary>
    [CustomEditor(typeof(AnimationLibrary))]
    public class AnimationLibraryEditor : UnityEditor.Editor
    {
        private AnimationLibrary library;
        private Dictionary<string, bool> categoryFoldouts = new Dictionary<string, bool>();
        private Dictionary<string, bool> entryFoldouts = new Dictionary<string, bool>(); // For expanded phased entries
        private bool showStanceButtons = true;
        private Vector2 scrollPosition;

        // Styles
        private GUIStyle headerStyle;
        private GUIStyle categoryHeaderStyle;
        private GUIStyle entryStyle;
        private GUIStyle missingClipStyle;
        private GUIStyle phasedBadgeStyle;
        private bool stylesInitialized;

        private void OnEnable()
        {
            library = (AnimationLibrary)target;
            // Reset styles on enable - they may be invalid after domain reload
            stylesInitialized = false;
        }

        private void InitStyles()
        {
            // Always reinitialize if styles are null (can happen after domain reload)
            if (stylesInitialized && phasedBadgeStyle != null) return;

            headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter
            };

            categoryHeaderStyle = new GUIStyle(EditorStyles.foldoutHeader)
            {
                fontStyle = FontStyle.Bold
            };

            entryStyle = new GUIStyle(EditorStyles.label)
            {
                richText = true
            };

            missingClipStyle = new GUIStyle(EditorStyles.label)
            {
                richText = true,
                normal = { textColor = new Color(1f, 0.5f, 0.5f) }
            };

            phasedBadgeStyle = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                fixedWidth = 20,
                fixedHeight = 16
            };

            stylesInitialized = true;
        }

        public override void OnInspectorGUI()
        {
            InitStyles();

            EditorGUILayout.Space(5);

            // Header with counts
            DrawHeader();

            EditorGUILayout.Space(10);

            // Quick action buttons
            DrawQuickActions();

            EditorGUILayout.Space(10);

            // Stance quick-select buttons
            DrawStanceButtons();

            EditorGUILayout.Space(10);

            // Category-organized animation list
            DrawCategoryList();
        }

        private void DrawHeader()
        {
            int enabledCount = library.GetEnabledCount();
            int totalCount = library.Entries.Count;
            int clipCount = library.GetClipCount();

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Animation Library", headerStyle);
            EditorGUILayout.Space(5);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField($"{enabledCount} of {totalCount} animations enabled", EditorStyles.centeredGreyMiniLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField($"{clipCount} animations have clips assigned", EditorStyles.centeredGreyMiniLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawQuickActions()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Quick Actions", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Enable All", GUILayout.Height(25)))
            {
                Undo.RecordObject(library, "Enable All Animations");
                library.SetAllEnabled(true);
                EditorUtility.SetDirty(library);
            }

            if (GUILayout.Button("Disable All", GUILayout.Height(25)))
            {
                Undo.RecordObject(library, "Disable All Animations");
                library.SetAllEnabled(false);
                EditorUtility.SetDirty(library);
            }

            if (GUILayout.Button("Invert Selection", GUILayout.Height(25)))
            {
                Undo.RecordObject(library, "Invert Animation Selection");
                library.InvertEnabled();
                EditorUtility.SetDirty(library);
            }

            EditorGUILayout.EndHorizontal();

            // Enable only animations with clips
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Enable All With Clips", GUILayout.Height(25)))
            {
                Undo.RecordObject(library, "Enable All With Clips");
                library.SetAllEnabled(false);
                foreach (var entry in library.Entries)
                {
                    if (entry.HasClip)
                        entry.Enabled = true;
                }
                EditorUtility.SetDirty(library);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            // Auto-assign clips button
            EditorGUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.6f, 0.9f, 0.6f);
            if (GUILayout.Button("Auto-Assign Clips...", GUILayout.Height(30)))
            {
                ClipAssignmentWindow.Open(library);
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawStanceButtons()
        {
            showStanceButtons = EditorGUILayout.BeginFoldoutHeaderGroup(showStanceButtons, "Quick Select by Stance");

            if (showStanceButtons)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                var stances = library.GetAllStances();

                // Draw stance buttons in rows of 4
                int buttonsPerRow = 4;
                for (int i = 0; i < stances.Count; i += buttonsPerRow)
                {
                    EditorGUILayout.BeginHorizontal();

                    for (int j = 0; j < buttonsPerRow && i + j < stances.Count; j++)
                    {
                        string stance = stances[i + j];
                        if (GUILayout.Button(stance, GUILayout.MinWidth(80)))
                        {
                            Undo.RecordObject(library, $"Select {stance} Animations");
                            // If shift is held, add to selection; otherwise replace
                            if (!Event.current.shift)
                                library.SetAllEnabled(false);
                            library.SetEnabledByStance(stance, true);
                            EditorUtility.SetDirty(library);
                        }
                    }

                    EditorGUILayout.EndHorizontal();
                }

                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Tip: Hold Shift to add to current selection", EditorStyles.centeredGreyMiniLabel);

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawCategoryList()
        {
            var categories = library.GetAllCategories();

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, GUILayout.MaxHeight(500));

            foreach (var category in categories)
            {
                DrawCategorySection(category);
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(10);

            // Default inspector for entries (collapsible)
            if (GUILayout.Button("Show Raw Entry List"))
            {
                DrawDefaultInspector();
            }
        }

        private void DrawCategorySection(string category)
        {
            // Initialize foldout state if needed
            if (!categoryFoldouts.ContainsKey(category))
                categoryFoldouts[category] = false;

            var entries = library.GetEntriesByCategory(category);
            int enabledCount = library.GetEnabledCountByCategory(category);
            int totalCount = library.GetCountByCategory(category);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Category header with foldout
            EditorGUILayout.BeginHorizontal();

            categoryFoldouts[category] = EditorGUILayout.Foldout(
                categoryFoldouts[category],
                $"{category} ({enabledCount}/{totalCount})",
                true,
                EditorStyles.foldoutHeader
            );

            GUILayout.FlexibleSpace();

            // Category quick buttons
            if (GUILayout.Button("All", GUILayout.Width(40)))
            {
                Undo.RecordObject(library, $"Enable All {category}");
                library.SetEnabledByCategory(category, true);
                EditorUtility.SetDirty(library);
            }

            if (GUILayout.Button("None", GUILayout.Width(45)))
            {
                Undo.RecordObject(library, $"Disable All {category}");
                library.SetEnabledByCategory(category, false);
                EditorUtility.SetDirty(library);
            }

            EditorGUILayout.EndHorizontal();

            // Draw entries if expanded
            if (categoryFoldouts[category])
            {
                EditorGUI.indentLevel++;

                foreach (var entry in entries)
                {
                    DrawAnimationEntry(entry);
                }

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawAnimationEntry(AnimationEntry entry)
        {
            // Get or create foldout state for this entry
            if (!entryFoldouts.ContainsKey(entry.ActionName))
                entryFoldouts[entry.ActionName] = false;

            EditorGUILayout.BeginVertical();

            // Main row
            EditorGUILayout.BeginHorizontal();

            // Enable toggle
            EditorGUI.BeginChangeCheck();
            bool newEnabled = EditorGUILayout.Toggle(entry.Enabled, GUILayout.Width(20));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(library, $"Toggle {entry.ActionName}");
                entry.Enabled = newEnabled;
                EditorUtility.SetDirty(library);
            }

            // Action name (clickable to expand if phased or to configure phased mode)
            string displayName = entry.ActionName;
            if (displayName.Length > 20)
                displayName = displayName.Substring(0, 17) + "...";

            GUIStyle style = entry.HasClip ? (entryStyle ?? EditorStyles.label) : (missingClipStyle ?? EditorStyles.label);

            // Foldout arrow for phased entries or entries that could be phased
            bool canBePhased = entry.Category == "Magic" || entry.ActionName.Contains("Cast") || entry.ActionName.Contains("Channel");
            if (entry.HasPhases || canBePhased)
            {
                entryFoldouts[entry.ActionName] = EditorGUILayout.Foldout(
                    entryFoldouts[entry.ActionName],
                    displayName,
                    true
                );
            }
            else
            {
                EditorGUILayout.LabelField(displayName, style, GUILayout.Width(150));
            }

            // Phased indicator/toggle button
            GUIStyle badgeStyle = phasedBadgeStyle ?? EditorStyles.miniButton;
            if (entry.HasPhases)
            {
                GUI.backgroundColor = new Color(0.5f, 0.8f, 1f);
                if (GUILayout.Button("P", badgeStyle, GUILayout.Width(20), GUILayout.Height(16)))
                {
                    entryFoldouts[entry.ActionName] = !entryFoldouts[entry.ActionName];
                }
                GUI.backgroundColor = Color.white;
            }
            else if (canBePhased)
            {
                GUI.backgroundColor = new Color(0.7f, 0.7f, 0.7f);
                if (GUILayout.Button("·", badgeStyle, GUILayout.Width(20), GUILayout.Height(16)))
                {
                    Undo.RecordObject(library, $"Enable Phased for {entry.ActionName}");
                    entry.HasPhases = true;
                    entry.LoopMode = PhaseLoopMode.UntilSignal;
                    entryFoldouts[entry.ActionName] = true;
                    EditorUtility.SetDirty(library);
                }
                GUI.backgroundColor = Color.white;
            }

            // Clip assignment field (main clip for non-phased, or StartClip indicator for phased)
            if (!entry.HasPhases)
            {
                EditorGUI.BeginChangeCheck();
                var newClip = (AnimationClip)EditorGUILayout.ObjectField(
                    entry.Clip,
                    typeof(AnimationClip),
                    false,
                    GUILayout.Width(160)
                );
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(library, $"Assign Clip to {entry.ActionName}");
                    entry.Clip = newClip;
                    EditorUtility.SetDirty(library);
                }
            }
            else
            {
                // Show phase clip summary for phased entries
                int clipCount = (entry.StartClip != null ? 1 : 0) + (entry.LoopClip != null ? 1 : 0) + (entry.EndClip != null ? 1 : 0);
                string phaseInfo = $"{clipCount}/3 clips";
                EditorGUILayout.LabelField(phaseInfo, EditorStyles.centeredGreyMiniLabel, GUILayout.Width(160));
            }

            // Weapon mode dropdown
            var resolvedMode = AnimationEntry.ResolveWeaponMode(entry.ActionName, entry.Category, entry.WeaponMode);
            string modeLabel = entry.WeaponMode == WeaponRenderMode.Auto
                ? resolvedMode.ToString().Substring(0, 1).ToLower()
                : resolvedMode.ToString().Substring(0, 1).ToUpper();
            var modeColor = resolvedMode == WeaponRenderMode.Drawn ? new Color(1f, 0.7f, 0.5f)
                : resolvedMode == WeaponRenderMode.Sheathed ? new Color(0.5f, 0.8f, 1f)
                : new Color(0.6f, 0.6f, 0.6f);
            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = modeColor;
            EditorGUI.BeginChangeCheck();
            var newWeaponMode = (WeaponRenderMode)EditorGUILayout.EnumPopup(entry.WeaponMode, GUILayout.Width(55));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(library, $"Change WeaponMode for {entry.ActionName}");
                entry.WeaponMode = newWeaponMode;
                EditorUtility.SetDirty(library);
            }
            GUI.backgroundColor = prevBg;

            // Frame count
            string frameInfo;
            if (entry.HasPhases)
            {
                int total = entry.GetTotalFrameCount();
                frameInfo = $"{total}f";
            }
            else
            {
                frameInfo = entry.IsStaticPose ? "static" : $"{entry.NumFrames}f";
            }
            EditorGUILayout.LabelField(frameInfo, EditorStyles.centeredGreyMiniLabel, GUILayout.Width(40));

            EditorGUILayout.EndHorizontal();

            // Expanded phased animation settings
            if (entryFoldouts[entry.ActionName] && (entry.HasPhases || canBePhased))
            {
                DrawPhasedAnimationSettings(entry);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawPhasedAnimationSettings(AnimationEntry entry)
        {
            EditorGUI.indentLevel += 2;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // HasPhases toggle
            EditorGUI.BeginChangeCheck();
            bool newHasPhases = EditorGUILayout.Toggle("Phased Animation", entry.HasPhases);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(library, $"Toggle Phased for {entry.ActionName}");
                entry.HasPhases = newHasPhases;
                if (newHasPhases && entry.LoopMode == PhaseLoopMode.None)
                    entry.LoopMode = PhaseLoopMode.UntilSignal;
                EditorUtility.SetDirty(library);
            }

            if (entry.HasPhases)
            {
                EditorGUILayout.Space(5);

                // Loop Mode
                EditorGUI.BeginChangeCheck();
                var newLoopMode = (PhaseLoopMode)EditorGUILayout.EnumPopup("Loop Mode", entry.LoopMode);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(library, $"Change LoopMode for {entry.ActionName}");
                    entry.LoopMode = newLoopMode;
                    EditorUtility.SetDirty(library);
                }

                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Phase Clips", EditorStyles.boldLabel);

                // Start Clip
                EditorGUI.BeginChangeCheck();
                var newStartClip = (AnimationClip)EditorGUILayout.ObjectField("Start Clip", entry.StartClip, typeof(AnimationClip), false);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(library, $"Assign StartClip to {entry.ActionName}");
                    entry.StartClip = newStartClip;
                    EditorUtility.SetDirty(library);
                }

                // Loop Clip
                EditorGUI.BeginChangeCheck();
                var newLoopClip = (AnimationClip)EditorGUILayout.ObjectField("Loop Clip", entry.LoopClip, typeof(AnimationClip), false);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(library, $"Assign LoopClip to {entry.ActionName}");
                    entry.LoopClip = newLoopClip;
                    EditorUtility.SetDirty(library);
                }

                // End Clip
                EditorGUI.BeginChangeCheck();
                var newEndClip = (AnimationClip)EditorGUILayout.ObjectField("End Clip", entry.EndClip, typeof(AnimationClip), false);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(library, $"Assign EndClip to {entry.ActionName}");
                    entry.EndClip = newEndClip;
                    EditorUtility.SetDirty(library);
                }

                EditorGUILayout.Space(5);

                // Frame counts (show calculated values, allow override)
                EditorGUILayout.LabelField("Frame Counts (0 = auto from clip)", EditorStyles.miniLabel);

                // Start frame count
                EditorGUI.BeginChangeCheck();
                int newStartFrames = EditorGUILayout.IntField($"Start Frames ({entry.GetStartFrameCount()})", entry.StartFrameCount);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(library, $"Change StartFrameCount for {entry.ActionName}");
                    entry.StartFrameCount = newStartFrames;
                    EditorUtility.SetDirty(library);
                }

                // Loop frame count
                EditorGUI.BeginChangeCheck();
                int newLoopFrames = EditorGUILayout.IntField($"Loop Frames ({entry.GetLoopFrameCount()})", entry.LoopFrameCount);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(library, $"Change LoopFrameCount for {entry.ActionName}");
                    entry.LoopFrameCount = newLoopFrames;
                    EditorUtility.SetDirty(library);
                }

                // End frame count
                EditorGUI.BeginChangeCheck();
                int newEndFrames = EditorGUILayout.IntField($"End Frames ({entry.GetEndFrameCount()})", entry.EndFrameCount);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(library, $"Change EndFrameCount for {entry.ActionName}");
                    entry.EndFrameCount = newEndFrames;
                    EditorUtility.SetDirty(library);
                }

                // Summary
                EditorGUILayout.Space(3);
                int totalFrames = entry.GetTotalFrameCount();
                int loopStart = entry.GetLoopStartFrame();
                int endStart = entry.GetEndStartFrame();
                EditorGUILayout.LabelField($"Total: {totalFrames} frames  |  Loop@{loopStart}  |  End@{endStart}", EditorStyles.centeredGreyMiniLabel);
            }

            EditorGUILayout.EndVertical();
            EditorGUI.indentLevel -= 2;
        }
    }
}
