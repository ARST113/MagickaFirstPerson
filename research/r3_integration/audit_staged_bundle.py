"""Verify the actual isolated game folder, without loading any game assembly."""
import hashlib
import json
import math
import struct
import sys
from datetime import datetime, timezone
from pathlib import Path

GAME = Path(__file__).resolve().parents[3]
MOD = GAME / 'FirstPersonMod'
BUNDLE = MOD / 'dist/rooms_blender_20261109_r3'
stage = Path(sys.argv[1]).resolve()
run = stage / 'game_test'
asset_dir = run / 'FirstPersonEnclosures'
manifest = json.loads((BUNDLE / 'manifest.json').read_text(encoding='utf-8-sig'))
errors, rows = [], []

def check(condition, message):
    if not condition:
        errors.append(message)

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

expected = {s['key'].lower(): s for s in manifest['scenes']}
index = {}
for line in (asset_dir / 'enclosures.index').read_text(encoding='utf-8-sig').splitlines():
    if not line.strip():
        continue
    key, filename = line.split('\t')
    key = key.lower()
    check(key not in index, 'Duplicate key: ' + key)
    check(Path(filename).name == filename, 'Unsafe asset filename: ' + filename)
    index[key] = filename
check(set(index) == set(expected), 'Actual runtime index differs from six-room manifest')
check({p.name for p in asset_dir.iterdir()} == set(index.values()) | {'enclosures.index'},
      'Unexpected file in actual runtime enclosure folder')
check({p.name for p in (stage/'FirstPersonEnclosures').iterdir()} == set(index.values()) | {'enclosures.index'},
      'Unexpected file in top-level active enclosure folder')
for filename in set(index.values()) | {'enclosures.index'}:
    check(sha(stage/'FirstPersonEnclosures'/filename) == sha(asset_dir/filename),
          'Top-level/runtime enclosure mismatch: ' + filename)
for key, scene in expected.items():
    file = asset_dir / index[key]
    raw = file.read_bytes()
    check(sha(file) == scene['binary_sha256'], key + ': staged binary hash differs')
    check(sha(Path(scene['blend'])) == scene['blend_sha256'], key + ': Blender package changed')
    check(raw[:4] == b'MENC', key + ': bad binary magic')
    version, length, groups = struct.unpack_from('<iii', raw, 4)
    check(version == 1, key + ': unsupported MENC version')
    source = raw[16:16+length].decode('utf-8').replace('\\', '/')
    fingerprint = raw[16+length:48+length].hex()
    check(source == scene['source_binding']['source_xnb'], key + ': source path mismatch')
    check(sha(GAME / source) == fingerprint == scene['source_binding']['source_xnb_sha256'],
          key + ': native source binding mismatch')
    at, triangles = 48 + length, 0
    actual_groups = []
    for _ in range(groups):
        donor, vertices = struct.unpack_from('<ii', raw, at)
        at += 8
        check(donor >= 0 and vertices > 0 and vertices % 3 == 0, key + ': invalid group')
        floats = struct.unpack_from('<' + str(vertices*15) + 'f', raw, at)
        check(all(math.isfinite(v) for v in floats), key + ': nonfinite vertex data')
        at += vertices * 60
        triangles += vertices // 3
        actual_groups.append({'donor': donor, 'vertices': vertices, 'triangles': vertices//3})
    check(at == len(raw), key + ': binary length mismatch')
    check(actual_groups == scene['source_binding']['groups'], key + ': material groups differ')
    rows.append({'key': key, 'file': index[key], 'sha256': sha(file), 'triangles': triangles})

config = {}
for line in (run / 'MagickaFirstPerson.ini').read_text(encoding='utf-8-sig').splitlines():
    if '=' in line and not line.lstrip().startswith(';'):
        k, v = line.split('=', 1)
        config[k.strip()] = v.strip()
for key, value in {'enabled': 'true', 'reconstructed_ceilings': 'true',
                   'show_hands': 'false', 'eye_offset_from_head': '-0.24'}.items():
    check(config.get(key) == value, 'Unexpected config: ' + key)
for source, dest in [('Magicka.FPS.staged.exe','Magicka.exe'),
                     ('PolygonHead.FPS.staged.dll','PolygonHead.dll'),
                     ('MagickaFirstPerson.dll','MagickaFirstPerson.dll')]:
    check(sha(stage/source) == sha(run/dest), 'Staged/runtime mismatch: ' + dest)
check((run/'Content').resolve() == (GAME/'Content').resolve(), 'Content junction target mismatch')
check((run/'SaveData').is_dir() and (run/'SaveData').resolve() != (GAME/'SaveData').resolve(),
      'Preview saves must be isolated')
comparison = (stage/'current_runtime_semantics.txt').read_text(encoding='utf-8-sig').splitlines()
check('changed_items=0' in comparison, 'Staged runtime semantics differ from audited current source')
check('current_source=' + str(stage/'MagickaFirstPerson.dll') in comparison,
      'Runtime semantic comparison refers to a different artifact')
original_hashes = {
    'Magicka.exe': 'd745d9e7a0f6e316f76ef64d611dc323cc189a64b8c07e2caeb7bdb42b7373b3',
    'PolygonHead.dll': 'aa564d61585b413ce4ab3eda2585f61568a07377f013274b3b790d3ed0a0d4b8'}
for name, digest in original_hashes.items():
    check(sha(GAME/name) == digest, 'Original game file hash changed: ' + name)
result = {'status': 'PASS_STAGED_SIX_ROOMS' if not errors else 'FAIL',
          'checked_at_utc': datetime.now(timezone.utc).isoformat(), 'stage': str(stage),
          'game_launched_by_audit': False, 'gameplay_verified': False,
          'original_files_match_known_hashes': not any('Original game' in e for e in errors),
          'scenes': rows, 'total_triangles': sum(r['triangles'] for r in rows),
          'config': config, 'errors': errors}
(stage/'staged_bundle_audit.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(result, ensure_ascii=True, indent=2))
sys.exit(bool(errors))
