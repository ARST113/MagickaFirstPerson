# Source-verified recovery: three Challenges XNB models

`ImportRecoveredStatic.ps1` imports only the three verified static scenes:

- `Challenges/chs_dungeons_ch2_s1.xml`: 98 exported roots, 30,857 original triangles.
- `Challenges/chs_dungeons_ch2_s2.xml`: 871 exported roots, 60,352 original triangles, 24 repeated-index degenerate triangles omitted by Blender.
- `Challenges/chs_dungeons_ch2_s7.xml`: 25 exported roots, 55,518 original triangles, 14 repeated-index degenerate triangles omitted by Blender.

The exporter test artifacts are in `../output/recovery_test/`. Their `.export.json`
metadata contains the original XNB SHA-256. The script refuses wrong source hashes,
wrong model names, missing assets, or pre-existing target files with different
content. OBJ, MTL, and export metadata are copied into
`../output/geometry_obj/Challenges/`, then imported by `../blender_import.py`
with Blender 4.5.14 LTS, one scene at a time. It verifies each imported JSON
schema2 report and exact original OBJ hash before recording `ok_recovered`.

From the Magicka root, safe preflight (read-only):

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\recovery\ImportRecoveredStatic.ps1 -PreflightOnly
```

Full recovery (already executed successfully, will verify existing assets on
rerun and never overwrite a differing file):

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\recovery\ImportRecoveredStatic.ps1
```

**Important:** `Highlands/hl_s2.xnb` has **zero static BiTree roots** and four
animated level parts according to the source-pinned `LevelModel` reader. A
zero-triangle OBJ is not a reconstructed map. It is intentionally excluded
from this script and must be recovered through the separate animated-model
reader before any claim of a 142/142 Blender rebuild.

The original `Magicka.exe`, `PolygonHead.dll`, and `Content/Levels` assets are
never modified by this recovery pipeline.
