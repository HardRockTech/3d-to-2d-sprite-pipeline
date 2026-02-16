using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.Utilities
{
    /// <summary>
    /// Generates animation manifest JSON file for Arena animation system.
    /// Maps descriptive action names to numeric indices for runtime lookup.
    /// </summary>
    public class AnimationManifestGenerator : MonoBehaviour
    {
        /// <summary>
        /// Generate animation manifest from sprite generation config
        /// </summary>
        public static AnimationManifest Generate(SpriteGenConfig config)
        {
            if (config == null)
            {
                Debug.LogError("Config is null");
                return null;
            }

            var manifest = new AnimationManifest
            {
                FormatVersion = "1.0",
                Generator = "Arena Teleport Sprite Generator v4.2",
                GeneratedDate = DateTime.UtcNow,
                BodyTypes = new Dictionary<int, BodyTypeInfo>()
            };

            // Create body type info
            var bodyInfo = new BodyTypeInfo
            {
                Name = config.BodyName,
                BodyID = config.BodyID,
                Description = $"Generated from Unity Sprite Generator",
                Actions = new Dictionary<int, ActionInfo>()
            };

            // Process each animation from AnimationLibrary
            var animations = config.GetAnimationsToRender();
            foreach (var anim in animations)
            {
                // Validate action index is unique
                if (bodyInfo.Actions.ContainsKey(anim.ActionIndex))
                {
                    Debug.LogWarning($"Duplicate action index {anim.ActionIndex} for {anim.ActionName}. Skipping.");
                    continue;
                }

                // Determine frame count
                int frameCount = anim.NumFrames;
                if (frameCount == 0 && anim.SourceClip != null)
                {
                    // Auto-detect from clip length
                    frameCount = Mathf.RoundToInt(anim.SourceClip.length * anim.FramesPerSecond);
                }

                // Create action info
                bodyInfo.Actions[anim.ActionIndex] = new ActionInfo
                {
                    Name = anim.ActionName,
                    SourceAnimation = anim.SourceClipName,
                    Category = anim.Category,
                    Description = $"{anim.Category} animation: {anim.ActionName}",
                    FrameCount = frameCount,
                    FramesPerSecond = anim.FramesPerSecond,
                    Looping = anim.Looping,
                    Directions = anim.Directions,
                    GIFFrameDuration = anim.GIFFrameDuration
                };
            }

            manifest.BodyTypes[config.BodyID] = bodyInfo;

            Debug.Log($"Generated manifest for Body {config.BodyID} with {bodyInfo.Actions.Count} animations");
            return manifest;
        }

        /// <summary>
        /// Save manifest to JSON file
        /// </summary>
        public static void SaveToFile(AnimationManifest manifest, string filePath)
        {
            if (manifest == null)
            {
                Debug.LogError("Manifest is null");
                return;
            }

            try
            {
                string directory = Path.GetDirectoryName(filePath);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = JsonUtility.ToJson(manifest, true);
                File.WriteAllText(filePath, json);

                Debug.Log($"Animation manifest saved to: {filePath}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"Failed to save manifest: {ex.Message}");
            }
        }

        /// <summary>
        /// Generate and save manifest from config
        /// </summary>
        public static void GenerateAndSave(SpriteGenConfig config, string outputDirectory)
        {
            var manifest = Generate(config);
            if (manifest != null)
            {
                string filePath = Path.Combine(outputDirectory, "animation_manifest.json");
                SaveToFile(manifest, filePath);
            }
        }
    }

    /// <summary>
    /// Animation manifest data structure
    /// </summary>
    [Serializable]
    public class AnimationManifest
    {
        public string FormatVersion;
        public string Generator;
        public DateTime GeneratedDate;
        public Dictionary<int, BodyTypeInfo> BodyTypes;
    }

    /// <summary>
    /// Body type information
    /// </summary>
    [Serializable]
    public class BodyTypeInfo
    {
        public int BodyID;
        public string Name;
        public string Description;
        public Dictionary<int, ActionInfo> Actions;
    }

    /// <summary>
    /// Action information
    /// </summary>
    [Serializable]
    public class ActionInfo
    {
        public string Name;              // "Walk_Forward"
        public string SourceAnimation;   // "A_MOD_BL_Walk_F_Masc"
        public string Category;          // "Locomotion"
        public string Description;       // "Forward walking animation"
        public int FrameCount;           // 10
        public float FramesPerSecond;    // 15
        public bool Looping;             // true
        public int Directions;           // 8
        public int GIFFrameDuration;     // 66 (milliseconds per frame in GIF)
    }
}
