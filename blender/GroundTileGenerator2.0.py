"""
Ground Tile Generator 2.0
==========================

Manifest-integrated ground tile rendering for Arena Teleport.

Major changes from 1.0:
- Reads tile IDs from MANIFEST.json
- Outputs to Art/Source/Terrain/ structure
- Generates manifest-compatible metadata
- Improved error handling and logging

Workflow:
1. User manually applies textures to planes in Blender scene
2. User positions camera to frame the scene
3. Script renders the scene
4. Script slices into grid tiles
5. Each tile is saved with proper metadata to Art/Source/Terrain/tile_{tileId}/

The script will prompt you to enter a tile name key (e.g., "Grass_01") to look up
the tileId from MANIFEST.json.
"""

import bpy
import os
import json
from pathlib import Path
from datetime import datetime
import tempfile
import shutil
import traceback
from PIL import Image

# === CONFIGURATION ===
if not bpy.data.filepath:
    raise RuntimeError("Please save the blend file before running the script.")

blend_file_path = bpy.data.filepath
blend_dir = os.path.dirname(blend_file_path)
project_root = Path(blend_dir).parent  # Navigate to project root

# Paths
manifest_path = project_root / "Source" / "_Registry" / "MANIFEST.json"
output_base_dir = project_root / "Source" / "Terrain"

print(f"Project root: {project_root}")
print(f"Manifest path: {manifest_path}")
print(f"Output base directory: {output_base_dir}")

# Ensure output directory exists
output_base_dir.mkdir(parents=True, exist_ok=True)

# Rendering settings
RENDER_RESOLUTION_X = 96
RENDER_RESOLUTION_Y = 96
TILE_GRID_ROWS = 3
TILE_GRID_COLS = 3
PIXELATION_FACTOR = 2
CAMERA_NAME = "TopDownCamera"
LIGHT_NAME = "TileSunLight"

# === LOAD MANIFEST ===
def load_manifest():
    """Load and parse the manifest file"""
    if not manifest_path.exists():
        raise FileNotFoundError(f"Manifest not found: {manifest_path}")

    with open(manifest_path, 'r') as f:
        return json.load(f)

# === SCENE SETUP ===
def setup_blender_scene_for_capture():
    """
    Sets up the Blender scene with a specific camera and lighting for capturing
    the currently visible scene. It reuses or creates a camera and light.
    """
    # Camera setup
    camera = bpy.data.objects.get(CAMERA_NAME)
    if not camera or camera.type != 'CAMERA':
        if camera:
            print(f"Object '{CAMERA_NAME}' exists but is not a camera. Removing it.")
            bpy.data.objects.remove(camera, do_unlink=True)
        print(f"Camera '{CAMERA_NAME}' not found or invalid. Creating a new one at (0,0,10).")
        bpy.ops.object.camera_add(location=(0, 0, 10))
        camera = bpy.context.active_object
        camera.name = CAMERA_NAME
    else:
        print(f"Using existing camera: {camera.name}")

    camera.data.type = 'ORTHO'
    bpy.context.scene.camera = camera
    print(f"Camera '{camera.name}' set to ORTHO and assigned as scene camera.")

    # Light setup
    sun_light = bpy.data.objects.get(LIGHT_NAME)
    if not sun_light or sun_light.type != 'LIGHT':
        if sun_light:
            print(f"Object '{LIGHT_NAME}' exists but is not a light. Removing it.")
            bpy.data.objects.remove(sun_light, do_unlink=True)
        print(f"Light '{LIGHT_NAME}' not found or invalid. Creating a new SUN light.")
        bpy.ops.object.light_add(type='SUN', location=(2, 2, 5))
        sun_light = bpy.context.active_object
        sun_light.name = LIGHT_NAME
    else:
        print(f"Using existing light: {sun_light.name}")

    sun_light.data.energy = 12.5
    print(f"Light '{sun_light.name}' configured.")

    # Render settings
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE_NEXT'

    if scene.render.engine == 'CYCLES':
        scene.cycles.device = 'GPU'
        scene.cycles.samples = 64
    elif scene.render.engine == 'BLENDER_EEVEE_NEXT':
        scene.eevee.taa_render_samples = 64

    scene.render.resolution_x = RENDER_RESOLUTION_X
    scene.render.resolution_y = RENDER_RESOLUTION_Y
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    print("Render settings configured for scene capture.")

# === IMAGE PROCESSING ===
def pixelate_image_internal(pil_image, pixel_size):
    """Pixelates a PIL Image object."""
    if not isinstance(pil_image, Image.Image):
        raise ValueError("Input must be a PIL Image object.")
    if pixel_size <= 1:
        return pil_image

    original_width, original_height = pil_image.size

    small_width = max(1, original_width // pixel_size)
    small_height = max(1, original_height // pixel_size)

    small_image = pil_image.resize((small_width, small_height), resample=Image.NEAREST)
    pixelated_image = small_image.resize((original_width, original_height), resample=Image.NEAREST)

    return pixelated_image

def save_tile_as_tiff(tile_image, output_tiff_path, current_pixel_factor):
    """Pixelates a PIL Image object (tile) and saves it as a TIFF file."""
    try:
        if not isinstance(tile_image, Image.Image):
             raise ValueError("tile_image must be a PIL Image object for save_tile_as_tiff.")

        pixelated_tile = pixelate_image_internal(tile_image, current_pixel_factor)

        os.makedirs(os.path.dirname(output_tiff_path), exist_ok=True)

        if pixelated_tile.mode != 'RGBA':
            pixelated_tile = pixelated_tile.convert('RGBA')

        pixelated_tile.save(output_tiff_path, format='TIFF', compression='tiff_lzw')
        print(f"  ✓ Saved TIFF: {output_tiff_path}")
    except Exception as e:
        print(f"  ✗ Error saving tile to TIFF {output_tiff_path}: {e}")
        traceback.print_exc()

# === METADATA GENERATION ===
def generate_tile_metadata(tile_key, tile_data, width, height):
    """Generate metadata for CAA pipeline (matching ConvertStaticArt format)"""
    metadata = {
        "itemName": tile_data["properties"]["name"],
        "graphicId": tile_data["tileId"],
        "centerX": width // 2,
        "centerY": height // 2,
        "width": width,
        "height": height,
        "assetType": "ARENA_LAND_TILE"
    }

    return metadata

# === MAIN GENERATION LOGIC ===
def generate_tiles_from_visible_scene(tile_name_key):
    """
    Captures the current view of the configured camera, then slices this capture
    into a grid of tiles, pixelates them, and saves them as TIFFs with metadata.

    Args:
        tile_name_key: The key from MANIFEST.json (e.g., "Grass_01")
    """
    # Load manifest
    manifest = load_manifest()

    # Look up tile in manifest
    if tile_name_key not in manifest['terrain']:
        print(f"ERROR: Tile key '{tile_name_key}' not found in manifest")
        print(f"Available terrain keys: {list(manifest['terrain'].keys())}")
        return

    tile_data = manifest['terrain'][tile_name_key]
    base_tile_id = tile_data['tileId']

    print(f"\n{'='*60}")
    print(f"Generating tiles for: {tile_name_key}")
    print(f"Base Tile ID: {base_tile_id}")
    print(f"{'='*60}\n")

    setup_blender_scene_for_capture()

    temp_dir = None
    try:
        temp_dir = tempfile.mkdtemp(prefix="blender_capture_")
        composite_render_path_png = os.path.join(temp_dir, f"{tile_name_key}_composite_render.png")
        bpy.context.scene.render.filepath = composite_render_path_png

        print(f"Rendering scene from camera '{CAMERA_NAME}'...")
        bpy.ops.render.render(write_still=True)
        print(f"✓ Scene rendered to: {composite_render_path_png}")

        if not os.path.exists(composite_render_path_png):
            print(f"ERROR: Composite render PNG not found at {composite_render_path_png}")
            return

        tiles_generated_count = 0
        with Image.open(composite_render_path_png) as composite_img:
            print(f"Processing composite image (Mode: {composite_img.mode}, Size: {composite_img.size})")

            if composite_img.mode != 'RGBA':
                composite_img = composite_img.convert('RGBA')

            img_width, img_height = composite_img.size

            if TILE_GRID_COLS <= 0 or TILE_GRID_ROWS <= 0:
                print("ERROR: TILE_GRID_COLS and TILE_GRID_ROWS must be greater than 0.")
                return

            tile_width = img_width // TILE_GRID_COLS
            tile_height = img_height // TILE_GRID_ROWS

            if tile_width == 0 or tile_height == 0:
                print(f"ERROR: Calculated tile dimensions are zero (Tile W: {tile_width}, H: {tile_height}).")
                return

            print(f"Slicing into {TILE_GRID_ROWS}x{TILE_GRID_COLS} grid. Each tile: {tile_width}x{tile_height} pixels\n")

            tile_index = 0
            for r in range(TILE_GRID_ROWS):
                for c in range(TILE_GRID_COLS):
                    left = c * tile_width
                    top = r * tile_height
                    right = (c + 1) * tile_width if c < TILE_GRID_COLS - 1 else img_width
                    bottom = (r + 1) * tile_height if r < TILE_GRID_ROWS - 1 else img_height

                    tile_box = (left, top, right, bottom)
                    individual_tile_img = composite_img.crop(tile_box)

                    if individual_tile_img.width == 0 or individual_tile_img.height == 0:
                        print(f"Warning: Cropped tile at R{r}, C{c} has zero dimension, skipping.")
                        continue

                    # Calculate tile ID for this grid position
                    current_tile_id = base_tile_id + tile_index

                    # Create output directory for this tile
                    tile_output_dir = output_base_dir / f"tile_{current_tile_id}"
                    tile_output_dir.mkdir(parents=True, exist_ok=True)

                    # Generate filenames
                    tile_filename = f"{tile_name_key}_R{r:02d}_C{c:02d}.tiff"
                    json_filename = f"{tile_name_key}_R{r:02d}_C{c:02d}.json"

                    output_tile_path = tile_output_dir / tile_filename
                    output_json_path = tile_output_dir / json_filename

                    # Save TIFF
                    save_tile_as_tiff(individual_tile_img, str(output_tile_path), PIXELATION_FACTOR)

                    # Generate and save metadata
                    metadata = generate_tile_metadata(
                        tile_name_key,
                        tile_data,
                        individual_tile_img.width,
                        individual_tile_img.height
                    )

                    # Override with actual tile ID
                    metadata["graphicId"] = current_tile_id

                    with open(output_json_path, 'w') as f:
                        json.dump(metadata, f, indent=2)

                    print(f"  ✓ Tile {tile_index} (ID: {current_tile_id}) -> {tile_output_dir.name}/")

                    tiles_generated_count += 1
                    tile_index += 1

        print(f"\n{'='*60}")
        print(f"Tile Generation Complete")
        print(f"{'='*60}")
        print(f"Generated {tiles_generated_count} tiles")
        print(f"Tile IDs: {base_tile_id} - {base_tile_id + tiles_generated_count - 1}")
        print(f"Output directory: {output_base_dir}")
        print(f"{'='*60}")

    except RuntimeError as e_render:
        print(f"ERROR: Blender rendering failed. Ensure '{CAMERA_NAME}' is set up correctly.")
        print(f"Blender error: {e_render}")
        traceback.print_exc()
    except Exception as e_general:
        print(f"An unexpected error occurred: {e_general}")
        traceback.print_exc()
    finally:
        if temp_dir and os.path.exists(temp_dir):
            try:
                shutil.rmtree(temp_dir)
                print(f"Cleaned up temporary directory: {temp_dir}")
            except Exception as e_clean:
                print(f"Error cleaning up temp directory {temp_dir}: {e_clean}")

# === EXECUTION ===
if __name__ == "__main__":
    try:
        from PIL import Image
    except ImportError:
        print("CRITICAL ERROR: Pillow (PIL) library is not installed.")
        print("Please install Pillow in Blender's Python environment.")
        raise

    # Prompt user for tile name key
    print("\n" + "="*60)
    print("Ground Tile Generator 2.0")
    print("="*60)
    print("\nThis script will:")
    print("1. Render the current Blender scene")
    print("2. Slice it into a grid of tiles")
    print("3. Save to Art/Source/Terrain/ with MANIFEST.json integration")
    print("\nPlease enter the tile name key from MANIFEST.json")
    print("Example: Grass_01, Dirt_01, Cobblestone_01, etc.")
    print()

    # For Blender scripting, we need to get input differently
    # This will need to be set manually or via command line
    # For now, set a default or ask user to edit this line:
    TILE_NAME_KEY = "Grass_Meadow_01"  # !!! USER: Change this to your tile name key !!!

    print(f"Using tile key: {TILE_NAME_KEY}")
    print("(To change, edit the TILE_NAME_KEY variable in the script)")
    print()

    generate_tiles_from_visible_scene(TILE_NAME_KEY)
