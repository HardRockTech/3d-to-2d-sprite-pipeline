using UnityEngine;
using System.Collections.Generic;

namespace SpriteGeneration.Core
{
    /// <summary>
    /// Controls masking for sprite rendering to handle part visibility and occlusion.
    /// The mask character should only contain naked/base body parts to provide proper occlusion
    /// without creating dependencies between armor pieces.
    /// </summary>
    public class MaskRenderController : MonoBehaviour
    {
        [Header("Characters")]
        [SerializeField] private GameObject mainCharacter;
        [SerializeField] private GameObject maskCharacter;
        [Tooltip("The naked/base character used for creating masks. Should never change once set.")]
        [SerializeField] private GameObject nakedCharacter;

        [Header("Part Groups")]
        [SerializeField] private Transform partGroupsRoot;

        [Header("Bone-Parented Part Groups")]
        [Tooltip("Part groups that live on the skeleton (e.g. weapons on hand bones) rather than under the PartGroups root. " +
                 "Name each entry like 'Mainhand_Parts' - the '_Parts' suffix is stripped to get the group name.")]
        [SerializeField] private List<Transform> boneParentedPartGroups = new List<Transform>();

        [Header("Settings")]
        [SerializeField] private Material blackMaskMaterial;
        [SerializeField] private bool autoInitialize = true;


        // Part group definitions
        private Dictionary<string, List<Transform>> partGroups = new Dictionary<string, List<Transform>>();

        /// <summary>
        /// Maps part group names to the body part codes that should be hidden on the mask.
        /// These codes are extracted from Synty naming convention (e.g., "SK_HUMN_BASE_01HNDL")
        /// </summary>
        private static readonly Dictionary<string, string[]> GroupToMaskBodyPartCodes = new Dictionary<string, string[]>
        {
            { "Head", new[] { "HEAD", "EYEL", "EYER", "EARL", "EARR", "NOSE", "TETH", "TONG", "AFAC", "AHED" } },
            { "Chest", new[] { "TORS", "AUPL", "AUPR", "ALWL", "ALWR" } },
            { "Gloves", new[] { "HNDL", "HNDR" } },
            { "Legs", new[] { "AKNL", "AKNR", "AHPL", "AHPR", "AHPF", "AHPB", "HIPS" } },
            { "Boots", new[] { "LEGL", "LEGR", "FOTL", "FOTR" } },
            { "Shoulders", new[] { "ASHR" } },
            { "Hair", new[] { "EBRL", "EBRR", "HAIR" } },
            { "FacialHair", new[] { "FCHR" } },
            { "Back", new[] { "ABAC" } },
            // Weapons: no mask body parts hidden — hands should stay visible to occlude hilts/grips
            { "Mainhand", new string[0] },
            { "Offhand", new string[0] },
            { "TwoHanded", new string[0] },
            // Sheathed weapon groups (hip/back mounted) — no mask parts hidden
            { "SheathedHip", new string[0] },
            { "SheathedBack", new string[0] },
        };

        // Renderer caches for faster switching
        private Dictionary<string, SkinnedMeshRenderer> mainRenderers = new Dictionary<string, SkinnedMeshRenderer>();
        private Dictionary<string, SkinnedMeshRenderer> maskRenderers = new Dictionary<string, SkinnedMeshRenderer>();

        // MeshRenderer caches for rigid objects (weapons)
        private Dictionary<string, MeshRenderer> mainMeshRenderers = new Dictionary<string, MeshRenderer>();
        private Dictionary<string, MeshRenderer> maskMeshRenderers = new Dictionary<string, MeshRenderer>();

        public bool IsInitialized { get; private set; }

        /// <summary>
        /// Initialize the mask controller
        /// </summary>
        public void Initialize()
        {
            if (IsInitialized)
                return;

            if (!ValidateSetup())
            {
                Debug.LogError("MaskRenderController: Setup validation failed!");
                return;
            }

            ParsePartGroups();
            CacheRenderers();
            ApplyMaskMaterials();
            ConfigureMaskForNakedBodyOnly();

            IsInitialized = true;
        }

        /// <summary>
        /// Validate that all required components are present
        /// </summary>
        private bool ValidateSetup()
        {
            if (mainCharacter == null)
            {
                Debug.LogError("Main character is not assigned!");
                return false;
            }

            if (maskCharacter == null)
            {
                Debug.LogError("Mask character is not assigned!");
                return false;
            }

            if (partGroupsRoot == null)
            {
                // Try to find it automatically
                GameObject partGroupsObj = GameObject.Find("PartGroups");
                if (partGroupsObj != null)
                {
                    partGroupsRoot = partGroupsObj.transform;
                }
                else
                {
                    Debug.LogError("PartGroups root not found! User must set up part groups first.");
                    return false;
                }
            }

            if (blackMaskMaterial == null)
            {
                Debug.LogWarning("Black mask material not assigned, creating one...");
                CreateDefaultMaskMaterial();
            }

            return true;
        }

        /// <summary>
        /// Create a default black mask material if none is assigned
        /// </summary>
        private void CreateDefaultMaskMaterial()
        {
            blackMaskMaterial = new Material(Shader.Find("Unlit/Color"));
            blackMaskMaterial.color = Color.black;
            blackMaskMaterial.name = "BlackMaskMaterial";

            // CRITICAL: Set render queue to render BEHIND main character
            // This prevents z-fighting and ensures main character parts are always visible
            // Geometry queue is 2000, we use 1999 to render mask first (behind)
            blackMaskMaterial.renderQueue = 1999;

        }

        /// <summary>
        /// Parse part groups from the user-defined structure
        /// </summary>
        private void ParsePartGroups()
        {
            partGroups.Clear();

            if (partGroupsRoot == null)
            {
                Debug.LogWarning("MaskRenderController: PartGroups root is null, cannot parse part groups");
                return;
            }


            foreach (Transform groupParent in partGroupsRoot)
            {
                string groupName = groupParent.name.Replace("_Parts", "");
                List<Transform> parts = new List<Transform>();

                // Get all children (the actual SK_... parts)
                foreach (Transform part in groupParent.GetComponentsInChildren<Transform>())
                {
                    if (part != groupParent) // Exclude the parent itself
                    {
                        parts.Add(part);
                    }
                }

                if (parts.Count > 0)
                {
                    partGroups[groupName] = parts;
                }
                else
                {
                    Debug.LogWarning($"MaskRenderController: Group '{groupParent.name}' has no child parts!");
                }
            }

            // Also include bone-parented part groups (e.g. weapons on hand bones)
            if (boneParentedPartGroups != null)
            {
                foreach (var groupTransform in boneParentedPartGroups)
                {
                    if (groupTransform == null) continue;

                    string groupName = groupTransform.name.Replace("_Parts", "");
                    List<Transform> parts = new List<Transform>();

                    foreach (Transform part in groupTransform.GetComponentsInChildren<Transform>())
                    {
                        if (part != groupTransform)
                        {
                            parts.Add(part);
                        }
                    }

                    if (parts.Count > 0)
                    {
                        partGroups[groupName] = parts;
                    }
                    else
                    {
                        Debug.LogWarning($"MaskRenderController: Bone-parented group '{groupTransform.name}' has no child parts!");
                    }
                }
            }

        }

        /// <summary>
        /// Manually refresh part groups without full initialization
        /// Useful for editor updates
        /// </summary>
        public void RefreshPartGroups()
        {
            if (partGroupsRoot != null)
            {
                ParsePartGroups();
            }
        }

        /// <summary>
        /// Cache all renderers for faster access
        /// </summary>
        private void CacheRenderers()
        {
            mainRenderers.Clear();
            maskRenderers.Clear();
            mainMeshRenderers.Clear();
            maskMeshRenderers.Clear();

            // Cache main character SkinnedMeshRenderers
            foreach (var renderer in mainCharacter.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                mainRenderers[renderer.name] = renderer;
            }

            // Cache main character MeshRenderers (weapons/rigid objects)
            foreach (var renderer in mainCharacter.GetComponentsInChildren<MeshRenderer>())
            {
                mainMeshRenderers[renderer.name] = renderer;
            }

            // Cache mask character SkinnedMeshRenderers
            foreach (var renderer in maskCharacter.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                maskRenderers[renderer.name] = renderer;
            }

            // Cache mask character MeshRenderers
            foreach (var renderer in maskCharacter.GetComponentsInChildren<MeshRenderer>())
            {
                maskMeshRenderers[renderer.name] = renderer;
            }

        }

        /// <summary>
        /// Apply black materials to all mask character renderers
        /// </summary>
        private void ApplyMaskMaterials()
        {
            foreach (var renderer in maskRenderers.Values)
            {
                Material[] materials = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = blackMaskMaterial;
                }
                renderer.sharedMaterials = materials;
            }

            foreach (var renderer in maskMeshRenderers.Values)
            {
                Material[] materials = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = blackMaskMaterial;
                }
                renderer.sharedMaterials = materials;
            }
        }

        /// <summary>
        /// Configure mask to only show naked/base body parts
        /// </summary>
        private void ConfigureMaskForNakedBodyOnly()
        {
            // Hide all armor/equipment on mask, keep only base body parts
            foreach (var kvp in maskRenderers)
            {
                bool isNakedPart = IsNakedBodyPart(kvp.Key);
                kvp.Value.enabled = isNakedPart;

                if (isNakedPart)
                {
                }
            }
        }

        /// <summary>
        /// Prepare renderers for a specific part group render
        /// IMPORTANT: Shows target parts on main, uses naked body on mask for occlusion
        /// </summary>
        /// <returns>True if part group has parts to render, false if empty or not found</returns>
        public bool PrepareForPartRender(string groupName)
        {
            if (!IsInitialized)
            {
                Debug.LogError("MaskRenderController not initialized!");
                return false;
            }

            // 1. Hide ALL parts on main character first
            SetAllRenderersEnabled(mainCharacter, false);

            // 2. Show only target part group on main character
            if (!partGroups.ContainsKey(groupName))
            {
                Debug.LogWarning($"Part group '{groupName}' not found!");
                return false;
            }

            // Check if part group is empty
            if (partGroups[groupName].Count == 0)
            {
                return false;
            }

            // Show parts in the group
            foreach (Transform part in partGroups[groupName])
            {
                SetRendererEnabled(part.gameObject, true, mainRenderers);
            }

            // 3. Show ALL parts on mask character (provides occlusion for the rest of the body)
            SetAllRenderersEnabled(maskCharacter, true);

            // 4. Hide ONLY the mask's body parts that correspond to the group being rendered
            // The textured part replaces the corresponding mask part
            // e.g., when rendering "Gloves", hide mask's hands (HNDL/HNDR) so textured gloves show through
            HideMaskPartsForGroup(groupName);

            return true; // Successfully prepared part group for rendering
        }

        /// <summary>
        /// Prepare renderers for complete character render (no masking)
        /// </summary>
        public void PrepareForCompleteRender()
        {
            if (!IsInitialized)
            {
                Debug.LogError("MaskRenderController not initialized!");
                return;
            }

            // Show all parts on main character
            SetAllRenderersEnabled(mainCharacter, true);

            // Hide entire mask character
            SetAllRenderersEnabled(maskCharacter, false);
        }

        /// <summary>
        /// Prepare renderers for item rendering - ONLY the target part visible.
        /// Both main character body and mask character are hidden.
        /// This renders the equipment piece in complete isolation for item icons.
        /// </summary>
        /// <param name="groupName">The part group to render (e.g., "Boots", "Head")</param>
        /// <returns>True if part group has content to render, false if empty or not found</returns>
        public bool PrepareForItemRender(string groupName)
        {
            if (!IsInitialized)
            {
                Debug.LogError("MaskRenderController not initialized!");
                return false;
            }

            // 1. Hide ALL parts on main character
            SetAllRenderersEnabled(mainCharacter, false);

            // 2. Hide ALL parts on mask character (no occlusion needed for isolated item)
            SetAllRenderersEnabled(maskCharacter, false);

            // 3. Check if part group exists
            if (!partGroups.ContainsKey(groupName))
            {
                Debug.LogWarning($"[ItemRender] Part group '{groupName}' not found!");
                return false;
            }

            // 4. Check if part group has content
            if (partGroups[groupName].Count == 0)
            {
                return false;
            }

            // 5. Show ONLY target part group on main character
            int enabledCount = 0;
            foreach (Transform part in partGroups[groupName])
            {
                SetRendererEnabled(part.gameObject, true, mainRenderers);
                enabledCount++;
            }

            return true;
        }

        /// <summary>
        /// Check if a part group exists and has renderable content.
        /// </summary>
        public bool HasRenderableContent(string groupName)
        {
            if (!partGroups.ContainsKey(groupName))
                return false;

            return partGroups[groupName].Count > 0;
        }

        /// <summary>
        /// Set enabled state for all renderers on a character
        /// </summary>
        private void SetAllRenderersEnabled(GameObject character, bool enabled)
        {
            var renderers = character == mainCharacter ? mainRenderers : maskRenderers;
            foreach (var renderer in renderers.Values)
            {
                renderer.enabled = enabled;
            }

            var meshRenderers = character == mainCharacter ? mainMeshRenderers : maskMeshRenderers;
            foreach (var renderer in meshRenderers.Values)
            {
                renderer.enabled = enabled;
            }
        }

        /// <summary>
        /// Set enabled state for a specific renderer
        /// </summary>
        private void SetRendererEnabled(GameObject part, bool enabled, Dictionary<string, SkinnedMeshRenderer> rendererCache)
        {
            // Determine which mesh renderer cache to use based on the skinned cache reference
            var meshCache = rendererCache == mainRenderers ? mainMeshRenderers : maskMeshRenderers;

            // Try to find by name in skinned mesh cache
            string partName = part.name;
            if (rendererCache.ContainsKey(partName))
            {
                rendererCache[partName].enabled = enabled;
            }

            // Try mesh renderer cache (weapons/rigid objects)
            if (meshCache.ContainsKey(partName))
            {
                meshCache[partName].enabled = enabled;
            }

            // Also check children
            foreach (Transform child in part.transform)
            {
                if (rendererCache.ContainsKey(child.name))
                {
                    rendererCache[child.name].enabled = enabled;
                }
                if (meshCache.ContainsKey(child.name))
                {
                    meshCache[child.name].enabled = enabled;
                }
            }
        }

        /// <summary>
        /// Hide mask character parts that correspond to a specific part group.
        /// This is used to prevent the mask from occluding the part being generated.
        /// </summary>
        private void HideMaskPartsForGroup(string groupName)
        {
            if (!GroupToMaskBodyPartCodes.TryGetValue(groupName, out string[] bodyCodes))
            {
                Debug.LogWarning($"No body part codes defined for group '{groupName}' - mask parts won't be hidden");
                return;
            }

            int hiddenCount = 0;
            foreach (var kvp in maskRenderers)
            {
                string rendererName = kvp.Key.ToUpper();
                foreach (string code in bodyCodes)
                {
                    if (rendererName.Contains(code))
                    {
                        kvp.Value.enabled = false;
                        hiddenCount++;
                        break; // No need to check other codes for this renderer
                    }
                }
            }

        }

        /// <summary>
        /// Determine if a part is a naked/base body part
        /// This should be customized based on your specific character setup
        /// </summary>
        private bool IsNakedBodyPart(string partName)
        {
            string lowerName = partName.ToLower();

            // IMPORTANT: Synty Sidekick uses SK_HUMN_BASE_* for naked body parts
            if (lowerName.Contains("sk_humn_base"))
                return true;

            // Common keywords for naked/base body parts
            string[] nakedKeywords = {
                "naked", "nude", "bare", "base", "body", "skin",
                "torso", "tors", "head", "nose", "eye", "ear", "teth",
                "arm", "leg", "hand", "hndr", "hndl", "foot", "fotr", "fotl",
                "chest_naked", "legs_naked", "feet_naked", "hips",
                "alwr", "alwl", "aupr", "aupl", "legl", "legr"
            };

            // Keywords that definitely indicate armor/equipment
            string[] armorKeywords = {
                "armor", "plate", "mail", "leather", "cloth",
                "helm", "helmet", "hat", "hood", "cap",
                "glove", "gauntlet", "bracelet", "bracer",
                "boot", "shoe", "sandal",
                "sword", "shield", "bow", "staff", "weapon",
                "cape", "cloak", "robe", "tunic", "shirt", "pants",
                "belt", "strap", "pouch"
            };

            // Check for explicit naked keywords
            foreach (string keyword in nakedKeywords)
            {
                if (lowerName.Contains(keyword))
                    return true;
            }

            // Check for armor keywords (these are NOT naked parts)
            foreach (string keyword in armorKeywords)
            {
                if (lowerName.Contains(keyword))
                    return false;
            }

            // Default: assume it's not a naked part if we can't tell
            return false;
        }

        /// <summary>
        /// Get list of all available part group names
        /// </summary>
        public List<string> GetPartGroupNames()
        {
            return new List<string>(partGroups.Keys);
        }

        /// <summary>
        /// Get the parts in a specific group
        /// </summary>
        public List<Transform> GetPartsInGroup(string groupName)
        {
            if (partGroups.ContainsKey(groupName))
            {
                return new List<Transform>(partGroups[groupName]);
            }
            return new List<Transform>();
        }

        /// <summary>
        /// Reset all renderers to visible state
        /// </summary>
        public void ResetToDefault()
        {
            SetAllRenderersEnabled(mainCharacter, true);
            SetAllRenderersEnabled(maskCharacter, true);
            IsInitialized = false;
        }

        /// <summary>
        /// Fully reset state: enable all renderers, clear caches, and mark as uninitialized
        /// so the next Initialize() call rebuilds everything from scratch.
        /// </summary>
        public void ResetState()
        {
            if (mainCharacter != null)
                SetAllRenderersEnabled(mainCharacter, true);
            if (maskCharacter != null)
                SetAllRenderersEnabled(maskCharacter, true);

            mainRenderers.Clear();
            maskRenderers.Clear();
            mainMeshRenderers.Clear();
            maskMeshRenderers.Clear();
            partGroups.Clear();

            IsInitialized = false;
        }

        /// <summary>
        /// Utility method to create mask character from naked character
        /// IMPORTANT: Mask should only have naked/base body parts, no armor
        /// Uses nakedCharacter if set, otherwise falls back to mainCharacter
        /// </summary>
        [ContextMenu("Create Mask Character")]
        public void CreateMaskCharacter()
        {
            // Prefer nakedCharacter, fall back to mainCharacter for backwards compatibility
            GameObject sourceCharacter = nakedCharacter != null ? nakedCharacter : mainCharacter;

            if (sourceCharacter == null)
            {
                Debug.LogError("No source character assigned! Set either nakedCharacter or mainCharacter.");
                return;
            }

            if (maskCharacter != null)
            {
                Debug.LogWarning("Mask character already exists!");
                return;
            }

            // Duplicate the source character (preferably naked character)
            maskCharacter = Instantiate(sourceCharacter);
            maskCharacter.name = "MaskCharacter";
            maskCharacter.transform.position = sourceCharacter.transform.position;
            maskCharacter.transform.rotation = sourceCharacter.transform.rotation;

            // Apply mask materials
            if (blackMaskMaterial == null)
            {
                CreateDefaultMaskMaterial();
            }

            // Apply black material to ALL parts initially
            foreach (var renderer in maskCharacter.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Material[] materials = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = blackMaskMaterial;
                }
                renderer.sharedMaterials = materials;

                // Disable shadow casting for mask
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            // Now configure to show only naked parts
            ConfigureMaskForNakedBodyOnly();

            string sourceType = nakedCharacter != null ? "naked character" : "main character";
        }

        /// <summary>
        /// Helper to manually configure which parts are naked body
        /// Call this after adjusting your character setup
        /// </summary>
        [ContextMenu("Configure Naked Parts on Mask")]
        public void ConfigureNakedPartsManually()
        {
            if (maskCharacter == null)
            {
                Debug.LogError("No mask character found!");
                return;
            }

            CacheRenderers();
            ConfigureMaskForNakedBodyOnly();
        }

        public GameObject MainCharacter => mainCharacter;
        public GameObject MaskCharacter => maskCharacter;
        public List<Transform> BoneParentedPartGroups => boneParentedPartGroups;
        public GameObject NakedCharacter => nakedCharacter;
        public bool HasMask => maskCharacter != null;

        #region Static Per-Instance Mask Setup (Parallel Capture)

        /// <summary>
        /// Set up mask visibility on an EXTERNAL character pair for a specific part group.
        /// This is a one-time baked setup — the pair's visibility won't change after this call.
        /// Used for parallel capture where each group has its own dedicated character pair.
        ///
        /// Since PartGroups is a separate scene object (not cloned with the character),
        /// we accept a list of renderer names that belong to the target group.
        /// These names are obtained from GetRendererNamesForGroup() on the original controller.
        /// </summary>
        /// <param name="mainInstance">The main character instance (shows target group parts)</param>
        /// <param name="maskInstance">The mask character instance (shows everything EXCEPT target group)</param>
        /// <param name="groupName">The part group name (for mask body part code lookup)</param>
        /// <param name="groupRendererNames">Names of renderers to enable on the main instance</param>
        /// <param name="blackMat">The black mask material to apply to the mask character</param>
        /// <returns>True if any renderers were enabled on main</returns>
        public static bool SetupInstanceForGroup(GameObject mainInstance, GameObject maskInstance,
            string groupName, List<string> groupRendererNames, Material blackMat)
        {
            // Cache renderers on the main instance
            var mainSkinned = new Dictionary<string, SkinnedMeshRenderer>();
            var mainMesh = new Dictionary<string, MeshRenderer>();
            foreach (var r in mainInstance.GetComponentsInChildren<SkinnedMeshRenderer>())
                mainSkinned[r.name] = r;
            foreach (var r in mainInstance.GetComponentsInChildren<MeshRenderer>())
                mainMesh[r.name] = r;

            // Cache renderers on the mask instance
            var maskSkinned = new Dictionary<string, SkinnedMeshRenderer>();
            var maskMeshR = new Dictionary<string, MeshRenderer>();
            foreach (var r in maskInstance.GetComponentsInChildren<SkinnedMeshRenderer>())
                maskSkinned[r.name] = r;
            foreach (var r in maskInstance.GetComponentsInChildren<MeshRenderer>())
                maskMeshR[r.name] = r;

            // Apply black material to ALL mask renderers
            foreach (var r in maskSkinned.Values)
            {
                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = blackMat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            foreach (var r in maskMeshR.Values)
            {
                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = blackMat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            // 1. Hide ALL parts on main character
            foreach (var r in mainSkinned.Values) r.enabled = false;
            foreach (var r in mainMesh.Values) r.enabled = false;

            // 2. Enable the target group parts on main (matched by renderer name)
            int enabledCount = 0;
            foreach (string rendererName in groupRendererNames)
            {
                if (mainSkinned.TryGetValue(rendererName, out var sr))
                {
                    sr.enabled = true;
                    enabledCount++;
                }
                if (mainMesh.TryGetValue(rendererName, out var mr))
                {
                    mr.enabled = true;
                    enabledCount++;
                }
            }

            if (enabledCount == 0)
            {
                return false;
            }

            // 3. Show naked body parts on mask (provides occlusion)
            foreach (var r in maskSkinned.Values)
            {
                r.enabled = IsNakedBodyPartStatic(r.name);
            }
            foreach (var r in maskMeshR.Values) r.enabled = false;

            // 4. Hide mask parts that correspond to the target group
            if (GroupToMaskBodyPartCodes.TryGetValue(groupName, out string[] codes))
            {
                foreach (var kvp in maskSkinned)
                {
                    string upperName = kvp.Key.ToUpper();
                    foreach (string code in codes)
                    {
                        if (upperName.Contains(code))
                        {
                            kvp.Value.enabled = false;
                            break;
                        }
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Get the renderer names that belong to a specific part group.
        /// These are the names used by SetRendererEnabled to match renderers on the character.
        /// </summary>
        public List<string> GetRendererNamesForGroup(string groupName)
        {
            var names = new List<string>();
            if (!partGroups.TryGetValue(groupName, out var parts))
                return names;

            foreach (var part in parts)
            {
                if (part == null) continue;
                names.Add(part.name);
                // Also include children (some parts have child renderers)
                foreach (Transform child in part)
                {
                    names.Add(child.name);
                }
            }
            return names;
        }

        /// <summary>
        /// Static version of IsNakedBodyPart for use without instance reference.
        /// </summary>
        private static bool IsNakedBodyPartStatic(string partName)
        {
            string lowerName = partName.ToLower();

            if (lowerName.Contains("sk_humn_base"))
                return true;

            string[] nakedKeywords = {
                "naked", "nude", "bare", "base", "body", "skin",
                "torso", "tors", "head", "nose", "eye", "ear", "teth",
                "arm", "leg", "hand", "hndr", "hndl", "foot", "fotr", "fotl",
                "chest_naked", "legs_naked", "feet_naked", "hips",
                "alwr", "alwl", "aupr", "aupl", "legl", "legr"
            };

            string[] armorKeywords = {
                "armor", "plate", "mail", "leather", "cloth",
                "helm", "helmet", "hat", "hood", "cap",
                "glove", "gauntlet", "bracelet", "bracer",
                "boot", "shoe", "sandal",
                "sword", "shield", "bow", "staff", "weapon",
                "cape", "cloak", "robe", "tunic", "shirt", "pants",
                "belt", "strap", "pouch"
            };

            foreach (string keyword in nakedKeywords)
            {
                if (lowerName.Contains(keyword))
                    return true;
            }

            foreach (string keyword in armorKeywords)
            {
                if (lowerName.Contains(keyword))
                    return false;
            }

            return false;
        }

        /// <summary>
        /// Set up an external character pair for complete render (no masking).
        /// Main: all visible. Mask: all hidden.
        /// </summary>
        public static void SetupInstanceForCompleteRender(GameObject mainInstance, GameObject maskInstance)
        {
            foreach (var r in mainInstance.GetComponentsInChildren<Renderer>())
                r.enabled = true;
            foreach (var r in maskInstance.GetComponentsInChildren<Renderer>())
                r.enabled = false;
        }

        /// <summary>
        /// Get the black mask material used by this controller.
        /// Used when setting up external instances for parallel capture.
        /// </summary>
        public Material GetBlackMaskMaterial()
        {
            if (blackMaskMaterial == null)
                CreateDefaultMaskMaterial();
            return blackMaskMaterial;
        }

        #endregion

        #region Weapon Render Mode Helpers

        /// <summary>
        /// Check if a part group name is a hand-held weapon group (Mainhand, Offhand, TwoHanded).
        /// </summary>
        public static bool IsHandWeaponGroup(string groupName)
        {
            return groupName == "Mainhand" || groupName == "Offhand" || groupName == "TwoHanded";
        }

        /// <summary>
        /// Check if a part group name is a sheathed weapon group (SheathedHip, SheathedBack).
        /// </summary>
        public static bool IsSheathedGroup(string groupName)
        {
            return groupName == "SheathedHip" || groupName == "SheathedBack";
        }

        /// <summary>
        /// Toggle child objects within a sheath part group based on draw/sheathe state.
        /// Children with "_Sheathed" in name are active when sheathed=true.
        /// Children with "_Empty" or "_Scabbard" in name are active when sheathed=false (weapon drawn, empty scabbard visible).
        /// Other children are always visible.
        /// </summary>
        public void SetSheathMode(string groupName, bool sheathed)
        {
            if (!partGroups.TryGetValue(groupName, out var parts))
                return;

            foreach (var part in parts)
            {
                if (part == null) continue;

                bool isSheathedMesh = part.name.IndexOf("_Sheathed", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool isEmptyMesh = part.name.IndexOf("_Empty", System.StringComparison.OrdinalIgnoreCase) >= 0
                                || part.name.IndexOf("_Scabbard", System.StringComparison.OrdinalIgnoreCase) >= 0;

                if (isSheathedMesh)
                    part.gameObject.SetActive(sheathed);
                else if (isEmptyMesh)
                    part.gameObject.SetActive(!sheathed);
                // Other children: always visible (don't touch)
            }
        }

        #endregion
    }
}