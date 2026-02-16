"""
Arena Teleport Sprite Generation Script 3.0
=============================================

Major changes from 2.0:
- 8-direction support (was 5)
- Manifest-based ID management
- Output to Art/Source/Characters/ structure
- Integrated metadata generation for CAA pipeline

Directions (UO standard):
- 0: South (0°)
- 1: Southeast (45°)
- 2: East (90°)
- 3: Northeast (135°)
- 4: North (180°)
- 5: Northwest (225°)
- 6: West (270°)
- 7: Southwest (315°)
"""

import bpy
import math
import os
import json
from pathlib import Path
from datetime import datetime
import traceback

# === CONFIGURATION ===
if not bpy.data.filepath:
    raise RuntimeError("Please save the blend file before running the script.")

blend_file_path = bpy.data.filepath
blend_dir = os.path.dirname(blend_file_path)
project_root = Path(blend_dir).parent.parent  # Navigate to project root

# Paths
manifest_path = project_root / "Art" / "Source" / "_Registry" / "MANIFEST.json"
output_base_dir = project_root / "Art" / "Source" / "Characters"

print(f"Project root: {project_root}")
print(f"Manifest path: {manifest_path}")
print(f"Output base directory: {output_base_dir}")

# Ensure output directory exists
output_base_dir.mkdir(parents=True, exist_ok=True)

# === LOAD MANIFEST ===
def load_manifest():
    """Load and parse the manifest file"""
    if not manifest_path.exists():
        raise FileNotFoundError(f"Manifest not found: {manifest_path}")

    with open(manifest_path, 'r') as f:
        return json.load(f)

# === 8-DIRECTION SUPPORT ===
# Angles in degrees for character rotation (Z-axis)
DIRECTIONS_8 = {
    0: {"name": "S",  "angle": 0,    "display": "South"},       # South
    1: {"name": "SE", "angle": 45,   "display": "Southeast"},   # Southeast
    2: {"name": "E",  "angle": 90,   "display": "East"},        # East
    3: {"name": "NE", "angle": 135,  "display": "Northeast"},   # Northeast
    4: {"name": "N",  "angle": 180,  "display": "North"},       # North
    5: {"name": "NW", "angle": 225,  "display": "Northwest"},   # Northwest
    6: {"name": "W",  "angle": 270,  "display": "West"},        # West
    7: {"name": "SW", "angle": 315,  "display": "Southwest"}    # Southwest
}

# === ANIMATION CONFIGURATION ===
CHARACTER_NAME = "Armature"
ANIMATION_NAME = "02 Run_01"  # Animation to export
NUM_FRAMES = 10  # Number of frames to output
ORTHO_SCALE = 8.0
INITIAL_RESOLUTION = 512
GIF_DURATION = 100  # ms per frame

# Body configuration
BODY_ID = 400  # Read from manifest in production
ACTION_ID = 2  # Run action
VARIATION = "00"  # Naked set

# === RENDER SETTINGS ===
def setup_render_settings():
    """Configure Blender render settings"""
    scene = bpy.context.scene

    # Use Cycles
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'GPU'
    scene.cycles.samples = 32
    scene.cycles.use_denoising = False

    # Resolution
    scene.render.resolution_x = INITIAL_RESOLUTION
    scene.render.resolution_y = INITIAL_RESOLUTION
    scene.render.film_transparent = True

    # Output format
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.image_settings.color_depth = '8'

    # World settings
    scene.world.use_nodes = False
    scene.world.color = (0, 0, 0)

    print("Render settings configured")

# === CAMERA SETUP ===
def setup_camera():
    """Setup isometric camera for UO-style rendering"""
    if 'Camera' not in bpy.data.objects:
        bpy.ops.object.camera_add()

    camera = bpy.data.objects['Camera']
    camera.data.type = 'PERSP'
    camera.data.lens = 80

    # UO isometric view
    camera.location = (12, -12, 25)
    camera.rotation_euler = (math.radians(30), 0, math.radians(45))

    bpy.context.scene.camera = camera
    print("Camera configured")

# === LIGHTING SETUP ===
def setup_lighting():
    """Setup lighting for character rendering"""
    # Remove existing lights
    for obj in bpy.data.objects:
        if obj.type == 'LIGHT':
            bpy.data.objects.remove(obj)

    # Main light
    bpy.ops.object.light_add(type='SUN', location=(8, -8, 12))
    main_light = bpy.context.active_object
    main_light.data.energy = 8.0
    main_light.data.angle = math.radians(10)

    # Ambient light
    bpy.ops.object.light_add(type='SUN', location=(0, 0, -1))
    ambient_light = bpy.context.active_object
    ambient_light.data.energy = 2.0
    ambient_light.data.angle = math.radians(90)

    print("Lighting configured")
    return main_light, ambient_light

# === CHARACTER SETUP ===
def setup_character():
    """Setup character for rendering"""
    if CHARACTER_NAME not in bpy.data.objects:
        raise ValueError(f"Character '{CHARACTER_NAME}' not found")

    character = bpy.data.objects[CHARACTER_NAME]
    character.rotation_mode = 'XYZ'
    character.location = (0, 0, -1)
    character.scale = (0.008, 0.010, 0.010)

    print("Character configured")
    return character

# === FRAME EXTRACTION ===
def get_animation_frames(character):
    """Get frame indices for the animation"""
    if not character.animation_data or not character.animation_data.action:
        raise ValueError(f"No animation found for '{CHARACTER_NAME}'")

    action = character.animation_data.action

    # Find last keyframe
    last_frame = 0
    for fcurve in action.fcurves:
        if fcurve.keyframe_points:
            for kf in fcurve.keyframe_points:
                frame_num = kf.co[0]
                if frame_num > 0:
                    last_frame = max(last_frame, frame_num)

    frame_end = int(round(last_frame)) - 1
    frame_start = 0

    print(f"Animation frames: {frame_start} to {frame_end}")

    # Calculate frame indices
    if NUM_FRAMES == 1:
        return [frame_start]

    anim_length = frame_end - frame_start
    step = anim_length / (NUM_FRAMES - 1)

    indices = []
    for i in range(NUM_FRAMES):
        if i == NUM_FRAMES - 1:
            frame = frame_end
        else:
            frame = int(round(frame_start + i * step))
        indices.append(frame)

    print(f"Selected frames: {indices}")
    return indices

# === IMAGE PROCESSING ===
def crop_to_content(image):
    """Crop image to content bounds"""
    import numpy as np
    from PIL import Image

    img_array = np.array(image)
    alpha = img_array[:, :, 3] > 0

    rows = np.any(alpha, axis=1)
    cols = np.any(alpha, axis=0)

    if not np.any(rows) or not np.any(cols):
        return None

    top, bottom = np.where(rows)[0][[0, -1]]
    left, right = np.where(cols)[0][[0, -1]]

    return image.crop((left, top, right + 1, bottom + 1))

# === METADATA GENERATION ===
def generate_metadata(width, height, body_id, action_id, direction, frame):
    """Generate metadata for CAA pipeline"""
    center_x = width // 2
    center_y = height - 68

    metadata = {
        "centerX": int(center_x),
        "centerY": int(center_y),
        "compositeId": {
            "bodyId": body_id,
            "actionId": action_id,
            "direction": direction,
            "frame": frame
        },
        "generatedAt": datetime.now().isoformat(),
        "version": "3.0"
    }

    return metadata

# === RENDERING ===
def render_direction(character, direction_num, direction_info, frame_indices, output_dir):
    """Render all frames for a specific direction"""
    angle_deg = direction_info["angle"]
    dir_name = direction_info["name"]

    print(f"\n=== Rendering Direction {direction_num}: {dir_name} ({angle_deg}°) ===")

    # Set character rotation
    character.rotation_euler[2] = math.radians(angle_deg)
    bpy.context.view_layer.update()

    # Create output directory
    dir_output = output_dir / f"direction_{direction_num}"
    dir_output.mkdir(parents=True, exist_ok=True)

    frames_data = []

    for frame_idx, frame_num in enumerate(frame_indices):
        try:
            # Set frame
            bpy.context.scene.frame_set(int(frame_num))
            bpy.context.view_layer.update()

            # Render
            temp_output = dir_output / f"temp_frame_{frame_idx}.png"
            bpy.context.scene.render.filepath = str(temp_output)
            bpy.ops.render.render(write_still=True)

            # Process image
            from PIL import Image
            img = Image.open(temp_output)
            cropped = crop_to_content(img)

            if cropped is None:
                print(f"  Warning: Frame {frame_idx} is transparent")
                continue

            # Save final image
            output_path = dir_output / f"frame_{frame_idx:03d}.tiff"
            cropped.save(output_path, 'TIFF', compression='tiff_lzw')

            # Generate metadata
            metadata = generate_metadata(
                cropped.width, cropped.height,
                BODY_ID, ACTION_ID, direction_num, frame_idx
            )

            # Save metadata
            json_path = dir_output / f"frame_{frame_idx:03d}.json"
            with open(json_path, 'w') as f:
                json.dump(metadata, f, indent=2)

            frames_data.append({
                "frame": frame_idx,
                "source": str(output_path.relative_to(project_root)),
                "metadata": str(json_path.relative_to(project_root))
            })

            print(f"  ✓ Frame {frame_idx} rendered")

            # Cleanup temp file
            if temp_output.exists():
                temp_output.unlink()

        except Exception as e:
            print(f"  ✗ Error rendering frame {frame_idx}: {e}")
            continue

    return frames_data

# === MAIN EXECUTION ===
def main():
    """Main execution function"""
    try:
        print("\n" + "="*60)
        print("Arena Teleport Sprite Generation 3.0")
        print("="*60)

        # Load manifest
        manifest = load_manifest()
        print(f"✓ Manifest loaded")

        # Setup scene
        setup_render_settings()
        setup_camera()
        main_light, ambient_light = setup_lighting()
        character = setup_character()

        # Get animation frames
        frame_indices = get_animation_frames(character)

        # Create output directory
        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        output_dir = output_base_dir / f"body_{BODY_ID}" / f"action_{ACTION_ID}" / f"render_{timestamp}"
        output_dir.mkdir(parents=True, exist_ok=True)
        print(f"Output directory: {output_dir}")

        # Render all 8 directions
        all_frames = {}
        for direction_num, direction_info in DIRECTIONS_8.items():
            frames_data = render_direction(
                character, direction_num, direction_info,
                frame_indices, output_dir
            )
            all_frames[direction_num] = frames_data

        # Generate render manifest
        render_manifest = {
            "version": "3.0",
            "generatedAt": datetime.now().isoformat(),
            "animation": {
                "name": ANIMATION_NAME,
                "bodyId": BODY_ID,
                "actionId": ACTION_ID,
                "variation": VARIATION,
                "numFrames": NUM_FRAMES,
                "directions": 8
            },
            "frames": all_frames,
            "settings": {
                "resolution": INITIAL_RESOLUTION,
                "orthoScale": ORTHO_SCALE
            }
        }

        manifest_output = output_dir / "render_manifest.json"
        with open(manifest_output, 'w') as f:
            json.dump(render_manifest, f, indent=2)

        print(f"\n✓ Render manifest saved: {manifest_output}")
        print("\n" + "="*60)
        print("Rendering complete!")
        print(f"Total frames rendered: {sum(len(f) for f in all_frames.values())}")
        print("="*60)

    except Exception as e:
        print(f"\n✗ Error during execution: {e}")
        print(traceback.format_exc())
        raise

if __name__ == "__main__":
    main()
