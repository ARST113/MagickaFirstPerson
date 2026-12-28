# Independent offline verification of all 142 Magicka scenes

The script VerifyAllScenes.ps1 audits the 142 original scene rows in
FirstPersonMod/rebuild_all/output/scene_manifest.json. It uses Windows
PowerShell 5.1 and reads the existing game data without starting Magicka,
Blender, the XNB exporter, texture conversion, or any other background job.
It never modifies an XNB, OBJ, MTL, export JSON, Blender scene, gameplay
binary, or reconstruction report. New machine-readable results are written
only under this directory's results subdirectory.

## Invocation

Run from the Magicka installation root in PowerShell:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\verification\VerifyAllScenes.ps1

The script returns exit code zero only when all 142 rows, the original game
executable, and the original rendering library pass. A missing or contradictory
artifact causes a nonzero process exit code, with complete scene-by-scene JSON
and CSV evidence still written. No missing files are fabricated.

Optional parameters: -GameRoot selects another authorized game installation;
-RoofManifest selects another roof candidate manifest under the rebuild_all/
ceilings folder; -SkipRoofManifest omits optional roof metadata entirely.
The default roof candidate manifest is all142_validated_v3, whose SHA-256
reference to scene_manifest.json must match the current manifest.

## Original files and source selection

There are 142 scene rows but fewer unique original XNB models. Several official
scenes reuse models; cross-category references are legitimate when explicitly
identified by the scene manifest. Each scene retains its own audit result.

The usual output files are in:

    output/geometry_obj/<scene-relative-folder>/<scene-basename>.obj
    output/geometry_obj/<scene-relative-folder>/<scene-basename>.mtl
    output/geometry_obj/<scene-relative-folder>/<scene-basename>.export.json
    output/blender_scenes/<scene-relative-folder>/<scene-basename>.blend
    output/blender_reports/<scene-relative-folder>/<scene-basename>.json

The early WizardCastle pilot OBJ, MTL and export JSON were placed in exports/.
For wc_s1 and wc_s2, the verifier accepts that location only if the Blender
report explicitly names that corresponding pilot OBJ. When production geometry
and an early pilot both exist, the audit verifies the artifact actually used
for the saved Blender scene and does not silently choose the wrong copy.

## Checks

1. The game-root Magicka.exe and PolygonHead.dll, plus their
   .before_firstperson_v11042 backups, must equal source-pinned original
   SHA-256 digests:

       Magicka.exe       D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3
       PolygonHead.dll   AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8

2. For each source XNB, the measured SHA-256 must match source_sha256 in the
   exporter's JSON. Original model reuse is retained, and the report records
   actual SHA-256 and byte length per artifact.

3. The OBJ's measured SHA-256 must equal the imported OBJ digest in the
   schema-2 Blender report. OBJ and MTL output names, original XNB names,
   coordinate policy, exported vertices, triangles and root data are checked
   against the export JSON. Metadata may include original hidden roots with
   exported=false; only exported=true roots must contribute to OBJ/MTL totals.

4. Each MTL's material definitions are checked for duplicates, matched to
   exported root material names, and cross-checked against the material
   names recorded for the hash-verified source OBJ by Blender. Material
   definitions missing from an MTL are counted independently of textures.

5. MTL provenance comments identifying source XNB textures are counted as
   references, but they are NOT decoded texture maps. Actual texture-map
   declarations are counted separately, and any unambiguous map filename
   referring to a missing image is reported. The source exporter commonly
   generates NON-TEXTURED PLACEHOLDERS; this is an explicit quality warning,
   not automatically an error claiming that a previously linked image vanished.
   The other worker's textures folder is neither read nor modified here.

6. The existing Blender file must have a valid BLENDER signature, its file
   length must match the Blender QA report, and the report must use schema 2,
   status ok, source XYZ identity, native Magicka Y-up/XZ footprint, and
   matching scene paths. Exported source and imported mesh geometry counts,
   original bounding-box checks and the declared geometry-preservation
   classification must be consistent. Any declared dropped triangle must
   correspond to the report's exactly counted, source-proven repeated-index
   nonpolygon cases. No unexplained geometry loss is accepted.

7. Where an earlier read-only Blender re-audit recorded the .blend SHA-256,
   the script verifies the hash against that previous immutable reference.
   Otherwise it records the current .blend SHA-256, validates the header and
   length, and expressly warns that an independent historical digest was
   unavailable.

8. The optional 142-scene roof candidate manifest is source-hash-pinned.
   Its REVIEW_REQUIRED status identifies a geometric wall-rim hypothesis
   requiring human review, NEVER an installed roof. Similarly, a Blender
   heuristic open-ceiling boundary loop is not proof of a missing roof.
   No roof geometry is created or inserted by this auditor. Roof scan metadata
   may predate recovery of a failed OBJ export: an AWAITING_ORIGINAL_OBJ_EXPORT
   row accompanied by a now-successful ok_recovered row is flagged as a
   stale roof-scan warning, without invalidating the independently
   hash-verified scene reconstruction.

## Limitations

Blender is not launched and the .blend binary is not decoded. The script
checks file identity evidence, its header, recorded size and the existing
Blender source-validation report. It does not claim a new geometric inspection
of the saved Blender mesh or a rendering/physics test. Import provenance
is independently supported by the actual OBJ hash, exporter geometry metadata
and source XNB hash, with an earlier .blend digest where available.

The current rebuild_status.csv contains historical attempts as well as later
recovery statuses. The auditor uses the last status for each exact scene.
It recognizes ok, already_done and ok_recovered; recovered scenes are considered
verified only after every actual artifact and digest passes. Historical failures
stay visible and are never automatically rewritten.

## Machine-readable output

Every invocation produces unique UTC-stamped files:

    verification/results/verify_all_scenes_YYYYMMDDTHHMMSSfffZ.json
    verification/results/verify_all_scenes_YYYYMMDDTHHMMSSfffZ.csv

The JSON includes a source manifest digest, original executable verification,
optional roof-candidate provenance, summary counters and exactly 142 per-scene
records with actual artifact hashes, sizes, geometry/material statistics,
roof diagnostics, structured error and warning codes, and a final
verified/failed_closed status. The CSV provides one compact searchable row
per scene, including key SHA-256 values, missing-material counts and errors.

The summary distinguishes 142 scene rows from unique source XNB models; counts
source-hash and OBJ-hash matches, missing required files, material definitions,
native XNB texture references, actual decoded material map declarations and
unresolved map file references. It also distinguishes open-ceiling heuristic
loops from reviewed structural rim hypotheses and verified constructed roofs.

No paths outside verification/results are used as output. An incomplete
pipeline legitimately produces a nonzero exit status while retaining the
complete report and the verified successes.
