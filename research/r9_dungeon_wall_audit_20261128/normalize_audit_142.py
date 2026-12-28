import argparse
import collections
import csv
import json
import math
import re
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent
PROJECT = ROOT.parents[1]
ASSEMBLED = PROJECT / "research" / "r8_blender_all" / "assembled_142"
CATALOG = ASSEMBLED / "scene_catalog_142.csv"
CONTENT = PROJECT.parent / "Content" / "Levels"
VARIANT_NAMES = {"original": "OriginalTextured", "experimental": "ExperimentalInterior"}


def load(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def dig(value, *keys, default=None):
    for key in keys:
        if not isinstance(value, dict) or key not in value:
            return default
        value = value[key]
    return value


def first(*values, default=None):
    for value in values:
        if value is not None:
            return value
    return default


def number(value, default=0.0):
    try:
        result = float(value)
        return result if math.isfinite(result) else default
    except (TypeError, ValueError):
        return default


def integer(value, default=0):
    try:
        return int(value)
    except (TypeError, ValueError):
        return default


def sequence(value):
    return value if isinstance(value, list) else []


def text_of(value):
    if isinstance(value, str):
        return value
    if isinstance(value, dict):
        return " ".join(text_of(v) for v in value.values())
    if isinstance(value, list):
        return " ".join(text_of(v) for v in value)
    return ""


def relative(path):
    try:
        return str(Path(path).resolve().relative_to(ROOT.resolve()))
    except (ValueError, OSError):
        return str(path)


def variant_name(value):
    return VARIANT_NAMES.get(str(value or "").lower(), value or "OriginalTextured")


def source_variants():
    result = []
    specs = [
        ("pack01", "audit_pack01.json", "scenes"),
        ("pack02", "pack02_summary.json", "scenes"),
        ("pack03", "audit_pack03.json", "scenes"),
        ("pack05", "audit_results.json", "results"),
        ("pack06", "audit_results.json", "variants"),
        ("pack07", "audit_results.json", "variants"),
    ]
    for pack, filename, key in specs:
        path = ROOT / pack / filename
        data = load(path)
        for index, record in enumerate(data.get(key, [])):
            result.append({
                "pack": pack,
                "record": record,
                "evidence_file": relative(path),
                "json_pointer": "/%s/%d" % (key, index),
            })

    path = ROOT / "pack04" / "pack04_results.json"
    for index, summary in enumerate(load(path).get("variant_summaries", [])):
        evidence_path = Path(summary["evidence_json"])
        record = load(evidence_path)
        record["_summary"] = summary
        result.append({
            "pack": "pack04",
            "record": record,
            "evidence_file": relative(evidence_path),
            "json_pointer": "/variant_summaries/%d" % index,
        })

    path = ROOT / "pack08" / "audit_results.json"
    data = load(path)
    for scene_index, scene in enumerate(data.get("results", [])):
        for variant_index, record in enumerate(scene.get("variants", [])):
            result.append({
                "pack": "pack08",
                "record": record,
                "evidence_file": relative(path),
                "json_pointer": "/results/%d/variants/%d" % (scene_index, variant_index),
            })
    supplemental = ROOT / "pack06" / "ru_s2_missing_audit.json"
    if supplemental.is_file():
        record = load(supplemental).get("result")
        if not isinstance(record, dict):
            raise RuntimeError("Supplemental ru_s2 audit has no result object")
        result.append({
            "pack": "pack06",
            "record": record,
            "evidence_file": relative(supplemental),
            "json_pointer": "/result",
        })
    return result


def expected_variants(catalog):
    expected = {}
    for row in catalog:
        scene = row["scene"]
        stem = scene[:-4] if scene.lower().endswith(".xml") else scene
        expected[(scene.lower(), "OriginalTextured")] = ASSEMBLED / "OriginalTextured" / (stem + ".blend")
    for path in (ASSEMBLED / "ExperimentalInterior").glob("**/*.blend"):
        stem = path.relative_to(ASSEMBLED / "ExperimentalInterior").as_posix()[:-6]
        expected[(stem.lower() + ".xml", "ExperimentalInterior")] = path
    return expected


def xml_context(scene):
    path = CONTENT / scene
    result = {
        "path": str(path),
        "exists": path.is_file(),
        "parse_ok": False,
        "indoor_values": [],
        "light_definition_elements": 0,
        "enable_light_elements": 0,
        "disable_light_elements": 0,
        "enable_light_ids": [],
        "disable_light_ids": [],
        "start_of_level_disable_light_ids": [],
        "trigger_light_actions": [],
        "lighting_scope": "XML_ACTIONS_ONLY_NATIVE_LIGHT_DEFINITIONS_ARE_NOT_IN_XML",
    }
    if not path.is_file():
        return result
    try:
        tree = ET.parse(path)
    except (ET.ParseError, OSError) as error:
        result["parse_error"] = str(error)
        return result
    result["parse_ok"] = True
    enable_ids, disable_ids, start_disable_ids = set(), set(), set()

    def ids_for(element):
        attrs = {key.rsplit("}", 1)[-1].lower(): value for key, value in element.attrib.items()}
        raw = first(attrs.get("id"), attrs.get("name"), attrs.get("light"), element.text.strip() if element.text else "")
        return [part.strip() for part in str(raw or "").split(",") if part.strip()]

    for element in tree.getroot().iter():
        tag = element.tag.rsplit("}", 1)[-1].lower()
        if tag == "indoor":
            attrs = {key.rsplit("}", 1)[-1].lower(): value for key, value in element.attrib.items()}
            value = first(attrs.get("value"), attrs.get("enabled"), element.text.strip() if element.text else None)
            if value is not None:
                result["indoor_values"].append(str(value))
        elif tag == "light":
            result["light_definition_elements"] += 1
        elif tag in {"enablelight", "disablelight"}:
            ids = ids_for(element)
            if tag == "enablelight":
                result["enable_light_elements"] += 1
                enable_ids.update(ids)
            else:
                result["disable_light_elements"] += 1
                disable_ids.update(ids)

    for trigger in tree.getroot().iter():
        if trigger.tag.rsplit("}", 1)[-1].lower() != "trigger":
            continue
        trigger_id = trigger.attrib.get("id", "")
        enabled, disabled = set(), set()
        for action in trigger.iter():
            tag = action.tag.rsplit("}", 1)[-1].lower()
            if tag == "enablelight":
                enabled.update(ids_for(action))
            elif tag == "disablelight":
                disabled.update(ids_for(action))
        if enabled or disabled:
            result["trigger_light_actions"].append({
                "trigger_id": trigger_id,
                "enable_light_ids": sorted(enabled),
                "disable_light_ids": sorted(disabled),
            })
            if trigger_id.lower() in {"startoflevel", "start", "levelstart"}:
                start_disable_ids.update(disabled)
    result["enable_light_ids"] = sorted(enable_ids)
    result["disable_light_ids"] = sorted(disable_ids)
    result["start_of_level_disable_light_ids"] = sorted(start_disable_ids)
    return result


def completeness(pack, record):
    if pack == "pack01":
        opened = record.get("opened") is True
        unchanged = record.get("hash_unchanged") is True
    elif pack == "pack02":
        opened = record.get("opened") is True
        unchanged = record.get("source_sha256_matches_catalog") is True and record.get("source_sha256_actual") == record.get("source_sha256_after_audit")
    elif pack == "pack03":
        opened = record.get("status") == "opened"
        unchanged = record.get("source_unchanged") is True
    elif pack == "pack04":
        integrity = record.get("integrity", {})
        opened = integrity.get("opened") is True
        unchanged = integrity.get("sha_match_catalog_and_after") is True
    elif pack == "pack05":
        opened = record.get("blender_open_pass") is True
        unchanged = record.get("source_unchanged") is True
    elif pack == "pack06":
        opened = record.get("status") == "verified"
        unchanged = record.get("source_unchanged") is True
    elif pack == "pack07":
        opened = record.get("open_ok") is True and record.get("audit_complete") is True
        unchanged = record.get("hash_unchanged") is True
    else:
        opened = record.get("opened") is True
        unchanged = record.get("sha256_unchanged") is True
    errors = sequence(record.get("errors"))
    return opened, unchanged, errors


def geometry_metrics(pack, record):
    metrics = record.get("compact_metrics", {})
    geometry = record.get("geometry", {})
    counts = record.get("counts", {})
    mesh = record.get("mesh", {})
    normals = record.get("normals", {})
    triangles = first(
        counts.get("visible_triangles"), counts.get("visible_faces"),
        geometry.get("triangles"), geometry.get("visible_triangles"),
        geometry.get("triangles_evaluated_render_visible"), geometry.get("visible_faces"),
        geometry.get("render_visible_faces"), geometry.get("faces"),
        metrics.get("visible_triangles"), record.get("visible_faces"),
        mesh.get("faces_visible"), mesh.get("faces_all"), default=0,
    )
    wall_area = first(
        counts.get("wall_like_area_m2"),
        dig(geometry, "visible_surface_area_by_normal_class", "wall_like"),
        dig(geometry, "visible_surface_area_by_normal_class_m2", "wall_like"),
        geometry.get("large_wall_area_m2"),
        dig(geometry, "surface_area_m2", "wall"),
        dig(geometry, "surface_area_m2", "wall_like"),
        dig(normals, "vertical", "area"),
        metrics.get("visible_wall_area_m2"), default=0,
    )
    floor_area = first(
        counts.get("horizontal_up_area_m2"),
        dig(geometry, "visible_surface_area_by_normal_class", "floor_like"),
        dig(geometry, "visible_surface_area_by_normal_class_m2", "floor_like"),
        geometry.get("large_floor_area_m2"),
        dig(geometry, "surface_area_m2", "floor"),
        dig(normals, "up", "area"),
        metrics.get("visible_floor_area_m2"), default=0,
    )
    ceiling_area = first(
        counts.get("horizontal_down_area_m2"),
        dig(geometry, "visible_surface_area_by_normal_class", "ceiling_like"),
        dig(geometry, "visible_surface_area_by_normal_class_m2", "ceiling_like"),
        geometry.get("large_ceiling_area_m2"),
        dig(geometry, "surface_area_m2", "ceiling"),
        dig(normals, "down", "area"),
        metrics.get("visible_ceiling_area_m2"), default=0,
    )
    return {
        "visible_triangles": integer(triangles),
        "hidden_triangles": integer(first(counts.get("hidden_triangles"), geometry.get("hidden_mesh_faces"), counts.get("hidden_faces"), default=0)),
        "wall_area_m2": round(number(wall_area), 4),
        "floor_area_m2": round(number(floor_area), 4),
        "ceiling_area_m2": round(number(ceiling_area), 4),
    }


def material_metrics(pack, record):
    materials = record.get("materials", {})
    if not isinstance(materials, dict):
        materials = {}
    geometry = record.get("geometry", {})
    counts = record.get("counts", {})
    metrics = record.get("compact_metrics", {})
    missing_images = first(
        len(sequence(materials.get("missing_texture_files"))),
        len(sequence(materials.get("used_materials_with_missing_reachable_images"))),
        len(sequence(materials.get("used_materials_missing_base_image"))),
        materials.get("missing_image_material_faces"),
        metrics.get("missing_image_materials"), default=0,
    )
    if pack == "pack02":
        missing_images = sum(integer(item.get("missing_image_nodes")) for item in sequence(materials.get("details")))
    if pack == "pack03":
        missing_images = integer(first(geometry.get("missing_used_reachable_image_nodes"), geometry.get("missing_image_nodes"), default=0))
    if pack == "pack07" and isinstance(record.get("materials"), dict):
        missing_images = sum(len(sequence(item.get("missing_images"))) for item in record["materials"].values() if isinstance(item, dict))
    black_area = first(
        materials.get("black_base_shell_area_m2"),
        materials.get("black_without_emission_area"),
        metrics.get("black_or_disconnected_architecture_area_m2"), default=0,
    )
    black_faces = first(
        materials.get("black_without_emission_faces"),
        geometry.get("black_or_disabled_material_faces"),
        materials.get("used_black_base_materials"),
        materials.get("black_base_no_texture"), default=0,
    )
    if pack == "pack06":
        black_faces = integer(round(number(materials.get("black_material_face_fraction")) * number(materials.get("visible_faces"))))
    disconnected = first(
        materials.get("missing_output_or_surface_link"),
        materials.get("surface_unlinked_used"),
        materials.get("disconnected_surface_faces"),
        geometry.get("materials_without_connected_surface"), default=0,
    )
    without_material = first(
        materials.get("visible_faces_without_material"),
        materials.get("faces_without_material"),
        materials.get("unassigned_material_faces"),
        materials.get("polygons_without_material"),
        geometry.get("faces_without_material"), default=0,
    )
    textured_without_uv = geometry.get("textured_faces_without_uv_area_m2")
    textured_without_uv_area = sum(number(v) for v in textured_without_uv.values()) if isinstance(textured_without_uv, dict) and textured_without_uv else None
    no_uv_area = first(
        textured_without_uv_area,
        materials.get("no_uv_area_m2"), default=0,
    )
    if pack == "pack02":
        no_uv_area = sum(number(item.get("no_uv_area_m2")) for item in sequence(materials.get("details")))
    faces_without_uv = first(
        materials.get("visible_faces_without_uv"),
        geometry.get("faces_on_meshes_without_uv"),
        geometry.get("render_visible_faces_without_active_render_uv"), default=0,
    )
    degenerate_uv = 0
    uv = record.get("uv", {})
    if isinstance(uv, dict):
        degenerate_uv = integer(first(uv.get("visible_faces_with_degenerate_uv"), uv.get("uv_degenerate_polygons_visible"), default=0))
    if pack == "pack04":
        for check in sequence(record.get("checks")):
            if check.get("id") == "uv_degenerate_polygons":
                degenerate_uv = integer(dig(check, "evidence", "uv_degenerate_polygons_visible", default=0))
    text = text_of([record.get("findings"), record.get("defects"), record.get("critical_findings"), dig(record, "assessment", "defects", default=[])])
    if re.search(r"degenerate\s+uv|uv\s+degenerate", text, re.I):
        degenerate_uv = max(degenerate_uv, 1)
    untextured_materials = 0
    untextured_area = 0.0
    if pack == "pack01":
        untextured_materials = integer(materials.get("without_image_nodes"))
    elif pack == "pack02":
        untextured_materials = sum(integer(item.get("image_texture_nodes")) == 0 for item in sequence(materials.get("details")))
        untextured_area = sum(number(item.get("no_uv_area_m2")) for item in sequence(materials.get("details")) if integer(item.get("image_texture_nodes")) == 0)
    elif pack == "pack03":
        untextured_materials = sum(integer(item.get("reachable_image_nodes")) == 0 for item in sequence(geometry.get("material_details")))
    elif pack == "pack05":
        untextured_materials = integer(materials.get("used_materials_without_texture_nodes"))
    elif pack == "pack06":
        names = set(sequence(materials.get("used_materials_without_reachable_texture")))
        untextured_materials = len(names)
        untextured_area = sum(number(item.get("face_area")) for item in materials.get("materials", {}).values() if item.get("name") in names)
    elif pack == "pack07":
        untextured_materials = sum(item.get("no_image_texture") is True for item in materials.values() if isinstance(item, dict))
        untextured_area = number(dig(geometry, "material_defect_area_m2", "no_image_texture"))
    elif pack == "pack08":
        details = sequence(materials.get("materials"))
        untextured_materials = sum(integer(item.get("active_image_texture_nodes")) == 0 for item in details)
        untextured_area = sum(number(item.get("visible_area")) for item in details if integer(item.get("active_image_texture_nodes")) == 0)
    return {
        "missing_image_signals": integer(missing_images),
        "black_architecture_area_m2": round(number(black_area), 6),
        "black_material_face_signals": integer(black_faces),
        "disconnected_surface_signals": integer(disconnected),
        "faces_without_material": integer(without_material),
        "faces_without_uv": integer(faces_without_uv),
        "textured_area_without_uv_m2": round(number(no_uv_area), 6),
        "degenerate_uv_face_signals": integer(degenerate_uv),
        "untextured_material_signals": integer(untextured_materials),
        "untextured_area_m2": round(number(untextured_area), 6),
    }


def ray_metrics(pack, record):
    locators = record.get("locators", {})
    if not isinstance(locators, dict):
        locators = {}
    summary = locators.get("summary", {})
    points = sequence(locators.get("points"))
    locator_checks = sequence(locators.get("checks"))
    diagnostics = sequence(record.get("locator_diagnostics"))
    probes = sequence(dig(record, "probes", "points", default=[]))
    audit_points = sequence(record.get("points"))
    rays = record.get("rays", {})
    grid = record.get("ray_grid", {})
    rays_summary = record.get("rays_summary", {})
    point_summary = record.get("point_summary", {})
    metrics = record.get("compact_metrics", {})
    locator_metadata = record.get("locator_metadata", {})

    native_count = max(
        integer(summary.get("marker_count")),
        integer(dig(locator_metadata, "locator_count")),
        integer(locators.get("locator_count")),
        integer(dig(record, "native_markers", "count")),
        integer(rays_summary.get("native_locator_points")),
        integer(point_summary.get("authoritative_locator_count")),
        len(points),
    )
    locator_status = first(
        summary.get("status"), locator_metadata.get("locator_extraction_status"),
        locators.get("source_status"), "VERIFIED" if record.get("locators_available") else "UNAVAILABLE",
    )
    if native_count == 0:
        locator_status = "UNAVAILABLE"

    floor_tested = 0
    floor_misses = 0
    floor_unusable = 0
    if pack == "pack01":
        floor_tested = native_count
        floor_misses = integer(summary.get("floor_missing_count"))
    elif pack == "pack04":
        floor_tested = native_count
        floor_misses = len(metrics.get("start_floor_missing", [])) + len(metrics.get("exit_floor_missing_inside_bbox", []))
    elif pack == "pack05":
        floor_tested = len(diagnostics)
        floor_misses = sum(not bool(dig(item, "floor_ray", "hit", default=False)) for item in diagnostics)
    elif pack == "pack08":
        valid_checks = [item for item in locator_checks if item.get("valid_floor") is True and sequence(item.get("eye_xyz"))]
        floor_tested = len(valid_checks)
        floor_misses = sum(item.get("floor_hit") is None for item in valid_checks)
        floor_unusable = integer(locators.get("invalid_floor_count"))
    elif pack == "pack02":
        floor_tested = integer(rays_summary.get("derived_floor_points"))
    elif pack == "pack03":
        floor_tested = len(probes)
        floor_misses = sum(not bool(dig(item, "ground_hit", default=False)) for item in probes)
    elif pack == "pack06":
        floor_tested = integer(rays.get("point_count"))
        floor_misses = sum(not bool(dig(item, "floor_hit_distance", default=0)) for item in sequence(rays.get("points")))
    elif pack == "pack07":
        floor_tested = integer(grid.get("tested_eye_points"))
        floor_misses = integer(grid.get("tested_eye_points")) - integer(grid.get("floor_hit_points"))

    overhead_tested = 0
    overhead_misses = 0
    low_overhead = 0
    if pack == "pack01":
        overhead_tested = native_count
        overhead_misses = integer(summary.get("start_ceiling_missing_count"))
    elif pack == "pack02":
        overhead_tested = integer(rays_summary.get("selected_points"))
        overhead_misses = integer(rays_summary.get("overhead_missing_points"))
    elif pack == "pack03":
        overhead_tested = len(probes)
        overhead_misses = sum(dig(item, "overhead", default=None) is None for item in probes)
    elif pack == "pack04":
        overhead_tested = native_count
        overhead_misses = len(metrics.get("start_up_miss", [])) + len(metrics.get("exit_up_miss", []))
        low_overhead = len(metrics.get("start_low_overhead_lt_1p8m", []))
    elif pack == "pack05":
        overhead_tested = len(audit_points)
        overhead_misses = sum(not bool(item.get("has_overhead")) for item in audit_points)
    elif pack == "pack06":
        overhead_tested = integer(rays.get("point_count"))
        overhead_misses = integer(rays.get("open_sky_count"))
        low_overhead = integer(rays.get("low_overhead_count"))
    elif pack == "pack07":
        overhead_tested = integer(grid.get("tested_eye_points"))
        overhead_misses = integer(grid.get("no_overhead_points"))
        low_overhead = integer(grid.get("tested_eye_points")) - integer(grid.get("overhead_within_5m_points")) if number(grid.get("overhead_distance_min_m")) < 1.8 else 0
    elif pack == "pack08":
        valid_checks = [item for item in locator_checks if item.get("valid_floor") is True and sequence(item.get("eye_xyz"))]
        overhead_tested = len(valid_checks)
        overhead_misses = sum(not any(sequence(item.get("overhead_rays"))) for item in valid_checks)
        low_overhead = sum(any(0 < number(hit.get("distance")) < 2.1 for hit in sequence(item.get("overhead_rays"))) for item in valid_checks)

    wall_hit_points = 0
    wall_tested_points = 0
    no_wall_points = 0
    min_wall_quadrants = None
    if pack == "pack01":
        wall_tested_points = native_count
        no_wall_points = integer(summary.get("start_no_wall_ray_count"))
        wall_hit_points = wall_tested_points - no_wall_points
    elif pack == "pack02":
        wall_tested_points = integer(rays_summary.get("selected_points"))
        wall_hit_points = integer(rays_summary.get("side_enclosed_points"))
        no_wall_points = wall_tested_points - wall_hit_points
    elif pack == "pack03":
        wall_tested_points = len(probes)
        wall_hit_points = sum(integer(item.get("side_wall_hit_count")) > 0 for item in probes)
        no_wall_points = wall_tested_points - wall_hit_points
    elif pack == "pack04":
        min_wall_quadrants = metrics.get("start_wall_quadrants_min")
        wall_tested_points = native_count if min_wall_quadrants is not None else 0
        wall_hit_points = wall_tested_points if number(min_wall_quadrants) > 0 else 0
        no_wall_points = wall_tested_points - wall_hit_points
    elif pack == "pack05":
        wall_tested_points = len(audit_points)
        wall_hit_points = sum(integer(item.get("side_hit_count")) > 0 for item in audit_points)
        no_wall_points = wall_tested_points - wall_hit_points
    elif pack == "pack06":
        wall_tested_points = integer(rays.get("point_count"))
        wall_hit_points = sum(any(dig(side, "hit", "hit", default=False) for side in sequence(item.get("sides"))) for item in sequence(rays.get("points")))
        no_wall_points = wall_tested_points - wall_hit_points
    elif pack == "pack07":
        wall_tested_points = integer(grid.get("tested_eye_points"))
        wall_hit_points = integer(grid.get("side_2plus_within_15m_points"))
        no_wall_points = wall_tested_points - wall_hit_points
    elif pack == "pack08":
        valid_checks = [item for item in locator_checks if item.get("valid_floor") is True and sequence(item.get("eye_xyz"))]
        wall_tested_points = len(valid_checks)
        wall_hit_points = sum(any(side is not None for side in dig(item, "side_rays", default={}).values()) for item in valid_checks)
        no_wall_points = wall_tested_points - wall_hit_points

    return {
        "native_locator_status": str(locator_status),
        "native_locator_count": native_count,
        "floor_tested_points": floor_tested,
        "floor_missing_points": floor_misses,
        "floor_unusable_locator_points": floor_unusable,
        "overhead_tested_points": overhead_tested,
        "overhead_missing_points": overhead_misses,
        "low_overhead_points": low_overhead,
        "wall_tested_points": wall_tested_points,
        "wall_hit_points": wall_hit_points,
        "wall_no_hit_points": no_wall_points,
        "minimum_wall_quadrants": min_wall_quadrants,
        "point_basis": "NATIVE_LOCATORS" if native_count else ("DERIVED_OR_GRID" if wall_tested_points or floor_tested or overhead_tested else "NOT_TESTED"),
    }


def normalize(item, catalog_by_scene):
    pack = item["pack"]
    record = item["record"]
    scene = record.get("scene") or dig(record, "_summary", "scene")
    variant = variant_name(record.get("variant") or dig(record, "_summary", "variant"))
    catalog = catalog_by_scene.get(str(scene).lower(), {})
    opened, unchanged, errors = completeness(pack, record)
    geometry = geometry_metrics(pack, record)
    materials = material_metrics(pack, record)
    rays = ray_metrics(pack, record)
    xml = xml_context(scene)
    xml_indoor = any(value.lower() in {"true", "1", "yes"} for value in xml["indoor_values"])
    record_indoor = first(record.get("xml_indoor_flag"), record.get("effective_indoor_for_checks"), default=False) is True
    indoor = catalog.get("indoor_class") == "INTERIOR" or xml_indoor or record_indoor
    assessment = record.get("assessment", {}) if isinstance(record.get("assessment"), dict) else {}
    raw_verdict = first(assessment.get("verdict"), record.get("verdict"), record.get("status"), default="UNKNOWN")
    if pack in {"pack01", "pack02", "pack03", "pack05"}:
        raw_verdict = record.get("verdict", raw_verdict)

    flags = []
    if not opened:
        flags.append("OPEN_UNVERIFIED")
    if not unchanged:
        flags.append("SOURCE_HASH_UNVERIFIED")
    if errors:
        flags.append("AUDIT_ERRORS")
    if pack == "pack01" and record.get("required_evidence_complete") is not True:
        flags.append("RENDER_EVIDENCE_UNVERIFIED")
    if geometry["visible_triangles"] <= 0:
        flags.append("VISIBLE_GEOMETRY_EMPTY_REVIEW")
    elif geometry["visible_triangles"] < 100:
        flags.append("VISIBLE_GEOMETRY_SPARSE_REVIEW")
    wall_signal = geometry["wall_area_m2"] > 0 or rays["wall_hit_points"] > 0
    if geometry["visible_triangles"] > 0 and not wall_signal:
        flags.append("WALL_SIGNAL_UNPROVEN")
    if rays["native_locator_count"] == 0:
        flags.append("NATIVE_LOCATOR_UNAVAILABLE")
    if rays["floor_tested_points"] and rays["floor_missing_points"]:
        flags.append("FLOOR_AT_SAMPLE_MISSING_REVIEW")
    if rays["floor_unusable_locator_points"]:
        flags.append("FLOOR_LOCATOR_UNUSABLE_REVIEW")
    if indoor and rays["overhead_tested_points"] and rays["overhead_missing_points"]:
        flags.append("INDOOR_OVERHEAD_OPEN_OR_MISSING_REVIEW")
    if rays["low_overhead_points"]:
        flags.append("LOW_OVERHEAD_REVIEW")
    if rays["wall_tested_points"] and rays["wall_no_hit_points"]:
        flags.append("WALL_RAY_GAP_REVIEW")
    if materials["missing_image_signals"] or materials["black_architecture_area_m2"] > 0 or materials["black_material_face_signals"] or materials["disconnected_surface_signals"] or materials["faces_without_material"]:
        flags.append("MATERIAL_DEFECT_REVIEW")
    if materials["untextured_material_signals"] or materials["untextured_area_m2"] > 0:
        flags.append("TEXTURE_LINK_REVIEW")
    if materials["faces_without_uv"] or materials["textured_area_without_uv_m2"] > 0 or materials["degenerate_uv_face_signals"]:
        flags.append("UV_DEFECT_REVIEW")
    if xml["exists"] and not xml["parse_ok"]:
        flags.append("NATIVE_XML_PARSE_REVIEW")
    if indoor and xml["parse_ok"] and not (xml["light_definition_elements"] or xml["enable_light_elements"] or xml["disable_light_elements"]):
        flags.append("NATIVE_XML_NO_LIGHT_ACTION_REVIEW")

    if not opened or not unchanged or errors:
        status = "AUDIT_INCOMPLETE"
        severity = "HIGH"
    elif "VISIBLE_GEOMETRY_EMPTY_REVIEW" in flags or "VISIBLE_GEOMETRY_SPARSE_REVIEW" in flags or "FLOOR_AT_SAMPLE_MISSING_REVIEW" in flags or "WALL_RAY_GAP_REVIEW" in flags:
        status = "BLENDER_GEOMETRY_REVIEW"
        severity = "HIGH"
    elif "MATERIAL_DEFECT_REVIEW" in flags or "TEXTURE_LINK_REVIEW" in flags or "UV_DEFECT_REVIEW" in flags:
        status = "BLENDER_MATERIAL_UV_REVIEW"
        severity = "MEDIUM"
    elif "INDOOR_OVERHEAD_OPEN_OR_MISSING_REVIEW" in flags or "LOW_OVERHEAD_REVIEW" in flags:
        status = "BLENDER_OVERHEAD_REVIEW"
        severity = "MEDIUM"
    elif "WALL_SIGNAL_UNPROVEN" in flags or "NATIVE_LOCATOR_UNAVAILABLE" in flags or "FLOOR_LOCATOR_UNUSABLE_REVIEW" in flags or "RENDER_EVIDENCE_UNVERIFIED" in flags:
        status = "BLENDER_GEOMETRY_PRESENT_COVERAGE_UNVERIFIED"
        severity = "INFO"
    else:
        status = "BLENDER_SIGNALS_PRESENT_NATIVE_UNVERIFIED"
        severity = "INFO"

    return {
        "catalog_physical_line": integer(catalog.get("_physical_line")),
        "scene": scene,
        "model": catalog.get("model") or record.get("model"),
        "variant": variant,
        "pack": pack,
        "blend_path": first(record.get("blend_path"), record.get("path"), record.get("blend"), dig(record, "_summary", "blend_path")),
        "raw_verdict": raw_verdict,
        "normalized_verdict": status,
        "severity": severity,
        "flags": flags,
        "opened": opened,
        "source_hash_unchanged": unchanged,
        "catalog_indoor_class": catalog.get("indoor_class"),
        "effective_indoor": indoor,
        "geometry": geometry,
        "wall_signal_present": wall_signal,
        "rays": rays,
        "materials": materials,
        "native_xml": xml,
        "native_normal_status": "NATIVE_UNVERIFIED",
        "native_lighting_status": "NATIVE_RUNTIME_UNVERIFIED",
        "blender_light_world_is_magicka_defect": False,
        "native_render_required": True,
        "evidence_file": item["evidence_file"],
        "json_pointer": item["json_pointer"],
    }


def scene_summary(row, variants):
    order = {"HIGH": 3, "MEDIUM": 2, "INFO": 1}
    worst = max(variants, key=lambda item: order[item["severity"]])
    return {
        "catalog_physical_line": row["_physical_line"],
        "scene": row["scene"],
        "model": row["model"],
        "catalog_indoor_class": row["indoor_class"],
        "reconstruction_status": row["reconstruction_status"],
        "expected_variants": sorted(name for scene, name in EXPECTED if scene == row["scene"].lower()),
        "audited_variants": sorted(item["variant"] for item in variants),
        "missing_variants": sorted(name for scene, name in EXPECTED if scene == row["scene"].lower() and name not in {item["variant"] for item in variants}),
        "scene_verdict": worst["normalized_verdict"],
        "severity": worst["severity"],
        "all_source_hashes_unchanged": all(item["source_hash_unchanged"] for item in variants),
        "native_normal_status": "NATIVE_UNVERIFIED",
        "native_lighting_status": "NATIVE_RUNTIME_UNVERIFIED",
        "native_render_required": True,
        "variants": variants,
    }


def write_outputs(catalog, variants, scenes, missing):
    normalized = {
        "schema": "magicka.r9.normalized_blender_audit.v1",
        "scope": "Read-only Blender evidence normalization; not native Magicka render/gameplay proof",
        "policies": {
            "zero_blender_light_world": "DIAGNOSTIC_LIMITATION_NOT_MAGICKA_DEFECT",
            "blender_winding_and_normals": "NOT_NATIVE_NORMAL_PROOF",
            "uv_outside_unit_range": "INFORMATIONAL_UNLESS_EXPLICITLY_DEGENERATE",
            "open_sky": "REVIEW_ONLY_REQUIRES_XML_AND_NATIVE_CONTEXT",
            "automatic_roofs": "NOT_AUTHORIZED",
            "native_verdict": "UNVERIFIED_WITHOUT_LIVE_RENDER",
        },
        "catalog_scene_count": len(catalog),
        "expected_variant_count": len(EXPECTED),
        "audited_variant_count": len(variants),
        "missing_variants": missing,
        "variant_verdict_counts": dict(collections.Counter(item["normalized_verdict"] for item in variants)),
        "scene_verdict_counts": dict(collections.Counter(item["scene_verdict"] for item in scenes)),
        "flag_counts": dict(collections.Counter(flag for item in variants for flag in item["flags"])),
        "raw_verdict_counts": dict(collections.Counter(str(item["raw_verdict"]) for item in variants)),
        "all_audited_source_hashes_unchanged": all(item["source_hash_unchanged"] for item in variants),
        "visible_geometry_present_count": sum(item["geometry"]["visible_triangles"] > 0 for item in variants),
        "wall_signal_present_count": sum(item["wall_signal_present"] for item in variants),
        "native_locator_verified_count": sum(item["rays"]["native_locator_count"] > 0 for item in variants),
        "native_xml_parsed_count": sum(item["native_xml"]["parse_ok"] for item in variants),
        "native_xml_light_action_scene_count": len({item["scene"] for item in variants if item["native_xml"]["enable_light_elements"] or item["native_xml"]["disable_light_elements"]}),
        "native_xml_start_disable_scene_count": len({item["scene"] for item in variants if item["native_xml"]["start_of_level_disable_light_ids"]}),
        "duplicate_evidence_count": sum(len(item.get("duplicate_evidence", [])) for item in variants),
        "scenes": scenes,
    }
    (ROOT / "normalized_audit_142.json").write_text(json.dumps(normalized, ensure_ascii=False, indent=2), encoding="utf-8")
    fields = [
        "catalog_physical_line", "scene", "model", "variant", "pack", "raw_verdict",
        "normalized_verdict", "severity", "opened", "source_hash_unchanged",
        "catalog_indoor_class", "effective_indoor", "visible_triangles", "hidden_triangles",
        "wall_area_m2", "floor_area_m2", "ceiling_area_m2", "wall_signal_present",
        "native_locator_status", "native_locator_count", "floor_tested_points",
        "floor_missing_points", "floor_unusable_locator_points", "overhead_tested_points", "overhead_missing_points",
        "low_overhead_points", "wall_tested_points", "wall_hit_points", "wall_no_hit_points",
        "minimum_wall_quadrants", "point_basis",
        "missing_image_signals", "black_architecture_area_m2", "black_material_face_signals", "disconnected_surface_signals",
        "faces_without_material", "faces_without_uv", "textured_area_without_uv_m2", "degenerate_uv_face_signals",
        "untextured_material_signals", "untextured_area_m2",
        "native_xml_light_definition_elements", "native_xml_enable_light_elements", "native_xml_disable_light_elements",
        "native_normal_status", "native_lighting_status", "flags", "evidence_file", "json_pointer",
    ]
    with (ROOT / "normalized_audit_142.csv").open("w", encoding="utf-8-sig", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=fields)
        writer.writeheader()
        for item in sorted(variants, key=lambda value: (value["catalog_physical_line"] or 0, value["variant"])):
            flat = {key: item.get(key) for key in fields}
            for section in ("geometry", "rays", "materials"):
                flat.update(item[section])
            flat["native_xml_light_definition_elements"] = item["native_xml"]["light_definition_elements"]
            flat["native_xml_enable_light_elements"] = item["native_xml"]["enable_light_elements"]
            flat["native_xml_disable_light_elements"] = item["native_xml"]["disable_light_elements"]
            flat["flags"] = ";".join(item["flags"])
            writer.writerow(flat)
    print(json.dumps({key: normalized[key] for key in (
        "catalog_scene_count", "expected_variant_count", "audited_variant_count", "missing_variants",
        "variant_verdict_counts", "scene_verdict_counts", "flag_counts", "raw_verdict_counts",
        "all_audited_source_hashes_unchanged", "visible_geometry_present_count", "wall_signal_present_count",
        "native_locator_verified_count", "native_xml_parsed_count",
    )}, ensure_ascii=False, indent=2))


def evidence_score(item):
    rays = item["rays"]
    return (
        item["opened"], item["source_hash_unchanged"],
        rays["native_locator_count"],
        rays["floor_tested_points"] + rays["overhead_tested_points"] + rays["wall_tested_points"],
        item["geometry"]["visible_triangles"] > 0,
        item["pack"] == "pack06",
    )


def main():
    global EXPECTED
    parser = argparse.ArgumentParser()
    parser.add_argument("--allow-incomplete", action="store_true")
    args = parser.parse_args()
    with CATALOG.open(encoding="utf-8-sig", newline="") as handle:
        catalog = list(csv.DictReader(handle))
    for line, row in enumerate(catalog, start=2):
        row["_physical_line"] = line
    if len(catalog) != 142:
        raise RuntimeError("Expected 142 catalog scenes, got %d" % len(catalog))
    catalog_by_scene = {row["scene"].lower(): row for row in catalog}
    if len(catalog_by_scene) != len(catalog):
        raise RuntimeError("Catalog contains case-insensitive duplicate scene names")
    EXPECTED = expected_variants(catalog)
    for key, path in EXPECTED.items():
        if not path.is_file():
            raise RuntimeError("Expected blend is missing: %s" % path)
    variants = [normalize(item, catalog_by_scene) for item in source_variants()]
    grouped = collections.defaultdict(list)
    for item in variants:
        key = (item["scene"].lower(), item["variant"])
        if key not in EXPECTED:
            raise RuntimeError("Audited variant is not present in assembled inventory: %r" % (key,))
        grouped[key].append(item)
    by_key = {}
    for key, items in grouped.items():
        chosen = max(items, key=evidence_score)
        chosen["duplicate_evidence"] = [
            {"pack": item["pack"], "evidence_file": item["evidence_file"], "json_pointer": item["json_pointer"]}
            for item in items if item is not chosen
        ]
        by_key[key] = chosen
    variants = list(by_key.values())
    missing = ["%s :: %s" % key for key in sorted(EXPECTED) if key not in by_key]
    scenes = []
    for row in catalog:
        items = [by_key[(row["scene"].lower(), name)] for scene, name in EXPECTED if scene == row["scene"].lower() and (scene, name) in by_key]
        if not items:
            raise RuntimeError("No audit evidence for scene %s" % row["scene"])
        scenes.append(scene_summary(row, items))
    write_outputs(catalog, variants, scenes, missing)
    if missing and not args.allow_incomplete:
        raise RuntimeError("Audit coverage is incomplete: %d variants missing" % len(missing))


if __name__ == "__main__":
    main()
