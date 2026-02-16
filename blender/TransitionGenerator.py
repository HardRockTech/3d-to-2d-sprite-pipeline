"""
Procedural Transition Tile Generator
=====================================

Automatically generates 8 transition tiles from two base textures using algorithmic blending.

Usage:
    python TransitionGenerator.py texture_a.png texture_b.png output_dir/

This creates 9 tiles:
- Center (R1C1): Pure texture_a
- 8 surrounding: Blended transitions to texture_b

Transition Patterns:
    R0C0: Corner (top-left)      R0C1: Edge (top)         R0C2: Corner (top-right)
    R1C0: Edge (left)            R1C1: Center (pure A)    R1C2: Edge (right)
    R2C0: Corner (bottom-left)   R2C1: Edge (bottom)      R2C2: Corner (bottom-right)

Can be used standalone or integrated with Blender workflow.
"""

import argparse
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
import numpy as np

# === CONFIGURATION ===
TILE_SIZE = 64  # Base tile size (will be scaled if needed)
BLEND_SOFTNESS = 8  # Pixels of feathering on blend edges
PIXELATION_FACTOR = 2  # Pixelation to match Blender output

# === TRANSITION MASK GENERATORS ===

def create_edge_mask(size, direction, softness):
    """
    Create a gradient mask for edge transitions.

    Args:
        size: (width, height) tuple
        direction: 'top', 'bottom', 'left', 'right'
        softness: pixels of gradient feathering

    Returns:
        PIL Image (grayscale) - alpha mask
    """
    width, height = size
    mask = Image.new('L', size, 0)
    draw = ImageDraw.Draw(mask)

    if direction == 'top':
        # Gradient from top (texture B) to bottom (texture A)
        for y in range(height):
            if y < softness:
                alpha = int(255 * (softness - y) / softness)
            else:
                alpha = 0
            draw.rectangle([0, y, width, y], fill=alpha)

    elif direction == 'bottom':
        # Gradient from bottom (texture B) to top (texture A)
        for y in range(height):
            if y > height - softness:
                alpha = int(255 * (y - (height - softness)) / softness)
            else:
                alpha = 0
            draw.rectangle([0, y, width, y], fill=alpha)

    elif direction == 'left':
        # Gradient from left (texture B) to right (texture A)
        for x in range(width):
            if x < softness:
                alpha = int(255 * (softness - x) / softness)
            else:
                alpha = 0
            draw.rectangle([x, 0, x, height], fill=alpha)

    elif direction == 'right':
        # Gradient from right (texture B) to left (texture A)
        for x in range(width):
            if x > width - softness:
                alpha = int(255 * (x - (width - softness)) / softness)
            else:
                alpha = 0
            draw.rectangle([x, 0, x, height], fill=alpha)

    return mask

def create_corner_mask(size, corner, softness):
    """
    Create a radial gradient mask for corner transitions.

    Args:
        size: (width, height) tuple
        corner: 'top-left', 'top-right', 'bottom-left', 'bottom-right'
        softness: radius of gradient

    Returns:
        PIL Image (grayscale) - alpha mask
    """
    width, height = size
    mask = Image.new('L', size, 0)

    # Determine corner origin
    if corner == 'top-left':
        origin = (0, 0)
    elif corner == 'top-right':
        origin = (width, 0)
    elif corner == 'bottom-left':
        origin = (0, height)
    elif corner == 'bottom-right':
        origin = (width, height)

    # Create radial gradient
    for y in range(height):
        for x in range(width):
            # Distance from corner
            dx = abs(x - origin[0])
            dy = abs(y - origin[1])
            distance = (dx**2 + dy**2)**0.5

            if distance < softness:
                alpha = int(255 * (softness - distance) / softness)
            else:
                alpha = 0

            mask.putpixel((x, y), alpha)

    return mask

def create_combined_edge_corner_mask(size, edges, corner, softness):
    """
    Create a mask for transitions that combine edge and corner (for corners).

    Args:
        size: (width, height) tuple
        edges: tuple of edge directions (e.g., ('top', 'left') for top-left corner)
        corner: corner type
        softness: gradient softness

    Returns:
        PIL Image (grayscale) - alpha mask
    """
    # Start with corner mask
    mask = create_corner_mask(size, corner, softness * 2)

    # Add edge masks
    for edge in edges:
        edge_mask = create_edge_mask(size, edge, softness)
        # Combine using maximum
        mask = Image.composite(edge_mask, mask, edge_mask)

    return mask

# === TILE GENERATION ===

def blend_textures(texture_a, texture_b, mask):
    """
    Blend two textures using an alpha mask.

    Args:
        texture_a: PIL Image (base texture)
        texture_b: PIL Image (transition texture)
        mask: PIL Image (grayscale mask, 255 = texture_b, 0 = texture_a)

    Returns:
        PIL Image (blended result)
    """
    # Ensure all images are RGBA
    if texture_a.mode != 'RGBA':
        texture_a = texture_a.convert('RGBA')
    if texture_b.mode != 'RGBA':
        texture_b = texture_b.convert('RGBA')

    # Resize mask to match texture size
    if mask.size != texture_a.size:
        mask = mask.resize(texture_a.size, Image.LANCZOS)

    # Blend using mask
    result = Image.composite(texture_b, texture_a, mask)

    return result

def pixelate_image(image, factor):
    """Apply pixelation effect to match Blender output"""
    if factor <= 1:
        return image

    width, height = image.size
    small_size = (max(1, width // factor), max(1, height // factor))

    small = image.resize(small_size, Image.NEAREST)
    pixelated = small.resize((width, height), Image.NEAREST)

    return pixelated

def generate_transition_tiles(texture_a_path, texture_b_path, output_dir, tile_size=None, pixelation_factor=None):
    """
    Generate all 9 transition tiles.

    Args:
        texture_a_path: Path to base texture (center tile)
        texture_b_path: Path to transition texture
        output_dir: Directory to save tiles
        tile_size: Optional target size (uses texture size if None)
        pixelation_factor: Optional pixelation factor (uses global default if None)

    Returns:
        List of generated file paths
    """
    output_dir = Path(output_dir)
    output_dir.mkdir(parents=True, exist_ok=True)

    # Use global default if not specified
    if pixelation_factor is None:
        pixelation_factor = PIXELATION_FACTOR

    # Load textures
    print(f"Loading textures...")
    texture_a = Image.open(texture_a_path)
    texture_b = Image.open(texture_b_path)

    # Ensure same size
    if texture_a.size != texture_b.size:
        print(f"Warning: Texture sizes don't match. Resizing to match texture A.")
        texture_b = texture_b.resize(texture_a.size, Image.LANCZOS)

    # Use texture size if not specified
    if tile_size is None:
        tile_size = texture_a.size
    else:
        # Resize textures to target size
        texture_a = texture_a.resize((tile_size, tile_size), Image.LANCZOS)
        texture_b = texture_b.resize((tile_size, tile_size), Image.LANCZOS)

    size = (tile_size, tile_size)
    softness = max(4, tile_size // 8)  # Adaptive softness based on tile size

    print(f"Tile size: {tile_size}x{tile_size}")
    print(f"Blend softness: {softness}px")
    print(f"Pixelation factor: {pixelation_factor}")
    print()

    generated_files = []

    # Define tile configurations
    # Format: (row, col): (type, params)
    tile_configs = {
        # Corners
        (0, 0): ('corner', ('top-left', ('top', 'left'))),
        (0, 2): ('corner', ('top-right', ('top', 'right'))),
        (2, 0): ('corner', ('bottom-left', ('bottom', 'left'))),
        (2, 2): ('corner', ('bottom-right', ('bottom', 'right'))),

        # Edges
        (0, 1): ('edge', 'top'),
        (1, 0): ('edge', 'left'),
        (1, 2): ('edge', 'right'),
        (2, 1): ('edge', 'bottom'),

        # Center (pure texture A)
        (1, 1): ('pure', None)
    }

    print("Generating tiles...")

    for (row, col), (tile_type, params) in tile_configs.items():
        tile_name = f"R{row}C{col}"

        if tile_type == 'pure':
            # Pure texture A (center tile)
            result = texture_a.copy()
            print(f"  ✓ {tile_name} [Pure texture A]")

        elif tile_type == 'edge':
            # Edge transition
            direction = params
            mask = create_edge_mask(size, direction, softness)
            result = blend_textures(texture_a, texture_b, mask)
            print(f"  ✓ {tile_name} [Edge: {direction}]")

        elif tile_type == 'corner':
            # Corner transition
            corner, edges = params
            mask = create_combined_edge_corner_mask(size, edges, corner, softness)
            result = blend_textures(texture_a, texture_b, mask)
            print(f"  ✓ {tile_name} [Corner: {corner}]")

        # Apply pixelation
        result = pixelate_image(result, pixelation_factor)

        # Save tile
        output_path = output_dir / f"tile_{tile_name}.png"
        result.save(output_path, 'PNG')
        generated_files.append(output_path)

    print()
    print(f"✓ Generated {len(generated_files)} tiles")
    print(f"Output directory: {output_dir}")

    return generated_files

# === MAIN EXECUTION ===
def main():
    parser = argparse.ArgumentParser(
        description='Generate procedural transition tiles from two textures',
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog="""
Examples:
  python TransitionGenerator.py grass.png dirt.png output/grass_to_dirt/
  python TransitionGenerator.py --size 128 cobblestone.png grass.png output/

This generates 9 tiles:
  - R1C1: Pure texture A (center)
  - 8 others: Blended transitions to texture B
        """
    )

    parser.add_argument('texture_a', help='Base texture (center tile)')
    parser.add_argument('texture_b', help='Transition texture')
    parser.add_argument('output_dir', help='Output directory for tiles')
    parser.add_argument('--size', type=int, default=None,
                       help='Target tile size (default: use texture size)')
    parser.add_argument('--pixelation', type=int, default=PIXELATION_FACTOR,
                       help='Pixelation factor (default: 2)')

    args = parser.parse_args()

    # Validate inputs
    if not Path(args.texture_a).exists():
        print(f"ERROR: Texture A not found: {args.texture_a}")
        sys.exit(1)

    if not Path(args.texture_b).exists():
        print(f"ERROR: Texture B not found: {args.texture_b}")
        sys.exit(1)

    print("="*60)
    print("Procedural Transition Tile Generator")
    print("="*60)
    print()
    print(f"Texture A (base): {args.texture_a}")
    print(f"Texture B (transition): {args.texture_b}")
    print(f"Output directory: {args.output_dir}")
    print()

    # Generate tiles
    generated_files = generate_transition_tiles(
        args.texture_a,
        args.texture_b,
        args.output_dir,
        tile_size=args.size,
        pixelation_factor=args.pixelation
    )

    print()
    print("="*60)
    print("Generation Complete!")
    print("="*60)
    print()
    print("You can now:")
    print("1. Review the generated tiles in the output directory")
    print("2. Use them directly, or import into Blender for refinement")
    print("3. Run GroundTileGenerator2.0.py to package them")
    print()

if __name__ == "__main__":
    main()
