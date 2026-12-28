"""Combine actual image-review notes; never promote render success to approval."""
import collections
import html
import json
from pathlib import Path
from urllib.parse import quote

HERE=Path(__file__).resolve().parent
AUDIT=HERE/'blender_visual_r16_gamepoints'
ROOT_NOTES={
 'wc_s1':('confirmed_regression','v2 adds disconnected roof strips; full r16 puts the original compact rooms inside one huge, densely tiled brick box. The separate two-triangle wooden ceiling study covers only the starter corridor and remains disconnected from room walls.'),
 'wc_s2':('confirmed_regression_and_camera_problem','p0: original arch opening gains a rough solid panel in v2. p1: original grey missing surfaces limit the view; v2 adds a freestanding incomplete wall arch, and full r16 adds the huge repeating enclosure.'),
 'wc_s3':('confirmed_regression','Both source-locator views now show the original dungeon floor and doors. v2 adds disconnected overlapping cobbled ceiling fragments; full r16 adds a dense continuous stone shell. Earlier views from the model bottom were invalid and are superseded.'),
 'mi_s2':('needs_reconstruction','New start/move cameras show actual rails and source cave walls, unlike the previous roof-top views. v2 is almost unchanged here; full r16 adds a very large repeat-textured rock roof and background wall. Lower black source gaps remain visible. These views do not certify all tunnels.'),
 'mi_s3':('confirmed_regression','p0: v2 adds a new large rounded vertical rock mass within the original open background gap, with visibly different texture scale; full r16 retains it. p1: original mine portal and rails remain visible; full fills the distant background with a new wall, without proving near-portal blockage.'),
 'mi_s4':('needs_reconstruction','Source locators show the rails and ground at a useful height. v2 adds little here; full r16 wraps the low original rock walls in a huge finely tiled roof/wall box. This is background coverage, not room-by-room mine reconstruction.'),
 'ru_s4s':('confirmed_regression','v2 adds disconnected narrow upper strips beyond the source pillars; full r16 turns missing space into an oversized repeated vault. Original white/grey surfaces remain unchanged; no doorway-blockage claim from these views.'),
 'tr_s6':('confirmed_regression','p0: v2 adds jagged disconnected upper planes and narrow vertical pieces; full r16 fills the background with a uniform wall/roof. p1 has an existing source cavity/close geometry, limiting the second view.'),
 'tr_s8':('needs_reconstruction','v2 adds a few ragged upper pieces. Full r16 replaces the large original black opening/background with a continuous green-grey wall/roof. The images do not establish that a near gameplay portal was blocked.'),
 'tr_s9BF':('needs_reconstruction','Both near start/move points show mostly original ground and white source surfaces; v2 changes little here. Full r16 fills the surrounding void with a uniform green-grey enclosure. This does not validate the full arena or native lighting.'),
}

def read(path): return json.loads(path.read_text(encoding='utf-8-sig'))
def write(path,value): path.write_text(json.dumps(value,ensure_ascii=False,indent=2),encoding='utf8')
def link(path): return quote(Path(path).relative_to(HERE).as_posix(),safe='/')

def main():
    renders=read(AUDIT/'batch_render_report.json')
    assert len(renders)==47 and all(r['status']!='failed' for r in renders)
    by_scene={r['scene']:r for r in renders}
    notes=[]
    for filename in ('challenges_review.json','regions_review.json'):
        for note in read(AUDIT/filename)['scenes']:
            note=dict(note)
            note['finding']=note.get('finding',note.get('text',''))
            notes.append(note)
    for r in renders:
        if r['model'] not in ROOT_NOTES: continue
        status,finding=ROOT_NOTES[r['model']]
        path=AUDIT/'contacts'/(r['scene'].replace('\\','__').replace('.xml','.png'))
        assert path.is_file()
        notes.append(dict(scene=r['scene'],status=status,finding=finding,viewed_paths=[str(path)]))
    assert len(notes)==47 and len({n['scene'] for n in notes})==47
    for note in notes:
        r=by_scene[note['scene']]
        note['model']=r['model']
        note['viewpoint_policy']=r['viewpoint_policy']
        note['source_blend']=r['source_blend']
        note['source_sha256']=r['source_sha256']
        note['source_scene_unchanged_by_renderer']=True
        note['derived_blend']=r['derived_blend']
        note['contact']=str(AUDIT/'contacts'/(note['scene'].replace('\\','__').replace('.xml','.png')))
        for path in note['viewed_paths']: assert Path(path).is_file(),path
    notes.sort(key=lambda n:n['scene'])
    result=dict(package='r16_offline',visual_status='REJECTED',game_started=False,
        scenes_in_catalog=142,indoor_scenes_rendered_and_images_reviewed=47,
        outdoor_scenes_not_in_this_visual_review=95,panorama_images=282,
        fallback_camera_scenes=[r['scene'] for r in renders if r['viewpoint_policy'].startswith('UNRELIABLE')],
        status_counts=dict(collections.Counter(n['status'] for n in notes)),
        limitations=['Two views per scene cannot approve all rooms, routes, portals or collision.',
            'Emission previews do not reproduce native lighting or full material shaders.',
            'This review first used opaque emission. A separate native-alpha-mask follow-up must be consulted before confirming alpha-dependent obstructions.',
            'Original grey/white surfaces and pre-existing camera obstructions are not overlay regressions.',
            'Old below-bridge ch1_s9 and closed-door ru_s3 conclusions are withdrawn; see updated individual notes.'],
        scenes=notes)
    write(HERE/'visual_review_20261108.json',result)
    page=['<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Magicka — Blender visual review</title>',
        '<style>body{background:#15171b;color:#eee;font:16px system-ui;max-width:1500px;margin:30px auto;padding:0 20px}h1{font-size:28px}aside{background:#542525;padding:18px;border-radius:8px}input{padding:12px;font:inherit;width:90%;margin:20px 0}article{border-top:1px solid #555;padding:20px 0}img{width:100%;height:auto}a{color:#93c8ff}small{color:#bbb}code{overflow-wrap:anywhere}</style>',
        '<h1>Magicka: проверка геометрии в Blender</h1><aside><b>r16 НЕ ПРОШЛА визуальную проверку.</b> Игра не запускалась. Просмотрены сравнения 47 внутренних сцен. Остальные 95 сцен в этот визуальный обзор не входят.</aside>',
        '<p>В каждом сравнении слева исходник, в центре локальные вставки v2, справа полная r16. Два ряда — две камеры. Чёрный фон показывает пустоту. Это текстурный предпросмотр без штатного освещения. Серая исходная геометрия и изначально перекрытая камера отдельно отмечены.</p>',
        '<p>Результат рендера не равен приёмке сцены. Шесть сцен используют ненадёжные запасные точки; отдельные игровые локаторы тоже дают плохой обзор. Старые утверждения о потолке ниже моста ch1_s9 и закрытой двери ru_s3 отозваны. Проверка масок прозрачности — отдельный последующий этап.</p>',
        '<p><a href="visual_review_20261108.json">Полный отчёт JSON</a></p><input id="filter" placeholder="Поиск сцены, например ru_s5 или Mines" aria-label="Поиск сцены">']
    for note in notes:
        esc=html.escape
        page.append('<article data-search="%s"><h2>%s</h2><small>%s</small><p>%s</p><p><code>%s</code></p><p><a href="%s">Открыть Blender-копию</a> · <a href="%s">Сравнение полностью</a></p><img loading="lazy" src="%s" alt="%s"></article>'%(
            esc((note['scene']+' '+note['finding']).lower()),esc(note['scene']),esc(note['status']),esc(note['finding']),esc(note['viewpoint_policy']),link(note['derived_blend']),link(note['contact']),link(note['contact']),esc(note['scene'])))
    page.append('<script>document.querySelector("#filter").addEventListener("input",e=>{let q=e.target.value.toLowerCase();document.querySelectorAll("article").forEach(a=>a.hidden=!a.dataset.search.includes(q))})</script></html>')
    (HERE/'visual_review_20261108.html').write_text('\n'.join(page),encoding='utf8')
    package=HERE.parent.parent/'dist/geometry_preview_20261108_r16_offline'
    summary=read(package/'validation_summary.json')
    summary.update(visual_validation='FAILED',visual_review=str(HERE/'visual_review_20261108.json'),
        release_recommendation='DO_NOT_INSTALL_R16_GEOMETRY',numeric_checks_scope='Sampled ray coverage and binary integrity only; not room fit, portal visibility or appearance')
    write(package/'validation_summary.json',summary)
    warning='## Визуальная проверка: НЕ ПРОЙДЕНА\n\nПоследующий просмотр в Blender выявил перекрытые исходные арки, поверхности поверх ступеней, висящие части потолков и неподходящие материалы. Численные проверки ниже подтверждают только формат и выборочные лучи; они не означают готовность геометрии. Этот пакет геометрии не устанавливать. См. `FirstPersonMod/rebuild_all/enclosures/visual_review_20261108.html`.\n\n'
    readme=package/'README_RU.md'
    text=readme.read_text(encoding='utf-8-sig')
    if not text.startswith('## Визуальная проверка:'): readme.write_text(warning+text,encoding='utf8')
    print(json.dumps({k:v for k,v in result.items() if k!='scenes'},ensure_ascii=False))

if __name__=='__main__': main()
