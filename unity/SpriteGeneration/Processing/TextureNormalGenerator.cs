using UnityEngine;

namespace SpriteGeneration.Processing
{
    /// <summary>
    /// Generates normal maps from diffuse textures using Sobel filtering.
    /// Used for terrain tiles where geometric capture produces flat (uniform) results.
    /// </summary>
    public static class TextureNormalGenerator
    {
        /// <summary>
        /// Generate a normal map from a diffuse texture using Sobel edge detection.
        /// Converts diffuse to grayscale luminance, applies Sobel X/Y kernels,
        /// and constructs a tangent-space normal map.
        /// </summary>
        /// <param name="diffuse">Source diffuse texture</param>
        /// <param name="strength">Normal strength multiplier (higher = more pronounced detail)</param>
        /// <returns>ARGB32 normal map texture</returns>
        public static Texture2D GenerateNormalFromDiffuse(Texture2D diffuse, float strength = 2.0f)
        {
            int width = diffuse.width;
            int height = diffuse.height;
            Color[] pixels = diffuse.GetPixels();

            // Build grayscale luminance array
            float[] luminance = new float[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                luminance[i] = 0.299f * pixels[i].r + 0.587f * pixels[i].g + 0.114f * pixels[i].b;
            }

            Color[] normalPixels = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // Sample 3x3 neighborhood (clamp to edges)
                    float tl = SampleLuminance(luminance, width, height, x - 1, y + 1);
                    float t  = SampleLuminance(luminance, width, height, x,     y + 1);
                    float tr = SampleLuminance(luminance, width, height, x + 1, y + 1);
                    float l  = SampleLuminance(luminance, width, height, x - 1, y);
                    float r  = SampleLuminance(luminance, width, height, x + 1, y);
                    float bl = SampleLuminance(luminance, width, height, x - 1, y - 1);
                    float b  = SampleLuminance(luminance, width, height, x,     y - 1);
                    float br = SampleLuminance(luminance, width, height, x + 1, y - 1);

                    // Sobel X: [-1 0 +1; -2 0 +2; -1 0 +1]
                    float gx = -tl - 2f * l - bl + tr + 2f * r + br;

                    // Sobel Y: [-1 -2 -1; 0 0 0; +1 +2 +1]
                    float gy = -tl - 2f * t - tr + bl + 2f * b + br;

                    // Construct normal vector
                    Vector3 normal = new Vector3(-gx * strength, -gy * strength, 1.0f).normalized;

                    // Encode to [0,1] range
                    float nx = normal.x * 0.5f + 0.5f;
                    float ny = normal.y * 0.5f + 0.5f;
                    float nz = normal.z * 0.5f + 0.5f;

                    // Preserve alpha from source diffuse
                    normalPixels[y * width + x] = new Color(nx, ny, nz, pixels[y * width + x].a);
                }
            }

            Texture2D result = new Texture2D(width, height, TextureFormat.ARGB32, false);
            result.SetPixels(normalPixels);
            result.Apply();
            return result;
        }

        private static float SampleLuminance(float[] luminance, int width, int height, int x, int y)
        {
            x = Mathf.Clamp(x, 0, width - 1);
            y = Mathf.Clamp(y, 0, height - 1);
            return luminance[y * width + x];
        }
    }
}
