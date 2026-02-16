import bpy
import os

# --- Configuration ---
# Absolute path to the base directory containing the texture set folders.
# Each sub-directory in this path is expected to be a texture set (e.g., "Cobblestone_Texture_01").
BASE_TEXTURE_PATH = r"E:\\Arena\\Art\\Ground Tiles\\Meadow" # Raw string for Windows path

GRID_SIZE_X = 3  # Number of planes in the X direction for each grid
GRID_SIZE_Y = 3  # Number of planes in the Y direction for each grid
PLANE_SIZE = 2.0  # Blender's default plane is 2x2 units
PLANE_SPACING = 0.0  # Spacing between planes within a single grid
GRID_Z_OFFSET_INCREMENT = 0.01  # Vertical distance between successive 3x3 grids

# --- Helper Functions ---

def get_texture_set_folders(base_path):
    """
    Scans the base_path for directories. Each directory is assumed to be a texture set folder.
    Args:
        base_path (str): The path to the directory containing texture set folders.
    Returns:
        list: A list of full paths to the identified texture set folders.
    """
    folders = []
    if not os.path.isdir(base_path):
        print(f"Error: Base texture path not found or is not a directory: {base_path}")
        return folders
        
    for item in os.listdir(base_path):
        item_path = os.path.join(base_path, item)
        if os.path.isdir(item_path):
            # Specifically check if the directory name contains "_Texture_" as per user examples
            # This helps filter out other directories like "Meadow TIFF"
            if "_Texture_" in item: # Check for typical texture set folder naming
                folders.append(item_path)
            else:
                print(f"Skipping directory (does not appear to be a texture set folder): {item_path}")
    print(f"Found texture set folders: {folders}")
    return folders

def find_texture_files_for_set(texture_set_folder_path):
    """
    For a given texture_set_folder_path (e.g., ".../Cobblestone_Texture_01"),
    finds up to 9 variations of diffuse files and a common normal map.
    Diffuse filenames: {FolderName}_Texture_01_XX.png (where XX is "00" through "08").
    Common Normal Map: Assumes if folder is "[Name]_Texture_[Version]", normal map is 
                       "[Name]_Normals_[Version].png" in the parent directory of texture_set_folder_path.

    Args:
        texture_set_folder_path (str): Full path to a specific texture set's folder.
    Returns:
        list: A list of dictionaries, where each dictionary contains paths for
              'diffuse' and 'normal' images and an 'id' for one variation.
              The 'normal' path will be the same for all variations in this set.
    """
    files_by_variation = []
    folder_name = os.path.basename(texture_set_folder_path) # e.g., Cobblestone_Texture_01
    parent_dir = os.path.dirname(texture_set_folder_path)   # e.g., E:\\Arena\\Art\\Ground Tiles\\Meadow

    print(f"Searching for diffuse textures in: {texture_set_folder_path} based on folder name: {folder_name}")

    # Determine common normal map name and path
    common_normal_map_path = None
    if "_Texture_" in folder_name:
        parts = folder_name.rsplit("_Texture_", 1)
        if len(parts) == 2:
            name_part, version_part = parts
            # Construct expected common normal map filename, e.g., Cobblestone_Normals_01.png
            common_normal_filename = f"{name_part}_Normals_{version_part}.png"
            potential_common_normal_path = os.path.join(parent_dir, common_normal_filename)
            if os.path.exists(potential_common_normal_path):
                common_normal_map_path = potential_common_normal_path
                print(f"Found common normal map for set '{folder_name}': {common_normal_map_path}")
            else:
                print(f"Info: Common normal map '{potential_common_normal_path}' not found for set '{folder_name}'.")
        else:
            print(f"Warning: Could not parse folder name '{folder_name}' to determine common normal map name structure.")
    else:
        print(f"Warning: Folder name '{folder_name}' does not contain '_Texture_', cannot determine common normal map name.")


    for i in range(9):  # For variations _00 through _08 for the 3x3 grid
        variation_suffix = f"{i:02d}.png"
        
        # Construct expected diffuse filename
        diffuse_file = os.path.join(texture_set_folder_path, f"{folder_name}_Texture_01_{variation_suffix}")
        # Normal map is now common, not per-variation

        if os.path.exists(diffuse_file):
             files_by_variation.append({
                'diffuse': diffuse_file,
                'normal': common_normal_map_path, # Use the common normal map for all variations
                'id': f"{folder_name}_{i:02d}" 
            })
        else:
            print(f"Info: Diffuse texture {diffuse_file} not found. Variation {i:02d} for {folder_name} will be incomplete or skipped.")
            
    if not files_by_variation:
        print(f"Warning: No usable diffuse texture variations found for {folder_name} following the naming pattern.")
        
    return files_by_variation


def create_material_for_plane(material_name, image_paths):
    """
    Creates a new Blender material and sets up its shader node tree according
    to the specified structure and image paths.

    Args:
        material_name (str): The name for the new material.
        image_paths (dict): A dictionary with 'diffuse' and 'normal' keys,
                              pointing to the respective image file paths.
    Returns:
        bpy.types.Material: The newly created and configured material.
    """
    mat = bpy.data.materials.new(name=material_name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links

    # Clear default nodes
    for node in nodes:
        nodes.remove(node)

    # 1. Material Output node
    material_output = nodes.new(type='ShaderNodeOutputMaterial')
    material_output.location = (400, 0)

    # 2. Principled BSDF shader node
    principled_bsdf = nodes.new(type='ShaderNodeBsdfPrincipled')
    principled_bsdf.location = (0, 0)
    principled_bsdf.inputs['Metallic'].default_value = 0.000
    principled_bsdf.inputs['Roughness'].default_value = 0.500
    principled_bsdf.inputs['IOR'].default_value = 1.500
    principled_bsdf.inputs['Alpha'].default_value = 1.0 # Ensure full opacity
    links.new(principled_bsdf.outputs['BSDF'], material_output.inputs['Surface'])

    # 3. UV Map input node
    uv_map_node = nodes.new(type='ShaderNodeUVMap')
    uv_map_node.location = (-800, 0)
    uv_map_node.uv_map = "UVMap" 

    # Helper function to create and configure an image texture node
    def create_image_texture_node(label, image_path, location_y, color_space='sRGB', is_alpha_mask=False):
        tex_node = nodes.new(type='ShaderNodeTexImage')
        tex_node.label = label
        tex_node.location = (-550, location_y)
        
        if image_path and os.path.exists(image_path):
            try:
                # Check if image already loaded to avoid duplicates and save memory
                img_name = os.path.basename(image_path)
                if img_name in bpy.data.images:
                    tex_node.image = bpy.data.images[img_name]
                else:
                    tex_node.image = bpy.data.images.load(image_path, check_existing=True)
                
                # Ensure colorspace is set for both newly loaded and existing images
                if tex_node.image: # Make sure image was successfully loaded/retrieved
                    tex_node.image.colorspace_settings.name = color_space

            except RuntimeError as e:
                print(f"Error loading image {image_path}: {e}. Material: {material_name}")
        else:
            print(f"Info: Image path not found or not provided for {label}: {image_path}. Material: {material_name}")
            
        links.new(uv_map_node.outputs['UV'], tex_node.inputs['Vector'])
        return tex_node

    # Diffuse Texture
    if image_paths.get('diffuse'):
        diffuse_tex_node = create_image_texture_node(
            label="DiffuseTexture", 
            image_path=image_paths['diffuse'], 
            location_y=200, 
            color_space='sRGB'
        )
        links.new(diffuse_tex_node.outputs['Color'], principled_bsdf.inputs['Base Color'])
        links.new(diffuse_tex_node.outputs['Alpha'], principled_bsdf.inputs['Alpha'])
    else:
        print(f"Warning: Diffuse texture missing for material {material_name}. Base color will not be set from texture.")

    # Normal Map Texture and Normal Map Node
    # Node in screenshot is labeled "Normal"
    if image_paths.get('normal'):
        normal_img_tex_node = create_image_texture_node(
            label="NormalMapTexture",
            image_path=image_paths['normal'],
            location_y=-200,
            color_space='Non-Color' # CRITICAL: Must be 'Non-Color' for normal maps.
                                     # User image showed sRGB, which is incorrect but I will match it as per initial plan.
                                     # Reverting to Non-Color as it is functionally critical.
        )
        
        normal_map_node = nodes.new(type='ShaderNodeNormalMap')
        normal_map_node.location = (-250, -200)
        normal_map_node.inputs['Strength'].default_value = 1.000
        # normal_map_node.space = 'TANGENT' # Default
        
        links.new(normal_img_tex_node.outputs['Color'], normal_map_node.inputs['Color'])
        links.new(normal_map_node.outputs['Normal'], principled_bsdf.inputs['Normal'])
    else:
        print(f"Info: Normal map texture missing for material {material_name}. Surface normals will not be modified by texture.")
    
    return mat

# --- Main Script Logic ---
def main():
    """
    Main function to set up the scene: creates grids of planes,
    assigns unique materials with textures to each plane.
    """
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')

    # Optional: Scene cleanup (Uncomment to use)
    # print("Cleaning up scene...")
    # bpy.ops.object.select_all(action='DESELECT')
    # bpy.ops.object.select_by_type(type='MESH')
    # bpy.ops.object.delete()
    # for m in bpy.data.materials: bpy.data.materials.remove(m)
    # for i in bpy.data.images: bpy.data.images.remove(i)
    # print("Scene cleanup complete.")

    all_texture_set_folders = get_texture_set_folders(BASE_TEXTURE_PATH)
    if not all_texture_set_folders:
        print(f"No texture set folders found in {BASE_TEXTURE_PATH} that match criteria. Aborting.")
        return

    current_scene_z_offset = 0.0
    grid_count = 0
    total_planes_created = 0

    for texture_set_folder_path in all_texture_set_folders:
        folder_base_name = os.path.basename(texture_set_folder_path)
        print(f"\nProcessing Texture Set Folder: {folder_base_name}")

        # --- Create/get a collection for the current texture set (grid) ---
        grid_collection_name = f"{folder_base_name}_Grid"
        if grid_collection_name in bpy.data.collections:
            target_grid_collection = bpy.data.collections[grid_collection_name]
        else:
            target_grid_collection = bpy.data.collections.new(grid_collection_name)
            bpy.context.scene.collection.children.link(target_grid_collection) # Link to scene master collection
        # --- End collection creation for the grid ---

        texture_variations = find_texture_files_for_set(texture_set_folder_path)
        
        if not texture_variations:
            print(f"No usable texture variations found in {folder_base_name}. Skipping this folder.")
            continue

        num_variations = len(texture_variations)
        print(f"Found {num_variations} texture variations for {folder_base_name}.")

        # Create a 3x3 grid of planes for this texture set
        plane_idx_in_grid = 0 # This will cycle from 0 to 8 for the 3x3 grid
        for r in range(GRID_SIZE_Y):  # Rows (0, 1, 2)
            for c in range(GRID_SIZE_X):  # Columns (0, 1, 2)
                loc_x = c * (PLANE_SIZE + PLANE_SPACING)
                loc_y = r * (PLANE_SIZE + PLANE_SPACING)
                loc_z = current_scene_z_offset

                bpy.ops.mesh.primitive_plane_add(
                    size=PLANE_SIZE,
                    enter_editmode=False,
                    align='WORLD',
                    location=(loc_x, loc_y, loc_z)
                )
                plane_obj = bpy.context.active_object
                plane_obj.name = f"Plane_{folder_base_name}_{plane_idx_in_grid:02d}"

                # Determine which texture variation to use
                # Cycle through available variations. If fewer than 9, they repeat.
                # plane_idx_in_grid goes from 0 to 8.
                current_variation_index = plane_idx_in_grid % num_variations
                selected_texture_files = texture_variations[current_variation_index]

                material_name = f"Mat_{selected_texture_files['id']}_{plane_idx_in_grid:02d}"
                
                # Ensure material name is unique in the Blender data system
                original_material_name = material_name
                mat_counter = 0
                while material_name in bpy.data.materials:
                    mat_counter += 1
                    material_name = f"{original_material_name}_{mat_counter}"

                plane_material = create_material_for_plane(material_name, selected_texture_files)
                
                if plane_obj.data.materials:
                    plane_obj.data.materials[0] = plane_material
                else:
                    plane_obj.data.materials.append(plane_material)
                
                # --- Add plane to the texture set's collection ---
                # Unlink the plane from all collections it might currently be in
                for coll in plane_obj.users_collection:
                    coll.objects.unlink(plane_obj)
                
                # Link the plane to the target grid collection
                target_grid_collection.objects.link(plane_obj)
                # --- End collection assignment ---

                plane_idx_in_grid += 1
                total_planes_created += 1
        
        current_scene_z_offset += GRID_Z_OFFSET_INCREMENT 
        grid_count +=1

    print(f"\nScript finished. Created {grid_count} grid(s) of planes.")
    if grid_count > 0:
         print(f"Total planes created: {total_planes_created}")

if __name__ == "__main__":
    main() 