"""Render non-native, geometry-only overview of saved Magicka Blender projects.

The camera is an automatic Y-up orthographic view, not a native game camera.
Blender source projects are never saved, materials are changed only in memory.
Do not infer native alpha/depth, physical collision or completed reconstruction
from the presence of an overview thumbnail.

Usage:
  blender -b -t 2 --factory-startup --disable-autoexec
          --python RenderSourceOverview.py -- tasks.json output_dir
"""
from __future__ import annotations

import hashlib
import json
import math
import os
from pathlib import Path
import sys
import time
import traceback

import bpy
from mathutils import Matrix, Vector


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def bbox_world(objects):
    pts = []
    for obj in objects:
        for corner in obj.bound_box:
            p = obj.matrix_world @ Vector(corner)
            if all(math.isfinite(x) for x in p):
                pts.append(p)
    if not pts:
        raise ValueError("No finite mesh bounding-box corners")
    low = Vector(tuple(min(p[k] for p in pts) for k in range(3)))
    high = Vector(tuple(max(p[k] for p in pts) for k in range(3)))
    return low, high


def source_emission():
    images = 0
    plain = 0
    for mat in bpy.data.materials:
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        links = mat.node_tree.links
        image = next((n for n in nodes if n.type == "TEX_IMAGE" and n.image), None)
        output = next((n for n in nodes if n.type == "OUTPUT_MATERIAL"), None)
        if output is None:
            output = nodes.new("ShaderNodeOutputMaterial")
        emission = nodes.new("ShaderNodeEmission")
        emission.inputs["Strength"].default_value = 1.0
        if image is not None:
            links.new(image.outputs["Color"], emission.inputs["Color"])
            images += 1
        else:
            emission.inputs["Color"].default_value = (0.55, 0.53, 0.52, 1.0)
            plain += 1
        links.new(emission.outputs[0], output.inputs["Surface"])
        mat.use_backface_culling = False
    return images, plain


def camera_at(center: Vector, span: float):
    camera_data = bpy.data.cameras.new("R8 overview Y-up ortho")
    camera_data.type = "ORTHO"
    camera_data.ortho_scale = span * 1.55
    camera_data.clip_start = 0.1
    camera_data.clip_end = max(1000.0, span * 10)
    camera = bpy.data.objects.new("R8 overview Y-up ortho", camera_data)
    bpy.context.scene.collection.objects.link(camera)
    eye = center + Vector((span * 0.85, span * 0.9, span * 0.85))
    forward = (center - eye).normalized()
    hint = Vector((0, 1, 0))
    right = forward.cross(hint).normalized()
    up = right.cross(forward).normalized()
    camera.matrix_world = Matrix.Translation(eye) @ Matrix((right, up, -forward)).transposed().to_4x4()
    bpy.context.scene.camera = camera


def run(task, root: Path):
    start = time.monotonic()
    path = Path(task["path"])
    name = task["name"]
    result = {
        "name": name,
        "scene": task["scene"],
        "status": "failed",
        "source_blend": str(path),
        "preview_path": str(root / (name + ".png")),
        "automated_camera_only": True,
        "native_lighting_and_alpha_verified": False,
    }
    try:
        if sha256(path) != task["sha256"]:
            raise ValueError("Blender source changed since catalog manifest")
        bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False, use_scripts=False)
        meshes = [obj for obj in bpy.data.objects if obj.type == "MESH" and not obj.hide_render]
        if not meshes:
            raise ValueError("No visible original meshes")
        lower, upper = bbox_world(meshes)
        span = max((upper - lower).x, (upper - lower).y, (upper - lower).z, 2.0)
        center = (lower + upper) / 2.0
        textured, plain = source_emission()
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 1
        scene.cycles.max_bounces = 0
        scene.render.resolution_x = 640
        scene.render.resolution_y = 360
        scene.render.resolution_percentage = 100
        scene.render.image_settings.file_format = "PNG"
        scene.render.film_transparent = False
        scene.render.filepath = result["preview_path"]
        scene.render.threads_mode = "FIXED"
        scene.render.threads = 2
        scene.view_settings.view_transform = "Standard"
        scene.world = scene.world or bpy.data.worlds.new("R8 black backdrop")
        scene.world.use_nodes = True
        bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
        bg.inputs["Color"].default_value = (0, 0, 0, 1)
        bg.inputs["Strength"].default_value = 0.0
        camera_at(center, span)
        bpy.ops.render.render(write_still=True)
        output = Path(result["preview_path"])
        if not output.is_file() or output.stat().st_size < 512:
            raise ValueError("Render did not create a valid preview")
        if sha256(path) != task["sha256"]:
            raise ValueError("Source Blender project changed during preview")
        result.update(
            status="rendered_needs_human_visual_review",
            bbox_min=list(lower),
            bbox_max=list(upper),
            span=span,
            mesh_objects=len(meshes),
            faces=sum(len(o.data.polygons) for o in meshes),
            material_images=textured,
            untextured_materials=plain,
            preview_sha256=sha256(output),
        )
    except Exception as e:
        result["error"] = type(e).__name__ + ": " + str(e)
        result["traceback"] = traceback.format_exc()[-1500:]
    result["seconds"] = round(time.monotonic() - start, 2)
    return result


def main():
    if "--" not in sys.argv:
        raise SystemExit("Expected -- tasks.json output_dir")
    args = sys.argv[sys.argv.index("--") + 1 :]
    if len(args) != 2:
        raise SystemExit("Expected tasks.json output_dir")
    tasks_path = Path(args[0]).resolve()
    output_dir = Path(args[1]).resolve()
    if output_dir.exists():
        raise SystemExit("Output directory already exists: " + str(output_dir))
    output_dir.mkdir(parents=True)
    tasks = json.loads(tasks_path.read_text(encoding="utf-8-sig"))
    if not isinstance(tasks, list) or not tasks:
        raise SystemExit("Tasks must be a nonempty list")
    failures = 0
    with (output_dir / "results.jsonl").open("x", encoding="utf-8") as stream:
        for i, task in enumerate(tasks, 1):
            result = run(task, output_dir)
            stream.write(json.dumps(result, ensure_ascii=False) + "\n")
            stream.flush()
            if result["status"] != "rendered_needs_human_visual_review":
                failures += 1
            print(
                "SOURCE_OVERVIEW",
                i,
                len(tasks),
                task["scene"],
                result["status"],
                flush=True,
            )
    print("SOURCE_OVERVIEW_FINISH", len(tasks), "failed", failures, flush=True)
    return 0 if failures == 0 else 2


if __name__ == "__main__":
    sys.exit(main())
