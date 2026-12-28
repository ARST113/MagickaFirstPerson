"""Render six experimental rooms using their corresponding source overview cameras.

Only changes in-memory Blender data. No `.blend` is saved and no game launched.
The comparison is non-native emission/diffuse0, not shader, collision or route QA.
"""
from __future__ import annotations

import json
from pathlib import Path
import sys

from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import RenderSourceOverview as source


def main():
    if "--" not in sys.argv:
        raise SystemExit("Expected -- tasks.json new_output_dir")
    args = sys.argv[sys.argv.index("--") + 1:]
    if len(args) != 2:
        raise SystemExit("Expected exactly 2 args")
    tasks = json.loads(Path(args[0]).read_text(encoding="utf-8-sig"))
    out = Path(args[1]).resolve()
    if out.exists():
        raise SystemExit("Destination already exists; refusing to overwrite")
    if len(tasks) != 6:
        raise SystemExit("Expected six experimental scenes")
    out.mkdir(parents=True)

    original_camera = source.camera_at
    failures = 0
    with (out / "results.jsonl").open("x", encoding="utf-8") as results:
        for task in tasks:
            fixed_center = Vector(task["source_camera_center"])
            fixed_span = float(task["source_camera_span"])

            def matched_camera(_candidate_center, _candidate_span):
                original_camera(fixed_center, fixed_span)

            source.camera_at = matched_camera
            try:
                result = source.run(task, out)
            finally:
                source.camera_at = original_camera
            result["camera_matched_original_scene"] = True
            result["source_camera_center"] = list(fixed_center)
            result["source_camera_span"] = fixed_span
            results.write(json.dumps(result, ensure_ascii=False) + "\n")
            results.flush()
            if result["status"] != "rendered_needs_human_visual_review":
                failures += 1
            print("MATCHED_EXPERIMENT", result["scene"], result["status"], flush=True)
    print("MATCHED_EXPERIMENT_FINISH", len(tasks), "failed", failures, flush=True)
    return 2 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
