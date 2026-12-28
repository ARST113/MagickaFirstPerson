// Offline validation of the rooms_blender_20261109_r3 bundle before staging.
// Read-only: checks MENC v1 structure, source XNB SHA bindings, manifest and
// index consistency. Never launches the game or touches game binaries.
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const GAME = path.resolve(__dirname, '..', '..', '..');
const bundle = process.argv[2]
    ? path.resolve(process.argv[2])
    : path.join(GAME, 'FirstPersonMod', 'dist', 'rooms_blender_20261109_r3');
const errors = [];
const warnings = [];
const rows = [];

function sha(file) {
    return crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
}
function fail(msg) { errors.push(msg); }
function check(cond, msg) { if (!cond) fail(msg); return cond; }

const manifestPath = path.join(bundle, 'manifest.json');
if (!fs.existsSync(manifestPath)) {
    console.log(JSON.stringify({ ok: false, errors: ['manifest.json missing: ' + manifestPath] }, null, 1));
    process.exit(1);
}
const manifest = JSON.parse(fs.readFileSync(manifestPath, 'utf8'));
check(manifest.status === 'OFFLINE_BLENDER_ASSET_BUNDLE', 'unexpected manifest status: ' + manifest.status);
check(manifest.game_started === false, 'manifest claims game started');
check(manifest.installed === false, 'manifest claims installed');
check(Array.isArray(manifest.scenes) && manifest.scenes.length === 6, 'expected 6 scenes');

for (const scene of manifest.scenes || []) {
    const row = { key: scene.key, scene: scene.scene, groups: [], triangles: 0 };
    try {
        const bin = path.resolve(scene.added_binary);
        check(fs.existsSync(bin), scene.key + ': binary missing');
        const binHash = sha(bin);
        check(binHash === scene.binary_sha256, scene.key + ': binary SHA mismatch ' + binHash);
        check(path.resolve(scene.blend) && fs.existsSync(scene.blend), scene.key + ': blend missing');
        check(sha(scene.blend) === scene.blend_sha256, scene.key + ': blend SHA mismatch');
        if (scene.source_work_blend && fs.existsSync(scene.source_work_blend))
            check(sha(scene.source_work_blend) === scene.source_work_blend_sha256,
                scene.key + ': work blend SHA mismatch');

        const raw = fs.readFileSync(bin);
        check(raw.length >= 16, scene.key + ': truncated header');
        const magic = raw.toString('ascii', 0, 4);
        const version = raw.readInt32LE(4);
        const plen = raw.readInt32LE(8);
        const count = raw.readInt32LE(12);
        check(magic === 'MENC' && version === 1, scene.key + ': bad magic/version');
        check(plen > 0 && plen < 1024 && count > 0 && count < 1024, scene.key + ': bad header counts');
        const source = raw.toString('utf8', 16, 16 + plen).replace(/\\/g, '/');
        const fingerprint = raw.toString('hex', 16 + plen, 48 + plen);
        check(source === scene.source_binding.source_xnb, scene.key + ': source path differs from manifest');
        const xnb = path.join(GAME, source);
        if (check(fs.existsSync(xnb), scene.key + ': source XNB missing ' + source)) {
            const actual = sha(xnb);
            check(actual === fingerprint, scene.key + ': source XNB SHA mismatch');
            check(actual === scene.source_binding.source_xnb_sha256, scene.key + ': manifest source SHA mismatch');
        }
        let at = 48 + plen;
        const manifestGroups = new Map((scene.source_binding.groups || []).map(g => [g.donor, g]));
        for (let g = 0; g < count; g++) {
            check(at + 8 <= raw.length, scene.key + ': truncated group header');
            const donor = raw.readInt32LE(at);
            const vertices = raw.readInt32LE(at + 4);
            at += 8;
            check(donor >= 0, scene.key + ': negative donor id');
            check(vertices > 0 && vertices % 3 === 0 && vertices <= 60000,
                scene.key + ': bad vertex count ' + vertices);
            check(at + vertices * 60 <= raw.length, scene.key + ': truncated vertex data');
            let finite = true;
            for (let i = 0; i < vertices * 15; i++) {
                if (!Number.isFinite(raw.readFloatLE(at + i * 4))) { finite = false; break; }
            }
            check(finite, scene.key + ': non-finite vertex floats in donor ' + donor);
            const mg = manifestGroups.get(donor);
            check(mg && mg.vertices === vertices, scene.key + ': donor ' + donor + ' not matching manifest groups');
            row.groups.push({ donor, vertices, triangles: vertices / 3 });
            row.triangles += vertices / 3;
            at += vertices * 60;
        }
        check(at === raw.length, scene.key + ': trailing bytes ' + (raw.length - at));
        check(count === (scene.source_binding.groups || []).length, scene.key + ': group count differs from manifest');
        for (const report of scene.reports || [])
            check(fs.existsSync(report), scene.key + ': report missing ' + report);
        row.ok = true;
    } catch (e) {
        fail(scene.key + ': ' + e.message);
        row.ok = false;
    }
    rows.push(row);
}

const indexPath = path.join(bundle, 'FirstPersonEnclosures', 'enclosures.index');
const indexKeys = [];
if (check(fs.existsSync(indexPath), 'enclosures.index missing')) {
    const lines = fs.readFileSync(indexPath, 'utf8').split(/\r?\n/).filter(l => l.trim());
    const sceneKeys = new Set((manifest.scenes || []).map(s => s.key.toLowerCase()));
    for (const line of lines) {
        const pair = line.split('\t');
        if (!check(pair.length === 2, 'index line not TAB pair: ' + line)) continue;
        const key = pair[0].trim().toLowerCase();
        const file = pair[1].trim();
        indexKeys.push(key);
        check(sceneKeys.has(key), 'index key not in manifest: ' + key);
        check(path.basename(file) === file, 'index file name unsafe: ' + file);
        const target = path.join(bundle, 'FirstPersonEnclosures', file);
        if (check(fs.existsSync(target), 'index target missing: ' + file)) {
            const scene = (manifest.scenes || []).find(s => s.key.toLowerCase() === key);
            if (scene) check(sha(target) === scene.binary_sha256, 'index target SHA differs from manifest: ' + file);
        }
    }
    check(indexKeys.length === (manifest.scenes || []).length, 'index row count != scene count');
    check(new Set(indexKeys).size === indexKeys.length, 'duplicate index keys');
}

for (const report of manifest.independent_reports || []) {
    if (check(fs.existsSync(report.path), 'independent report missing: ' + report.path))
        check(sha(report.path) === report.sha256, 'independent report SHA mismatch: ' + report.path);
}

const result = {
    bundle,
    checked_at: new Date().toISOString(),
    game_started: false,
    installed: false,
    ok: errors.length === 0,
    scenes: rows,
    index_keys: indexKeys,
    total_triangles: rows.reduce((n, r) => n + r.triangles, 0),
    warnings,
    errors
};
const outDir = path.join(GAME, 'FirstPersonMod', 'research', 'r3_integration');
fs.mkdirSync(outDir, { recursive: true });
const outPath = path.join(outDir, 'r3_validation.json');
fs.writeFileSync(outPath, JSON.stringify(result, null, 1));
console.log(JSON.stringify(result, null, 1));
process.exit(result.ok ? 0 : 1);