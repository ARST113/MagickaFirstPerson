"""Independent Blender 4.5 headless reopen audit. No saving, no scene edits.

Usage inside Blender:
  blender -b -t 1 --factory-startup --python AuditLoadedBlends.py -- tasks.json report.jsonl
"""
import json
import math
import os
import sys
import traceback

import bpy


def inspect(task):
    output = {"scene": task["scene"], "kind": task["kind"], "path": task["path"],
              "status": "failed", "errors": [], "warnings": []}
    p = task["path"]
    if not os.path.isfile(p):
        output["errors"].append("blend_not_found")
        return output
    try:
        bpy.ops.wm.open_mainfile(filepath=p, load_ui=False)
        objects = [o for o in bpy.data.objects if o.type == "MESH"]
        mesh_count = len(objects)
        faces = sum(len(o.data.polygons) for o in objects)
        vertices = sum(len(o.data.vertices) for o in objects)
        loops = sum(len(o.data.loops) for o in objects)
        uv_layers = sum(len(o.data.uv_layers) for o in objects)
        output["actual"] = {"meshes": mesh_count, "faces": faces,
                            "vertices": vertices, "loops": loops,
                            "uv_layers": uv_layers,
                            "hidden_meshes": sum(bool(o.hide_render) for o in objects)}
        for field in ("meshes", "faces", "vertices", "loops", "uv_layers"):
            expected = task["expected"].get(field)
            if expected is not None and output["actual"][field] != expected:
                output["errors"].append("geometry_{}_mismatch:{}!={}".format(
                    field, output["actual"][field], expected))
        if faces == 0 or mesh_count == 0:
            output["errors"].append("no_mesh_geometry")
        for o in objects:
            for coord in o.matrix_world:
                if any(not math.isfinite(float(v)) for v in coord):
                    output["errors"].append("nonfinite_object_transform:" + o.name)
                    break

        external_files = []
        missing_files = []
        linked_nodes = 0
        for material in bpy.data.materials:
            if not material.use_nodes or material.node_tree is None:
                continue
            for node in material.node_tree.nodes:
                if node.type != "TEX_IMAGE" or node.image is None:
                    continue
                linked_nodes += 1
                img = node.image
                if img.source != "FILE":
                    continue
                actual_path = bpy.path.abspath(img.filepath, library=img.library)
                external_files.append(actual_path)
                if not os.path.isfile(actual_path):
                    missing_files.append(actual_path)
        output["actual"].update({"image_nodes": linked_nodes,
                                  "external_images": len(external_files),
                                  "unique_external_images": len(set(external_files)),
                                  "missing_external_images": len(missing_files)})
        if missing_files:
            output["errors"].append("missing_external_texture:" + str(len(missing_files)))
            output["missing_image_samples"] = missing_files[:4]
        if task["kind"] == "materialized" and linked_nodes < task["expected_image_nodes_min"]:
            output["errors"].append("image_nodes_too_few:{}<{}".format(
                linked_nodes, task["expected_image_nodes_min"]))
        if task["kind"] == "source" and linked_nodes:
            output["warnings"].append("source_blend_contains_linked_image_nodes")
        output["status"] = "verified" if not output["errors"] else "failed"
    except Exception as exc:
        output["errors"].append("blender_exception:" + type(exc).__name__ + ":" + str(exc))
        output["traceback"] = traceback.format_exc()[-3000:]
    return output


def main():
    if "--" not in sys.argv:
        raise SystemExit("missing -- taskfile outputfile")
    args = sys.argv[sys.argv.index("--") + 1:]
    if len(args) != 2:
        raise SystemExit("expected tasks.json and output.jsonl")
    with open(args[0], "r", encoding="utf-8-sig") as f:
        tasks = json.load(f)
    if not isinstance(tasks, list) or not tasks:
        raise SystemExit("task list is empty")
    if os.path.exists(args[1]):
        raise SystemExit("output already exists: " + args[1])
    failed = 0
    with open(args[1], "x", encoding="utf-8") as out:
        for i, task in enumerate(tasks):
            result = inspect(task)
            out.write(json.dumps(result, ensure_ascii=False, sort_keys=True) + "\n")
            out.flush()
            if result["status"] != "verified":
                failed += 1
            print("BLEND_OPEN_AUDIT {}/{} {} {} {}".format(
                i + 1, len(tasks), task["kind"], task["scene"], result["status"]), flush=True)
    print("BLEND_OPEN_AUDIT_FINISH total={} failed={}".format(len(tasks), failed), flush=True)
    return 0 if failed == 0 else 2


if __name__ == "__main__":
    sys.exit(main())
