import os
import shutil

def organize_textures():
    base_path = os.path.join("Art", "Ground Tiles", "Meadow")

    source_textures_to_process = []
    try:
        items_in_meadow = os.listdir(base_path)
    except FileNotFoundError:
        print(f"ERROR: Base directory not found: {base_path}. Cannot scan for textures.")
        return
    except Exception as e:
        print(f"ERROR: Could not list directory {base_path}: {e}")
        return

    for item_name in items_in_meadow:
        item_path = os.path.join(base_path, item_name)
        if os.path.isfile(item_path) and "_Texture_" in item_name and item_name.endswith(".png"):
            folder_and_variant_prefix = item_name[:-len(".png")]
            current_source_texture_path = os.path.join(base_path, item_name)

            name_parts = item_name.rsplit("_Texture_", 1)
            if len(name_parts) == 2:
                base_for_normal = name_parts[0]
                id_for_normal_with_ext = name_parts[1]
                derived_normal_name = f"{base_for_normal}_Normals_{id_for_normal_with_ext}"
                current_source_normal_path = os.path.join(base_path, derived_normal_name)

                source_textures_to_process.append({
                    "folder_prefix": folder_and_variant_prefix,
                    "source_texture_path": current_source_texture_path,
                    "source_normal_path": current_source_normal_path
                })
            else:
                print(f"WARNING: Could not derive normal map name for {item_name} using rsplit. Skipping.")
                continue
    
    if not source_textures_to_process:
        print(f"No texture files matching pattern found in {base_path}.")
        return

    print(f"Dynamically discovered texture sets to process: {[entry['folder_prefix'] for entry in source_textures_to_process]}\n")

    for entry in source_textures_to_process:
        dir_and_file_prefix = entry["folder_prefix"]
        actual_source_texture_file = entry["source_texture_path"]
        actual_source_normal_file = entry["source_normal_path"]

        full_target_dir_path = os.path.join(base_path, dir_and_file_prefix)

        if not os.path.exists(full_target_dir_path):
            try:
                os.makedirs(full_target_dir_path)
                print(f"Created directory: {full_target_dir_path}")
            except OSError as e:
                print(f"ERROR: Could not create directory {full_target_dir_path}: {e}")
                continue
        else:
            print(f"Directory already exists: {full_target_dir_path}")

        if not os.path.exists(actual_source_texture_file):
             print(f"CRITICAL WARNING: Source texture {actual_source_texture_file} was listed but not found. Skipping set {dir_and_file_prefix}.")
             continue
        
        if not os.path.exists(actual_source_normal_file):
            print(f"WARNING: Common source normal map not found: {actual_source_normal_file} for texture set {dir_and_file_prefix}. Normal map will not be created in the subfolder.")
        else:
            # Derive the name for the normal map based on the folder prefix and a common pattern
            # E.g., if dir_and_file_prefix is "Cobblestone_Texture_01", normal name becomes "Cobblestone_Texture_01_Normals_01_00.png"
            # This assumes the "_01" part for normals is consistent or should be derived if it varies based on texture ID.
            # Based on "derived_normal_name = f"{base_for_normal}_Normals_{id_for_normal_with_ext}" " above,
            # id_for_normal_with_ext seems to be like "01.png". We'll use "01" for now.
            name_parts_for_id = dir_and_file_prefix.rsplit('_Texture_', 1)
            normal_id_part = "01" # Default if not found
            if len(name_parts_for_id) == 2 and name_parts_for_id[1]:
                normal_id_part = name_parts_for_id[1]

            dest_normal_file_name = f"{dir_and_file_prefix}_Normals_{normal_id_part}_00.png"
            dest_normal_path = os.path.join(full_target_dir_path, dest_normal_file_name)
            try:
                shutil.copy2(actual_source_normal_file, dest_normal_path)
                print(f"  Copied common normal map {actual_source_normal_file} to {dest_normal_path}")
            except Exception as e:
                print(f"  ERROR copying source normal map to {dest_normal_path}: {e}")

        print(f"Processing diffuse texture variations for folder: {dir_and_file_prefix}")
        for i in range(9):
            index_str = f"{i:02d}"

            dest_texture_file = os.path.join(full_target_dir_path, f"{dir_and_file_prefix}_Texture_01_{index_str}.png")

            try:
                shutil.copy2(actual_source_texture_file, dest_texture_file)
                print(f"  Copied {actual_source_texture_file} to {dest_texture_file}")
            except Exception as e:
                print(f"  ERROR copying source texture to {dest_texture_file}: {e}")
        
        print(f"Finished processing diffuse variations for folder: {dir_and_file_prefix}\n")

    print("Texture organization script finished.")

if __name__ == "__main__":
    organize_textures() 