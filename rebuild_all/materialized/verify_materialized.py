"""No-Blender, read-only, SHA-based audit of all materialized Magicka scenes.

Usage from game root:
    python materialized/verify_materialized.py

Writes NEW JSON and CSV summary files inside materialized/ only.
Does not edit any source .blend, XNB, PNG or per-scene report.
"""
import csv
import hashlib
import json
import os
import sys
from collections import Counter
from pathlib import Path
from pathlib import PureWindowsPath

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
GAME = ROOT.parent.parent
VERIFICATION = ROOT / "verification" / "results"
PNG_ROOT = ROOT / "textures" / "png"
LEVEL_TEXTURES = GAME / "Content" / "Levels" / "Textures"
SCENES = HERE / "scenes"
REPORTS = HERE / "reports"
HASHES = {}


def read_json(path):
    with Path(path).open("r", encoding="utf-8-sig") as stream:
        return json.load(stream)


def sha256(path):
    path = Path(path).resolve(strict=True)
    if not path.is_file():
        raise ValueError("Not a file: " + str(path))
    key = str(path).casefold()
    if key in HASHES:
        return HASHES[key]
    d = hashlib.sha256()
    with path.open("rb") as file:
        for chunk in iter(lambda: file.read(1024 * 1024), b""):
            d.update(chunk)
    result = (d.hexdigest().upper(), path.stat().st_size)
    HASHES[key] = result
    return result


def within(path, parent):
    try:
        Path(path).resolve().relative_to(Path(parent).resolve())
        return True
    except ValueError:
        return False


def verify_scene(source):
    scene = source["scene"]
    rel = Path(*PureWindowsPath(scene).parts).with_suffix("")
    dest = SCENES / rel.with_suffix(".blend")
    report_path = REPORTS / rel.with_suffix(".materials.json")
    row = {
        "scene": scene,
        "status": "failed_closed",
        "error": "",
        "source_blend_sha256": "",
        "materialized_blend_sha256": "",
        "source_blend_bytes": 0,
        "materialized_blend_bytes": 0,
        "material_roots": 0,
        "diffuse0_linked": 0,
        "diffuse0_unlinked": 0,
        "unique_png_in_scene": 0,
        "animated_t0_only": False,
    }
    try:
        if not (within(dest, HERE) and within(report_path, HERE)):
            raise ValueError("Output destination outside materialized folder")
        record = read_json(report_path)
        if record["schema"] != "magicka-materialized-diffuse0-v1" or record["status"] != "ok":
            raise ValueError("Missing successful materialized report")
        actual_output, size_output = sha256(dest)
        if actual_output != record["output_blend"]["sha256"].upper():
            raise ValueError("New .blend SHA differs from recorded materialization")
        if size_output != record["output_blend"]["bytes"]:
            raise ValueError("New .blend byte size differs from recorded materialization")
        if Path(record["output_blend"]["path"]).resolve() != dest.resolve():
            raise ValueError("Materialization points to a different output .blend")
        original = Path(source["artifacts"]["blend"]["path"])
        original_sha, original_size = sha256(original)
        if original_sha != source["artifacts"]["blend"]["sha256"].upper():
            raise ValueError("Original scene differs from pre-materialization 142-scene verifier")
        if original_sha != record["input_blend"]["sha256"].upper():
            raise ValueError("Original scene SHA differs from materializer's source hash")
        if original_sha != record["original_blend_sha256_unchanged"].upper():
            raise ValueError("Original scene was not preserved according to save report")
        if original_size != record["input_blend"]["bytes"]:
            raise ValueError("Original scene byte size differs from materializer's source size")
        if not record["readback_saved_blend_passed"] or not record["all_linked_images_exist_and_uv_verified"]:
            raise ValueError("Saved output was not reopened with verified nodes, UVs and PNGs")
        if not record["saved_geometry_identical_to_source_by_counts"]:
            raise ValueError("Geometry count invariant failed")
        source_geometry = record["source_geometry"]
        blueprint = read_json(source["artifacts"]["blender_report"]["path"])["imported_scene"]
        if (source_geometry["meshes"] != blueprint["mesh_object_count"] or
            source_geometry["vertices"] != blueprint["mesh_vertices"] or
            source_geometry["faces"] != blueprint["mesh_faces"] or
            source_geometry["loops"] != blueprint["mesh_face_corners"]):
            raise ValueError("Mesh counts differ from original Blender schema-2 report")
        actual_export_sha, _ = sha256(source["artifacts"]["export_json"]["path"])
        if actual_export_sha != record["source_export_json"].upper():
            raise ValueError("Source export metadata changed since materialization")
        if sha256(source["artifacts"]["xnb"]["path"])[0] != record["source_original_xnb"].upper():
            raise ValueError("Original level XNB changed since materialization")
        materials = record["materials"]
        if len(materials) != record["exported_material_count"]:
            raise ValueError("Root material count mismatch")
        if sum(bool(material["linked"]) for material in materials) != record["materialized_diffuse0_count"]:
            raise ValueError("Linked diffuse0 root count mismatch")
        if sum(not bool(material["linked"]) for material in materials) != record["unlinked_diffuse0_count"]:
            raise ValueError("Unlinked diffuse0 root count mismatch")
        png_unique = set()
        for material in materials:
            if not material["linked"]:
                continue
            if material["diffuse0"]["status"] != "PROVEN_EXACT_SOURCE_AND_PNG":
                raise ValueError("Linked material does not have source-proven diffuse0")
            png_path = Path(material["diffuse0"]["decoded_png"])
            xnb_path = Path(material["diffuse0"]["source_xnb"])
            if not within(png_path, PNG_ROOT) or not within(xnb_path, LEVEL_TEXTURES):
                raise ValueError("Linked image or original texture is outside trusted source root")
            if xnb_path.relative_to(LEVEL_TEXTURES).with_suffix(".png") != png_path.relative_to(PNG_ROOT):
                raise ValueError("XNB/PNG paths are not exact relative mirrors")
            if sha256(png_path)[0] != material["diffuse0"]["png_sha256"].upper():
                raise ValueError("Linked decoded PNG has changed: " + str(png_path))
            if sha256(xnb_path)[0] != material["diffuse0"]["source_sha256"].upper():
                raise ValueError("Linked original XNB texture has changed: " + str(xnb_path))
            if not material.get("uv_layer_used"):
                raise ValueError("Linked material has no UV layer proof")
            for mesh in material["meshes"]:
                if (material["uv_layer_used"] not in mesh["uv_layer_names"] or
                    mesh["uv_loops"] != mesh["mesh_loops"]):
                    raise ValueError("Material UV layer is missing or has inconsistent loop count")
            png_unique.add(str(png_path).lower())
        if len(png_unique) != record["unique_linked_png_count"]:
            raise ValueError("Unique PNG count differs from materializer report")
        animated = record.get("animated_static_first_frame_only", False)
        if animated:
            if (scene.lower() != "highlands\\hl_s2.xml" or
                record["materialized_diffuse0_count"] != 0 or
                record["animated_source_t0_meshes"] != 15 or
                len(record.get("animated_original_hidden_materials", [])) != 2):
                raise ValueError("Animated source snapshot/unlinked/no-hidden-substitution requirements not met")
        row.update({
            "status": "verified",
            "source_blend_sha256": original_sha,
            "materialized_blend_sha256": actual_output,
            "source_blend_bytes": original_size,
            "materialized_blend_bytes": size_output,
            "material_roots": len(materials),
            "diffuse0_linked": record["materialized_diffuse0_count"],
            "diffuse0_unlinked": record["unlinked_diffuse0_count"],
            "unique_png_in_scene": len(png_unique),
            "animated_t0_only": animated,
        })
    except Exception as error:
        row["error"] = str(error)
    return row


def main():
    manifests = sorted(VERIFICATION.glob("verify_all_scenes_*.json"), key=lambda p: p.stat().st_mtime_ns)
    audited = None
    for path in reversed(manifests):
        candidate = read_json(path)
        if (candidate["summary"]["verified_scene_rows"] == 142 and
            candidate["summary"]["failed_closed_scene_rows"] == 0 and
            len(candidate["scenes"]) == 142):
            audited = candidate
            break
    if audited is None:
        raise RuntimeError("No independently verified 142-scene source manifest found")
    rows = [verify_scene(scene) for scene in audited["scenes"]]
    success = [r for r in rows if r["status"] == "verified"]
    failure = [r for r in rows if r["status"] != "verified"]
    total_linked = sum(r["diffuse0_linked"] for r in success)
    total_unlinked = sum(r["diffuse0_unlinked"] for r in success)
    output = {
        "schema": "magicka-all142-materialized-sha-audit-v1",
        "source_independent_142_scene_verifier": audited["source_manifest"]["path"],
        "scenes_expected": 142,
        "scenes_verified": len(success),
        "scenes_failed": len(failure),
        "materialized_diffuse0_root_assignments": total_linked,
        "unlinked_original_root_materials": total_unlinked,
        "all_original_blend_shas_unchanged": not failure,
        "linked_png_shas_and_uv_report_verified": not failure,
        "animated_highlands_t0_only": True,
        "files": rows,
    }
    timestamp = __import__("datetime").datetime.now(__import__("datetime").timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
    json_out = HERE / ("final_materialized_verify_" + timestamp + ".json")
    csv_out = HERE / ("final_materialized_verify_" + timestamp + ".csv")
    if json_out.exists() or csv_out.exists():
        raise FileExistsError("Refusing overwrite of existing final audit")
    json_out.write_text(json.dumps(output, indent=2) + "\n", encoding="utf-8")
    with csv_out.open("w", encoding="utf-8-sig", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
    print("FINAL_MATERIALIZED_AUDIT JSON", json_out)
    print("FINAL_MATERIALIZED_AUDIT CSV", csv_out)
    print("RESULT verified=%d failed=%d linked_roots=%d unlinked_roots=%d" %
          (len(success), len(failure), total_linked, total_unlinked))
    if failure:
        for row in failure[:12]:
            print("FAILED", row["scene"], row["error"])
        sys.exit(1)


if __name__ == "__main__":
    main()
