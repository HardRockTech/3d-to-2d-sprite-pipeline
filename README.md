# 3D to 2D Sprite Pipeline

A complete pipeline for rendering 3D character models into 2D isometric sprite sheets. Captures multi-direction frames with normal maps, height maps, and shadow masks from 3D assets using both **Blender** (Python) and **Unity** (C#) tooling.

## What It Does

Takes 3D character models (with skeletal animations, equipment, VFX) and renders them into:
- **8-direction sprite sheets** (S, SW, W, NW, N, NE, E, SE)
- **Normal maps** (view-space) for dynamic lighting in 2D
- **Height maps** for depth-based effects
- **Shadow masks** for ground shadow rendering
- **Frame metadata** (JSON) with bounding boxes, offsets, and timing

## Architecture

### Blender Scripts (`blender/`)

Python scripts run inside Blender to set up cameras, lighting, and batch render:

| Script | Purpose |
|--------|---------|
| `SpriteGenerationScript3.0.py` | Main 8-direction character capture with manifest-based ID management |
| `SpriteGenerationScript2.0.py` | Earlier 5-direction version (reference) |
| `BatchRenderer.py` | Batch processing multiple models |
| `CameraSetup8Dir.py` | Isometric camera rig for 8 directions |
| `RenderSettings.py` | Render configuration (resolution, transparency, etc.) |
| `process_sprites.py` | Post-processing sprite frames |
| `GroundTileGenerator.py` / `2.0` | Terrain tile rendering |
| `TransitionGenerator.py` | Terrain transition tile generation |
| `TileGridSetup.py` | Tile grid visualization in Blender |
| `blender_texture_setup.py` | Material/texture setup automation |
| `organize_textures.py` | Texture file organization utility |

### Unity Scripts (`unity/`)

C# scripts for the Unity Editor-based pipeline (more advanced, replaced the Blender workflow for characters):

**Core Pipeline** (`SpriteGeneration/Core/`):
- `SpriteGenerationPipeline.cs` - Main orchestrator: iterates directions, animations, frames, captures renders
- `AnimationSynchronizer.cs` - Syncs animation playback for frame-accurate capture
- `MaskRenderController.cs` - Isolates body parts via material masks for layered sprites
- `FootIKPinner.cs` - Locks feet to ground plane to prevent sliding
- `VFXPlaybackController.cs` - Controls particle/VFX timing for spell effect captures

**Rendering** (`SpriteGeneration/Rendering/`):
- `CameraController.cs` - Orthographic camera orbiting for each direction
- `RenderCapture.cs` - GPU readback and PNG encoding
- `LightingController.cs` - Consistent lighting across all captures
- `NormalCaptureController/Helper.cs` - View-space normal map generation
- `HeightCaptureController/Helper.cs` - Height map generation
- `ShadowMaskGenerator/CaptureHelper/Mesh.cs` - Ground shadow mask pipeline
- `PixelationRenderFeature.cs` - Optional retro pixelation effect

**Processing** (`SpriteGeneration/Processing/`):
- `ImageProcessor.cs` - Cropping, padding, sheet assembly
- `MetadataGenerator.cs` - Frame offset/timing JSON output
- `UOTiffConverter.cs` - Converts to TIFF format
- `DarkAestheticProcessor.cs` - Color grading/aesthetic post-process
- `TextureNormalGenerator.cs` - Normal map from diffuse textures
- `BackgroundFileSaver.cs` - Async file I/O

**Configuration** (`SpriteGeneration/Configuration/`):
- `SpriteGenConfig.cs` - Master config (resolution, directions, animation list)
- `AnimationLibrary.cs` - Maps action IDs to animation clips
- `ActionIdAllocator.cs` / `ItemIdAllocator.cs` - Unique ID management

**Editor Windows** (`unity/Editor/`):
- `SpriteGenerationWindow.cs` - Main editor UI for running the pipeline
- `SpellEffectRendererWindow.cs` - VFX sprite capture UI
- `StaticItemRenderer.cs` - Static object sprite generation
- `GroundTileRenderer.cs` - Terrain tile rendering in Unity
- `SetupWizard.cs` - First-time project setup

## Pipeline Flow

```
3D Model + Animations
        |
        v
[Camera orbits 8 directions]
        |
        v
[For each direction, sample N frames]
        |
        v
[Capture: Diffuse + Normal + Height + Shadow Mask]
        |
        v
[Crop to tight bounds (consistent across body parts)]
        |
        v
[Assemble sprite sheet + metadata JSON]
        |
        v
Output: PNG sheets + frame metadata
```

## Context

This pipeline was used to render thousands of character animation frames, equipment variations, spell effects, and static items into 2D sprites for an isometric game. The project later transitioned to a full 3D renderer, making this pipeline obsolete for our use case — but it may be useful for anyone building isometric 2D games from 3D assets.

## Requirements

- **Blender scripts**: Blender 3.x+ with Python scripting
- **Unity scripts**: Unity 2022+ (Built-in or URP render pipeline)

## License

MIT
