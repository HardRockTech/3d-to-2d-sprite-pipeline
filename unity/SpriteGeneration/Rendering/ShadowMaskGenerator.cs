using UnityEngine;
using System.Collections.Generic;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Generates shadow mask meshes by clipping object geometry at a Y-plane threshold.
    /// The clipped mesh represents the trunk/base of an object that should cast point light shadows.
    /// Artists can adjust clipPercent or manually edit the resulting mesh.
    /// </summary>
    public static class ShadowMaskGenerator
    {
        /// <summary>
        /// Create a shadow mask mesh from the parent object by clipping at the bottom clipPercent of its height.
        /// Returns the created child GameObject with ShadowMaskMesh component.
        /// </summary>
        public static GameObject CreateFromClippedMesh(GameObject parent, float clipPercent = 0.10f)
        {
            if (parent == null) return null;

            // Collect all meshes from parent (excluding existing shadow masks)
            var meshFilters = parent.GetComponentsInChildren<MeshFilter>();
            if (meshFilters.Length == 0)
            {
                Debug.LogWarning("ShadowMaskGenerator: No MeshFilter components found on parent.");
                return null;
            }

            // Compute combined world-space bounds
            Bounds combinedBounds = new Bounds();
            bool boundsInit = false;

            foreach (var mf in meshFilters)
            {
                if (mf.sharedMesh == null) continue;
                if (mf.GetComponent<ShadowMaskMesh>() != null) continue;

                var renderer = mf.GetComponent<Renderer>();
                if (renderer == null) continue;

                if (!boundsInit)
                {
                    combinedBounds = renderer.bounds;
                    boundsInit = true;
                }
                else
                {
                    combinedBounds.Encapsulate(renderer.bounds);
                }
            }

            if (!boundsInit)
            {
                Debug.LogWarning("ShadowMaskGenerator: No valid renderers found.");
                return null;
            }

            float thresholdY = combinedBounds.min.y + clipPercent * combinedBounds.size.y;

            // Clip each mesh and combine
            var allVertices = new List<Vector3>();
            var allTriangles = new List<int>();

            foreach (var mf in meshFilters)
            {
                if (mf.sharedMesh == null) continue;
                if (mf.GetComponent<ShadowMaskMesh>() != null) continue;

                // Transform threshold to local space of this mesh
                float localThresholdY = mf.transform.InverseTransformPoint(
                    new Vector3(0, thresholdY, 0)).y;

                Mesh clipped = ClipMeshAtHeight(mf.sharedMesh, localThresholdY);
                if (clipped == null || clipped.vertexCount == 0) continue;

                // Transform clipped vertices to parent's local space
                int baseVertex = allVertices.Count;
                var verts = clipped.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 worldPos = mf.transform.TransformPoint(verts[i]);
                    Vector3 localPos = parent.transform.InverseTransformPoint(worldPos);
                    allVertices.Add(localPos);
                }

                var tris = clipped.triangles;
                for (int i = 0; i < tris.Length; i++)
                {
                    allTriangles.Add(tris[i] + baseVertex);
                }

                Object.DestroyImmediate(clipped);
            }

            if (allVertices.Count == 0)
            {
                Debug.LogWarning("ShadowMaskGenerator: Clipping produced no geometry.");
                return null;
            }

            // Create combined mesh
            var combinedMesh = new Mesh();
            combinedMesh.name = "ShadowMask_Clipped";
            combinedMesh.vertices = allVertices.ToArray();
            combinedMesh.triangles = allTriangles.ToArray();
            combinedMesh.RecalculateNormals();
            combinedMesh.RecalculateBounds();

            // Create child GameObject
            var child = new GameObject("ShadowMask");
            child.transform.SetParent(parent.transform, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;

            var meshFilter = child.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = combinedMesh;

            var meshRenderer = child.AddComponent<MeshRenderer>();
            // Use a simple white unlit material
            var shader = Shader.Find("Hidden/SpriteGen/ShadowMask");
            if (shader != null)
                meshRenderer.sharedMaterial = new Material(shader);
            else
                meshRenderer.sharedMaterial = new Material(Shader.Find("Unlit/Color"));

            var shadowMask = child.AddComponent<ShadowMaskMesh>();
            shadowMask.clipPercent = clipPercent;
            shadowMask.isActive = true;

            // Assign layer
            int layer = LayerMask.NameToLayer("ShadowMask");
            if (layer >= 0)
                child.layer = layer;

            Debug.Log($"ShadowMaskGenerator: Created shadow mask with {allVertices.Count} vertices, " +
                      $"{allTriangles.Count / 3} triangles (clip at {clipPercent:P0} height)");

            return child;
        }

        /// <summary>
        /// Clips a mesh at the given local Y height. Keeps all geometry at or below maxY.
        /// Triangles crossing the plane are clipped, and a cap polygon is generated at the cut.
        /// </summary>
        public static Mesh ClipMeshAtHeight(Mesh source, float maxY)
        {
            if (source == null) return null;

            var srcVerts = source.vertices;
            var srcTris = source.triangles;

            var outVerts = new List<Vector3>();
            var outTris = new List<int>();
            var capEdgeVerts = new List<Vector3>();

            // Vertex cache for deduplication at clip plane
            var vertexMap = new Dictionary<int, int>();

            int AddVertex(Vector3 v)
            {
                int idx = outVerts.Count;
                outVerts.Add(v);
                return idx;
            }

            Vector3 InterpolateAtY(Vector3 a, Vector3 b, float y)
            {
                float t = (y - a.y) / (b.y - a.y);
                return Vector3.Lerp(a, b, t);
            }

            for (int i = 0; i < srcTris.Length; i += 3)
            {
                Vector3 v0 = srcVerts[srcTris[i]];
                Vector3 v1 = srcVerts[srcTris[i + 1]];
                Vector3 v2 = srcVerts[srcTris[i + 2]];

                bool b0 = v0.y <= maxY;
                bool b1 = v1.y <= maxY;
                bool b2 = v2.y <= maxY;

                int below = (b0 ? 1 : 0) + (b1 ? 1 : 0) + (b2 ? 1 : 0);

                if (below == 3)
                {
                    // All below — keep entire triangle
                    int i0 = AddVertex(v0);
                    int i1 = AddVertex(v1);
                    int i2 = AddVertex(v2);
                    outTris.Add(i0);
                    outTris.Add(i1);
                    outTris.Add(i2);
                }
                else if (below == 0)
                {
                    // All above — discard
                    continue;
                }
                else if (below == 2)
                {
                    // Two below, one above — clip to quadrilateral (2 triangles)
                    Vector3 above, belowA, belowB;
                    if (!b0) { above = v0; belowA = v1; belowB = v2; }
                    else if (!b1) { above = v1; belowA = v2; belowB = v0; }
                    else { above = v2; belowA = v0; belowB = v1; }

                    Vector3 clipA = InterpolateAtY(belowA, above, maxY);
                    Vector3 clipB = InterpolateAtY(belowB, above, maxY);

                    int iA = AddVertex(belowA);
                    int iB = AddVertex(belowB);
                    int iCA = AddVertex(clipA);
                    int iCB = AddVertex(clipB);

                    outTris.Add(iA); outTris.Add(iB); outTris.Add(iCA);
                    outTris.Add(iCA); outTris.Add(iB); outTris.Add(iCB);

                    capEdgeVerts.Add(clipA);
                    capEdgeVerts.Add(clipB);
                }
                else
                {
                    // One below, two above — clip to single triangle
                    Vector3 belowV, aboveA, aboveB;
                    if (b0) { belowV = v0; aboveA = v1; aboveB = v2; }
                    else if (b1) { belowV = v1; aboveA = v2; aboveB = v0; }
                    else { belowV = v2; aboveA = v0; aboveB = v1; }

                    Vector3 clipA = InterpolateAtY(belowV, aboveA, maxY);
                    Vector3 clipB = InterpolateAtY(belowV, aboveB, maxY);

                    int iB = AddVertex(belowV);
                    int iCA = AddVertex(clipA);
                    int iCB = AddVertex(clipB);

                    outTris.Add(iB); outTris.Add(iCA); outTris.Add(iCB);

                    capEdgeVerts.Add(clipA);
                    capEdgeVerts.Add(clipB);
                }
            }

            // Generate cap polygon at the clip plane (fan triangulation)
            if (capEdgeVerts.Count >= 3)
            {
                GenerateCapPolygon(capEdgeVerts, maxY, outVerts, outTris);
            }

            if (outVerts.Count == 0)
                return null;

            var mesh = new Mesh();
            mesh.name = "ClippedMesh";
            mesh.vertices = outVerts.ToArray();
            mesh.triangles = outTris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Generate a cap polygon from edge vertices at the clip plane using fan triangulation.
        /// </summary>
        private static void GenerateCapPolygon(List<Vector3> edgeVerts, float capY,
            List<Vector3> outVerts, List<int> outTris)
        {
            if (edgeVerts.Count < 3) return;

            // Snap all cap verts to exact Y and compute centroid
            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < edgeVerts.Count; i++)
            {
                var v = edgeVerts[i];
                v.y = capY;
                edgeVerts[i] = v;
                centroid += v;
            }
            centroid /= edgeVerts.Count;
            centroid.y = capY;

            // Sort by angle around centroid for consistent winding
            edgeVerts.Sort((a, b) =>
            {
                float angleA = Mathf.Atan2(a.z - centroid.z, a.x - centroid.x);
                float angleB = Mathf.Atan2(b.z - centroid.z, b.x - centroid.x);
                return angleA.CompareTo(angleB);
            });

            // Remove duplicates (within small tolerance)
            var unique = new List<Vector3> { edgeVerts[0] };
            for (int i = 1; i < edgeVerts.Count; i++)
            {
                if (Vector3.Distance(edgeVerts[i], unique[unique.Count - 1]) > 0.001f)
                    unique.Add(edgeVerts[i]);
            }

            if (unique.Count < 3) return;

            // Fan triangulation from centroid
            int centroidIdx = outVerts.Count;
            outVerts.Add(centroid);

            int[] vertIndices = new int[unique.Count];
            for (int i = 0; i < unique.Count; i++)
            {
                vertIndices[i] = outVerts.Count;
                outVerts.Add(unique[i]);
            }

            for (int i = 0; i < unique.Count; i++)
            {
                int next = (i + 1) % unique.Count;
                outTris.Add(centroidIdx);
                outTris.Add(vertIndices[i]);
                outTris.Add(vertIndices[next]);
            }
        }
    }
}
