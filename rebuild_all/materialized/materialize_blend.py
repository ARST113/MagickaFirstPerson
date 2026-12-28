"""Materialize EXACT native diffuse0 XNB references in a NEW Blender copy.

Blender 4.5:
    blender.exe -b -t 1 --factory-startup --python materialize_blend.py -- \
       INPUT.blend INPUT.mesh_report.json INPUT.export.json \
       INPUT-original-level.xnb OUTPUT.blend OUTPUT.materials.json

Only changes the newly saved copy. Missing/ambiguous texture provenance
remains unlinked and is reported, never replaced by guessed material names.
"""
import hashlib
import json
import os
import re
import sys
import tempfile
import traceback
from pathlib import Path, PureWindowsPath

import bpy

SCHEMA = "magicka-materialized-diffuse0-v1"
EXPECTED_SUFFIXES = (".blend", ".json", ".json", ".xnb", ".blend", ".json")
_file_hash_cache = {}


def digest(path):
    path = Path(path).resolve(strict=True)
    key = str(path).lower()
    stat = path.stat()
    if key in _file_hash_cache:
        cached = _file_hash_cache[key]
        if stat.st_size != cached["bytes"] or stat.st_mtime_ns != cached["mtime_ns"]:
            raise RuntimeError("Input file was modified during audit: %s" % path)
        return cached
    h = hashlib.sha256()
    with path.open("rb") as file:
        for block in iter(lambda: file.read(1024 * 1024), b""):
            h.update(block)
    stat2 = path.stat()
    if stat.st_size != stat2.st_size or stat.st_mtime_ns != stat2.st_mtime_ns:
        raise RuntimeError("Input file was modified while hashing: %s" % path)
    item = {
        "path": str(path), "sha256": h.hexdigest(),
        "bytes": stat.st_size, "mtime_ns": stat.st_mtime_ns,
    }
    _file_hash_cache[key] = item
    return item


def within(path, folder):
    try:
        Path(path).resolve().relative_to(Path(folder).resolve())
        return True
    except (ValueError, OSError):
        return False


def read_json(path):
    with open(path, "r", encoding="utf-8-sig") as file:
        return json.load(file)


def write_json(path, obj):
    with open(path, "w", encoding="utf-8") as file:
        json.dump(obj, file, ensure_ascii=False, indent=2, allow_nan=False)
        file.write("\n")


def args():
    if "--" not in sys.argv:
        raise ValueError("Six arguments required after Blender -- separator")
    values = sys.argv[sys.argv.index("--") + 1:]
    if len(values) != 6:
        raise ValueError(
            "Expected INPUT.blend INPUT.mesh_report.json INPUT.export.json "
            "INPUT-original-level.xnb OUTPUT.blend OUTPUT.materials.json"
        )
    paths = [Path(v).resolve() for v in values]
    for path, suffix in zip(paths, EXPECTED_SUFFIXES):
        if path.suffix.lower() != suffix:
            raise ValueError("Incorrect input/output extension: %s" % path)
    for path in paths[:4]:
        if not path.is_file():
            raise FileNotFoundError("Source artifact missing: %s" % path)
    for path in paths[4:]:
        if path.exists() or not path.parent.is_dir():
            raise FileExistsError("Output must be a new file under an existing directory: %s" % path)
    if len(set(str(p).casefold() for p in paths)) != len(paths):
        raise ValueError("All input/output paths must be distinct")
    materialized_dir = Path(__file__).resolve().parent
    if not all(within(path, materialized_dir) for path in paths[4:]):
        raise ValueError("Output paths must stay inside rebuild_all/materialized/")
    return paths


def checked_source_and_png(raw_ref, model_xnb, level_tex_root, png_root):
    """Resolve the EXACT original XNB reference relative to source level XNB.

    Do not normalize basename or try alternate parent depths. The reference is
    source/model-relative and can resolve to Content/Models; that is OUT_OF_SCOPE.
    """
    if not isinstance(raw_ref, str) or not raw_ref:
        return {"status": "NO_DIFFUSE0"}
    if (":" in raw_ref or raw_ref.startswith(("\\", "/")) or
            raw_ref.endswith((".png", ".xnb")) or
            re.search(r"[\x00-\x1f*?<>|]", raw_ref)):
        return {"status": "INVALID_SOURCE_REF", "raw": raw_ref}
    parts = raw_ref.replace("/", "\\").split("\\")
    if not parts or any(not part or part == "." for part in parts):
        return {"status": "INVALID_SOURCE_REF", "raw": raw_ref}
    source = (model_xnb.parent / Path(*parts)).with_suffix(".xnb").resolve()
    resolved = {"raw": raw_ref, "source_xnb": str(source)}
    if not within(source, level_tex_root):
        resolved["status"] = "OUT_OF_SCOPE_OR_INVALID"
        return resolved
    rel = source.relative_to(level_tex_root)
    png = png_root / rel.with_suffix(".png")
    resolved["relative_from_levels_textures"] = rel.as_posix()
    resolved["decoded_png"] = str(png)
    if not source.is_file():
        resolved["status"] = "SOURCE_XNB_MISSING"
    elif not png.is_file():
        resolved["status"] = "PNG_MISSING"
        resolved["source_sha256"] = digest(source)["sha256"]
    else:
        resolved["status"] = "PROVEN_EXACT_SOURCE_AND_PNG"
        resolved["source_sha256"] = digest(source)["sha256"]
        resolved["png_sha256"] = digest(png)["sha256"]
        resolved["png_bytes"] = png.stat().st_size
    return resolved


def source_mesh_counts():
    meshes = [ob for ob in bpy.data.objects if ob.type == "MESH"]
    return {
        "meshes": len(meshes),
        "vertices": sum(len(ob.data.vertices) for ob in meshes),
        "faces": sum(len(ob.data.polygons) for ob in meshes),
        "loops": sum(len(ob.data.loops) for ob in meshes),
        "uv_layers": sum(len(ob.data.uv_layers) for ob in meshes),
    }


def get_material_uses():
    mapping = {}
    for ob in bpy.data.objects:
        if ob.type != "MESH":
            continue
        mesh = ob.data
        if len(mesh.polygons) == 0:
            continue
        by_slot = {}
        for face in mesh.polygons:
            by_slot[face.material_index] = by_slot.get(face.material_index, 0) + 1
        for slot_index, face_count in by_slot.items():
            if slot_index >= len(mesh.materials):
                raise RuntimeError("Mesh has unassigned material slot: %s" % ob.name)
            material = mesh.materials[slot_index]
            if material is None:
                raise RuntimeError("Missing mesh material: %s" % ob.name)
            group = mapping.setdefault(material.name, [])
            group.append({
                "mesh": ob.name, "faces": face_count,
                "uv_layer_names": [layer.name for layer in mesh.uv_layers],
                "uv_loops": len(mesh.uv_layers[0].data) if mesh.uv_layers else 0,
                "mesh_loops": len(mesh.loops),
            })
    return mapping


def create_diffuse_texture(material, image, uv_map):
    # Original imported material is a placeholder. Save changes to an output
    # copy ONLY; never create fake normal maps, diffuse1 or shader parameters.
    material.use_nodes = True
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    output.location = (460.0, 0.0)
    surface = nodes.new("ShaderNodeBsdfPrincipled")
    surface.location = (170.0, 0.0)
    texture = nodes.new("ShaderNodeTexImage")
    texture.location = (-380.0, 0.0)
    texture.image = image
    texture.extension = "REPEAT"
    texture.interpolation = "Linear"
    uv = nodes.new("ShaderNodeUVMap")
    uv.uv_map = uv_map
    uv.location = (-650.0, 0.0)
    links.new(uv.outputs["UV"], texture.inputs["Vector"])
    links.new(texture.outputs["Color"], surface.inputs["Base Color"])
    links.new(texture.outputs["Alpha"], surface.inputs["Alpha"])
    links.new(surface.outputs["BSDF"], output.inputs["Surface"])
    image.colorspace_settings.name = "sRGB"
    material.diffuse_color = (1.0, 1.0, 1.0, 1.0)


def assert_connected(material_name, image_path, uv_map):
    material = bpy.data.materials.get(material_name)
    if material is None or not material.use_nodes:
        raise RuntimeError("Material missing after output reload: " + material_name)
    image_nodes = [node for node in material.node_tree.nodes if node.type == "TEX_IMAGE"]
    if len(image_nodes) != 1 or image_nodes[0].image is None:
        raise RuntimeError("Expected one actual Image Texture node in " + material_name)
    image = image_nodes[0].image
    actual_path = Path(bpy.path.abspath(image.filepath)).resolve()
    if str(actual_path).lower() != str(image_path).lower() or not actual_path.is_file():
        raise RuntimeError("Saved image path is missing/incorrect in " + material_name)
    if len([n for n in material.node_tree.nodes if n.type == "UVMAP" and n.uv_map == uv_map]) != 1:
        raise RuntimeError("Explicit source UVMap not stored in " + material_name)
    nodes = material.node_tree.nodes
    principled = [n for n in nodes if n.type == "BSDF_PRINCIPLED"]
    if len(principled) != 1 or not principled[0].inputs["Base Color"].is_linked:
        raise RuntimeError("Diffuse node is disconnected from Base Color: " + material_name)
    if not image_nodes[0].inputs["Vector"].is_linked:
        raise RuntimeError("Image Texture node lacks explicit UV input: " + material_name)
    if image.size[0] <= 0 or image.size[1] <= 0:
        raise RuntimeError("Image has no readable dimensions: " + material_name)
    return {"image_dimensions": [int(image.size[0]), int(image.size[1])]}


def run():
    original_blend, original_report, export_json, model_xnb, output_blend, output_report = args()
    root = Path(__file__).resolve().parent.parent
    game_root = root.parent.parent
    tex_root = (game_root / "Content" / "Levels" / "Textures").resolve()
    png_root = (root / "textures" / "png").resolve()
    if not within(model_xnb, game_root / "Content" / "Levels") or not png_root.is_dir():
        raise RuntimeError("Original model or decoded PNG source tree outside approved roots")
    source_report = read_json(original_report)
    original_export = read_json(export_json)
    if source_report.get("schema_version") != 2 or source_report.get("status") != "ok":
        raise RuntimeError("Only a source Blender scene with successful schema-2 QA is supported")
    if str(Path(source_report.get("blend_path", "")).resolve()).lower() != str(original_blend).lower():
        raise RuntimeError("Blender QA points to a different original .blend")
    source_obj = Path(source_report.get("source_path", "")).resolve()
    if not source_obj.is_file() or digest(source_obj)["sha256"].lower() != source_report["source_obj"]["sha256"].lower():
        raise RuntimeError("Original Blender scene's OBJ SHA-256 no longer matches disk")
    if str(original_export.get("source_file", "")).lower() != model_xnb.name.lower() or (
        original_export.get("source_sha256", "").lower() != digest(model_xnb)["sha256"].lower()
    ):
        raise RuntimeError("Exporter source XNB SHA/filename does not match original model")
    if original_export.get("obj", "").lower() != source_obj.name.lower():
        if not (model_xnb.name.lower() == "hl_s2.xnb" and
                source_obj.name.lower() == "hl_s2.obj" and
                original_export.get("obj", "") == "hl_s2_animated_v2.obj"):
            raise RuntimeError("Source OBJ and export JSON do not describe the same asset")
    animated = (model_xnb.name.lower() == "hl_s2.xnb" and
                original_export.get("obj", "") == "hl_s2_animated_v2.obj")
    if not animated and original_export.get("coordinate_transform") != "none; source XNA XYZ and winding":
        raise RuntimeError("Original coordinates not identity; refusing materialization")
    if animated and (
        float(original_export.get("animated_pose_time_seconds", -1)) != 0.0 or
        len(original_export.get("objects", [])) != 15 or
        int(original_export.get("object_count", -1)) != 15 or
        int(original_export.get("source_top_animated_level_parts", -1)) != 4 or
        int(original_export.get("source_recursive_animated_parts", -1)) != 16 or
        int(original_export.get("triangles", -1)) != 48409 or
        int(original_export.get("vertices", -1)) != 82015 or
        int(original_export.get("uv0", -1)) != 82015 or
        original_export.get("mtl") != "hl_s2_animated_v2.mtl"
    ):
        raise RuntimeError("AnimatedLevelPart t=0 model schema/provenance not established")
    exporter_dir = export_json.parent.resolve()
    if exporter_dir != source_obj.parent.resolve():
        raise RuntimeError("Export JSON and imported OBJ must be in the same source directory")
    mtl_path = exporter_dir / str(original_export.get("mtl", ""))
    if not mtl_path.is_file():
        raise RuntimeError("Exporter source MTL missing or name mismatch")
    if animated:
        alias = exporter_dir / "hl_s2.mtl"
        if not alias.is_file() or digest(mtl_path)["sha256"] != digest(alias)["sha256"]:
            raise RuntimeError("Animated source MTL alias does not match exported material")
    elif mtl_path.name != source_obj.stem + ".mtl":
        raise RuntimeError("Static exporter MTL name does not match source scene")
    old_bytes = digest(original_blend)
    report = {
        "schema": SCHEMA,
        "status": "failed",
        "blender": bpy.app.version_string,
        "input_blend": {k: v for k, v in old_bytes.items() if k != "mtime_ns"},
        "source_export_json": digest(export_json)["sha256"],
        "source_original_xnb": digest(model_xnb)["sha256"],
        "source_original_mtl": digest(mtl_path)["sha256"],
        "source_original_obj": digest(source_obj)["sha256"],
        "source_qa_report": digest(original_report)["sha256"],
        "input_obj_path": str(source_obj),
        "source_model_xnb": str(model_xnb),
        "png_source_root": str(png_root),
        "diffuse_slot": "diffuse0_only",
        "source_path_resolution": "exact original model XNB directory + raw xnb_ref; no basename fallback",
        "other_texture_roles": "not materialized; may require original game shader reconstruction",
        "animated_static_first_frame_only": animated,
    }

    if "FINISHED" not in bpy.ops.wm.open_mainfile(
            filepath=str(original_blend), load_ui=False, use_scripts=False):
        raise RuntimeError("Unable to load original Blender scene")
    base_geometry = source_mesh_counts()
    expected = source_report["imported_scene"]
    if (base_geometry["meshes"] != expected["mesh_object_count"] or
        base_geometry["faces"] != expected["mesh_faces"] or
        base_geometry["vertices"] != expected["mesh_vertices"] or
        base_geometry["loops"] != expected["mesh_face_corners"]):
        raise RuntimeError("Original Blender geometry differs from source schema-2 report")
    material_uses = get_material_uses()
    root_names = set()
    items = []
    image_cache = {}
    roots = original_export.get("objects", []) if animated else original_export.get("roots", [])
    hidden_materials = []
    for root_entry in roots:
        if root_entry.get("exported") is not True:
            if not animated:
                continue
        name = str(root_entry.get("name", "")) if animated else str(root_entry.get("material", ""))
        if name in root_names or name not in material_uses:
            raise RuntimeError("Duplicate/unused/unknown exact exported material: " + name)
        root_names.add(name)
        material = bpy.data.materials.get(name)
        if material is None:
            raise RuntimeError("Original material missing: " + name)
        refs = [entry for entry in root_entry.get("texture_refs", []) if entry.get("role") == "diffuse0"]
        if animated and refs:
            raise RuntimeError("Unverified diffuse0 role unexpectedly appeared in animated object")
        if len(refs) > 1:
            raise RuntimeError("Ambiguous multiple diffuse0 role refs in " + name)
        ref = str(refs[0].get("xnb_ref", "")) if refs else ""
        source = checked_source_and_png(ref, model_xnb, tex_root, png_root)
        uses = material_uses[name]
        uv_layers = set()
        for use in uses:
            if len(use["uv_layer_names"]) > 0:
                uv_layers.add(use["uv_layer_names"][0])
        item = {
            "material": name, "root_id": root_entry.get("id", name),
            "uv0_exported": root_entry.get("uv0_exported"),
            "meshes": uses, "diffuse0": source,
            "linked": False,
        }
        if animated:
            item["skip_reason"] = "ANIMATED_SHARED_EFFECT_HAS_NO_SOURCE_PROVEN_DIFFUSE0_ROLE"
            item["native_shared_effect_id"] = root_entry.get("shared_effect_id")
            item["original_visible_in_game"] = root_entry.get("visible_in_game")
            if root_entry.get("visible_in_game") is False:
                if len(uses) != 1:
                    raise RuntimeError("Cannot exactly identify hidden original animated mesh: " + name)
                ob = bpy.data.objects.get(uses[0]["mesh"])
                if ob is None or ob.type != "MESH":
                    raise RuntimeError("Hidden original animated mesh missing: " + name)
                ob.hide_render = True
                ob.hide_viewport = True
                hidden_materials.append(name)
            items.append(item)
            continue
        if source["status"] == "PROVEN_EXACT_SOURCE_AND_PNG":
            if root_entry.get("uv0_exported") is not True:
                item["skip_reason"] = "ROOT_UV0_NOT_EXPORTED"
            elif (len(uv_layers) != 1 or
                  any(not u["uv_layer_names"] or
                      u["uv_loops"] != u["mesh_loops"] for u in uses)):
                item["skip_reason"] = "MESH_UV_LAYER_MISSING_OR_INCONSISTENT"
            else:
                uv = next(iter(uv_layers))
                png = Path(source["decoded_png"]).resolve()
                png_key = str(png).casefold()
                if png_key not in image_cache:
                    image = bpy.data.images.load(str(png), check_existing=True)
                    if image.size[0] <= 0 or image.size[1] <= 0:
                        raise RuntimeError("Unreadable image: " + str(png))
                    image.filepath = str(png)
                    image_cache[png_key] = image
                create_diffuse_texture(material, image_cache[png_key], uv)
                item["linked"] = True
                item["uv_layer_used"] = uv
                item["image_dimensions"] = [
                    int(image_cache[png_key].size[0]), int(image_cache[png_key].size[1])
                ]
        items.append(item)
    extra_materials = set(material_uses) - root_names
    if extra_materials:
        raise RuntimeError("Scene contains material IDs not backed by exporter roots: %r" %
                           sorted(extra_materials))
    if not items:
        raise RuntimeError("No exported roots available for materialization")
    if not any(item["linked"] for item in items) and not animated:
        if any(item["diffuse0"]["status"] != "NO_DIFFUSE0" for item in items):
            raise RuntimeError("No exactly resolved diffuse0 images; refusing an unproven texture mapping")
    if source_mesh_counts() != base_geometry:
        raise RuntimeError("Geometry changed during material wiring (forbidden)")

    bpy.context.preferences.filepaths.use_relative_paths = False
    with tempfile.TemporaryDirectory(prefix=".materialize_stage_", dir=str(output_blend.parent)) as tmp:
        stage_blend = Path(tmp) / "stage.blend"
        stage_report = Path(tmp) / "stage.report.json"
        result = bpy.ops.wm.save_as_mainfile(
            filepath=str(stage_blend), check_existing=False, relative_remap=False
        )
        if "FINISHED" not in result or not stage_blend.is_file():
            raise RuntimeError("Could not save staged Blender copy")
        stage_digest = digest(stage_blend)
        # Essential verification: re-open the newly SAVED copy, prove all image
        # nodes retained actual absolute paths, valid UVMap, and are connected.
        if "FINISHED" not in bpy.ops.wm.open_mainfile(
                filepath=str(stage_blend), load_ui=False, use_scripts=False):
            raise RuntimeError("Cannot re-open staged Blender copy")
        if source_mesh_counts() != base_geometry:
            raise RuntimeError("Geometry changed in staged .blend")
        for item in items:
            if not item["linked"]:
                continue
            check = assert_connected(
                item["material"], item["diffuse0"]["decoded_png"], item["uv_layer_used"]
            )
            if check["image_dimensions"] != item["image_dimensions"]:
                raise RuntimeError("PNG dimensions changed in staged blend")
            linked_png = Path(item["diffuse0"]["decoded_png"])
            if digest(linked_png)["sha256"] != item["diffuse0"]["png_sha256"]:
                raise RuntimeError("Linked PNG changed while materializing")
        if animated:
            for item in items:
                if item["material"] not in hidden_materials:
                    continue
                ob = bpy.data.objects.get(item["meshes"][0]["mesh"])
                if ob is None or not ob.hide_render or not ob.hide_viewport:
                    raise RuntimeError("Initially hidden original animated mesh became visible on save")
        if digest(original_blend)["sha256"] != old_bytes["sha256"]:
            raise RuntimeError("Original .blend changed during materialization")
        report.update({
            "status": "ok",
            "output_blend": {
                "path": str(output_blend), "bytes": stage_digest["bytes"],
                "sha256": stage_digest["sha256"],
            },
            "source_geometry": base_geometry,
            "saved_geometry_identical_to_source_by_counts": True,
            "materials": items,
            "exported_material_count": len(items),
            "materialized_diffuse0_count": sum(int(item["linked"]) for item in items),
            "unlinked_diffuse0_count": sum(int(not item["linked"]) for item in items),
            "unique_linked_png_count": len(image_cache),
            "animated_original_hidden_materials": hidden_materials,
            "animated_source_t0_meshes": len(items) if animated else None,
            "source_has_no_proven_diffuse0_roles": bool(
                not any(item["linked"] for item in items)
            ),
            "all_linked_images_exist_and_uv_verified": True,
            "readback_saved_blend_passed": True,
            "original_blend_sha256_unchanged": old_bytes["sha256"],
        })
        write_json(stage_report, report)
        if output_blend.exists() or output_report.exists():
            raise FileExistsError("Destination appeared during materialization")
        os.replace(str(stage_blend), str(output_blend))
        try:
            os.replace(str(stage_report), str(output_report))
        except Exception:
            output_blend.unlink()
            raise
    print(
        "MATERIALIZATION_OK linked=%d unlinked=%d image_files=%d output=%s report=%s" %
        (report["materialized_diffuse0_count"], report["unlinked_diffuse0_count"],
         report["unique_linked_png_count"], output_blend, output_report),
        flush=True,
    )


if __name__ == "__main__":
    try:
        run()
    except Exception:
        traceback.print_exc()
        sys.exit(1)
