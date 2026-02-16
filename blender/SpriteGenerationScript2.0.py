import bpy
import math
import os
import numpy as np
from PIL import Image
from datetime import datetime
import shutil
import tempfile
from PIL import TiffImagePlugin
import PIL.ImageOps
import traceback
import json # Added import

# === CONFIG ===
# Get paths relative to the blend file for robustness within Blender
if not bpy.data.filepath:
    raise RuntimeError("Please save the blend file before running the script.")

blend_file_path = bpy.data.filepath
blend_dir = os.path.dirname(blend_file_path) # Should be <...>/Character/Blends
character_dir = os.path.dirname(blend_dir)   # Should be <...>/Character
project_root = os.path.dirname(character_dir) # Should be <...>/Arena

# Use forward slashes for better cross-platform compatibility
base_output_dir = os.path.join(character_dir, "sprites") # <...>/Character/sprites
fiddler_reference_file = os.path.join(project_root, "Fiddler", "UoFiddler", "bin", "Debug", "AnimationOutput", "Mob 400.tiff")  # Updated reference file path from UO Fiddler

# === ADDED: Define TileData Graphic IDs for naked parts that need grayscaling ===
naked_set_graphic_ids_for_grayscale = [5907, 5908, 5909, 5910, 5911, 5912]
# === END ADDED ===

print(f"Blend file directory: {blend_dir}")
print(f"Character directory: {character_dir}")
print(f"Calculated project root: {project_root}")
print(f"Calculated base output directory: {base_output_dir}")
print(f"Calculated fiddler reference file path: {fiddler_reference_file}")

# Ensure the sprites directory exists
if not os.path.exists(base_output_dir):
    print(f"Attempting to create base output directory: {base_output_dir}")
    os.makedirs(base_output_dir)

character_name = "Armature"
animation_name = "02 Run_01"  # Name of the animation being exported
num_frames = 10  # Number of frames to output
ortho_scale = 8.0  # Increased to ensure full character visibility in all directions
initial_resolution = 512  # Increased resolution for better quality
gif_duration = 100  # Duration of each frame in milliseconds
uo_transparency_color = (0, 0, 0)  # UO client treats black as transparent

# Body IDs for different parts
body_ids_complete = '400' # For the full character render

# Renamed: This dictionary now defines the ANIMATION ID used for pathing/anim.mul
animation_ids_by_variation_and_group = {
    '00': {  # Naked set - Animation IDs
        'Head': '404',
        'Chest': '405',
        'Gloves': '407',
        'Legs': '408',
        'Boots': '409'
    },
    '01': {  # Leather set
        'Head': '560',
        'Chest': '542',
        'Shoulders': '544',
        'Gloves': '545',
        'Legs': '543',
        'Boots': '477'
    },
    '02': {  # Plate set
        'Head': '563',
        'Chest': '527',
        'Shoulders': '528',
        'Gloves': '530',
        'Legs': '529',
        'Boots': '480'
    }
}

# === NEW MAPPING: Animation ID -> TileData Graphic ID ===
# This dictionary maps the Animation ID (used for folder paths)
# to the TileData Graphic ID (used for tiledata.mul entries).
animation_id_to_tiledata_id_map = {
    # Naked Set (Animation ID -> List of TileData Graphic IDs)
    '404': [5907],
    '405': [5908],
    '406': [5909],
    '407': [5910],
    '408': [5911],
    '409': [5912],

    # Leather Set (Animation ID -> List of TileData Graphic IDs)
    '560': [7609, 7610],
    '542': [5068, 5075],
    '544': [5061, 5069],
    '545': [5062, 5070],
    '543': [5067, 5074],
    '477': [5899, 5900],

    # Plate Set (Animation ID -> List of TileData Graphic IDs)
    '563': [5138, 5145],
    '527': [5141, 5142],
    '528': [5136, 5143],
    '530': [5140, 5144],
    '529': [5137, 5146],
    '480': [5903, 5904]

    # Add mappings for any other animation IDs you might use
}
# === END OF NEW MAPPING ===

# Direction number mapping
direction_to_number = {
    'S': '0',
    'SW': '1',
    'W': '2',
    'NW': '3',
    'N': '4'
}

# === NEW MAPPINGS FOR TILE RDATA ===
# Mapping from variation ID to a descriptive material name
variation_to_material_name = {
    '00': "Naked",      # For the naked set (Body IDs 404-409)
    '01': "Leather",    # For the leather set
    '02': "Plate"       # For the plate set
    # Add more variations as your project expands (e.g., '03': "Ringmail")
}

# Mapping from piece group name to UO Layer ID
group_to_uo_layer = {
    'Head': 6,        # Layer 6: Helm/Hat
    'Chest': 5,       # Layer 5: Shirt (can also be 13:InnerTorso, 16:MiddleTorso, 20:OuterTorso depending on item)
    'Shoulders': 18,       # Layer 18: Arms
    'Gloves': 7,      # Layer 7: Gloves
    'Legs': 4,        # Layer 4: Pants (can also be 21:OuterLegs, 22:InnerLegs)
    'Boots': 3,       # Layer 3: Shoes
    'Hair': 11,       # Layer 11: Hair (if you render hair separately with body IDs)
    'FacialHair': 15, # Layer 15: FacialHair (if you render facial hair separately with body IDs)
    'Back': 19        # Layer 19: Cloak (if 'Back' group represents cloaks)
}

# Standard flags for these body/equipment parts in TileData
default_tiledata_flags = ["Wearable", "Animation"]
# === END NEW MAPPINGS ===

# Define piece groups to render together
piece_groups = {
    'Shoulders': ['Chr_ShoulderAttach'],
    'Chest': ['Chr_Torso', 'Chr_ArmUpper', 'Chr_ArmLower', 'Chr_ElbowAttach'],
    'Legs': ['Chr_Hips', 'Chr_KneeAttach'],
    'Boots': ['Chr_Leg'],
    'Gloves': ['Chr_Hand'],
    'Head': ['Chr_Head'],
    'Eyebrows': ['Chr_Eyebrow'],
    'Hair': ['Chr_Hair'],
    'FacialHair': ['Chr_FacialHair'],
    'Back': ['Chr_Back']
}

# === Helper Functions ===
def safe_object_operation(func):
    """Decorator to safely handle object operations"""
    def wrapper(*args, **kwargs):
        try:
            return func(*args, **kwargs)
        except Exception as e:
            print(f"Warning: Operation failed: {str(e)}")
            return None
    return wrapper

@safe_object_operation
def get_modular_pieces():
    """Get all objects that start with 'Chr_' and organize them by group and variation"""
    pieces = {}
    variations = {}  # Track available variations for each group
    try:
        # First pass: collect all pieces and their variations
        for obj in bpy.data.objects:
            if obj.name.startswith('Chr_'):
                # Find which group this piece belongs to
                for group_name, prefixes in piece_groups.items():
                    # Check if object name contains any of the group's prefixes
                    if any(prefix in obj.name for prefix in prefixes):
                        # Extract variation number (e.g., "_00", "_01", etc.)
                        variation = obj.name.split('_')[-1]
                        if not variation.isdigit():
                            continue
                            
                        # Skip _00 variations for individual group renders since they're in complete
                        # Removed: if variation == "00":
                        # Removed:     continue
                            
                        if group_name not in variations:
                            variations[group_name] = set()
                        variations[group_name].add(variation)
                        
                        if group_name not in pieces:
                            pieces[group_name] = {}
                        if variation not in pieces[group_name]:
                            pieces[group_name][variation] = []
                        pieces[group_name][variation].append(obj)
                        break
        
        # Sort variations numerically
        for group_name in variations:
            variations[group_name] = sorted(variations[group_name], key=lambda x: int(x))
        
        return pieces
    except Exception as e:
        print(f"Error in get_modular_pieces: {str(e)}")
        return {}

@safe_object_operation
def show_mask_pieces(exclude_groups=None):
    """Show all mask pieces except those in exclude_groups"""
    try:
        for obj in bpy.data.objects:
            if obj.name.endswith('.Mask'):
                # Check if this mask piece should be excluded
                should_exclude = False
                if exclude_groups:
                    for group_name in exclude_groups:
                        # Get the prefixes for this group
                        group_prefixes = piece_groups.get(group_name, [])
                        # Check if this mask piece's name contains any of the group's prefixes
                        if any(prefix in obj.name for prefix in group_prefixes):
                            should_exclude = True
                            break
                
                if not should_exclude:
                    obj.hide_render = False
                    obj.hide_viewport = False
                    obj.update_tag()
                    print(f"Showing mask piece: {obj.name}")
                else:
                    print(f"Hiding mask piece: {obj.name} (belongs to excluded group)")
        
        bpy.context.view_layer.update()
    except Exception as e:
        print(f"Error in show_mask_pieces: {str(e)}")

@safe_object_operation
def hide_mask_pieces():
    """Hide all mask pieces"""
    try:
        for obj in bpy.data.objects:
            if obj.name.endswith('.Mask'):
                obj.hide_render = True
                obj.hide_viewport = True
                obj.update_tag()
        
        bpy.context.view_layer.update()
    except Exception as e:
        print(f"Error in hide_mask_pieces: {str(e)}")

@safe_object_operation
def hide_all_pieces():
    """Hide all modular pieces and masks"""
    try:
        # First, force-disable any previous visibility states
        for obj in bpy.data.objects:
            if obj.name.startswith('Chr_'):
                obj.hide_render = True
                obj.hide_viewport = True
                # Force update the visibility state
                obj.update_tag()
        
        # Hide all mask pieces
        hide_mask_pieces()
        
        # Force update the view layer to ensure changes take effect
        bpy.context.view_layer.update()
    except Exception as e:
        print(f"Error in hide_all_pieces: {str(e)}")

@safe_object_operation
def show_pieces_for_variation(group_name, pieces, variation):
    """Show only the specified group's pieces for a specific variation number"""
    try:
        # First ensure everything is hidden
        hide_all_pieces()
        
        # Then show only the pieces for this group and variation
        if variation in pieces:
            for piece in pieces[variation]:
                if piece and piece.name in bpy.data.objects:
                    piece.hide_render = False
                    piece.hide_viewport = False
                    # Force update the visibility state
                    piece.update_tag()
                    print(f"Showing piece: {piece.name}")
        
        # Show mask pieces, excluding only the current group
        show_mask_pieces(exclude_groups=[group_name])
        
        # Force update the view layer to ensure changes take effect
        bpy.context.view_layer.update()
        
        # Verify only the correct pieces are visible
        visible_count = 0
        for obj in bpy.data.objects:
            if obj.name.startswith('Chr_'):
                should_be_visible = False
                if variation in pieces:
                    should_be_visible = obj in pieces[variation]
                
                is_visible = not obj.hide_render and not obj.hide_viewport
                if should_be_visible != is_visible:
                    if should_be_visible:
                        print(f"Warning: {obj.name} should be visible but is hidden")
                    else:
                        print(f"Warning: {obj.name} should be hidden but is visible")
                elif is_visible:
                    visible_count += 1
        
        print(f"Total pieces visible for {group_name} variation {variation}: {visible_count}")
    except Exception as e:
        print(f"Error in show_pieces_for_variation: {str(e)}")

@safe_object_operation
def show_base_pieces():
    """Show all _00 variations of each piece for complete character"""
    try:
        # First ensure everything is hidden
        hide_all_pieces()
        
        # Show every piece that ends with _00, not just those in our groups
        for obj in bpy.data.objects:
            if obj.name.startswith('Chr_') and obj.name.endswith('_00'):
                obj.hide_render = False
                obj.hide_viewport = False
                # Force update the visibility state
                obj.update_tag()
                print(f"Showing base piece: {obj.name}")
        
        # Force update the view layer to ensure changes take effect
        bpy.context.view_layer.update()
        
        # Verify all _00 pieces are visible
        visible_count = 0
        for obj in bpy.data.objects:
            if obj.name.startswith('Chr_') and obj.name.endswith('_00'):
                if not obj.hide_render and not obj.hide_viewport:
                    visible_count += 1
                else:
                    print(f"Warning: _00 piece {obj.name} is not visible")
        print(f"Total _00 pieces visible: {visible_count}")
        
    except Exception as e:
        print(f"Error in show_base_pieces: {str(e)}")

def verify_scene_state():
    """Verify that the scene is in a valid state for rendering"""
    try:
        # Verify character exists
        if character_name not in bpy.data.objects:
            raise ValueError(f"Character '{character_name}' not found in the scene")
        
        # Verify camera exists
        if 'Camera' not in bpy.data.objects:
            raise ValueError("Camera not found in the scene")
        
        # Verify scene settings
        scene = bpy.context.scene
        if not scene.render.engine == 'CYCLES':
            raise ValueError("Scene must use Cycles render engine")
        
        return True
    except Exception as e:
        print(f"Scene state verification failed: {str(e)}")
        return False

def cleanup_scene():
    """Clean up scene state"""
    try:
        # Reset object visibility
        for obj in bpy.data.objects:
            if obj.name.startswith('Chr_'):
                obj.hide_render = False
                obj.hide_viewport = False
        
        # Reset scene settings
        scene = bpy.context.scene
        scene.frame_set(0)
        bpy.context.view_layer.update()
    except Exception as e:
        print(f"Warning: Cleanup failed: {str(e)}")

def get_content_bounds(image):
    """Find the bounds of non-transparent content in an RGBA image"""
    # Convert image to numpy array
    img_array = np.array(image)
    
    # Find all non-transparent pixels (alpha > 0)
    alpha = img_array[:, :, 3] > 0
    
    # Find the bounds of non-transparent content
    rows = np.any(alpha, axis=1)
    cols = np.any(alpha, axis=0)
    
    if not np.any(rows) or not np.any(cols):
        return None  # Image is completely transparent
        
    top, bottom = np.where(rows)[0][[0, -1]]
    left, right = np.where(cols)[0][[0, -1]]
    
    return left, top, right + 1, bottom + 1

def get_standard_size(width, height):
    """Get the exact size needed for the content"""
    return width, height

def center_sprite_on_canvas(image, canvas_size):
    """Create a canvas exactly matching the sprite dimensions"""
    # Create a new image with the exact dimensions of the sprite
    new_img = Image.new('RGBA', (image.width, image.height), (0, 0, 0, 0))
    
    # Paste the sprite at (0,0)
    new_img.paste(image, (0, 0))
    return new_img

def get_animation_length():
    """Get the actual length of the animation in frames by finding the last keyframe before loop"""
    if character_name not in bpy.data.objects:
        raise ValueError(f"Character '{character_name}' not found in the scene.")
    
    character = bpy.data.objects[character_name]
    if not character.animation_data or not character.animation_data.action:
        raise ValueError(f"No animation found for character '{character_name}'.")
    
    action = character.animation_data.action
    
    # Find the actual last keyframe by checking all F-curves
    last_frame = 0
    for fcurve in action.fcurves:
        if fcurve.keyframe_points:  # Only check curves that have keyframes
            # Get the frame number of the last keyframe in this curve
            for kf in fcurve.keyframe_points:
                frame_num = kf.co[0]
                # Skip the last frame if it's the same as frame 0 (loop point)
                if frame_num > 0:
                    value_at_frame = fcurve.evaluate(frame_num)
                    value_at_start = fcurve.evaluate(0)
                    # If this frame is different from the start frame, consider it
                    if abs(value_at_frame - value_at_start) > 0.0001:  # Small threshold for floating point comparison
                        last_frame = max(last_frame, frame_num)
    
    # Round to nearest integer frame and subtract 1 to avoid the loop point
    frame_end = int(round(last_frame)) - 1
    frame_start = 0  # Animation typically starts at frame 0
    
    print(f"Detected actual animation range: {frame_start} to {frame_end} (total {frame_end + 1} frames)")
    return frame_start, frame_end

def get_frame_indices(frame_start, frame_end, num_frames):
    """Get evenly distributed frame indices across the animation range"""
    # Handle case where only one frame is requested
    if num_frames == 1:
        return [frame_start]

    anim_length = frame_end - frame_start
    
    if anim_length < 1:
        raise ValueError(f"Animation is too short: only {anim_length + 1} frames")
    
    if anim_length < num_frames:
        print(f"Warning: Animation length ({anim_length + 1}) is shorter than requested frames ({num_frames})")
        # If animation is shorter than desired frames, repeat some frames
        indices = list(range(frame_start, frame_end + 1))
        while len(indices) < num_frames:
            indices.extend(indices[:num_frames - len(indices)])
        return indices[:num_frames]
    
    # Calculate step size to get exactly num_frames
    step = anim_length / (num_frames - 1)
    
    # Generate indices with floating-point precision, then round to nearest frame
    indices = []
    for i in range(num_frames):
        # For the last frame, use frame_end instead of the calculated value
        if i == num_frames - 1:
            frame = frame_end
        else:
            frame = int(round(frame_start + i * step))
        indices.append(frame)
    
    # Verify we have unique frames
    if len(set(indices)) < num_frames:
        print("Warning: Adjusting frames to ensure uniqueness")
        # Try to fix duplicates by adjusting frames
        seen = set()
        for i in range(len(indices)):
            if i == 0:  # Keep first frame at start
                seen.add(indices[i])
                continue
            if i == len(indices) - 1:  # Keep last frame at end
                if indices[i] in seen:
                    # Find the last unused frame before frame_end
                    while indices[i] in seen and indices[i] > frame_start:
                        indices[i] -= 1
                seen.add(indices[i])
                continue
            
            # For middle frames, try to find unique position
            while indices[i] in seen and indices[i] < frame_end:
                indices[i] += 1
            seen.add(indices[i])
    
    indices.sort()  # Keep frames in order
    print(f"Selected frames: {indices}")
    return indices

def analyze_uo_tiff(filepath):
    """Analyze a UO Fiddler exported TIFF file to understand its format"""
    with Image.open(filepath) as img:
        print("\nAnalyzing UO TIFF file:")
        print(f"Format: {img.format}")
        print(f"Mode: {img.mode}")
        print(f"Size: {img.size}")
        print(f"Info: {img.info}")
        print(f"Bands: {img.getbands()}")
        print(f"Palette: {img.palette}")
        
        # Save sample of the image data
        data = np.array(img)
        print(f"Data shape: {data.shape}")
        print(f"Data type: {data.dtype}")
        print(f"Unique values in first few pixels: {np.unique(data[:10,:10])}")
        
        # Try to get TIFF-specific tags
        if hasattr(img, 'tag'):
            print("\nTIFF Tags:")
            for tag, value in img.tag.items():
                print(f"Tag {tag}: {value}")
        
        # If it's a palette image, analyze the palette
        if img.palette:
            print("\nPalette Analysis:")
            pal = img.getpalette()
            if pal:
                pal = np.array(pal).reshape(-1, 3)
                print(f"Palette shape: {pal.shape}")
                print(f"First few palette entries: {pal[:5]}")
                print(f"Unique palette colors: {len(np.unique(pal, axis=0))}")
        
        return img.mode, img.info

def setup_mask_materials():
    """Set up materials for mask objects to ensure true black (0,0,0) output"""
    try:
        # Create a pure black emission material if it doesn't exist
        mask_mat_name = "Pure_Black_Mask"
        if mask_mat_name not in bpy.data.materials:
            mask_material = bpy.data.materials.new(name=mask_mat_name)
            mask_material.use_nodes = True
            nodes = mask_material.node_tree.nodes
            
            # Clear default nodes
            nodes.clear()
            
            # Create emission node for pure black
            emission = nodes.new('ShaderNodeEmission')
            emission.inputs[0].default_value = (0, 0, 0, 1)  # Pure black
            emission.inputs[1].default_value = 1  # Full strength
            
            # Create material output node
            material_output = nodes.new('ShaderNodeOutputMaterial')
            
            # Link nodes
            links = mask_material.node_tree.links
            links.new(emission.outputs[0], material_output.inputs[0])
            
            # Set material settings
            mask_material.use_backface_culling = True
            mask_material.shadow_method = 'NONE'
            
        # Apply material to all mask objects
        for obj in bpy.data.objects:
            if obj.name.endswith('.Mask'):
                if obj.data and obj.data.materials:
                    # Clear existing materials
                    obj.data.materials.clear()
                    # Add pure black material
                    obj.data.materials.append(bpy.data.materials[mask_mat_name])
                    
                # Set object properties for masks (updated for newer Blender API)
                obj.visible_shadow = False
                obj.visible_diffuse = False
                obj.visible_glossy = False
                obj.visible_transmission = False
                obj.visible_volume_scatter = False
                
    except Exception as e:
        print(f"Error setting up mask materials: {str(e)}")

def setup_render_settings():
    """Configure render settings to optimize GPU memory usage and prevent crashes"""
    scene = bpy.context.scene
    
    # Use GPU rendering
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'GPU'
    
    # Configure Cycles settings for precise color values
    scene.cycles.samples = 32  # Reduced samples since we don't need complex lighting
    scene.cycles.use_denoising = False  # Disable denoising to preserve exact color values
    scene.cycles.max_bounces = 1  # Minimize light bounces
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.transmission_bounces = 1
    scene.cycles.volume_bounces = 0
    scene.cycles.transparent_max_bounces = 1
    
    # Optimize memory usage
    scene.render.use_persistent_data = False
    scene.render.use_single_layer = True
    
    # Set viewport and render settings
    scene.render.resolution_x = initial_resolution
    scene.render.resolution_y = initial_resolution
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.image_settings.color_depth = '8'
    
    # Configure world settings
    scene.world.use_nodes = False
    scene.world.color = (0, 0, 0)  # Pure black world background
    
    # Force garbage collection
    import gc
    gc.collect()

def pixelate_image_internal(img, pixel_size):
    """Pixelates a PIL Image object."""
    if pixel_size <= 1:
        return img # No pixelation needed
    # Resize down
    small = img.resize(
        (max(1, img.width // pixel_size), max(1, img.height // pixel_size)),
        resample=Image.NEAREST
    )
    # Resize back up
    result = small.resize(img.size, Image.NEAREST)
    return result

def convert_to_uo_tiff(image, body_id):
    """Convert image to match UO Fiddler TIFF format while maintaining canvas size and transparency.
    Only applies grayscale conversion if body_id matches the 'complete' body ID.
    """
    # First analyze a reference file
    ref_mode, ref_info = analyze_uo_tiff(fiddler_reference_file)
    
    # Create a new image with the same size as the input
    output = Image.new('RGBA', image.size, (0, 0, 0, 0))
    
    # Get the image data as numpy array
    img_array = np.array(image)
    
    # Create mask for non-transparent pixels (alpha > 0)
    alpha = img_array[:, :, 3] > 0
    
    # Create mask for black pixels with some tolerance
    black_tolerance = 5  # Allow slight variation from pure black
    is_black = ((img_array[:, :, 0] <= black_tolerance) & 
                (img_array[:, :, 1] <= black_tolerance) & 
                (img_array[:, :, 2] <= black_tolerance))
    
    # Combine masks: pixel must be non-transparent AND not black
    mask = alpha & ~is_black
    
    # Create output array with the correct dimensions
    output_array = np.zeros((image.height, image.width, 4), dtype=np.uint8)
    
    # For pixels that should be visible:
    # - Use the grayscale value for all RGB channels
    # - Set alpha to 255 (fully opaque)
    visible_pixels = np.where(mask)
    if len(visible_pixels[0]) > 0:
        # Check if this is a naked character sprite (body ID 400 or in the naked set list)
        is_complete_body = str(body_id) == body_ids_complete
        is_naked_part = body_id in naked_set_graphic_ids_for_grayscale
        
        # === NEW: Increase brightness of dark pixels for naked character sprites ===
        if is_complete_body or is_naked_part:
            # Get RGB values for visible pixels
            rgb_values = img_array[visible_pixels[0], visible_pixels[1], 0:3].copy()
            
            # Calculate luminance for each visible pixel
            luminance = 0.299 * rgb_values[:, 0] + 0.587 * rgb_values[:, 1] + 0.114 * rgb_values[:, 2]
            
            # Identify dark pixels (luminance < 50)
            dark_pixels_mask = luminance < 50
            
            # Only process if there are dark pixels
            if np.any(dark_pixels_mask):
                # Minimum luminance we want (raising darker pixels up to this threshold)
                min_luminance = 150
                
                # For each dark pixel
                for i in range(len(dark_pixels_mask)):
                    if dark_pixels_mask[i]:
                        # Calculate how much to increase this pixel's brightness
                        current_lum = luminance[i]
                        # Skip pixels that are already at our threshold
                        if current_lum >= min_luminance:
                            continue
                            
                        # Avoid division by zero
                        if current_lum < 1:
                            current_lum = 1
                        
                        # Scale factor to increase brightness (higher for darker pixels)
                        scale_factor = min_luminance / current_lum
                        
                        # Apply scaling to increase brightness
                        for channel in range(3):  # R, G, B
                            # Scale up RGB values
                            new_value = int(rgb_values[i, channel] * scale_factor)
                            # Clamp to valid range
                            rgb_values[i, channel] = min(255, new_value)
            
            # === NEW: Reduce excessive red in naked character sprites ===
            # Look for pixels where red is too dominant compared to green and blue
            r_channel = rgb_values[:, 0]
            g_channel = rgb_values[:, 1]
            b_channel = rgb_values[:, 2]
            
            # Calculate how much red exceeds the average of green and blue
            avg_gb = (g_channel + b_channel) / 2.0
            red_excess = r_channel - avg_gb
            
            # Get pixel positions for spatial targeting
            y_positions = visible_pixels[0]
            x_positions = visible_pixels[1]
            
            # Calculate height and width of content for relative positioning
            if len(y_positions) > 0 and len(x_positions) > 0:
                min_y, max_y = np.min(y_positions), np.max(y_positions)
                min_x, max_x = np.min(x_positions), np.max(x_positions)
                height = max_y - min_y + 1
                width = max_x - min_x + 1
                
                # Calculate normalized positions (0-1 range)
                norm_y = (y_positions - min_y) / max(1, height - 1)  # bottom = 1, top = 0
                norm_x = (x_positions - min_x) / max(1, width - 1)   # right = 1, left = 0
                
                # Calculate distance from bottom-right corner
                # This will help target the specific area with orange pixels
                bottom_right_distance = np.sqrt((1 - norm_y)**2 + (1 - norm_x)**2)
                
                # MUCH more specific targeting:
                # 1. Very high red compared to green and blue (much stronger threshold)
                # 2. Red must also be relatively high in absolute terms
                # 3. Must be closer to the bottom-right corner
                # 4. Green should be lower than red but higher than blue (typical for orange)
                red_orange_mask = (
                    (red_excess > 50) &                      # Red exceeds G/B average by at least 50
                    (r_channel > 120) &                      # Red is quite bright
                    (bottom_right_distance < 0.4) &          # Closer to bottom-right corner
                    (r_channel > g_channel) &                # Red > Green (typical for orange/brown)
                    (g_channel > b_channel * 1.2)            # Green notably higher than blue
                )
                
                # Reduce red ONLY for these specifically orange pixels
                if np.any(red_orange_mask):
                    num_affected = np.sum(red_orange_mask)
                    print(f"Targeting {num_affected} orange-red pixels near bottom-right for body ID {body_id}")
                    
                    for i in range(len(red_orange_mask)):
                        if red_orange_mask[i]:
                            # More conservative reduction, based on how orange the pixel is
                            # Calculate "orangeness" as (red - blue) / red
                            orangeness = (r_channel[i] - b_channel[i]) / max(1, r_channel[i])
                            
                            # Stronger reduction for more orange pixels - INCREASED REDUCTION FACTOR
                            # Original: reduction_amount = min(orangeness * 60, red_excess[i] * 0.7)
                            reduction_amount = min(orangeness * 90, red_excess[i] * 0.85)
                            
                            # For extremely orange pixels (where red dominates), apply even stronger reduction
                            if orangeness > 0.6 and red_excess[i] > 70:
                                reduction_amount = red_excess[i] * 0.95  # Take away almost all excess red
                            
                            # Apply the reduction
                            rgb_values[i, 0] = max(int(r_channel[i] - reduction_amount), 
                                                  int(g_channel[i] * 1.1))  # Keep red at least 10% above green
            # === END NEW RED REDUCTION ===
            
            # Apply modified RGB values to output
            output_array[visible_pixels[0], visible_pixels[1], 0:3] = rgb_values
        else:
            # For non-naked character sprites, preserve original colors
            output_array[visible_pixels[0], visible_pixels[1], 0:3] = img_array[visible_pixels[0], visible_pixels[1], 0:3]
        # === END NEW ===
            
        # Set alpha to 255 (fully opaque) for all visible pixels
        output_array[visible_pixels[0], visible_pixels[1], 3] = 255  # A
    
    # Convert back to PIL Image
    result = Image.fromarray(output_array, 'RGBA')
    
    # Copy compression and other info from reference
    result.info['compression'] = 'tiff_lzw'
    if 'dpi' in ref_info:
        result.info['dpi'] = ref_info['dpi']
    
    # Pixelate the image
    pixelated_result = pixelate_image_internal(result, pixel_size=2)
    
    return pixelated_result

def get_next_version_number():
    # Get all existing folders that match our pattern
    existing_folders = [f for f in os.listdir(base_output_dir) 
                       if f.startswith(f"{animation_name}_v") 
                       and os.path.isdir(os.path.join(base_output_dir, f))]
    
    if not existing_folders:
        return 1
    
    # Extract version numbers from folder names
    versions = []
    for folder in existing_folders:
        try:
            # Look for pattern: animation_v###
            version_str = folder.split('_v')[1]
            version_num = int(version_str)
            versions.append(version_num)
        except (IndexError, ValueError):
            continue
    
    if not versions:
        return 1
    
    return max(versions) + 1

def cleanup_temp_files(temp_dir=None):
    """Clean up temporary files and directories"""
    if temp_dir and os.path.exists(temp_dir):
        try:
            shutil.rmtree(temp_dir)
        except Exception as e:
            print(f"Warning: Could not clean up temporary directory: {str(e)}")

def create_short_path(path):
    """Create a short path to avoid Windows path length limitations"""
    if os.name == 'nt':  # Windows
        # Normalize the path to use backslashes and remove any trailing slashes
        path = os.path.normpath(path)
        # Add the long path prefix if it's not already there
        if not path.startswith('\\\\?\\'):
            path = '\\\\?\\' + path
    return path

def safe_render(scene, filepath):
    """Safely render a frame with error handling and memory management"""
    try:
        # Clear any existing render results
        if bpy.data.images.get("Render Result"):
            bpy.data.images.remove(bpy.data.images["Render Result"])
        
        # Set render path
        scene.render.filepath = filepath
        
        # Render
        bpy.ops.render.render(write_still=True)
        
        # Force cleanup
        import gc
        gc.collect()
        
        return True
    except Exception as e:
        print(f"Error during rendering: {str(e)}")
        return False

# === Main execution ===
try:
    # Create a temporary directory for intermediate files
    temp_dir = tempfile.mkdtemp()
    
    # Setup mask materials
    setup_mask_materials()
    
    # Verify scene state
    if not verify_scene_state():
        raise ValueError("Scene state verification failed")
    
    # Setup render settings
    setup_render_settings()
    
    # Start with everything hidden
    hide_all_pieces()
    
    # Get all modular pieces
    modular_pieces = get_modular_pieces()
    if not modular_pieces:
        raise ValueError("No modular pieces found in the scene")
    
    print(f"Found {len(modular_pieces)} piece groups")
    for group_name, variations in modular_pieces.items():
        print(f"  {group_name}: {len(variations)} variations")
        for var_num, pieces in variations.items():
            print(f"    Variation {var_num}: {len(pieces)} pieces")
    
    # Get actual animation frame range
    frame_start, frame_end = get_animation_length()
    print(f"Animation frame range: {frame_start} to {frame_end}")
    
    # Get frame indices for rendering
    frame_indices = get_frame_indices(frame_start, frame_end, num_frames)
    print(f"Rendering frames at indices: {frame_indices}")
            
    # Get the next version number
    version_number = get_next_version_number()

    # Create output directories
    output_dir = os.path.normpath(os.path.join(base_output_dir, f"{animation_name}_v{version_number:03d}"))
    png_frames_dir = os.path.normpath(os.path.join(output_dir, "png"))
    tiff_frames_dir = os.path.normpath(os.path.join(output_dir, "tiff"))
    
    # Create directories with short paths
    output_dir = create_short_path(output_dir)
    png_frames_dir = create_short_path(png_frames_dir)
    tiff_frames_dir = create_short_path(tiff_frames_dir)
    
    # Create the directory structure
    for directory in [output_dir, png_frames_dir, tiff_frames_dir]:
        if not os.path.exists(directory):
            os.makedirs(directory)
    
    print(f"Created output directories:\n{output_dir}\n{png_frames_dir}\n{tiff_frames_dir}")

    # === RENDER SETTINGS ===
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.world.use_nodes = False
    scene.world.color = (0.2, 0.2, 0.2)  # Lighter background for better visibility
    scene.render.image_settings.file_format = 'PNG'
    scene.render.resolution_x = initial_resolution
    scene.render.resolution_y = initial_resolution
    scene.render.film_transparent = True  # Ensure transparent background
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.image_settings.color_depth = '8'  # Use 8-bit color

    # Ensure the view layer is properly configured
    view_layer = bpy.context.view_layer
    view_layer.use_pass_z = False
    view_layer.use_pass_normal = False
    view_layer.use_pass_diffuse_color = True
    view_layer.use_pass_glossy_color = True
    view_layer.use_pass_emit = True

    # === CAMERA SETUP ===
    # Get or create camera
    if 'Camera' not in bpy.data.objects:
        bpy.ops.object.camera_add()
    camera = bpy.data.objects['Camera']

    # Set camera to perspective with appropriate settings
    camera.data.type = 'PERSP'
    camera.data.lens = 80  # Keep the same focal length
    
    # Position camera for Ultima Online style isometric view
    camera.location = (12, -12, 25)  # Raised camera back up and moved back for full view
    camera.rotation_euler = (math.radians(30), 0, math.radians(45))  # Adjusted angle to see full character

    # Set camera as active
    scene.camera = camera

    # === LIGHTING SETUP ===
    # Remove existing lights
    for obj in bpy.data.objects:
        if obj.type == 'LIGHT':
            bpy.data.objects.remove(obj)

    # Create main light (key light)
    bpy.ops.object.light_add(type='SUN', location=(8, -8, 12))
    main_light = bpy.context.active_object
    main_light.data.energy = 8.0
    main_light.data.angle = math.radians(10)

    # Create ambient light for flat illumination
    bpy.ops.object.light_add(type='SUN', location=(0, 0, -1))
    ambient_light = bpy.context.active_object
    ambient_light.data.energy = 2.0
    ambient_light.data.angle = math.radians(90)  # Very soft

    # === CHARACTER SETUP ===
    character = bpy.data.objects[character_name]
    # Ensure character can be rotated
    character.rotation_mode = 'XYZ'

    # Position character at origin and slightly lower to stay in frame
    character.location = (0, 0, -1)  # Lowered the Z position to keep character centered

    # Set the desired scale
    character.scale = (0.008, 0.010, 0.010)

    # Force update the scene
    bpy.context.view_layer.update()

    # === DIRECTION ANGLES ===
    directions = {
        'S':   45,    # South
        'SW':  0,     # Southwest (was incorrectly labeled as SE)
        'W':   315,   # West
        'NW':  270,   # Northwest (was incorrectly labeled as NE)
        'N':   225    # North
    }

    # === RENDER LOOP ===
    first_frame = True
    standard_size = None
    
    # First, render the complete character using only _00 variations
    print("\nRendering complete character with _00 variations...")
    hide_all_pieces()  # Ensure clean state
    show_base_pieces()
    
    for dir_name, angle_deg in directions.items():
        print(f"\nRendering complete character direction: {dir_name} at {angle_deg} degrees")

        # --- Store original lighting ---
        original_main_energy = main_light.data.energy
        original_main_angle = main_light.data.angle
        original_ambient_energy = ambient_light.data.energy

        # --- Apply flat lighting for complete character (body ID 400) ---
        print(f"Applying flat lighting for complete character (body ID {body_ids_complete})...")
        main_light.data.energy = 0.0
        main_light.data.angle = math.radians(90) # Angle for softest shadows, though energy is 0
        ambient_light.data.energy = 7.0
        bpy.context.view_layer.update() # Ensure light changes apply
        
        # Create directory for this direction in both PNG and TIFF folders
        png_dir_path = os.path.normpath(os.path.join(png_frames_dir, "complete", animation_name, direction_to_number[dir_name]))
        tiff_dir_path = os.path.normpath(os.path.join(tiff_frames_dir, body_ids_complete, animation_name, direction_to_number[dir_name]))
        png_dir_path = create_short_path(png_dir_path)
        tiff_dir_path = create_short_path(tiff_dir_path)
        
        # Create the direction directories
        for directory in [png_dir_path, tiff_dir_path]:
            if not os.path.exists(directory):
                os.makedirs(directory)
        
        # Clear any existing rotation animation data
        if character.animation_data and character.animation_data.action:
            fcurves = character.animation_data.action.fcurves
            for fc in fcurves:
                if fc.data_path == "rotation_euler":
                    if fc.array_index == 2:  # Z-axis rotation
                        for kf in fc.keyframe_points:
                            kf.co[1] = math.radians(angle_deg)  # Set all keyframes to our desired angle
        
        # Set the base rotation
        character.rotation_euler[2] = math.radians(angle_deg)
        
        # Force update the scene
        bpy.context.view_layer.update()
        
        # Print current rotation for debugging
        current_rot = math.degrees(character.rotation_euler[2])
        print(f"Character rotation set to: {current_rot} degrees")
        
        # List to store frames for this direction's GIF
        direction_frames = []
        
        # Process frames for this direction
        for i, frame in enumerate(frame_indices):
            try:
                # Set the frame
                scene.frame_set(int(frame))
                
                # Force update after frame change
                bpy.context.view_layer.update()
                
                # Render to a temporary file
                temp_filepath = os.path.join(temp_dir, f"temp_frame_{i}.png")
                if not safe_render(scene, temp_filepath):
                    print(f"Warning: Failed to render frame {i}")
                    continue
                
                # Process the rendered image
                if os.path.exists(temp_filepath):
                    temp_img = Image.open(temp_filepath)
                    bounds = get_content_bounds(temp_img)
                    
                    if bounds is None:
                        print(f"Warning: Frame {i} is completely transparent")
                        continue
                    
                    # Crop to content
                    left, top, right, bottom = bounds
                    content_width = right - left
                    content_height = bottom - top
                    cropped_img = temp_img.crop(bounds)
                    
                    # Use exact content dimensions
                    final_img = cropped_img
                    
                    # Determine standard size on first frame
                    if first_frame:
                        standard_size = (content_width, content_height)
                        print(f"Detected content size: {content_width}x{content_height}")
                        print(f"Using standard canvas size: {standard_size}")
                        first_frame = False
                    
                    # Position on standard-sized canvas in top-left corner
                    final_img = center_sprite_on_canvas(final_img, standard_size)
                    
                    # --- Calculate Center Point ---
                    # Relative to the top-left corner of the final_img (which is the cropped content size)
                    center_x = content_width // 2
                    center_y = (content_height - 68) # Adjusted to reduce range in y movement while centering the sprite correctly
                    # Convert numpy types to standard Python int for JSON serialization
                    metadata = {"centerX": int(center_x), "centerY": int(center_y)}
                    # NOTE: No tileData block added for the "complete" character JSON here intentionally.
                    # The UO Fiddler plugin will handle TileData for specific body IDs (404-409, armor, etc.)
                    # based on the JSONs generated for those individual pieces.
                    # --------------------------------------------------------

                    # Save as PNG and TIFF
                    png_filepath = os.path.join(png_dir_path, f"{animation_name}_complete_{dir_name}_frame{i:02d}.png")
                    tiff_filepath = os.path.join(tiff_dir_path, f"{animation_name}_{body_ids_complete}_{dir_name}_frame{i:02d}.tiff")
                    json_filepath = os.path.join(tiff_dir_path, f"{animation_name}_{body_ids_complete}_{dir_name}_frame{i:02d}.json")
                    png_filepath = create_short_path(png_filepath)
                    tiff_filepath = create_short_path(tiff_filepath)
                    json_filepath = create_short_path(json_filepath)

                    # Create TIFF directory if it doesn't exist
                    tiff_dir_path = os.path.dirname(tiff_filepath)
                    if not os.path.exists(tiff_dir_path):
                        print(f"Attempting to create TIFF directory: {tiff_dir_path}")
                        os.makedirs(tiff_dir_path)
                    
                    final_img.save(png_filepath, 'PNG')
                    
                    # Convert and save as TIFF with UO-compatible transparency
                    print(f"Attempting to save TIFF to: {tiff_filepath}")
                    tiff_img = convert_to_uo_tiff(final_img, body_ids_complete) # This now returns an already pixelated image
                    # Pixelate the TIFF image # MODIFIED: Removed redundant pixelation call
                    # pixelated_tiff_img = pixelate_image_internal(tiff_img, pixel_size=2) # MODIFIED: Commented out
                    tiff_img.save(tiff_filepath, 'TIFF', compression='tiff_lzw') # MODIFIED: Save tiff_img directly
                    if not os.path.exists(tiff_filepath):
                        print(f"Error: TIFF file NOT created at: {tiff_filepath}")
                    
                    # --- Save Metadata JSON --- Corrected JSON writing
                    try:
                        print(f"DEBUG: Metadata to write: {metadata}") # DEBUG
                        with open(json_filepath, 'w') as f_json:
                            print(f"DEBUG: Opening {json_filepath} for writing...") # DEBUG
                            print(f"DEBUG: About to dump JSON...") # DEBUG
                            # Ensure the complete metadata dictionary is dumped
                            json.dump(metadata, f_json, indent=4)
                            print(f"DEBUG: JSON dump finished.") # DEBUG
                            print(f"DEBUG: Flushing file...") # DEBUG
                            f_json.flush() # Explicitly flush buffer
                            print(f"DEBUG: Flush finished.") # DEBUG
                        print(f"DEBUG: Closing file {json_filepath}.") # DEBUG
                        print(f"Saved metadata: {json_filepath}")
                    except Exception as e_json:
                        print(f"Error saving JSON metadata for frame {i}: {str(e_json)}")
                    # --------------------------

                    direction_frames.append(final_img)
                    
                    # Clean up temporary file
                    try:
                        os.remove(temp_filepath)
                    except Exception as e:
                        print(f"Warning: Could not remove temporary file: {str(e)}")
            except Exception as e:
                print(f"Error processing frame {i}: {str(e)}")
                continue
        
        # Create GIF in the same directory as the PNGs and TIFFs
        png_gif_path = os.path.join(png_dir_path, f"{animation_name}_complete_{dir_name}.gif")
        tiff_gif_path = os.path.join(tiff_dir_path, f"{animation_name}_{body_ids_complete}_{dir_name}.gif")
        png_gif_path = create_short_path(png_gif_path)
        tiff_gif_path = create_short_path(tiff_gif_path)
        
        # Lists to store frames for GIFs
        png_frames = []
        tiff_frames = []
        
        # Save the GIFs without duplicating frames
        if direction_frames:
            try:
                # Create PNG GIF
                direction_frames[0].save(
                    png_gif_path,
                    save_all=True,
                    append_images=direction_frames[1:],
                    duration=gif_duration,
                    loop=0,
                    disposal=2,
                    transparency=0,
                    optimize=False
                )
                print(f"Created PNG GIF: {png_gif_path}")
                
                # Load TIFF frames and create TIFF GIF
                for i in range(len(direction_frames)):
                    tiff_frame_path = os.path.join(tiff_dir_path, f"{animation_name}_{body_ids_complete}_{dir_name}_frame{i:02d}.tiff")
                    tiff_frame_path = create_short_path(tiff_frame_path)
                    if os.path.exists(tiff_frame_path):
                        tiff_frame = Image.open(tiff_frame_path)
                        tiff_frames.append(tiff_frame.copy())  # Make a copy to avoid file handle issues
                        tiff_frame.close()
                
                if tiff_frames:
                    tiff_frames[0].save(
                        tiff_gif_path,
                        save_all=True,
                        append_images=tiff_frames[1:],
                        duration=gif_duration,
                        loop=0,
                        disposal=2,
                        transparency=0,
                        optimize=False
                    )
                    print(f"Created TIFF GIF: {tiff_gif_path}")
                    
                    # Clean up TIFF frame copies
                    for frame in tiff_frames[1:]:
                        frame.close()
                    tiff_frames[0].close()
                    
            except Exception as e:
                print(f"Error saving GIFs: {str(e)}")
        
        # --- Restore original lighting ---
        print(f"Restoring original lighting after rendering complete character direction {dir_name}...")
        main_light.data.energy = original_main_energy
        main_light.data.angle = original_main_angle
        ambient_light.data.energy = original_ambient_energy
        bpy.context.view_layer.update() # Ensure light changes apply
        
        # Force cleanup after each direction
        import gc
        gc.collect()
    
    # Now render individual piece groups
    print("\nRendering individual piece groups...")
    # Define naked animation IDs for check (IDs for which flat lighting is applied)
    # These are Animation IDs like '404', '405', etc. from the '00' (Naked) variation
    naked_anim_ids_for_flat_lighting = list(animation_ids_by_variation_and_group.get('00', {}).values())

    for group_name, variations in modular_pieces.items():
        print(f"\nProcessing piece group: {group_name}")
        
        for variation in variations.keys():
            print(f"  Processing variation: {variation}")
            
            # Ensure clean state before each variation
            hide_all_pieces()
            
            # Show only this group's pieces for this variation
            show_pieces_for_variation(group_name, variations, variation)
            
            # Check if body ID is defined for this group and variation
            # Use the RENAMED dictionary to get the ANIMATION ID for pathing
            current_animation_id = None
            if variation in animation_ids_by_variation_and_group and group_name in animation_ids_by_variation_and_group[variation]:
                current_animation_id = animation_ids_by_variation_and_group[variation][group_name]
                print(f"    Using Animation ID for path: {current_animation_id}")
            else:
                print(f"    Skipping generation for {group_name} variation {variation}: Animation ID not defined.")
                continue # Skip this variation/group combo if no Animation ID is defined for pathing

            # Now, check if there's a corresponding TileData ID list in the new map
            tiledata_graphic_id_list = animation_id_to_tiledata_id_map.get(current_animation_id)
            if not tiledata_graphic_id_list: # Check if list is None or empty
                print(f"    Warning: No TileData Graphic ID mapping found for Animation ID {current_animation_id}. JSON 'graphicIds' will be missing.")

            for dir_name, angle_deg in directions.items():
                print(f"    Rendering direction: {dir_name} at {angle_deg} degrees")
                
                # --- Store original lighting (before potentially changing it) ---
                original_main_energy = main_light.data.energy
                original_main_angle = main_light.data.angle
                original_ambient_energy = ambient_light.data.energy
                
                should_apply_flat_lighting_for_part = False
                if current_animation_id in naked_anim_ids_for_flat_lighting:
                    should_apply_flat_lighting_for_part = True
                    print(f"    Applying flat lighting for naked part (Animation ID {current_animation_id})...")
                    main_light.data.energy = 0.0
                    main_light.data.angle = math.radians(90) # Angle for softest shadows, though energy is 0
                    ambient_light.data.energy = 7.0
                    bpy.context.view_layer.update() # Ensure light changes apply
                
                # Force update visibility state before each render
                bpy.context.view_layer.update()
                
                # Create directory for this direction in both PNG and TIFF folders
                png_dir_path = os.path.normpath(os.path.join(png_frames_dir, group_name, variation, animation_name, direction_to_number[dir_name]))
                
                # Use the Animation ID for the TIFF directory path
                tiff_dir_path = os.path.normpath(os.path.join(tiff_frames_dir, current_animation_id, animation_name, direction_to_number[dir_name]))
                tiff_dir_path = create_short_path(tiff_dir_path)

                png_dir_path = create_short_path(png_dir_path)
                
                # Create the direction directories
                if not os.path.exists(png_dir_path):
                    os.makedirs(png_dir_path)
                if tiff_dir_path and not os.path.exists(tiff_dir_path):
                    os.makedirs(tiff_dir_path)
                
                # Clear any existing rotation animation data
                if character.animation_data and character.animation_data.action:
                    fcurves = character.animation_data.action.fcurves
                    for fc in fcurves:
                        if fc.data_path == "rotation_euler":
                            if fc.array_index == 2:  # Z-axis rotation
                                for kf in fc.keyframe_points:
                                    kf.co[1] = math.radians(angle_deg)  # Set all keyframes to our desired angle
                
                # Set the base rotation
                character.rotation_euler[2] = math.radians(angle_deg)
                
                # Force update the scene
                bpy.context.view_layer.update()
                
                # Print current rotation for debugging
                current_rot = math.degrees(character.rotation_euler[2])
                print(f"    Character rotation set to: {current_rot} degrees")
                
                # List to store frames for this direction's GIF
                direction_frames = []
                
                # Process frames for this direction
                for i, frame in enumerate(frame_indices):
                    try:
                        # Set the frame
                        scene.frame_set(int(frame))
                        
                        # Force update after frame change
                        bpy.context.view_layer.update()
                        
                        # Render to a temporary file
                        temp_filepath = os.path.join(temp_dir, f"temp_frame_{i}.png")
                        if not safe_render(scene, temp_filepath):
                            print(f"Warning: Failed to render frame {i}")
                            continue
                        
                        # Process the rendered image
                        if os.path.exists(temp_filepath):
                            temp_img = Image.open(temp_filepath)
                            bounds = get_content_bounds(temp_img)
                            
                            if bounds is None:
                                print(f"    Warning: Frame {i} is completely transparent")
                                continue
                            
                            # Crop to content
                            left, top, right, bottom = bounds
                            content_width = right - left
                            content_height = bottom - top
                            cropped_img = temp_img.crop(bounds)
                            
                            # Use exact content dimensions
                            final_img = cropped_img
                            
                            # Position on standard-sized canvas in top-left corner
                            # Use the standard_size determined from the 'complete' render
                            if standard_size is None:
                                 print("Warning: standard_size not set, using current content size. Render 'complete' first.")
                                 canvas_to_use = (content_width, content_height)
                            else:
                                 canvas_to_use = standard_size
                            final_img = center_sprite_on_canvas(final_img, canvas_to_use)

                            # --- Calculate Center Point ---
                            # Relative to the top-left corner of the final_img (which is the cropped content size)
                            center_x = content_width // 2
                            center_y = (content_height - 55) // 5 # Adjusted based on user feedback for target range // is to reduce the range of the y movement while centering the sprite correctly
                            # Convert numpy types to standard Python int for JSON serialization
                            metadata = {"centerX": int(center_x), "centerY": int(center_y)}
                            
                            # === MODIFIED: tileData for JSON (using mapped Graphic ID list) ===
                            if tiledata_graphic_id_list: # Only add tileData if we have a mapped graphic ID list
                                material_desc = variation_to_material_name.get(variation, "Unknown Material")
                                piece_type_desc = group_name # e.g., "Head", "Chest"
                                
                                tiledata_name_str = f"{material_desc} {piece_type_desc}"
                                # Truncate name if necessary (max 19 usable chars for TileData name, leaves 1 for null terminator)
                                if len(tiledata_name_str) > 19:
                                    tiledata_name_str = tiledata_name_str[:19]

                                tiledata_layer_id = group_to_uo_layer.get(group_name, 0) # Default to layer 0 if not mapped

                                metadata["tileData"] = {
                                    "name": tiledata_name_str,
                                    "layer": tiledata_layer_id,
                                    "flagsToAdd": default_tiledata_flags
                                }
                                # Include the list of mapped TileData Graphic IDs
                                metadata["graphicIds"] = tiledata_graphic_id_list # Changed key to 'graphicIds' (plural) and value is the list
                            else:
                                print(f"    Skipping tileData in JSON for AnimID {current_animation_id} frame {i} - No TileData mapping.")
                            # === END MODIFIED ===
                            # --------------------------------------------------------

                            # Save as PNG and TIFF
                            png_filepath = os.path.join(png_dir_path, f"{animation_name}_{group_name}_{variation}_{dir_name}_frame{i:02d}.png")
                            png_filepath = create_short_path(png_filepath)
                            final_img.save(png_filepath, 'PNG')

                            # Filenames still use the Animation ID for consistency with folder structure
                            tiff_filepath = os.path.join(tiff_dir_path, f"{animation_name}_{current_animation_id}_{dir_name}_frame{i:02d}.tiff")
                            json_filepath = os.path.join(tiff_dir_path, f"{animation_name}_{current_animation_id}_{dir_name}_frame{i:02d}.json")
                            tiff_filepath = create_short_path(tiff_filepath)
                            json_filepath = create_short_path(json_filepath)

                            # Convert and save as TIFF with UO-compatible transparency
                            print(f"Attempting to save TIFF to: {tiff_filepath}")
                            # Use the FIRST graphic ID for the converter function (or decide if it needs specific logic)
                            # The primary purpose here was grayscale, which might apply based on the *type* (e.g., naked) rather than specific ID.
                            # If grayscale logic needs refinement based on multiple IDs, convert_to_uo_tiff might need an update.
                            # For now, using the first ID in the list if available.
                            representative_graphic_id = tiledata_graphic_id_list[0] if tiledata_graphic_id_list else -1
                            tiff_img = convert_to_uo_tiff(final_img, representative_graphic_id)
                            # Pixelate the TIFF image
                            # pixelated_tiff_img = pixelate_image_internal(tiff_img, pixel_size=2)
                            tiff_img.save(tiff_filepath, 'TIFF', compression='tiff_lzw')
                            if not os.path.exists(tiff_filepath):
                                print(f"Error: TIFF file NOT created at: {tiff_filepath}")
                            
                            # --- Save Metadata JSON --- Corrected JSON writing
                            try:
                                print(f"DEBUG: Metadata to write: {metadata}") # DEBUG
                                with open(json_filepath, 'w') as f_json:
                                    print(f"DEBUG: Opening {json_filepath} for writing...") # DEBUG
                                    print(f"DEBUG: About to dump JSON...") # DEBUG
                                    # Ensure the complete metadata dictionary is dumped
                                    json.dump(metadata, f_json, indent=4)
                                    print(f"DEBUG: JSON dump finished.") # DEBUG
                                    print(f"DEBUG: Flushing file...") # DEBUG
                                    f_json.flush() # Explicitly flush buffer
                                    print(f"DEBUG: Flush finished.") # DEBUG
                                print(f"DEBUG: Closing file {json_filepath}.") # DEBUG
                                print(f"    Saved metadata: {json_filepath}")
                            except Exception as e_json:
                                print(f"    Error saving JSON metadata for frame {i}: {str(e_json)}")
                            # --------------------------

                            direction_frames.append(final_img)
                            
                            # Clean up temporary file
                            try:
                                os.remove(temp_filepath)
                            except Exception as e:
                                print(f"Warning: Could not remove temporary file: {str(e)}")
                        
                    except Exception as e:
                        print(f"    Error processing frame {i}: {str(e)}")
                        continue
                
                # Create GIF in the same directory as the PNGs and TIFFs
                png_gif_path = os.path.join(png_dir_path, f"{animation_name}_{group_name}_{variation}_{dir_name}.gif")
                png_gif_path = create_short_path(png_gif_path)

                tiff_gif_path = None
                if current_animation_id and tiff_dir_path:
                    tiff_gif_path = os.path.join(tiff_dir_path, f"{animation_name}_{current_animation_id}_{dir_name}.gif")
                    tiff_gif_path = create_short_path(tiff_gif_path)
                
                # Lists to store frames for GIFs
                png_frames = []
                tiff_frames = []
                
                # Save the GIFs without duplicating frames
                if direction_frames:
                    try:
                        # Create PNG GIF
                        direction_frames[0].save(
                            png_gif_path,
                            save_all=True,
                            append_images=direction_frames[1:],
                            duration=gif_duration,
                            loop=0,
                            disposal=2,
                            transparency=0,
                            optimize=False
                        )
                        print(f"    Created PNG GIF: {png_gif_path}")
                        
                        # Load TIFF frames and create TIFF GIF
                        for i in range(len(direction_frames)):
                            if current_animation_id and tiff_dir_path: # Check before accessing tiff_frame_path
                                tiff_frame_path = os.path.join(tiff_dir_path, f"{animation_name}_{current_animation_id}_{dir_name}_frame{i:02d}.tiff")
                                tiff_frame_path = create_short_path(tiff_frame_path)
                                if os.path.exists(tiff_frame_path):
                                    tiff_frame = Image.open(tiff_frame_path)
                                    tiff_frames.append(tiff_frame.copy())  # Make a copy to avoid file handle issues
                                    tiff_frame.close()
                        
                        if tiff_frames:
                            tiff_frames[0].save(
                                tiff_gif_path,
                                save_all=True,
                                append_images=tiff_frames[1:],
                                duration=gif_duration,
                                loop=0,
                                disposal=2,
                                transparency=0,
                                optimize=False
                            )
                            print(f"    Created TIFF GIF: {tiff_gif_path}")
                            
                            # Clean up TIFF frame copies
                            for frame in tiff_frames[1:]:
                                frame.close()
                            tiff_frames[0].close()
                            
                    except Exception as e:
                        print(f"    Error saving GIFs: {str(e)}")
                
                # --- Restore original lighting if it was changed ---
                if should_apply_flat_lighting_for_part:
                    print(f"    Restoring original lighting after rendering naked part (Animation ID {current_animation_id}) direction {dir_name}...")
                    main_light.data.energy = original_main_energy
                    main_light.data.angle = original_main_angle
                    ambient_light.data.energy = original_ambient_energy
                    bpy.context.view_layer.update() # Ensure light changes apply
                
                # Force cleanup after each direction
                import gc
                gc.collect()
        
        # Force cleanup after each group
        import gc
        gc.collect()
    
    # Create a reference file with basic information
    try:
        reference_path = os.path.join(output_dir, f"{animation_name}_reference_v{version_number:03d}.txt")
        reference_path = create_short_path(reference_path)
        with open(reference_path, 'w') as f:
            f.write(f"Animation: {animation_name}\n")
            f.write(f"Version: {version_number:03d}\n")
            f.write(f"Resolution: {initial_resolution}x{initial_resolution}\n")
            f.write(f"Frame count: {num_frames}\n")
            f.write(f"GIF frame duration: {gif_duration}ms\n")
            f.write(f"Camera ortho scale: {ortho_scale}\n\n")
            
            f.write("Body IDs:\n")
            for part, id in animation_ids_by_variation_and_group.items():
                f.write(f"  {part}: {id}\n")
            
            f.write("\nDirection Numbers:\n")
            for direction, number in direction_to_number.items():
                f.write(f"  {direction}: {number}\n")
            
            f.write("\nPiece Groups:\n")
            for group_name in modular_pieces.keys():
                f.write(f"  {group_name}\n")
            
            f.write(f"\nExport timestamp: {datetime.now().strftime('%Y%m%d_%H%M%S')}")
        
        print(f"Layout reference saved to: {reference_path}")
    except Exception as e:
        print(f"Error creating reference file: {str(e)}")

except Exception as e:
    print(f"Error during sprite generation: {str(e)}")
    print("Traceback:")
    print(traceback.format_exc())
    raise

finally:
    # Clean up scene state
    hide_all_pieces()
    cleanup_scene()
    
    # Clean up temporary files
    cleanup_temp_files(temp_dir)
    
    # Final garbage collection
    import gc
    gc.collect()
    
    print("\nAll processing complete!") 