"""Write an evidence-linked handoff for the continuation after Qoder."""
import hashlib, html, json
from pathlib import Path
HERE=Path(__file__).resolve().parent
MOD=HERE.parents[1]
STAGE=MOD/'dist/rooms_integration_20261109_codex_r2'
ROOM=MOD/'rebuild_all/enclosures/rooms_20261109/wc_s3'
def read(path):return json.loads(path.read_text(encoding='utf-8-sig'))
audit=read(STAGE/'staged_bundle_audit.json')
room=read(ROOM/'entrance_reopen_verification.json')
assert audit['status']=='PASS_STAGED_SIX_ROOMS' and not audit['errors']
assert room['status']=='PASS_REOPENED_PARTIAL_WC_S3_ENTRANCE'
assert hashlib.sha256((ROOM/'wc_s3_entrance_reconstructed.blend').read_bytes()).hexdigest()==room['blend_sha256']
qa=(HERE/'validate_codex_r2.log').read_text(encoding='utf-8-sig',errors='replace')
assert 'OFFLINE_CHECKS_PASSED; game was not started' in qa
assert 'PASS runtime mouse ownership:' in qa
cards=[]
for before in sorted(ROOM.glob('[0-9][0-9]_*_original.png')):
    after=before.with_name(before.name.replace('_original','_reconstructed'))
    if not after.exists():continue
    label=before.stem.removesuffix('_original')
    cards.append('<section><h2>'+html.escape(label)+'</h2><div class="pair">'+
                 '<figure><figcaption>Исходная сцена</figcaption><img src="'+before.name+'"></figure>'+
                 '<figure><figcaption>Достроенный участок</figcaption><img src="'+after.name+'"></figure></div></section>')
assert len(cards)==7
(ROOM/'Обзор_участка.html').write_text('''<!doctype html><html lang="ru"><meta charset="utf-8">
<title>Magicka wc_s3 — входной участок</title><style>
body{max-width:1500px;margin:32px auto;padding:0 24px;background:#171b20;color:#e5e9ef;font:17px/1.5 system-ui}
h1{font-size:30px}h2{font-size:19px}.pair{display:grid;grid-template-columns:1fr 1fr;gap:16px}
figure{margin:0}img{width:100%;display:block}section{margin:28px 0}a{color:#9dc9ff}
@media(max-width:700px){.pair{grid-template-columns:1fr}}</style>
<h1>WizardCastle/wc_s3 — входной зал, кладовая и возвратный коридор</h1>
<p>Достроен участок локации: стены, своды и участок пола за точкой возврата.
Остальные участки обучения пока не восстановлены. Проект не добавлен в игровую сборку r2.</p>
<p>Все пары сняты из одинаковых камер в Blender. Просмотр использует diffuse-текстуры;
нативное освещение и сложные шейдерные маски здесь не воспроизводятся.</p>
<p><a href="wc_s3_entrance_reconstructed.blend">Редактируемый Blender-проект</a> ·
<a href="entrance_reopen_verification.json">Проверка повторного открытия</a></p>'''+''.join(cards)+'</html>',encoding='utf-8')
readme='''# Продолжение сборки Qoder — Codex r2, 9 ноября 2026

Собрана отдельная офлайн-копия. Игра не запускалась. Исходные EXE/DLL не заменялись.

## Состав
- Шесть готовых Blender-реконструкций r3: wc_s1, wc_s2, havindr_s2, sw_s2S, ru_s4s, md_s5S.
- 9361 треугольник дополнений. Точные исходные XNB/SHA и материалы проверены.
- В `game_test/FirstPersonEnclosures` и верхнем `FirstPersonEnclosures` ровно эти шесть файлов и индекс.
- Исторические отвергнутые оболочки, автоматически скопированные старым build.ps1,
  перемещены в `historical_rejected_do_not_install`: это архив, не активные ресурсы.
- Взята текущая версия RuntimeHooks.cs: диагностический журнал больше не вызывает
  Mouse.GetState() в потоке обработки ввода, а читает сохранённый снимок кадра.
  По сравнению с Qoder это единственное изменение инструкций в 241 сравниваемом элементе DLL.
- Конфиг: FPS и реконструкции включены; временные руки выключены; eye_offset_from_head=-0.24.

## Проверка
Политика относительной мыши — 14 проверок; владение движением/привязка источников — 11;
форматы вершин — 130; жизненный цикл геометрии, фон неба и прекращение движения при
потере фокуса — PASS. Вызовы 18 заклинаний/действий в патченном EXE сохранены.
Проверены место вызова геометрии и CLR2 JIT без создания Game/GraphicsDevice.
Новая IL-проверка владения мышью обнаруживает два лишних опроса в старой DLL Qoder,
а на этой DLL проходит. Это не подтверждение отсутствия дрейфа во время игры.

Доказательства: `staged_bundle_audit.json`, `current_runtime_semantics.txt`,
`qa/VerifyMouseOwnership.exe`; подробные журналы — `../../research/r3_integration/`.
Патченные EXE/PolygonHead совпадают со сборкой Qoder, изменена только runtime DLL.

## Ограничения и продолжение
Работа в игровом рендере, физика и управление ещё не проверены в игре.
Остальные локации целиком не восстановлены. Новый входной участок wc_s3 с кладовой
проверен отдельно в Blender и намеренно не включён в эту шестикомнатную сборку.

Без нового указания пользователя Magicka не запускать. Для дальнейшей разработки
открывать `../../../FirstPersonMod/rebuild_all/enclosures/rooms_20261109/wc_s3/`.
'''
(STAGE/'README_RU.md').write_text(readme,encoding='utf-8')
note=f'''# Где продолжено после Qoder — 9 ноября 2026

Последняя рабочая офлайн-сборка: `dist/rooms_integration_20261109_codex_r2`.
Проверка: PASS_STAGED_SIX_ROOMS; полный журнал `validate_codex_r2.log`.
Сборка Qoder сохранена без изменений. Разница runtime — только диагностический опрос мыши
в AfterInput. Изменение уже находилось в текущих исходниках; Codex перенёс его в новую сборку
и добавил регрессионную IL-проверку в `research/ValidateOffline.ps1`.
Проверка на старой DLL воспроизводит дефект: `qoder_mouse_regression.log`.

## Новая фактическая работа над локацией
`rebuild_all/enclosures/rooms_20261109/wc_s3/wc_s3_entrance_reconstructed.blend`
и `Обзор_участка.html`: входной зал, северная кладовая, возвратный коридор.
Добавлено {room['new_triangles']} треугольника, упакована {room['packed_readable_images']} текстура.
Сохранены все {room['original_meshes_preserved']} исходных меша: XYZ, UV, топология, матрицы, слоты материалов.
Проверены 7 пар рендеров, 6 отрезков проходов и 8 вертикальных проверок потолка.
При повторном открытии проверено совпадение XYZ/UV дополнений с экспортом MENC,
все нормали единичные; два вырожденных треугольника обнаружены и удалены при построении.
Отчёт: `entrance_reopen_verification.json`.

Это ЧАСТЬ wc_s3, не седьмая завершённая сцена. `wc_s3_entrance_ONLY.bin` не добавлять
в активный индекс до восстановления остальных участков и общего аудита.
Текущие общие счётчики остаются: 6 восстановленных сцен, 9 локальных исправлений,
32 незавершённых интерьера, 95 исходных наружных сцен. Исходный экспорт 142 сцен не повторялся.

## Точная следующая область
В локальных координатах U=(X+Z)/sqrt(2), V=(Z-X)/sqrt(2), Y вверх:
- Готовый участок: основной зал U[-28,14], V[-7,9], северный проход/кладовая до V26;
  возвратный коридор U[-24.18,-19.18], V[-16.3,-7.16].
- Сохранены открытыми: северная арка U≈-22,V15; западный проход кладовой U≈-28,V21;
  южный проход к механизмам U≈7,V-7. Западный и южный проходы ведут в недостроенные части.
- Продолжать западную кладовую/каменный коридор U[-36,-28], V[16,26] и далее к пещере;
  затем южную трассу механизмов, мостов и финального участка обучения.
- Не закрывать отверстия мостов, не добавлять статические стены поверх движущихся механизмов.
  Проверять исходные root32/36 (пол), root43/52 (стены) и XML wc_s3 с анимациями/событиями.
- В Blender preview скрыты сохранённые no-diffuse плоскости: это не утверждение об их
  видимости в движке. Освещение и сложные native shader masks остаются непроверенными.

Magicka НЕ запускалась. Исходные Magicka.exe/PolygonHead.dll имеют прежние SHA-256.
В исходные сохранения не записывалось; r2 использует отдельную копию SaveData.
'''
(HERE/'CODEX_CONTINUATION_RU.md').write_text(note,encoding='utf-8')
progress_path=MOD/'rebuild_all/enclosures/rooms_20261109/scene_progress_142.json'
progress=read(progress_path)
progress['partial_blender_sections']=[{'model':'wc_s3','status':room['status'],
    'blend':str(ROOM/'wc_s3_entrance_reconstructed.blend'),
    'report':str(ROOM/'entrance_reopen_verification.json'),
    'full_scene_count_increment':0,'engine_installed':False}]
progress['latest_offline_integration']=str(STAGE)
progress_path.write_text(json.dumps(progress,ensure_ascii=False,indent=2),encoding='utf-8')
print('CONTINUATION_DOCUMENTED: six-room stage + verified partial wc_s3; game not launched')
