"""Read-only Blender scene audit + atomic schema-v1 -> schema-v2 JSON upgrade.

Usage:
  blender -b -t 1 --factory-startup --python blender_reaudit.py -- OBJ EXISTING.blend EXISTING.json

Never saves or modifies a .blend. Existing schema-1 JSON is backed up under a
distinct .bak filename before the validated v2 JSON is published.
"""

import hashlib
import importlib.util
import os
import shutil
import sys
import tempfile
import traceback
from pathlib import Path

import bpy


def file_hash(path):
    hasher = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1048576), b""):
            hasher.update(chunk)
    return hasher.hexdigest()


def main():
    if "--" not in sys.argv:
        raise ValueError("Expected -- INPUT.obj EXISTING.blend EXISTING.json")
    args = sys.argv[sys.argv.index("--") + 1:]
    if len(args) != 3:
        raise ValueError("Expected exactly: INPUT.obj EXISTING.blend EXISTING.json")

    source, blend, report = [Path(arg).resolve() for arg in args]
    for path, extension in ((source, ".obj"), (blend, ".blend"), (report, ".json")):
        if path.suffix.lower() != extension or not path.is_file():
            raise ValueError("Required existing %s file: %s" % (extension, path))
    if len({str(p).casefold() for p in (source, blend, report)}) != 3:
        raise ValueError("Input files must be distinct")

    importer_path = Path(__file__).with_name("blender_import.py")
    spec = importlib.util.spec_from_file_location("magicka_blender_import_qa", str(importer_path))
    if spec is None or spec.loader is None:
        raise ImportError("Cannot load geometry diagnostic implementation")
    qa = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(qa)

    old_data = qa.json.loads(report.read_text(encoding="utf-8"))
    if old_data.get("status") != "ok":
        raise ValueError("Only successful existing Blender scene reports can be reaudited")
    old_schema = old_data.get("schema_version")
    if old_schema == 2:
        print("BLENDER_REAUDIT_ALREADY_SCHEMA2", str(report), flush=True)
        return
    if old_schema != 1:
        raise ValueError("Unsupported source report schema: %r" % old_schema)
    backup = report.with_name(report.name + ".schema1.bak")

    old_report_hash = file_hash(report)
    if backup.exists() and file_hash(backup) != old_report_hash:
        raise FileExistsError(
            "Backup already exists with different bytes; refusing to overwrite: " + str(backup)
        )
    old_blend_hash = file_hash(blend)
    scan = qa.source_obj_scan(source)
    pinned_source = old_data.get("source_obj", {}).get("sha256")
    if not pinned_source or scan["sha256"].lower() != pinned_source.lower():
        raise ValueError("Original source OBJ SHA-256 no longer matches the schema-1 report")
    if str(source).casefold() != str(Path(old_data.get("source_path", "")).resolve()).casefold():
        raise ValueError("Source OBJ path differs from original report")
    if str(blend).casefold() != str(Path(old_data.get("blend_path", "")).resolve()).casefold():
        raise ValueError("Blend path differs from original report")

    result = bpy.ops.wm.open_mainfile(filepath=str(blend), load_ui=False, use_scripts=False)
    if "FINISHED" not in result:
        raise RuntimeError("Blender could not open existing .blend read-only")
    scene = qa.scene_diagnostics(scan)
    preservation = qa.preservation_policy(scan, scene)
    if scan["face_corners_with_uv"] and not any(
        obj["uv_layer_names"] for obj in scene["mesh_objects"]
    ):
        raise ValueError("UVs expected from OBJ were lost in existing .blend")
    if file_hash(blend) != old_blend_hash:
        raise RuntimeError("Existing .blend changed during re-audit; refusing report update")

    updated = dict(old_data)
    updated.update({
        "schema_version": 2,
        "axis_policy": (
            "Magicka native Y-up OBJ XYZ kept as Blender XYZ identity; "
            "diagnostics use Y height and XZ area"
        ),
        "source_obj": scan,
        "imported_scene": scene,
        "report_path": str(report),
        "geometry_preservation": preservation,
        "output_blend_bytes": blend.stat().st_size,
        "re_audit": {
            "source_schema_version": 1,
            "source_report_sha256": old_report_hash,
            "original_report_backup": str(backup),
            "existing_blend_sha256_before_after": old_blend_hash,
            "blend_modified": False,
            "audit_tool": str(Path(__file__).resolve()),
        },
    })

    with tempfile.TemporaryDirectory(prefix=".blender_reaudit_", dir=str(report.parent)) as tmpdir:
        stage_report = Path(tmpdir) / "new_report.json"
        qa.write_json(stage_report, updated)
        if file_hash(report) != old_report_hash:
            raise RuntimeError("Report changed since reading")
        if file_hash(blend) != old_blend_hash:
            raise RuntimeError("Existing .blend was modified during report staging")
        # Preserve a separate durable copy of the old JSON before replacing
        # the report in ONE atomic operation. A crash cannot leave the report
        # missing between rename-to-backup and installing the new JSON.
        if not backup.exists():
            stage_backup = Path(tmpdir) / "schema1.backup"
            shutil.copyfile(str(report), str(stage_backup))
            if file_hash(stage_backup) != old_report_hash or backup.exists():
                raise RuntimeError("Backup bytes changed or backup created concurrently")
            os.replace(str(stage_backup), str(backup))
        if file_hash(report) != old_report_hash:
            raise RuntimeError("Report changed just before atomic replacement")
        os.replace(str(stage_report), str(report))
    print(
        "BLENDER_REAUDIT_OK",
        "schema=2",
        "candidate_count=%s" % scene["boundary"]["candidate_count"],
        str(report),
        flush=True,
    )


if __name__ == "__main__":
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.exit(1)
