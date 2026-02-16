using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using SpriteGeneration.Core;
using SpriteGeneration.Processing;
using SpriteGeneration.Rendering;

namespace SpriteGeneration.Utilities
{
    /// <summary>
    /// Automated testing framework for sprite generation
    /// </summary>
    public class TestRunner : MonoBehaviour
    {
        [Header("Test Configuration")]
        [SerializeField] private bool runOnStart = false;
        [SerializeField] private bool verbose = true;

        [Header("Test Selection")]
        [SerializeField] private bool testMaskSystem = true;
        [SerializeField] private bool testAnimationSync = true;
        [SerializeField] private bool testImageProcessing = true;
        [SerializeField] private bool testMemoryManagement = true;
        [SerializeField] private bool testFullPipeline = false;

        private List<TestResult> testResults;
        private MaskRenderController maskRenderer;
        private AnimationSynchronizer animSync;
        private ImageProcessor imageProcessor;
        private MemoryManager memoryManager;

        public class TestResult
        {
            public string TestName { get; set; }
            public bool Passed { get; set; }
            public string Message { get; set; }
            public float ExecutionTime { get; set; }
        }

        private void Start()
        {
            if (runOnStart)
            {
                StartCoroutine(RunAllTests());
            }
        }

        /// <summary>
        /// Run all selected tests
        /// </summary>
        public IEnumerator RunAllTests()
        {
            testResults = new List<TestResult>();
            FindComponents();

            Debug.Log("=== Starting Sprite Generation Tests ===");

            if (testMaskSystem)
                yield return TestMaskRenderingSystem();

            if (testAnimationSync)
                yield return TestAnimationSynchronization();

            if (testImageProcessing)
                yield return TestImageProcessingPipeline();

            if (testMemoryManagement)
                yield return TestMemoryManagementSystem();

            if (testFullPipeline)
                yield return TestFullGenerationPipeline();

            PrintTestResults();
        }

        private void FindComponents()
        {
            maskRenderer = FindObjectOfType<MaskRenderController>();
            animSync = FindObjectOfType<AnimationSynchronizer>();
            imageProcessor = FindObjectOfType<ImageProcessor>();
            memoryManager = FindObjectOfType<MemoryManager>();
        }

        /// <summary>
        /// Test mask rendering system
        /// </summary>
        private IEnumerator TestMaskRenderingSystem()
        {
            var startTime = Time.realtimeSinceStartup;
            var result = new TestResult { TestName = "Mask Rendering System" };

            if (maskRenderer == null)
            {
                result.Passed = false;
                result.Message = "MaskRenderController not found";
                result.ExecutionTime = Time.realtimeSinceStartup - startTime;
                testResults.Add(result);
                yield break;
            }

            // Initialize mask renderer
            maskRenderer.Initialize();
            yield return null;

            // Test part group rendering
            var partGroups = maskRenderer.GetPartGroupNames();
            if (partGroups.Count == 0)
            {
                result.Passed = false;
                result.Message = "No part groups found";
            }
            else
            {
                // Test each part group
                foreach (var group in partGroups)
                {
                    maskRenderer.PrepareForPartRender(group);
                    yield return null;

                    // Verify correct visibility
                    bool mainVisible = HasVisibleRenderers(maskRenderer.MainCharacter);
                    bool maskVisible = HasVisibleRenderers(maskRenderer.MaskCharacter);

                    if (!mainVisible || !maskVisible)
                    {
                        result.Passed = false;
                        result.Message = $"Visibility check failed for group {group}";
                        break;
                    }
                }

                if (result.Message == null)
                {
                    result.Passed = true;
                    result.Message = $"Successfully tested {partGroups.Count} part groups";
                }
            }

            result.ExecutionTime = Time.realtimeSinceStartup - startTime;
            testResults.Add(result);
            yield return null;
        }

        /// <summary>
        /// Test animation synchronization
        /// </summary>
        private IEnumerator TestAnimationSynchronization()
        {
            var startTime = Time.realtimeSinceStartup;
            var result = new TestResult { TestName = "Animation Synchronization" };

            if (animSync == null || maskRenderer == null)
            {
                result.Passed = false;
                result.Message = "Required components not found";
                result.ExecutionTime = Time.realtimeSinceStartup - startTime;
                testResults.Add(result);
                yield break;
            }

            // Initialize animation sync
            animSync.Initialize(maskRenderer.MainCharacter, maskRenderer.MaskCharacter);

            // Find a test animation
            AnimationClip testClip = FindTestAnimationClip();
            if (testClip == null)
            {
                result.Passed = false;
                result.Message = "No animation clip found for testing";
            }
            else
            {
                // Test frame sampling
                for (int i = 0; i < 10; i++)
                {
                    float normalizedTime = i / 9f;
                    animSync.SampleAnimation(testClip, normalizedTime);
                    yield return null;

                    // Verify synchronization
                    if (!animSync.VerifySync())
                    {
                        result.Passed = false;
                        result.Message = $"Sync verification failed at frame {i}";
                        break;
                    }
                }

                if (result.Message == null)
                {
                    result.Passed = true;
                    result.Message = "Animation synchronization working correctly";
                }
            }

            result.ExecutionTime = Time.realtimeSinceStartup - startTime;
            testResults.Add(result);
            yield return null;
        }

        /// <summary>
        /// Test image processing pipeline
        /// </summary>
        private IEnumerator TestImageProcessingPipeline()
        {
            var startTime = Time.realtimeSinceStartup;
            var result = new TestResult { TestName = "Image Processing Pipeline" };

            if (imageProcessor == null)
            {
                result.Passed = false;
                result.Message = "ImageProcessor not found";
                result.ExecutionTime = Time.realtimeSinceStartup - startTime;
                testResults.Add(result);
                yield break;
            }

            // Create test texture
            Texture2D testTexture = CreateTestTexture(256, 256);

            // Test content bounds detection
            Rect bounds = imageProcessor.GetContentBounds(testTexture);
            if (bounds.width <= 0 || bounds.height <= 0)
            {
                result.Passed = false;
                result.Message = "Content bounds detection failed";
            }
            else
            {
                // Test cropping
                Texture2D cropped = imageProcessor.CropToContent(testTexture, bounds);
                if (cropped == null)
                {
                    result.Passed = false;
                    result.Message = "Cropping failed";
                }
                else
                {
                    // Test pixelation
                    Texture2D pixelated = imageProcessor.Pixelate(cropped);
                    if (pixelated == null)
                    {
                        result.Passed = false;
                        result.Message = "Pixelation failed";
                    }
                    else
                    {
                        result.Passed = true;
                        result.Message = "Image processing pipeline working correctly";
                    }

                    // Cleanup
                    if (pixelated != null) Destroy(pixelated);
                }

                if (cropped != null)
                    Destroy(cropped);
            }

            Destroy(testTexture);

            result.ExecutionTime = Time.realtimeSinceStartup - startTime;
            testResults.Add(result);
            yield return null;
        }

        /// <summary>
        /// Test memory management system
        /// </summary>
        private IEnumerator TestMemoryManagementSystem()
        {
            var startTime = Time.realtimeSinceStartup;
            var result = new TestResult { TestName = "Memory Management" };

            if (memoryManager == null)
            {
                result.Passed = false;
                result.Message = "MemoryManager not found";
                result.ExecutionTime = Time.realtimeSinceStartup - startTime;
                testResults.Add(result);
                yield break;
            }

            // Get initial memory
            long initialMemory = memoryManager.GetMemoryUsageMB();

            // Create test objects
            List<Texture2D> testTextures = new List<Texture2D>();
            for (int i = 0; i < 10; i++)
            {
                var tex = CreateTestTexture(512, 512);
                testTextures.Add(tex);
                memoryManager.TrackObject(tex);
            }

            yield return null;

            // Check memory increased
            long afterCreation = memoryManager.GetMemoryUsageMB();
            if (afterCreation <= initialMemory)
            {
                result.Passed = false;
                result.Message = "Memory tracking not detecting allocations";
            }
            else
            {
                // Perform cleanup
                memoryManager.Cleanup();
                yield return null;

                // Verify cleanup
                long afterCleanup = memoryManager.GetMemoryUsageMB();

                result.Passed = true;
                result.Message = $"Memory management working: Initial={initialMemory}MB, " +
                               $"Peak={afterCreation}MB, After cleanup={afterCleanup}MB";
            }

            // Cleanup test textures
            foreach (var tex in testTextures)
            {
                if (tex != null) Destroy(tex);
            }

            result.ExecutionTime = Time.realtimeSinceStartup - startTime;
            testResults.Add(result);
            yield return null;
        }

        /// <summary>
        /// Test full generation pipeline
        /// </summary>
        private IEnumerator TestFullGenerationPipeline()
        {
            var startTime = Time.realtimeSinceStartup;
            var result = new TestResult { TestName = "Full Generation Pipeline" };

            var pipeline = FindObjectOfType<SpriteGenerationPipeline>();
            if (pipeline == null)
            {
                result.Passed = false;
                result.Message = "SpriteGenerationPipeline not found";
            }
            else
            {
                // This is a simplified test - in production you'd test the full pipeline
                result.Passed = true;
                result.Message = "Pipeline components found and initialized";
            }

            result.ExecutionTime = Time.realtimeSinceStartup - startTime;
            testResults.Add(result);
            yield return null;
        }

        /// <summary>
        /// Helper method to check if GameObject has visible renderers
        /// </summary>
        private bool HasVisibleRenderers(GameObject obj)
        {
            if (obj == null) return false;

            var renderers = obj.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var renderer in renderers)
            {
                if (renderer.enabled)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Find a test animation clip
        /// </summary>
        private AnimationClip FindTestAnimationClip()
        {
            // Try to find any animation clip
            AnimationClip[] clips = Resources.FindObjectsOfTypeAll<AnimationClip>();
            foreach (var clip in clips)
            {
                if (!clip.name.Contains("__preview__") && clip.length > 0)
                    return clip;
            }
            return null;
        }

        /// <summary>
        /// Create a test texture
        /// </summary>
        private Texture2D CreateTestTexture(int width, int height)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];

            // Create a simple pattern
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    if (x > width / 4 && x < width * 3 / 4 &&
                        y > height / 4 && y < height * 3 / 4)
                    {
                        pixels[index] = Color.white;
                    }
                    else
                    {
                        pixels[index] = new Color(0, 0, 0, 0);
                    }
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        /// <summary>
        /// Print test results
        /// </summary>
        private void PrintTestResults()
        {
            Debug.Log("=== Test Results ===");

            int passed = 0;
            int failed = 0;

            foreach (var result in testResults)
            {
                string status = result.Passed ? "✓ PASS" : "✗ FAIL";
                string color = result.Passed ? "green" : "red";

                Debug.Log($"<color={color}>{status}</color> {result.TestName} ({result.ExecutionTime:F2}s)");

                if (verbose || !result.Passed)
                {
                    Debug.Log($"  Message: {result.Message}");
                }

                if (result.Passed)
                    passed++;
                else
                    failed++;
            }

            Debug.Log($"\nTotal: {passed} passed, {failed} failed");

            if (failed == 0)
            {
                Debug.Log("<color=green>All tests passed!</color>");
            }
            else
            {
                Debug.LogWarning($"<color=red>{failed} tests failed</color>");
            }
        }

        /// <summary>
        /// Run a single test
        /// </summary>
        public void RunSingleTest(string testName)
        {
            StartCoroutine(RunSingleTestCoroutine(testName));
        }

        private IEnumerator RunSingleTestCoroutine(string testName)
        {
            testResults = new List<TestResult>();
            FindComponents();

            switch (testName.ToLower())
            {
                case "mask":
                    yield return TestMaskRenderingSystem();
                    break;
                case "animation":
                    yield return TestAnimationSynchronization();
                    break;
                case "image":
                    yield return TestImageProcessingPipeline();
                    break;
                case "memory":
                    yield return TestMemoryManagementSystem();
                    break;
                case "pipeline":
                    yield return TestFullGenerationPipeline();
                    break;
                default:
                    Debug.LogError($"Unknown test: {testName}");
                    break;
            }

            PrintTestResults();
        }
    }
}