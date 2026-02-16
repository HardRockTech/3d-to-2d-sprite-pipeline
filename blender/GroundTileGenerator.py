import bpy
import os
from PIL import Image, TiffImagePlugin, ImageOps
import tempfile
import shutil
import traceback

# --- CONFIGURATION ---
# !!! USER: Update these paths and settings !!!
OUTPUT_TIFF_DIR = r"E:\Arena\Art\Ground Tiles\Meadow"  # Base output directory for tilesets
OUTPUT_TILESET_NAME = "VisibleSceneTiles"  # Name for the subfolder and tile prefix for this capture
RENDER_RESOLUTION_X = 96  # Resolution of the *overall* captured image (width)
RENDER_RESOLUTION_Y = 96  # Resolution of the *overall* captured image (height)
TILE_GRID_ROWS = 3         # How many rows to slice the captured image into
TILE_GRID_COLS = 3         # How many columns to slice the captured image into
PIXELATION_FACTOR = 2      # e.g., 2 means 2x2 pixel blocks for pixelation. 1 for no pixelation.
CAMERA_NAME = "TopDownCamera"    # Name of the camera to use for capturing the scene
LIGHT_NAME = "TileSunLight"      # Name of the sun light to use/create for consistent lighting
# --- END CONFIGURATION ---

# --- HELPER FUNCTIONS ---

def clear_script_elements():
    """
    Optional: Removes specific camera and light possibly created by previous script runs
    to avoid duplication. Does not clear other user-created scene elements.
    Call this manually at the start of generate_tiles_from_visible_scene if needed.
    """
    if bpy.ops.object.mode_set.poll():
        bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')

    cam_obj = bpy.data.objects.get(CAMERA_NAME)
    if cam_obj and cam_obj.type == 'CAMERA':
        bpy.data.objects.remove(cam_obj, do_unlink=True)
        print(f"Removed previous script camera: {CAMERA_NAME}")

    light_obj = bpy.data.objects.get(LIGHT_NAME)
    if light_obj and light_obj.type == 'LIGHT':
        bpy.data.objects.remove(light_obj, do_unlink=True)
        print(f"Removed previous script light: {LIGHT_NAME}")

    # Clean up unused images that might be lingering
    for image in list(bpy.data.images):
        if image.users == 0:
            bpy.data.images.remove(image)
    print("Script elements cleanup check complete.")


def setup_blender_scene_for_capture():
    """
    Sets up the Blender scene with a specific camera and lighting for capturing
    the currently visible scene. It reuses or creates a camera and light.
    The user is expected to position the CAMERA_NAME camera appropriately in Blender
    before running the script to frame the desired shot.
    """
    # Camera setup
    camera = bpy.data.objects.get(CAMERA_NAME)
    if not camera or camera.type != 'CAMERA':
        if camera: # Exists but is not a camera, remove to avoid conflict
            print(f"Object '{CAMERA_NAME}' exists but is not a camera. Removing it.")
            bpy.data.objects.remove(camera, do_unlink=True)
        print(f"Camera '{CAMERA_NAME}' not found or invalid. Creating a new one at (0,0,10).")
        bpy.ops.object.camera_add(location=(0, 0, 10)) # Default position
        camera = bpy.context.active_object
        camera.name = CAMERA_NAME
    else:
        print(f"Using existing camera: {camera.name}")

    camera.data.type = 'ORTHO'
    # User should adjust ortho_scale and camera position/rotation in Blender UI
    # For example: camera.data.ortho_scale = 10
    # camera.rotation_euler = (0, 0, 0) # Pointing straight down
    bpy.context.scene.camera = camera
    print(f"Camera '{camera.name}' set to ORTHO and assigned as scene camera.")
    print("IMPORTANT: Please ensure the camera is positioned and scaled correctly in Blender to frame your desired shot.")

    # Light setup
    sun_light = bpy.data.objects.get(LIGHT_NAME)
    if not sun_light or sun_light.type != 'LIGHT':
        if sun_light: # Exists but is not a light
            print(f"Object '{LIGHT_NAME}' exists but is not a light. Removing it.")
            bpy.data.objects.remove(sun_light, do_unlink=True)
        print(f"Light '{LIGHT_NAME}' not found or invalid. Creating a new SUN light.")
        bpy.ops.object.light_add(type='SUN', location=(2, 2, 5)) # Default position
        sun_light = bpy.context.active_object
        sun_light.name = LIGHT_NAME
    else:
        print(f"Using existing light: {sun_light.name}")

    sun_light.data.energy = 12.5 # Adjust for desired brightness
    # sun_light.rotation_euler = (0.5, -0.5, 0) # Angled light for some definition
    print(f"Light '{sun_light.name}' configured.")

    # Render settings
    scene = bpy.context.scene
    # scene.render.engine = 'CYCLES' # Default to Cycles
    scene.render.engine = 'BLENDER_EEVEE_NEXT' # Or 'CYCLES'. Use 'BLENDER_EEVEE_NEXT' as per your Blender version's valid enums

    if scene.render.engine == 'CYCLES':
        scene.cycles.device = 'GPU'  # Use 'CPU' if GPU is unavailable/problematic
        scene.cycles.samples = 64    # Adjust for quality vs. speed for the composite shot
    elif scene.render.engine == 'BLENDER_EEVEE_NEXT':
        # For Eevee Next, device selection is often automatic or handled elsewhere.
        # If you have specific GPU/CPU preferences for Eevee Next, you might need to set them globally in Blender's preferences.
        scene.eevee.taa_render_samples = 64 # Eevee Next typically uses TAA samples
        # scene.eevee.taa_samples = 64 # Older Eevee, taa_render_samples is for newer versions.
    # Add other engine configurations if needed, e.g., for BLENDER_WORKBENCH

    scene.render.resolution_x = RENDER_RESOLUTION_X
    scene.render.resolution_y = RENDER_RESOLUTION_Y
    scene.render.film_transparent = True  # Crucial for tiles with alpha
    scene.render.image_settings.file_format = 'PNG' # Intermediate format for the composite image
    scene.render.image_settings.color_mode = 'RGBA'
    print("Render settings configured for scene capture.")


def pixelate_image_internal(pil_image, pixel_size):
    """Pixelates a PIL Image object."""
    if not isinstance(pil_image, Image.Image):
        raise ValueError("Input must be a PIL Image object.")
    if pixel_size <= 1:
        return pil_image
    
    original_width, original_height = pil_image.size
    
    # Resize down to pixelated size
    small_width = max(1, original_width // pixel_size)
    small_height = max(1, original_height // pixel_size)
    
    small_image = pil_image.resize((small_width, small_height), resample=Image.NEAREST)
    
    # Resize back up to original size using nearest neighbor to maintain pixelated look
    pixelated_image = small_image.resize((original_width, original_height), resample=Image.NEAREST)
    
    return pixelated_image

def save_tile_as_tiff(tile_image, output_tiff_path, current_pixel_factor):
    """Pixelates a PIL Image object (tile) and saves it as a TIFF file."""
    try:
        if not isinstance(tile_image, Image.Image):
             raise ValueError("tile_image must be a PIL Image object for save_tile_as_tiff.")

        pixelated_tile = pixelate_image_internal(tile_image, current_pixel_factor)
        
        os.makedirs(os.path.dirname(output_tiff_path), exist_ok=True)
        
        # Ensure image is RGBA before saving to TIFF, especially if it might have an alpha channel
        if pixelated_tile.mode != 'RGBA':
            pixelated_tile = pixelated_tile.convert('RGBA')
            
        pixelated_tile.save(output_tiff_path, format='TIFF', compression='tiff_lzw')
        print(f"Saved pixelated TIFF tile: {output_tiff_path}")
    except Exception as e:
        print(f"Error saving tile to TIFF {output_tiff_path}: {e}")
        traceback.print_exc()

# --- MAIN GENERATION LOGIC ---
def generate_tiles_from_visible_scene():
    """
    Captures the current view of the configured camera, then slices this capture
    into a grid of tiles, pixelates them, and saves them as TIFFs.
    """
    # Optional: Call clear_script_elements() if you want to remove and recreate
    # the script's camera and light each time.
    # clear_script_elements()

    # Sanitize OUTPUT_TILESET_NAME for use as a directory name
    safe_tileset_name = "".join(c for c in OUTPUT_TILESET_NAME if c.isalnum() or c in (' ', '_', '-')).strip()
    if not safe_tileset_name:
        safe_tileset_name = "DefaultTileset"
        print(f"Warning: OUTPUT_TILESET_NAME was empty or invalid, using '{safe_tileset_name}'.")
        
    output_subdirectory = os.path.join(OUTPUT_TIFF_DIR, safe_tileset_name)
    if not os.path.isdir(output_subdirectory):
        try:
            os.makedirs(output_subdirectory, exist_ok=True)
            print(f"Created output subdirectory: {output_subdirectory}")
        except OSError as e:
            print(f"ERROR: Could not create output subdirectory {output_subdirectory}: {e}")
            return

    setup_blender_scene_for_capture()

    temp_dir = None # Initialize to ensure it's defined for finally block
    try:
        temp_dir = tempfile.mkdtemp(prefix="blender_capture_")
        composite_render_path_png = os.path.join(temp_dir, f"{safe_tileset_name}_composite_render.png")
        bpy.context.scene.render.filepath = composite_render_path_png

        print(f"\nAttempting to render current scene view from camera '{CAMERA_NAME}' to: {composite_render_path_png}")
        bpy.ops.render.render(write_still=True)
        print(f"Scene rendered to temporary PNG: {composite_render_path_png}")

        if not os.path.exists(composite_render_path_png):
            print(f"ERROR: Composite render PNG not found at {composite_render_path_png}. Aborting.")
            return

        tiles_generated_count = 0
        with Image.open(composite_render_path_png) as composite_img:
            print(f"Opened composite image: {composite_render_path_png} (Mode: {composite_img.mode}, Size: {composite_img.size})")
            
            # Ensure image is RGBA for consistent processing, especially if film_transparent is True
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
                print("This can happen if RENDER_RESOLUTION is too small for the TILE_GRID settings.")
                print("Please increase RENDER_RESOLUTION_X/Y or decrease TILE_GRID_ROWS/COLS.")
                return

            print(f"Slicing into {TILE_GRID_ROWS}x{TILE_GRID_COLS} grid. Each base tile approx: {tile_width}x{tile_height} pixels.")

            for r in range(TILE_GRID_ROWS):
                for c in range(TILE_GRID_COLS):
                    left = c * tile_width
                    top = r * tile_height
                    # For the last column/row, take all remaining pixels to avoid small gaps due to // division
                    right = (c + 1) * tile_width if c < TILE_GRID_COLS - 1 else img_width
                    bottom = (r + 1) * tile_height if r < TILE_GRID_ROWS - 1 else img_height
                    
                    tile_box = (left, top, right, bottom)
                    individual_tile_img = composite_img.crop(tile_box)
                    
                    if individual_tile_img.width == 0 or individual_tile_img.height == 0:
                        print(f"Warning: Cropped tile at R{r}, C{c} has zero dimension, skipping.")
                        continue

                    tile_filename = f"{safe_tileset_name}_Tile_R{r:02d}_C{c:02d}.tiff"
                    output_tile_path = os.path.join(output_subdirectory, tile_filename)
                    
                    save_tile_as_tiff(individual_tile_img, output_tile_path, PIXELATION_FACTOR)
                    tiles_generated_count += 1
        
        print(f"\n--- Tile Generation from Visible Scene Complete ---")
        print(f"Generated {tiles_generated_count} tiles.")
        print(f"Output TIFFs are in: {output_subdirectory}")

    except RuntimeError as e_render:
        print(f"ERROR: Blender rendering failed. Ensure '{CAMERA_NAME}' is set up, visible, and can see your scene.")
        print(f"Blender error: {e_render}")
        traceback.print_exc()
    except Exception as e_general:
        print(f"An unexpected error occurred during tile generation: {e_general}")
        traceback.print_exc()
    finally:
        if temp_dir and os.path.exists(temp_dir):
            try:
                shutil.rmtree(temp_dir)
                print(f"Cleaned up temporary directory: {temp_dir}")
            except Exception as e_clean:
                print(f"Error cleaning up temp directory {temp_dir}: {e_clean}")
        
        # Optional: Clean up unused images from Blender's data to free memory
        # for image_data in list(bpy.data.images):
        #     if image_data.users == 0:
        #         bpy.data.images.remove(image_data)

# --- EXECUTION ---
if __name__ == "__main__":
    try:
        # This check remains important for users running this script in environments
        # where Pillow might not be standard (like a fresh Blender Python installation).
        from PIL import Image, TiffImagePlugin, ImageOps
    except ImportError:
        print("CRITICAL ERROR: Pillow (PIL) library is not installed or not found in Blender's Python environment.")
        print("This script requires Pillow to process images.")
        print("Please install it. If using Blender's bundled Python, you might need to:")
        print("1. Open a terminal or command prompt.")
        print("2. Navigate to Blender's Python binary directory. Example (Windows, adjust path and version):")
        print(r"   cd C:\Program Files\Blender Foundation\Blender <YourVersion>\<YourVersion>\python\bin")
        print("3. Run: python.exe -m pip install Pillow")
        print("   (You might need to use 'pip3' or run the terminal as administrator).")
        print("Script will now exit.")
        bpy.ops.wm.quit_blender() # Exit Blender if Pillow is not found

    generate_tiles_from_visible_scene() 