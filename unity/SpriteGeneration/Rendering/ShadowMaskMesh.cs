using UnityEngine;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Marker component for shadow mask child objects. Attach to GameObjects
    /// that define which parts of an object cast point light shadows.
    /// Shadow mask meshes are rendered in a separate capture pass to produce
    /// a binary shadow mask atlas (white = casts shadow, transparent = no shadow).
    /// </summary>
    public class ShadowMaskMesh : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Whether this shadow mesh is active and should be captured")]
        public bool isActive = true;

        [SerializeField, Range(0.01f, 1.0f)]
        [Tooltip("Height threshold for mesh clipping (fraction of total height)")]
        public float clipPercent = 0.10f;

        private void Awake()
        {
            // Auto-assign to ShadowMask layer
            int layer = LayerMask.NameToLayer("ShadowMask");
            if (layer >= 0)
                gameObject.layer = layer;
        }

        private void OnDrawGizmosSelected()
        {
            if (!isActive) return;

            var mf = GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            Gizmos.color = new Color(1f, 0.5f, 0f, 0.4f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireMesh(mf.sharedMesh);
        }
    }
}
