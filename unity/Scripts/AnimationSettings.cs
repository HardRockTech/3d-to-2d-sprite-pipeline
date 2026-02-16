using UnityEngine;
using System;

/// <summary>
/// Animation settings for animated static items.
/// Used by StaticItemRenderConfig when isAnimated is true.
/// </summary>
[System.Serializable]
public class AnimationSettings
{
    [Header("Animation Source")]
    [Tooltip("How the animation is generated")]
    public AnimationSourceType sourceType = AnimationSourceType.TimeBased;

    public enum AnimationSourceType
    {
        TimeBased,      // Shader _Time manipulation (wind, procedural)
        VFXPlayback,    // ParticleSystem/VFX Graph simulation
        Animator,       // Animation clip sampling (doors, chests)
        CustomShader    // Specific shader parameter animation
    }

    [Header("Frame Settings")]
    [Tooltip("Number of frames to capture (max 64 due to animdata.mul limitation)")]
    [Range(2, 64)]
    public int frameCount = 8;

    [Tooltip("Total animation duration in seconds")]
    [Range(0.1f, 10f)]
    public float animationDuration = 2.0f;

    [Tooltip("Delay before first frame capture (for VFX warmup)")]
    [Range(0f, 5f)]
    public float startDelay = 0f;

    [Header("AnimData Output")]
    [Tooltip("Frame interval in ~50ms units (2 = 100ms per frame)")]
    [Range(1, 10)]
    public int frameInterval = 2;

    [Tooltip("Starting frame offset")]
    [Range(0, 63)]
    public int frameStart = 0;

    [Tooltip("Frame sequence pattern")]
    public FrameSequenceType frameSequence = FrameSequenceType.Sequential;

    public enum FrameSequenceType
    {
        Sequential,     // 0, 1, 2, 3, 4, 5... (forward only)
        PingPong,       // 0, 1, 2, 3, 2, 1... (bounce back)
        Custom          // User-defined sequence
    }

    [Tooltip("Custom frame offsets (only used when frameSequence is Custom)")]
    public int[] customFrameOffsets = new int[64];

    [Header("Time-Based Settings (for wind/procedural)")]
    [Tooltip("Name of the shader time parameter to control")]
    public string timeParameterName = "_Time";

    [Tooltip("Which component of _Time vector to use (0=t/20, 1=t, 2=t*2, 3=t*3)")]
    [Range(0, 3)]
    public int timeComponentIndex = 1;

    [Header("VFX Settings (for particles/effects)")]
    [Tooltip("Clear particles between frame captures")]
    public bool clearBetweenFrames = true;

    [Tooltip("Use fixed random seed for reproducible results")]
    public bool useFixedRandomSeed = true;

    [Tooltip("Random seed value (if useFixedRandomSeed is true)")]
    public int randomSeed = 12345;

    [Header("Animator Settings (for rigged animation)")]
    [Tooltip("Name of the animation clip to sample")]
    public string animationClipName = "";

    [Tooltip("Sample at keyframes only instead of uniform time intervals")]
    public bool sampleAtKeyframes = false;

    [Header("Custom Shader Settings")]
    [Tooltip("Name of the shader parameter to animate")]
    public string shaderParameterName = "_Phase";

    [Tooltip("Parameter value at animation start")]
    public float parameterMin = 0f;

    [Tooltip("Parameter value at animation end")]
    public float parameterMax = 1f;

    /// <summary>
    /// Copy settings from another animation settings instance
    /// </summary>
    public void CopyFrom(AnimationSettings other)
    {
        if (other == null) return;

        sourceType = other.sourceType;
        frameCount = other.frameCount;
        animationDuration = other.animationDuration;
        startDelay = other.startDelay;
        frameInterval = other.frameInterval;
        frameStart = other.frameStart;
        frameSequence = other.frameSequence;

        if (other.customFrameOffsets != null)
        {
            customFrameOffsets = new int[other.customFrameOffsets.Length];
            Array.Copy(other.customFrameOffsets, customFrameOffsets, other.customFrameOffsets.Length);
        }

        timeParameterName = other.timeParameterName;
        timeComponentIndex = other.timeComponentIndex;

        clearBetweenFrames = other.clearBetweenFrames;
        useFixedRandomSeed = other.useFixedRandomSeed;
        randomSeed = other.randomSeed;

        animationClipName = other.animationClipName;
        sampleAtKeyframes = other.sampleAtKeyframes;

        shaderParameterName = other.shaderParameterName;
        parameterMin = other.parameterMin;
        parameterMax = other.parameterMax;
    }

    /// <summary>
    /// Reset to default animation settings
    /// </summary>
    public void ResetToDefaults()
    {
        sourceType = AnimationSourceType.TimeBased;
        frameCount = 8;
        animationDuration = 2.0f;
        startDelay = 0f;
        frameInterval = 2;
        frameStart = 0;
        frameSequence = FrameSequenceType.Sequential;
        customFrameOffsets = new int[64];

        timeParameterName = "_Time";
        timeComponentIndex = 1;

        clearBetweenFrames = true;
        useFixedRandomSeed = true;
        randomSeed = 12345;

        animationClipName = "";
        sampleAtKeyframes = false;

        shaderParameterName = "_Phase";
        parameterMin = 0f;
        parameterMax = 1f;
    }

    /// <summary>
    /// Calculate the time in seconds for a given frame index
    /// </summary>
    public float GetFrameTime(int frameIndex)
    {
        if (frameCount <= 1) return startDelay;
        float frameDuration = animationDuration / frameCount;
        return startDelay + (frameIndex * frameDuration);
    }

    /// <summary>
    /// Generate the frame offset sequence for animdata
    /// </summary>
    public int[] GenerateFrameOffsets()
    {
        int[] offsets = new int[frameCount];

        switch (frameSequence)
        {
            case FrameSequenceType.Sequential:
                for (int i = 0; i < frameCount; i++)
                    offsets[i] = i;
                break;

            case FrameSequenceType.PingPong:
                // Forward: 0, 1, 2, 3 then backward: 2, 1 (excluding first and last)
                int forwardCount = frameCount / 2 + 1;
                int backwardCount = frameCount - forwardCount;
                for (int i = 0; i < forwardCount; i++)
                    offsets[i] = i;
                for (int i = 0; i < backwardCount; i++)
                    offsets[forwardCount + i] = forwardCount - 2 - i;
                break;

            case FrameSequenceType.Custom:
                Array.Copy(customFrameOffsets, offsets, Mathf.Min(customFrameOffsets.Length, frameCount));
                break;
        }

        return offsets;
    }
}
