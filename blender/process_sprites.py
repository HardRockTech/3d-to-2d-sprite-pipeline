print("--- Sprite Processor Script Version 1.6 ---", flush=True)
import os
import re
from PIL import Image
import argparse

def add_black_outline(image: Image.Image, outline_color=(0, 0, 0, 255)):
    """
    Adds a 1-pixel black outline to an RGBA image by coloring transparent pixels 
    that are adjacent to opaque pixels.
    """
    if image.mode != 'RGBA':
        image = image.convert('RGBA')

    width, height = image.size
    original_pixels = image.load()
    
    # Create an outline layer, initially transparent.
    outline_image = Image.new('RGBA', (width, height), (0, 0, 0, 0)) 
    outline_pixels = outline_image.load()

    for y in range(height):
        for x in range(width):
            # If the current pixel in the *original* image is transparent
            if original_pixels[x, y][3] == 0: # Check alpha of original pixel
                is_adjacent_to_opaque = False
                # Check its 8 neighbors in the *original* image
                for dx in [-1, 0, 1]:
                    for dy in [-1, 0, 1]:
                        if dx == 0 and dy == 0:
                            continue # Skip the pixel itself

                        nx, ny = x + dx, y + dy

                        if 0 <= nx < width and 0 <= ny < height:
                            # If a neighbor is opaque in the *original* image
                            if original_pixels[nx, ny][3] > 0: 
                                is_adjacent_to_opaque = True
                                break
                    if is_adjacent_to_opaque:
                        break
                
                if is_adjacent_to_opaque:
                    outline_pixels[x, y] = outline_color # Color the pixel on the outline_image
    
    # Composite the original image on top of the generated outline
    final_image = Image.alpha_composite(outline_image, image)
    return final_image

def process_sprites_in_directory(input_folder, output_folder, grayscale_range_start=404, grayscale_range_end=409):
    """
    Processes all TIFF sprites in the input_folder and its subdirectories, 
    saving them to output_folder while replicating the directory structure.
    Applies grayscale to sprites in the specified numeric range and adds a black outline to all.
    """
    if not os.path.exists(input_folder):
        print(f"Error: Input directory '{input_folder}' not found.", flush=True)
        return

    processed_count = 0
    total_files_scanned = 0
    print(f"Starting scan in directory: {input_folder}", flush=True) # Added flush

    for current_dir, _, files_in_dir in os.walk(input_folder):
        print(f"Scanning subdirectory: {current_dir}", flush=True) # Added flush
        for filename in files_in_dir:
            total_files_scanned += 1
            # Added print to show every file found by os.walk before extension check
            print(f"  Found file: {os.path.join(current_dir, filename)}", flush=True) # Added flush
            
            if filename.lower().endswith((".tiff", ".tif")):
                input_filepath = os.path.join(current_dir, filename)
                
                # Determine the relative path from the base input folder
                relative_path = os.path.relpath(input_filepath, input_folder)
                
                # Construct the output filepath, preserving the subdirectory structure
                output_filepath = os.path.join(output_folder, relative_path)
                
                # Ensure the output subdirectory exists
                output_subdir = os.path.dirname(output_filepath)
                if not os.path.exists(output_subdir):
                    os.makedirs(output_subdir)
                    # print(f"Created output subdirectory: {output_subdir}") # Optional: for debugging

                try:
                    img = Image.open(input_filepath)
                    img = img.convert("RGBA")

                    apply_grayscale = False
                    # Navigate three levels up to get the Anim ID folder name
                    try:
                        # current_dir is the directory where the file 'filename' is located.
                        # For a structure like ReadyForPostProcessing/404/00_Walk_01/0/sprite.tiff
                        # current_dir = E:\Arena\Character\sprites\ReadyForPostProcessing\404\00_Walk_01\0
                        # input_filepath = E:\Arena\Character\sprites\ReadyForPostProcessing\404\00_Walk_01\0\sprite.tiff
                        
                        # path_to_facing_folder (e.g., .../0) is current_dir itself
                        # path_to_anim_name_folder (e.g., .../00_Walk_01)
                        path_to_anim_name_folder = os.path.dirname(current_dir)
                        # path_to_anim_id_folder (e.g., .../404)
                        path_to_anim_id_folder = os.path.dirname(path_to_anim_name_folder)
                        # anim_id_folder_name (e.g., "404")
                        anim_id_folder_name = os.path.basename(path_to_anim_id_folder)

                        print(f"  File: {filename}, Path to Anim ID folder: {path_to_anim_id_folder}, Extracted Anim ID folder name: {anim_id_folder_name}", flush=True)

                        anim_id = int(anim_id_folder_name)
                        print(f"    Identified Anim ID: {anim_id}", flush=True)
                        if grayscale_range_start <= anim_id <= grayscale_range_end:
                            apply_grayscale = True
                            print(f"    Grayscale will be applied to files in Anim ID {anim_id} (File: {filename})", flush=True)
                        else:
                            print(f"    Anim ID {anim_id} is not in the grayscale range ({grayscale_range_start}-{grayscale_range_end}).", flush=True)
                            
                    except ValueError:
                        # Anim ID folder name is not a simple number
                        print(f"    Anim ID folder name '{anim_id_folder_name}' is not purely numeric. Skipping grayscale check for this file.", flush=True)
                    except Exception as e_path:
                        # Handle cases where the path might not be as deep as expected (e.g. files directly in input_folder)
                        print(f"    Could not determine Anim ID folder (3 levels up) for {input_filepath}: {e_path}. Skipping grayscale check.", flush=True)

                    if apply_grayscale:
                        img = img.convert("LA").convert("RGBA")
                        print(f"Applied grayscale to: {input_filepath}", flush=True)

                    # Temporarily disabling black outline as per request
                    # img_with_outline = add_black_outline(img)
                    img_with_outline = img # Bypassing outline function
                    print(f"  Skipping black outline for: {filename}", flush=True) # Notify that outline is skipped

                    img_with_outline.save(output_filepath, "TIFF")
                    print(f"Processed and saved: {output_filepath}", flush=True)
                    processed_count += 1
                except Exception as e:
                    print(f"Error processing {input_filepath}: {e}", flush=True)
    
    print(f"\nScanned {total_files_scanned} files in total.", flush=True)
    if processed_count == 0:
        print(f"No TIFF files found or processed in '{input_folder}' and its subdirectories.", flush=True)
    else:
        print(f"Finished processing. {processed_count} sprites saved to '{output_folder}' and its subdirectories.", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Process TIFF sprite images with grayscale and outlining, supporting subdirectories.")
    parser.add_argument("--input_dir", type=str, required=True, help="Directory containing the input TIFF sprites.")
    parser.add_argument("--output_dir", type=str, required=True, help="Directory where processed sprites will be saved.")
    
    args = parser.parse_args()

    input_directory = args.input_dir
    output_directory = args.output_dir
    
    print(f"Input directory: {os.path.abspath(input_directory)}", flush=True)
    print(f"Output directory: {os.path.abspath(output_directory)}", flush=True)
    
    process_sprites_in_directory(input_directory, output_directory)
    print("\nScript execution finished.", flush=True) 