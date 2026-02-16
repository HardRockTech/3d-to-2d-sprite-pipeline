"""
Tile Grid Setup - Blender Automation
=====================================

Automatically creates a 3x3 grid of planes with unique materials for terrain tile painting.

Usage:
1. Run this script in Blender
2. It will prompt for a base texture file path
3. Script creates 9 planes in a grid, each with its own unique material
4. You can then use texture painting to paint transitions on each tile independently

The grid layout matches the GroundTileGenerator output:
  R0C0  R0C1  R0C2
  R1C0  R1C1  R1C2
  R2C0  R2C1  R2C2

Where R1C1 (center) is the "pure" texture, and others are transition tiles.
"""

import bpy
import os
from pathlib import Path
import shutil

# === CONFIGURATION ===
PLANE_SIZE = 2.0  # Size of each plane in Blender units
GRID_SPACING = 0.0  # Gap between planes (set to 0 for flush tiles)
GRID_ROWS = 3
GRID_COLS = 3
CAMERA_HEIGHT = 10.0
COLLECTION_NAME = "TileGrid"
LAYER_OFFSET_Z = 0.01  # Z-offset between base and top layer (small value to avoid z-fighting)

# === HELPER FUNCTIONS ===

def clear_scene():
    """Remove all mesh objects from the scene"""
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    print("✓ Cleared scene")

def create_collection(name):
    """Create or get a collection for organizing tiles"""
    if name in bpy.data.collections:
        collection = bpy.data.collections[name]
    else:
        collection = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(collection)
    return collection

def setup_camera_and_light():
    """Setup orthographic camera and lighting for tile rendering"""
    # Create camera
    bpy.ops.object.camera_add(location=(0, 0, CAMERA_HEIGHT))
    camera = bpy.context.active_object
    camera.name = "TileGridCamera"
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = (PLANE_SIZE * GRID_COLS) + (GRID_SPACING * (GRID_COLS - 1)) + 1
    camera.rotation_euler = (0, 0, 0)
    bpy.context.scene.camera = camera
    print(f"✓ Created camera at height {CAMERA_HEIGHT}")

    # Create sun light
    bpy.ops.object.light_add(type='SUN', location=(2, 2, 5))
    light = bpy.context.active_object
    light.name = "TileGridLight"
    light.data.energy = 5.0
    light.rotation_euler = (0.785398, 0, 0.785398)  # 45 degrees
    print("✓ Created sun light")

def create_unique_material(base_texture_path, normal_map_path, tile_name, enable_alpha=False):
    """
    Create a unique material with a copy of the base texture and optional normal map.

    Args:
        base_texture_path: Path to the base texture file
        normal_map_path: Path to the normal map file (can be None)
        tile_name: Name for this tile (e.g., "R0C0")
        enable_alpha: If True, enable alpha transparency (for top layer)

    Returns:
        Material object
    """
    # Create material
    mat = bpy.data.materials.new(name=f"Mat_{tile_name}")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links

    # Enable alpha blending if requested (for top layer)
    if enable_alpha:
        mat.blend_method = 'BLEND'  # Enable alpha blending
        mat.shadow_method = 'CLIP'  # Proper shadow handling with alpha

    # Clear default nodes
    nodes.clear()

    # Create shader nodes
    output_node = nodes.new(type='ShaderNodeOutputMaterial')
    bsdf_node = nodes.new(type='ShaderNodeBsdfPrincipled')
    tex_node = nodes.new(type='ShaderNodeTexImage')

    # Position nodes
    output_node.location = (300, 0)
    bsdf_node.location = (0, 0)
    tex_node.location = (-300, 0)

    # Load texture image
    if os.path.exists(base_texture_path):
        # Create a unique copy of the image for this material
        original_image = bpy.data.images.load(base_texture_path)

        # Copy the image data with a unique name
        image = original_image.copy()
        image.name = f"Tex_{tile_name}"

        # Enable alpha channel for painting
        if enable_alpha:
            image.alpha_mode = 'STRAIGHT'

        # Assign to texture node
        tex_node.image = image

        # Link color
        links.new(tex_node.outputs['Color'], bsdf_node.inputs['Base Color'])

        # Link alpha channel if enabled (for top layer)
        if enable_alpha:
            links.new(tex_node.outputs['Alpha'], bsdf_node.inputs['Alpha'])

        print(f"  ✓ Created material '{mat.name}' with unique texture" + (" (alpha enabled)" if enable_alpha else ""))
    else:
        print(f"  ✗ Warning: Texture not found: {base_texture_path}")

    # Add normal map if provided
    if normal_map_path and os.path.exists(normal_map_path):
        # Create normal map nodes
        normal_tex_node = nodes.new(type='ShaderNodeTexImage')
        normal_map_node = nodes.new(type='ShaderNodeNormalMap')

        # Position nodes
        normal_tex_node.location = (-600, -300)
        normal_map_node.location = (-300, -300)

        # Load normal map image
        original_normal = bpy.data.images.load(normal_map_path)
        normal_image = original_normal.copy()
        normal_image.name = f"Normal_{tile_name}"

        # Assign to texture node
        normal_tex_node.image = normal_image

        # Set color space to Non-Color for normal maps
        normal_tex_node.image.colorspace_settings.name = 'Non-Color'

        # Link normal map
        links.new(normal_tex_node.outputs['Color'], normal_map_node.inputs['Color'])
        links.new(normal_map_node.outputs['Normal'], bsdf_node.inputs['Normal'])

        print(f"    + Normal map added")
    elif normal_map_path:
        print(f"  ✗ Warning: Normal map not found: {normal_map_path}")

    # Link BSDF to output
    links.new(bsdf_node.outputs['BSDF'], output_node.inputs['Surface'])

    return mat

def create_tile_grid(base_texture_path, top_texture_path, base_normal_path, top_normal_path, collection):
    """
    Create TWO 3x3 grids of planes (base layer + top layer), each with unique material and texture.

    Args:
        base_texture_path: Path to the base texture file (bottom layer)
        top_texture_path: Path to the top texture file (layer to paint through)
        base_normal_path: Path to base layer normal map (can be None)
        top_normal_path: Path to top layer normal map (can be None)
        collection: Blender collection to add objects to

    Returns:
        Tuple of (base_planes, top_planes)
    """
    base_planes = []
    top_planes = []

    # Calculate grid center offset to center the grid at world origin
    total_width = (PLANE_SIZE * GRID_COLS) + (GRID_SPACING * (GRID_COLS - 1))
    total_height = (PLANE_SIZE * GRID_ROWS) + (GRID_SPACING * (GRID_ROWS - 1))
    offset_x = -total_width / 2 + PLANE_SIZE / 2
    offset_y = -total_height / 2 + PLANE_SIZE / 2

    print(f"\nCreating {GRID_ROWS}x{GRID_COLS} tile grid with 2 layers...")

    for row in range(GRID_ROWS):
        for col in range(GRID_COLS):
            # Calculate position
            x = offset_x + col * (PLANE_SIZE + GRID_SPACING)
            y = offset_y + row * (PLANE_SIZE + GRID_SPACING)

            tile_name = f"R{row}C{col}"

            # === CREATE BASE LAYER (Bottom) ===
            bpy.ops.mesh.primitive_plane_add(size=PLANE_SIZE, location=(x, y, 0))
            base_plane = bpy.context.active_object
            base_plane.name = f"Base_{tile_name}"

            # Create unique material for base layer with normal map (NO alpha)
            base_mat = create_unique_material(base_texture_path, base_normal_path, f"Base_{tile_name}", enable_alpha=False)
            if base_plane.data.materials:
                base_plane.data.materials[0] = base_mat
            else:
                base_plane.data.materials.append(base_mat)

            # Move to collection
            if base_plane.name in bpy.context.scene.collection.objects:
                bpy.context.scene.collection.objects.unlink(base_plane)
            if base_plane.name not in collection.objects:
                collection.objects.link(base_plane)

            base_planes.append(base_plane)

            # === CREATE TOP LAYER (Above, with offset) ===
            bpy.ops.mesh.primitive_plane_add(size=PLANE_SIZE, location=(x, y, LAYER_OFFSET_Z))
            top_plane = bpy.context.active_object
            top_plane.name = f"Top_{tile_name}"

            # Create unique material for top layer with normal map (WITH alpha transparency)
            top_mat = create_unique_material(top_texture_path, top_normal_path, f"Top_{tile_name}", enable_alpha=True)
            if top_plane.data.materials:
                top_plane.data.materials[0] = top_mat
            else:
                top_plane.data.materials.append(top_mat)

            # Move to collection
            if top_plane.name in bpy.context.scene.collection.objects:
                bpy.context.scene.collection.objects.unlink(top_plane)
            if top_plane.name not in collection.objects:
                collection.objects.link(top_plane)

            top_planes.append(top_plane)

            # Special marking for center tile (pure texture)
            if row == 1 and col == 1:
                print(f"  ✓ {tile_name} [CENTER - Pure Texture] - Base + Top layers")
            else:
                print(f"  ✓ {tile_name} - Base + Top layers")

    print(f"\n✓ Created {len(base_planes)} base tiles + {len(top_planes)} top tiles")
    print(f"Total: {len(base_planes) + len(top_planes)} planes with unique materials")
    return base_planes, top_planes

def setup_texture_paint_mode():
    """Configure Blender for texture painting"""
    # Set render engine to support texture painting
    bpy.context.scene.render.engine = 'BLENDER_EEVEE_NEXT'

    # Enable texture painting in shading
    for area in bpy.context.screen.areas:
        if area.type == 'VIEW_3D':
            for space in area.spaces:
                if space.type == 'VIEW_3D':
                    space.shading.type = 'MATERIAL'

    print("✓ Configured for texture painting (use Texture Paint mode)")

# === MAIN EXECUTION ===
def main():
    """Main execution function"""
    print("\n" + "="*60)
    print("Tile Grid Setup - Blender Automation")
    print("="*60)
    print()

    # Get texture paths from user
    # NOTE: In Blender scripting, you'll need to edit these lines directly
    # BASE texture = bottom layer (e.g., dirt - what shows through)
    # TOP texture = top layer (e.g., grass - what you paint away)
    # NORMAL maps = optional, set to None if you don't have them
    BASE_TEXTURE_PATH = r"E:\ArenaTeleport\Art\Ground Tiles\Meadow\Dirt_Texture_01.png"
    TOP_TEXTURE_PATH = r"E:\ArenaTeleport\Art\Ground Tiles\Meadow\Grass_Texture_01.png"
    BASE_NORMAL_PATH = r"E:\ArenaTeleport\Art\Ground Tiles\Meadow\Dirt_Normals_01.png"  # Or None
    TOP_NORMAL_PATH = r"E:\ArenaTeleport\Art\Ground Tiles\Meadow\Grass_Normals_01.png"  # Or None

    print(f"Base texture (bottom): {BASE_TEXTURE_PATH}")
    print(f"Top texture (top):     {TOP_TEXTURE_PATH}")
    if BASE_NORMAL_PATH:
        print(f"Base normal map:       {BASE_NORMAL_PATH}")
    if TOP_NORMAL_PATH:
        print(f"Top normal map:        {TOP_NORMAL_PATH}")
    print()

    if not os.path.exists(BASE_TEXTURE_PATH):
        print(f"ERROR: Base texture not found: {BASE_TEXTURE_PATH}")
        print("Please edit the BASE_TEXTURE_PATH variable in this script")
        return

    if not os.path.exists(TOP_TEXTURE_PATH):
        print(f"ERROR: Top texture not found: {TOP_TEXTURE_PATH}")
        print("Please edit the TOP_TEXTURE_PATH variable in this script")
        return

    # User confirmation
    print("This script will:")
    print("1. Clear the current scene")
    print("2. Create TWO 3x3 grids (base layer + top layer)")
    print("3. Assign unique materials with independent textures")
    print("4. Setup camera and lighting")
    print()
    print("!!! WARNING: This will DELETE all objects in your scene !!!")
    print()
    print("Workflow:")
    print("- Base layer (bottom) = texture that shows through (e.g., dirt)")
    print("- Top layer (above) = texture you paint away (e.g., grass)")
    print("- Paint on top layer to create transitions to base layer")
    print()
    print("To proceed, make sure texture paths are set correctly,")
    print("then run the script.")
    print()

    # Clear scene
    clear_scene()

    # Create collection
    collection = create_collection(COLLECTION_NAME)

    # Create tile grid with TWO layers and normal maps
    base_planes, top_planes = create_tile_grid(
        BASE_TEXTURE_PATH,
        TOP_TEXTURE_PATH,
        BASE_NORMAL_PATH,
        TOP_NORMAL_PATH,
        collection
    )

    # Setup camera and light
    setup_camera_and_light()

    # Configure for texture painting
    setup_texture_paint_mode()

    print()
    print("="*60)
    print("Setup Complete!")
    print("="*60)
    print()
    print("Next steps:")
    print("1. Select a TOP layer tile (e.g., Top_R0C0)")
    print("2. Switch to 'Texture Paint' mode (top-left dropdown)")
    print("3. In Texture Paint mode, go to Image menu > Image Paint Settings")
    print("4. Paint with BLACK to erase/make transparent, WHITE to restore")
    print("5. Painting black removes the top texture, revealing base underneath")
    print("6. Paint transitions on the 8 surrounding tiles")
    print("7. Leave center tile (Top_R1C1) untouched (pure top texture)")
    print("8. Run GroundTileGenerator2.0.py to export tiles")
    print()
    print("Tips:")
    print("- Base_* planes = bottom layer (e.g., dirt) - DON'T paint these")
    print("- Top_* planes = top layer with ALPHA enabled - paint on these!")
    print("- Paint BLACK to make top layer transparent (reveals base)")
    print("- Paint WHITE to restore top layer (covers base)")
    print("- Use soft brush for smooth transitions")
    print("- Each tile has its OWN texture copy - edit independently!")
    print("- Materials already configured with alpha transparency")
    print("="*60)

if __name__ == "__main__":
    main()
