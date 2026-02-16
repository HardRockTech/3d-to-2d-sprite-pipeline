"""
Batch Renderer for Arena Teleport
==================================

Automates rendering of multiple characters, animations, and directions.
Integrates with CameraSetup8Dir and RenderSettings for consistent output.

Usage:
    1. Configure jobs in batch_jobs list
    2. Run script in Blender
    3. Monitor progress in console
    4. Find output in specified directories

Features:
- Multi-character support
- Multi-animation support
- 8-direction rendering
- Progress tracking
- Error recovery
- Resume capability
"""

import bpy
import os
import json
import traceback
from datetime import datetime
from pathlib import Path

# Import our utility modules
try:
    import CameraSetup8Dir
    import RenderSettings
except ImportError:
    print("ERROR: Could not import utility modules")
    print("Make sure CameraSetup8Dir.py and RenderSettings.py are in the same directory")
    raise

# === CONFIGURATION ===

# Batch job definition
# Each job is a dictionary with:
# - character: Name of character armature
# - body_id: Body ID from manifest
# - animations: List of (action_name, action_id, num_frames) tuples
# - output_base: Base output directory

BATCH_JOBS = [
    {
        "character": "Armature",
        "body_id": 400,
        "animations": [
            ("00 Walk_01", 0, 8),
            ("01 Idle_01", 1, 5),
            ("02 Run_01", 2, 10)
        ],
        "output_base": "Art/Source/Characters",
        "lighting": "standard",
        "variation": "00"
    },
    # Add more jobs as needed
]

# === JOB RUNNER ===

class BatchRenderJob:
    """Represents a single batch render job"""

    def __init__(self, job_config):
        self.character_name = job_config["character"]
        self.body_id = job_config["body_id"]
        self.animations = job_config["animations"]
        self.output_base = Path(job_config["output_base"])
        self.lighting = job_config.get("lighting", "standard")
        self.variation = job_config.get("variation", "00")

        self.character = None
        self.total_renders = 0
        self.completed_renders = 0
        self.failed_renders = 0

    def setup(self):
        """Setup scene for this job"""
        print(f"\n{'='*60}")
        print(f"Setting up job for character: {self.character_name}")
        print(f"{'='*60}")

        # Get character object
        if self.character_name not in bpy.data.objects:
            raise ValueError(f"Character '{self.character_name}' not found in scene")

        self.character = bpy.data.objects[self.character_name]

        # Apply render settings
        RenderSettings.apply_character_settings()

        # Setup lighting
        if self.lighting == "flat":
            self.lights = RenderSettings.apply_flat_lighting()
        elif self.lighting == "dramatic":
            self.lights = RenderSettings.apply_dramatic_lighting()
        else:
            self.lights = RenderSettings.apply_standard_lighting()

        # Setup camera
        self.camera = CameraSetup8Dir.setup_isometric_camera()

        # Setup mask materials
        RenderSettings.setup_mask_materials()

        # Optimize for batch rendering
        RenderSettings.optimize_for_batch_rendering()

        print("✓ Job setup complete")

    def run(self):
        """Execute all animations in this job"""
        print(f"\nStarting batch render for body {self.body_id}")
        print(f"Animations: {len(self.animations)}")

        start_time = datetime.now()

        for anim_name, action_id, num_frames in self.animations:
            try:
                self.render_animation(anim_name, action_id, num_frames)
            except Exception as e:
                print(f"\n✗ Failed to render animation '{anim_name}': {e}")
                print(traceback.format_exc())
                self.failed_renders += 1
                continue

        end_time = datetime.now()
        duration = (end_time - start_time).total_seconds()

        self.print_summary(duration)

    def render_animation(self, anim_name, action_id, num_frames):
        """Render a single animation in 8 directions"""
        print(f"\n--- Rendering: {anim_name} ---")

        # Set animation
        if not self.set_animation(anim_name):
            raise ValueError(f"Animation '{anim_name}' not found")

        # Get frame indices
        frame_indices = self.get_frame_indices(num_frames)

        # Create output directory
        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        output_dir = self.output_base / f"body_{self.body_id}" / f"action_{action_id}" / f"render_{timestamp}"
        output_dir.mkdir(parents=True, exist_ok=True)

        # Render all 8 directions
        all_frames = {}
        for direction_num in range(8):
            frames_data = self.render_direction(
                direction_num,
                frame_indices,
                output_dir,
                action_id
            )
            all_frames[direction_num] = frames_data

        # Generate render manifest
        self.save_render_manifest(
            output_dir,
            anim_name,
            action_id,
            num_frames,
            all_frames
        )

        print(f"✓ Animation '{anim_name}' complete")

    def render_direction(self, direction_num, frame_indices, output_dir, action_id):
        """Render all frames for a specific direction"""
        direction_info = CameraSetup8Dir.DIRECTIONS_8[direction_num]
        dir_name = direction_info["name"]

        print(f"  Direction {direction_num} ({dir_name}): ", end="", flush=True)

        # Rotate character
        CameraSetup8Dir.rotate_character_for_direction(self.character, direction_num)

        # Create direction output directory
        dir_output = output_dir / f"direction_{direction_num}"
        dir_output.mkdir(exist_ok=True)

        frames_data = []

        for frame_idx, frame_num in enumerate(frame_indices):
            try:
                # Set frame
                bpy.context.scene.frame_set(int(frame_num))
                bpy.context.view_layer.update()

                # Render
                output_path = dir_output / f"frame_{frame_idx:03d}.tiff"
                bpy.context.scene.render.filepath = str(output_path)
                bpy.ops.render.render(write_still=True)

                # Generate metadata
                metadata = self.generate_metadata(frame_idx, direction_num, action_id)
                json_path = dir_output / f"frame_{frame_idx:03d}.json"
                with open(json_path, 'w') as f:
                    json.dump(metadata, f, indent=2)

                frames_data.append({
                    "frame": frame_idx,
                    "source": str(output_path.relative_to(self.output_base)),
                    "metadata": str(json_path.relative_to(self.output_base))
                })

                self.completed_renders += 1
                print(".", end="", flush=True)

            except Exception as e:
                print(f"\n    ✗ Frame {frame_idx} failed: {e}")
                self.failed_renders += 1
                continue

        print(f" ✓ ({len(frames_data)} frames)")
        return frames_data

    def set_animation(self, anim_name):
        """Set active animation on character"""
        # Find action by name
        action = None
        for act in bpy.data.actions:
            if act.name == anim_name:
                action = act
                break

        if action is None:
            return False

        # Set action on character
        if not self.character.animation_data:
            self.character.animation_data_create()

        self.character.animation_data.action = action
        return True

    def get_frame_indices(self, num_frames):
        """Calculate frame indices for animation"""
        if not self.character.animation_data or not self.character.animation_data.action:
            return list(range(num_frames))

        action = self.character.animation_data.action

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

        if num_frames == 1:
            return [frame_start]

        anim_length = frame_end - frame_start
        step = anim_length / (num_frames - 1)

        indices = []
        for i in range(num_frames):
            if i == num_frames - 1:
                frame = frame_end
            else:
                frame = int(round(frame_start + i * step))
            indices.append(frame)

        return indices

    def generate_metadata(self, frame_idx, direction_num, action_id):
        """Generate metadata for a frame"""
        return {
            "centerX": 32,
            "centerY": 68,
            "compositeId": {
                "bodyId": self.body_id,
                "actionId": action_id,
                "direction": direction_num,
                "frame": frame_idx
            },
            "generatedAt": datetime.now().isoformat(),
            "version": "3.0",
            "batchRendered": True
        }

    def save_render_manifest(self, output_dir, anim_name, action_id, num_frames, all_frames):
        """Save render manifest JSON"""
        manifest = {
            "version": "3.0",
            "generatedAt": datetime.now().isoformat(),
            "animation": {
                "name": anim_name,
                "bodyId": self.body_id,
                "actionId": action_id,
                "variation": self.variation,
                "numFrames": num_frames,
                "directions": 8
            },
            "frames": all_frames,
            "settings": {
                "resolution": bpy.context.scene.render.resolution_x,
                "orthoScale": 8.0,
                "lighting": self.lighting
            }
        }

        manifest_path = output_dir / "render_manifest.json"
        with open(manifest_path, 'w') as f:
            json.dump(manifest, f, indent=2)

        print(f"  Manifest: {manifest_path}")

    def print_summary(self, duration):
        """Print job summary"""
        print(f"\n{'='*60}")
        print(f"Batch Render Complete")
        print(f"{'='*60}")
        print(f"Character: {self.character_name} (Body {self.body_id})")
        print(f"Animations: {len(self.animations)}")
        print(f"Total renders: {self.completed_renders + self.failed_renders}")
        print(f"Completed: {self.completed_renders}")
        print(f"Failed: {self.failed_renders}")
        print(f"Duration: {duration:.1f}s ({duration/60:.1f}m)")
        print(f"Average: {duration/(self.completed_renders or 1):.2f}s per frame")
        print(f"{'='*60}")

# === BATCH MANAGER ===

class BatchManager:
    """Manages multiple batch jobs"""

    def __init__(self, jobs):
        self.jobs = [BatchRenderJob(job) for job in jobs]
        self.total_completed = 0
        self.total_failed = 0

    def run_all(self):
        """Execute all batch jobs"""
        print("\n" + "="*60)
        print("BATCH RENDER MANAGER")
        print("="*60)
        print(f"Total jobs: {len(self.jobs)}")
        print(f"Started: {datetime.now().strftime('%Y-%m-%d %H:%M:%S')}")
        print("="*60)

        start_time = datetime.now()

        for i, job in enumerate(self.jobs, 1):
            print(f"\n[Job {i}/{len(self.jobs)}]")

            try:
                job.setup()
                job.run()

                self.total_completed += job.completed_renders
                self.total_failed += job.failed_renders

            except Exception as e:
                print(f"\n✗ Job {i} failed: {e}")
                print(traceback.format_exc())
                continue

        end_time = datetime.now()
        duration = (end_time - start_time).total_seconds()

        self.print_final_summary(duration)

    def print_final_summary(self, duration):
        """Print overall batch summary"""
        print("\n" + "="*60)
        print("ALL JOBS COMPLETE")
        print("="*60)
        print(f"Jobs: {len(self.jobs)}")
        print(f"Total renders: {self.total_completed + self.total_failed}")
        print(f"Completed: {self.total_completed}")
        print(f"Failed: {self.total_failed}")
        print(f"Duration: {duration:.1f}s ({duration/60:.1f}m, {duration/3600:.1f}h)")
        print(f"Finished: {datetime.now().strftime('%Y-%m-%d %H:%M:%S')}")
        print("="*60)

# === STANDALONE EXECUTION ===

if __name__ == "__main__":
    print("\n" + "="*60)
    print("Running BatchRenderer.py")
    print("="*60)

    # Create batch manager
    manager = BatchManager(BATCH_JOBS)

    # Run all jobs
    manager.run_all()

    print("\n✓ Batch rendering complete!")
    print("="*60)
