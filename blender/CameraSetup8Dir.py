"""
Camera Setup for 8-Direction Rendering
=======================================

Reusable module for setting up cameras for UO-style 8-direction isometric rendering.
Can be imported by other Blender scripts or run standalone.

Usage in other scripts:
    import CameraSetup8Dir
    camera = CameraSetup8Dir.setup_isometric_camera()
    CameraSetup8Dir.point_camera_at_origin()

Usage standalone:
    Run this script in Blender to setup the camera for the current scene.
"""

import bpy
import math

# === DIRECTION DEFINITIONS ===
DIRECTIONS_8 = {
    0: {"name": "S",  "angle": 0,    "display": "South"},
    1: {"name": "SE", "angle": 45,   "display": "Southeast"},
    2: {"name": "E",  "angle": 90,   "display": "East"},
    3: {"name": "NE", "angle": 135,  "display": "Northeast"},
    4: {"name": "N",  "angle": 180,  "display": "North"},
    5: {"name": "NW", "angle": 225,  "display": "Northwest"},
    6: {"name": "W",  "angle": 270,  "display": "West"},
    7: {"name": "SW", "angle": 315,  "display": "Southwest"}
}

# === DEFAULT CAMERA SETTINGS ===
DEFAULT_CAMERA_DISTANCE = 30.0    # Distance from origin
DEFAULT_CAMERA_HEIGHT = 25.0       # Height above ground
DEFAULT_CAMERA_ANGLE = 30.0        # Elevation angle (degrees)
DEFAULT_FOCAL_LENGTH = 80          # mm

def setup_isometric_camera(
    name="Camera",
    distance=DEFAULT_CAMERA_DISTANCE,
    height=DEFAULT_CAMERA_HEIGHT,
    elevation_angle=DEFAULT_CAMERA_ANGLE,
    focal_length=DEFAULT_FOCAL_LENGTH
):
    """
    Create or update camera for isometric UO-style rendering.

    Args:
        name: Camera object name
        distance: Distance from origin
        height: Height above ground plane
        elevation_angle: Camera elevation angle in degrees
        focal_length: Lens focal length in mm

    Returns:
        Camera object
    """
    # Get or create camera
    if name in bpy.data.objects:
        camera = bpy.data.objects[name]
    else:
        bpy.ops.object.camera_add()
        camera = bpy.context.active_object
        camera.name = name

    # Configure camera type
    camera.data.type = 'PERSP'
    camera.data.lens = focal_length

    # Calculate isometric position
    # Standard UO isometric: 45° azimuth, 30° elevation
    azimuth_rad = math.radians(45)
    elevation_rad = math.radians(elevation_angle)

    # Calculate camera position
    # Using spherical coordinates: (r, θ, φ)
    # where r = distance, θ = azimuth, φ = elevation
    camera.location.x = distance * math.cos(azimuth_rad)
    camera.location.y = -distance * math.sin(azimuth_rad)
    camera.location.z = height

    # Calculate rotation to point at origin
    # For isometric view: 30° pitch, 0° roll, 45° yaw
    camera.rotation_euler.x = elevation_rad
    camera.rotation_euler.y = 0
    camera.rotation_euler.z = azimuth_rad

    # Set as active camera
    bpy.context.scene.camera = camera

    print(f"Camera '{name}' configured for isometric rendering")
    print(f"  Position: ({camera.location.x:.2f}, {camera.location.y:.2f}, {camera.location.z:.2f})")
    print(f"  Rotation: ({math.degrees(camera.rotation_euler.x):.1f}°, "
          f"{math.degrees(camera.rotation_euler.y):.1f}°, "
          f"{math.degrees(camera.rotation_euler.z):.1f}°)")

    return camera

def point_camera_at_target(camera, target_location=(0, 0, 0)):
    """
    Point camera at specific target location.

    Args:
        camera: Camera object
        target_location: (x, y, z) tuple
    """
    # Calculate direction vector
    direction = (
        target_location[0] - camera.location.x,
        target_location[1] - camera.location.y,
        target_location[2] - camera.location.z
    )

    # Calculate rotation angles
    # This uses Track-To constraint approach
    rot_quat = direction_to_rotation(direction)
    camera.rotation_euler = rot_quat.to_euler()

    print(f"Camera pointed at ({target_location[0]}, {target_location[1]}, {target_location[2]})")

def direction_to_rotation(direction):
    """Convert direction vector to quaternion rotation"""
    import mathutils
    # Normalize direction
    dir_normalized = mathutils.Vector(direction).normalized()
    # Create rotation quaternion
    # Camera points along -Z axis by default
    rot_quat = dir_normalized.to_track_quat('-Z', 'Y')
    return rot_quat

def create_camera_rig(character_object, distance=DEFAULT_CAMERA_DISTANCE):
    """
    Create a camera rig that follows a character.
    Useful for animated camera movements.

    Args:
        character_object: The character to follow
        distance: Distance from character

    Returns:
        (camera, empty) tuple
    """
    # Create empty at character position
    bpy.ops.object.empty_add(location=character_object.location)
    empty = bpy.context.active_object
    empty.name = f"CameraTarget_{character_object.name}"

    # Create camera
    camera = setup_isometric_camera(
        name=f"Camera_{character_object.name}",
        distance=distance
    )

    # Add Track-To constraint
    constraint = camera.constraints.new(type='TRACK_TO')
    constraint.target = empty
    constraint.track_axis = 'TRACK_NEGATIVE_Z'
    constraint.up_axis = 'UP_Y'

    print(f"Camera rig created for '{character_object.name}'")

    return camera, empty

def rotate_character_for_direction(character, direction_num):
    """
    Rotate character to face specified direction.

    Args:
        character: Character object
        direction_num: Direction index (0-7)

    Returns:
        Angle in radians
    """
    if direction_num not in DIRECTIONS_8:
        raise ValueError(f"Invalid direction: {direction_num} (must be 0-7)")

    direction_info = DIRECTIONS_8[direction_num]
    angle_deg = direction_info["angle"]
    angle_rad = math.radians(angle_deg)

    # Set rotation (Z-axis for top-down rotation)
    character.rotation_euler[2] = angle_rad

    # Update scene
    bpy.context.view_layer.update()

    print(f"Character '{character.name}' rotated to {direction_info['display']} ({angle_deg}°)")

    return angle_rad

def test_camera_setup():
    """
    Test function to verify camera setup.
    Creates a test cube and sets up camera.
    """
    print("\n=== Testing Camera Setup ===")

    # Create test cube if not exists
    if "TestCube" not in bpy.data.objects:
        bpy.ops.mesh.primitive_cube_add(location=(0, 0, 1))
        cube = bpy.context.active_object
        cube.name = "TestCube"
    else:
        cube = bpy.data.objects["TestCube"]

    # Setup camera
    camera = setup_isometric_camera()

    # Test all 8 directions
    print("\nTesting 8 directions:")
    for dir_num, dir_info in DIRECTIONS_8.items():
        rotate_character_for_direction(cube, dir_num)
        print(f"  Direction {dir_num}: {dir_info['display']} - {dir_info['angle']}°")

    # Reset to South
    rotate_character_for_direction(cube, 0)

    print("\n=== Camera Setup Test Complete ===")

# === STANDALONE EXECUTION ===
if __name__ == "__main__":
    print("\n" + "="*60)
    print("Running CameraSetup8Dir.py")
    print("="*60)

    # Setup camera for current scene
    setup_isometric_camera()

    # Run test if requested
    # Uncomment to test:
    # test_camera_setup()

    print("\nCamera setup complete!")
    print("="*60)
