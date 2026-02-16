using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.Editor
{
    /// <summary>
    /// Editor window for intelligent clip-to-action assignment.
    /// Scans available clips, suggests matches, and allows bulk assignment.
    /// </summary>
    public class ClipAssignmentWindow : EditorWindow
    {
        private AnimationLibrary library;
        private List<MatchResult> matches = new List<MatchResult>();
        private Vector2 scrollPosition;

        // Filter settings
        private float minConfidence = 0.3f;
        private bool showHighConfidence = true;
        private bool showMediumConfidence = true;
        private bool showLowConfidence = false;
        private bool hideAlreadyAssigned = true;
        private string stanceFilter = "All";
        private string categoryFilter = "All";

        // UI state
        private bool isScanning;
        private string statusMessage = "Click 'Scan for Clips' to find matches.";
        private int matchesApplied;

        // Styles
        private GUIStyle headerStyle;
        private GUIStyle highConfidenceStyle;
        private GUIStyle mediumConfidenceStyle;
        private GUIStyle lowConfidenceStyle;
        private bool stylesInitialized;

        /// <summary>
        /// Open the window with a reference to the library.
        /// </summary>
        public static void Open(AnimationLibrary library)
        {
            var window = GetWindow<ClipAssignmentWindow>("Clip Assignment");
            window.library = library;
            window.minSize = new Vector2(700, 500);
            window.Show();
        }

        private void InitStyles()
        {
            if (stylesInitialized) return;

            headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter
            };

            highConfidenceStyle = new GUIStyle(EditorStyles.label)
            {
                normal = { textColor = new Color(0.4f, 0.8f, 0.4f) }
            };

            mediumConfidenceStyle = new GUIStyle(EditorStyles.label)
            {
                normal = { textColor = new Color(0.9f, 0.7f, 0.2f) }
            };

            lowConfidenceStyle = new GUIStyle(EditorStyles.label)
            {
                normal = { textColor = new Color(0.8f, 0.4f, 0.4f) }
            };

            stylesInitialized = true;
        }

        private void OnGUI()
        {
            InitStyles();

            if (library == null)
            {
                EditorGUILayout.HelpBox("No AnimationLibrary selected. Open this window from the AnimationLibrary inspector.", MessageType.Warning);
                return;
            }

            EditorGUILayout.Space(10);

            // Header
            DrawHeader();

            EditorGUILayout.Space(10);

            // Scan controls
            DrawScanControls();

            EditorGUILayout.Space(10);

            // Filters
            DrawFilters();

            EditorGUILayout.Space(10);

            // Results list
            DrawResultsList();

            EditorGUILayout.Space(10);

            // Action buttons
            DrawActionButtons();
        }

        private void DrawHeader()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField("Intelligent Clip Assignment", headerStyle);
            EditorGUILayout.Space(5);

            var stats = ClipMatcher.GetMatchStats(matches);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField($"Found: {matches.Count} matches ({stats.high} high, {stats.medium} medium, {stats.low} low)", EditorStyles.centeredGreyMiniLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField(statusMessage, EditorStyles.centeredGreyMiniLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawScanControls()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Scan Settings", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.LabelField("Min Confidence:", GUILayout.Width(100));
            minConfidence = EditorGUILayout.Slider(minConfidence, 0f, 1f);

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            EditorGUI.BeginDisabledGroup(isScanning);
            if (GUILayout.Button("Scan for Clips", GUILayout.Height(30)))
            {
                ScanForMatches();
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndVertical();
        }

        private void DrawFilters()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Filters", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();

            // Confidence level toggles
            EditorGUILayout.LabelField("Show:", GUILayout.Width(40));
            showHighConfidence = GUILayout.Toggle(showHighConfidence, "High", GUILayout.Width(50));
            showMediumConfidence = GUILayout.Toggle(showMediumConfidence, "Medium", GUILayout.Width(60));
            showLowConfidence = GUILayout.Toggle(showLowConfidence, "Low", GUILayout.Width(45));

            GUILayout.Space(20);
            hideAlreadyAssigned = GUILayout.Toggle(hideAlreadyAssigned, "Hide entries with clips", GUILayout.Width(150));

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();

            // Stance filter
            EditorGUILayout.LabelField("Stance:", GUILayout.Width(50));
            var stances = new List<string> { "All" };
            stances.AddRange(library.GetAllStances());
            int stanceIndex = stances.IndexOf(stanceFilter);
            if (stanceIndex < 0) stanceIndex = 0;
            stanceIndex = EditorGUILayout.Popup(stanceIndex, stances.ToArray(), GUILayout.Width(100));
            stanceFilter = stances[stanceIndex];

            GUILayout.Space(20);

            // Category filter
            EditorGUILayout.LabelField("Category:", GUILayout.Width(60));
            var categories = new List<string> { "All" };
            categories.AddRange(library.GetAllCategories());
            int catIndex = categories.IndexOf(categoryFilter);
            if (catIndex < 0) catIndex = 0;
            catIndex = EditorGUILayout.Popup(catIndex, categories.ToArray(), GUILayout.Width(100));
            categoryFilter = categories[catIndex];

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawResultsList()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Match Results", EditorStyles.boldLabel);

            // Select/Deselect all
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select All Visible", GUILayout.Width(120)))
            {
                foreach (var match in GetFilteredMatches())
                {
                    match.Selected = true;
                }
            }
            if (GUILayout.Button("Deselect All", GUILayout.Width(100)))
            {
                foreach (var match in matches)
                {
                    match.Selected = false;
                }
            }
            if (GUILayout.Button("Select High Confidence", GUILayout.Width(140)))
            {
                foreach (var match in matches.Where(m => m.Confidence >= 0.8f))
                {
                    match.Selected = true;
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            // Header row
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("", GUILayout.Width(20)); // Checkbox column
            EditorGUILayout.LabelField("Clip Name", EditorStyles.miniBoldLabel, GUILayout.Width(200));
            EditorGUILayout.LabelField("→", EditorStyles.miniBoldLabel, GUILayout.Width(20));
            EditorGUILayout.LabelField("Action Entry", EditorStyles.miniBoldLabel, GUILayout.Width(200));
            EditorGUILayout.LabelField("Conf.", EditorStyles.miniBoldLabel, GUILayout.Width(50));
            EditorGUILayout.LabelField("Reason", EditorStyles.miniBoldLabel);
            EditorGUILayout.EndHorizontal();

            // Results scroll view
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, GUILayout.MaxHeight(300));

            var filteredMatches = GetFilteredMatches();
            int displayed = 0;
            int maxDisplay = 200; // Limit for performance

            foreach (var match in filteredMatches)
            {
                if (displayed >= maxDisplay)
                {
                    EditorGUILayout.HelpBox($"Showing first {maxDisplay} results. Use filters to narrow down.", MessageType.Info);
                    break;
                }

                DrawMatchRow(match);
                displayed++;
            }

            if (displayed == 0 && matches.Count > 0)
            {
                EditorGUILayout.HelpBox("No matches visible with current filters.", MessageType.Info);
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawMatchRow(MatchResult match)
        {
            // Get confidence style
            GUIStyle confStyle = match.Confidence >= 0.8f ? highConfidenceStyle :
                                 match.Confidence >= 0.5f ? mediumConfidenceStyle :
                                 lowConfidenceStyle;

            EditorGUILayout.BeginHorizontal();

            // Selection checkbox
            match.Selected = EditorGUILayout.Toggle(match.Selected, GUILayout.Width(20));

            // Clip name
            string clipName = match.Clip != null ? match.Clip.name : "(null)";
            if (clipName.Length > 28) clipName = clipName.Substring(0, 25) + "...";
            EditorGUILayout.LabelField(clipName, GUILayout.Width(200));

            // Arrow
            EditorGUILayout.LabelField("→", GUILayout.Width(20));

            // Entry name
            string entryName = match.Entry != null ? match.Entry.ActionName : "(null)";
            if (entryName.Length > 28) entryName = entryName.Substring(0, 25) + "...";

            // Color the entry name if it already has a clip
            if (match.Entry != null && match.Entry.HasClip)
            {
                EditorGUILayout.LabelField(entryName + " *", lowConfidenceStyle, GUILayout.Width(200));
            }
            else
            {
                EditorGUILayout.LabelField(entryName, GUILayout.Width(200));
            }

            // Confidence
            EditorGUILayout.LabelField($"{match.Confidence:P0}", confStyle, GUILayout.Width(50));

            // Reason
            EditorGUILayout.LabelField(match.Reason, EditorStyles.miniLabel);

            EditorGUILayout.EndHorizontal();
        }

        private void DrawActionButtons()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            int selectedCount = matches.Count(m => m.Selected);
            EditorGUILayout.LabelField($"{selectedCount} matches selected", EditorStyles.centeredGreyMiniLabel);

            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginDisabledGroup(selectedCount == 0);
            if (GUILayout.Button($"Apply Selected ({selectedCount})", GUILayout.Height(30)))
            {
                ApplySelectedMatches();
            }
            EditorGUI.EndDisabledGroup();

            int highCount = matches.Count(m => m.Confidence >= 0.8f && !m.Entry.HasClip);
            EditorGUI.BeginDisabledGroup(highCount == 0);
            if (GUILayout.Button($"Apply All High Confidence ({highCount})", GUILayout.Height(30)))
            {
                ApplyHighConfidenceMatches();
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndHorizontal();

            if (matchesApplied > 0)
            {
                EditorGUILayout.HelpBox($"Applied {matchesApplied} clip assignments. Don't forget to save the asset!", MessageType.Info);
            }

            EditorGUILayout.EndVertical();
        }

        private List<MatchResult> GetFilteredMatches()
        {
            return matches.Where(m =>
            {
                // Confidence filter
                if (m.Confidence >= 0.8f && !showHighConfidence) return false;
                if (m.Confidence >= 0.5f && m.Confidence < 0.8f && !showMediumConfidence) return false;
                if (m.Confidence < 0.5f && !showLowConfidence) return false;

                // Hide already assigned
                if (hideAlreadyAssigned && m.Entry.HasClip) return false;

                // Stance filter
                if (stanceFilter != "All")
                {
                    var entryStance = AnimationLibrary.GetStanceFromActionName(m.Entry.ActionName);
                    if (entryStance != stanceFilter) return false;
                }

                // Category filter
                if (categoryFilter != "All" && m.Entry.Category != categoryFilter) return false;

                return true;
            }).ToList();
        }

        private void ScanForMatches()
        {
            isScanning = true;
            statusMessage = "Scanning...";
            Repaint();

            try
            {
                matches = ClipMatcher.MatchAllClips(library, minConfidence, "Assets/ExplosiveLLC");

                var stats = ClipMatcher.GetMatchStats(matches);
                statusMessage = $"Scan complete. Found {matches.Count} potential matches.";

                // Auto-select high confidence matches
                foreach (var match in matches.Where(m => m.Confidence >= 0.8f && !m.Entry.HasClip))
                {
                    match.Selected = true;
                }
            }
            catch (System.Exception ex)
            {
                statusMessage = $"Error: {ex.Message}";
                Debug.LogException(ex);
            }
            finally
            {
                isScanning = false;
                Repaint();
            }
        }

        private void ApplySelectedMatches()
        {
            Undo.RecordObject(library, "Apply Clip Assignments");

            int applied = 0;
            foreach (var match in matches.Where(m => m.Selected))
            {
                if (match.Entry != null && match.Clip != null)
                {
                    match.Entry.Clip = match.Clip;
                    match.Entry.Enabled = true;
                    match.Selected = false;
                    applied++;
                }
            }

            EditorUtility.SetDirty(library);
            matchesApplied = applied;
            statusMessage = $"Applied {applied} assignments.";

            // Re-scan to update states
            ScanForMatches();
        }

        private void ApplyHighConfidenceMatches()
        {
            Undo.RecordObject(library, "Apply High Confidence Clip Assignments");

            int applied = 0;
            foreach (var match in matches.Where(m => m.Confidence >= 0.8f && !m.Entry.HasClip))
            {
                if (match.Entry != null && match.Clip != null)
                {
                    match.Entry.Clip = match.Clip;
                    match.Entry.Enabled = true;
                    applied++;
                }
            }

            EditorUtility.SetDirty(library);
            matchesApplied = applied;
            statusMessage = $"Applied {applied} high-confidence assignments.";

            // Re-scan to update states
            ScanForMatches();
        }
    }
}
