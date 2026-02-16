"""
Standardized Render Settings for Arena Teleport
================================================

Consistent render settings across all asset types.
Ensures uniform quality and compatibility with the CAA pipeline.

Usage in other scripts:
    import RenderSettings
    RenderSettings.apply_character_settings()
    RenderSettings.apply_static_item_settings()

Usage standalone:
    Run this script in Blender to apply settings to current scene.
"""

import bpy
import math

# === PRESET CONFIGURATIONS ===

PRESETS = {
    "character": {
        "name": "Character Animation",
        "resolution": 512,
        "samples": 32,
        "transparent": True,
        "denoising": False,
        "device": "GPU",
        "max_bounces": 1
    },
    "static_item": {
        "name": "Static Item",
        "resolution": 256,
        "samples": 64,
        "transparent": True,
        "denoising": True,
        "device": "GPU",
        "max_bounces": 2
    },
    "terrain": {
        "name": "Terrain Tile",
        "resolution": 128,
        "samples": 32,
        "transparent": False,
        "denoising": False,
        "device": "GPU",
        "max_bounces": 1
    },
    "high_quality": {
        "name": "High Quality (Preview)",
        "resolution": 1024,
        "samples": 128,
        "transparent": True,
        "denoising": True,
        "device": "GPU",
        "max_bounces": 4
    }
}

# === LIGHTING PRESETS ===

LIGHTING_PRESETS = {
    "flat": {
        "name": "Flat Lighting (Naked Character)",
        "main_energy": 0.0,
        "ambient_energy": 7.0,
        "main_angle": 90
    },
    "standard": {
        "name": "Standard Lighting (Default)",
        "main_energy": 8.0,
        "ambient_energy": 2.0,
        "main_angle": 10
    },
    "dramatic": {
        "name": "Dramatic Lighting",
        "main_energy": 12.0,
        "ambient_energy": 1.0,
        "main_angle": 5
    }
}

# === CORE FUNCTIONS ===

def apply_preset(preset_name="character"):
    """
    Apply a named preset to the current scene.

    Args:
        preset_name: One of: 'character', 'static_item', 'terrain', 'high_quality'

    Returns:
        Preset configuration dict
    """
    if preset_name not in PRESETS:
        raise ValueError(f"Unknown preset: {preset_name}. Available: {list(PRESETS.keys())}")

    preset = PRESETS[preset_name]
    print(f"\nApplying preset: {preset['name']}")

    scene = bpy.context.scene

    # === RENDER ENGINE ===
    scene.render.engine = 'CYCLES'
    if preset["device"] == "GPU":
        scene.cycles.device = 'GPU'
        # Enable GPU if available
        prefs = bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type = 'CUDA'  # or 'OPTIX', 'HIP', 'METAL' depending on hardware
    else:
        scene.cycles.device = 'CPU'

    # === SAMPLES ===
    scene.cycles.samples = preset["samples"]
    scene.cycles.use_denoising = preset["denoising"]

    # === LIGHT BOUNCES ===
    scene.cycles.max_bounces = preset["max_bounces"]
    scene.cycles.diffuse_bounces = preset["max_bounces"]
    scene.cycles.glossy_bounces = preset["max_bounces"]
    scene.cycles.transmission_bounces = preset["max_bounces"]
    scene.cycles.volume_bounces = 0
    scene.cycles.transparent_max_bounces = preset["max_bounces"]

    # === RESOLUTION ===
    scene.render.resolution_x = preset["resolution"]
    scene.render.resolution_y = preset["resolution"]
    scene.render.resolution_percentage = 100

    # === TRANSPARENCY ===
    scene.render.film_transparent = preset["transparent"]

    # === OUTPUT FORMAT ===
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA' if preset["transparent"] else 'RGB'
    scene.render.image_settings.color_depth = '8'
    scene.render.image_settings.compression = 15  # PNG compression

    # === WORLD SETTINGS ===
    scene.world.use_nodes = False
    scene.world.color = (0, 0, 0)  # Pure black background

    # === OPTIMIZATION ===
    scene.render.use_persistent_data = False
    scene.render.use_single_layer = True

    # === VIEW LAYER ===
    view_layer = bpy.context.view_layer
    view_layer.use_pass_z = False
    view_layer.use_pass_normal = False
    view_layer.use_pass_diffuse_color = True
    view_layer.use_pass_glossy_color = True
    view_layer.use_pass_emit = True

    print(f"✓ Render settings applied:")
    print(f"  Resolution: {preset['resolution']}×{preset['resolution']}")
    print(f"  Samples: {preset['samples']}")
    print(f"  Device: {preset['device']}")
    print(f"  Transparent: {preset['transparent']}")
    print(f"  Denoising: {preset['denoising']}")

    return preset

def apply_character_settings():
    """Apply settings optimized for character animations."""
    return apply_preset("character")

def apply_static_item_settings():
    """Apply settings optimized for static items."""
    return apply_preset("static_item")

def apply_terrain_settings():
    """Apply settings optimized for terrain tiles."""
    return apply_preset("terrain")

def apply_high_quality_settings():
    """Apply high-quality settings for previews/marketing."""
    return apply_preset("high_quality")

# === LIGHTING FUNCTIONS ===

def setup_lighting(preset_name="standard"):
    """
    Setup scene lighting with specified preset.

    Args:
        preset_name: One of: 'flat', 'standard', 'dramatic'

    Returns:
        (main_light, ambient_light) tuple
    """
    if preset_name not in LIGHTING_PRESETS:
        raise ValueError(f"Unknown lighting preset: {preset_name}. Available: {list(LIGHTING_PRESETS.keys())}")

    preset = LIGHTING_PRESETS[preset_name]
    print(f"\nApplying lighting preset: {preset['name']}")

    # Remove existing lights
    for obj in bpy.data.objects:
        if obj.type == 'LIGHT':
            bpy.data.objects.remove(obj, do_unlink=True)

    # Create main light (key light)
    bpy.ops.object.light_add(type='SUN', location=(8, -8, 12))
    main_light = bpy.context.active_object
    main_light.name = "MainLight"
    main_light.data.energy = preset["main_energy"]
    main_light.data.angle = math.radians(preset["main_angle"])

    # Create ambient light (fill light)
    bpy.ops.object.light_add(type='SUN', location=(0, 0, -1))
    ambient_light = bpy.context.active_object
    ambient_light.name = "AmbientLight"
    ambient_light.data.energy = preset["ambient_energy"]
    ambient_light.data.angle = math.radians(90)  # Very soft

    print(f"✓ Lighting configured:")
    print(f"  Main energy: {preset['main_energy']}")
    print(f"  Ambient energy: {preset['ambient_energy']}")
    print(f"  Main angle: {preset['main_angle']}°")

    return main_light, ambient_light

def apply_flat_lighting():
    """Apply flat lighting for naked characters."""
    return setup_lighting("flat")

def apply_standard_lighting():
    """Apply standard lighting for most assets."""
    return setup_lighting("standard")

def apply_dramatic_lighting():
    """Apply dramatic lighting for hero shots."""
    return setup_lighting("dramatic")

# === MATERIAL FUNCTIONS ===

def setup_mask_materials():
    """
    Setup materials for mask objects.
    Mask objects should render as pure black (for transparency keying).
    """
    mask_mat_name = "Pure_Black_Mask"

    # Create material if doesn't exist
    if mask_mat_name not in bpy.data.materials:
        mask_material = bpy.data.materials.new(name=mask_mat_name)
        mask_material.use_nodes = True
        nodes = mask_material.node_tree.nodes
        links = mask_material.node_tree.links

        # Clear default nodes
        nodes.clear()

        # Create emission node for pure black
        emission = nodes.new('ShaderNodeEmission')
        emission.inputs[0].default_value = (0, 0, 0, 1)  # Pure black
        emission.inputs[1].default_value = 1  # Full strength

        # Create material output node
        material_output = nodes.new('ShaderNodeOutputMaterial')

        # Link nodes
        links.new(emission.outputs[0], material_output.inputs[0])

        # Material settings
        mask_material.use_backface_culling = True
        mask_material.shadow_method = 'NONE'

    # Apply to all mask objects
    material = bpy.data.materials[mask_mat_name]
    count = 0
    for obj in bpy.data.objects:
        if obj.name.endswith('.Mask'):
            if obj.data and hasattr(obj.data, 'materials'):
                obj.data.materials.clear()
                obj.data.materials.append(material)

                # Disable various visibility options
                obj.visible_shadow = False
                obj.visible_diffuse = False
                obj.visible_glossy = False
                obj.visible_transmission = False
                obj.visible_volume_scatter = False

                count += 1

    print(f"✓ Mask materials applied to {count} objects")

# === PERFORMANCE OPTIMIZATION ===

def optimize_for_batch_rendering():
    """
    Apply optimizations for batch rendering multiple frames/angles.
    Reduces memory usage and speeds up rendering.
    """
    scene = bpy.context.scene

    # Disable persistent data (frees memory between frames)
    scene.render.use_persistent_data = False

    # Disable unnecessary render passes
    view_layer = bpy.context.view_layer
    view_layer.use_pass_z = False
    view_layer.use_pass_normal = False
    view_layer.use_pass_mist = False
    view_layer.use_pass_object_index = False
    view_layer.use_pass_material_index = False

    # Disable motion blur
    scene.render.use_motion_blur = False

    # Simplify settings
    scene.render.use_simplify = True
    scene.render.simplify_subdivision = 2
    scene.cycles.use_camera_cull = True

    print("✓ Batch rendering optimizations applied")

# === UTILITY FUNCTIONS ===

def save_preset_to_file(preset_name, filepath):
    """
    Save current render settings as a JSON preset file.

    Args:
        preset_name: Name for the preset
        filepath: Output JSON file path
    """
    import json

    scene = bpy.context.scene

    preset = {
        "name": preset_name,
        "resolution": scene.render.resolution_x,
        "samples": scene.cycles.samples,
        "transparent": scene.render.film_transparent,
        "denoising": scene.cycles.use_denoising,
        "device": scene.cycles.device,
        "max_bounces": scene.cycles.max_bounces
    }

    with open(filepath, 'w') as f:
        json.dump(preset, f, indent=2)

    print(f"✓ Preset saved to: {filepath}")

def print_current_settings():
    """Print current render settings to console."""
    scene = bpy.context.scene

    print("\n=== Current Render Settings ===")
    print(f"Engine: {scene.render.engine}")
    print(f"Device: {scene.cycles.device}")
    print(f"Resolution: {scene.render.resolution_x}×{scene.render.resolution_y}")
    print(f"Samples: {scene.cycles.samples}")
    print(f"Denoising: {scene.cycles.use_denoising}")
    print(f"Transparent: {scene.render.film_transparent}")
    print(f"Max Bounces: {scene.cycles.max_bounces}")
    print(f"Format: {scene.render.image_settings.file_format}")
    print(f"Color Mode: {scene.render.image_settings.color_mode}")
    print("="*40)

# === STANDALONE EXECUTION ===

if __name__ == "__main__":
    print("\n" + "="*60)
    print("Running RenderSettings.py")
    print("="*60)

    # Print current settings
    print_current_settings()

    # Apply character preset by default
    apply_character_settings()
    apply_standard_lighting()
    setup_mask_materials()

    # Print updated settings
    print_current_settings()

    print("\nRender settings configured!")
    print("="*60)
