# r8 — исходная физическая геометрия Magicka 1, все 142 игровые сцены, OFFLINE

Обновлено: 24 ноября 2026 года. **Итог: 142/142 сцены и 131/131 уникальных XNB-модели имеют доказанно декодированный корневой `LevelModel.CollisionSkin` (10 слотов) и `CameraMesh`; fail-closed случаев нет.** Ранее три заблокированные сцены декодированы последовательным читателем до точного EOF с разбором `AnimatedLevelPart`, `ForceField`, liquids и shared resources. Игра не запускалась. Исходные XNB, `Magicka.exe`, `PolygonHead.dll`, `JigLibX.dll`, общие `src`, `tools`, `dist` и r7 не менялись. Работа и выходные файлы находятся только в `research/r8_native_collision_all/`.

## Точная инвентаризация

| Показатель | Проверенное значение |
| --- | ---: |
| Игровые сцены по исходному манифесту | **142/142** |
| Уникальные исходные XNB-модели | **131**, SHA256 прикреплён к оригиналам |
| Доказанно декодированная нативная физика | **131/131 XNB; 142/142 сцены** |
| Fail-closed / непроверенные модели и сцены | **0 / 0** |
| Source-serialized records | **1 441**: 131 × (10 `CollisionSkin` + 1 `CameraMesh`) |
| Записи слотов после развёртки на сцены | **1 562** = 142 × 11 |
| Заполненные collision-слоты по сценам | **338** |
| Треугольники корневого `LevelModel.CollisionSkin` по сценам | **238 191** |
| Исходные отдельные физические OBJ | **131** (Y-up XYZ, исходная индексация и winding) |
| Blender 4.5.14 LTS headless | **131/131 OBJ, 434/434 меш-объекта, 0 ошибок** |
| Native Water render по сценам (r7) | **91**, из них **83** с `collision_enabled=true` |
| Water-to-LevelModel AABB candidate pairs | **189**, не точные контакты треугольников |

`LevelModel.CollisionSkin` — статическая геометрия физических коллизий JigLibX. Исходный `Magicka.Levels.LevelModel` сериализует строго десять `TriangleMesh`: `ReadBoolean`, при `true` — typed `List<Vector3>`, число треугольников и три `Int32`-индекса на треугольник. `CameraMesh` читается независимо. Эти данные могут отличаться от визуальной BiTree-геометрии. Слот с `ReadBoolean==false` означает отсутствие сериализованной геометрии, а не невидимую стену.

## Доказательный пайплайн

1. **Native read-only decoder.** `NativeLevelCollisionProbe.cs` читает оригинальный Windows XNB4, проверяет SHA и распаковывает его оригинальным XNA 3.1 `Content.DecompressStream`. Для 128 моделей принята единственная полная цепочка `10 slots → CameraMesh → TriggerArea → Locator → NavMesh → shared-resource EOF` с исходным prefix. Несколько кандидатов, неизвестные readers или неполный payload дают `FAIL_CLOSED`.
2. **Последовательный decoder для трёх бывших блокеров.** `r8_fail3_decode_20261124/SequentialLevelModelDecoder.cs` начинает с корня XNB и последовательно разбирает BiTree, рекурсивные `AnimatedLevelPart` (включая их collision/navmesh), lights, effects, physics entities, Water/Lava, `ForceField`, затем корневые collision slots, triggers, locators, NavMesh и все shared resources до точного EOF. Для трёх моделей получен статус `EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF`.
3. **Независимая повторная проверка.** `VerifyNativeCollisionOffline.cs` имеет отдельный read-only парсер байтов и не ищет блок эвристически. По source-pinned позициям он повторно проверяет 131 XNB SHA, decompressed SHA, typed readers, 1 441 запись, реальные индексы, bounds, incidence рёбер и SHA сериализованных мешей. `VerifySequentialProofOffline.cs` независимо проверяет section offsets, 33 меш-записи и EOF трёх последовательных proofs. Исходные SHA также проверяет `Verify-AllR8.ps1`.
4. **Фактическая Blender QA.** `blender_verify_colliders.py` импортирует 131 source-pinned OBJ в память Blender без сохранения `.blend`. Для 434 объектов сверены OBJ SHA, source vertices/triangles, Y-up XYZ bounds и index-edge incidence. Blender отбрасывает 124 исходные вершины, не использованные гранями; они отдельно учтены и не считаются дефектом.
5. **Water crosswalk.** `blender_native_collision_join.py` сопоставляет r7 Water Y-up AABB с корневым `LevelModel.CollisionSkin`. 189 пар — только консервативные пространственные кандидаты, не доказательство контакта, проходимости или поведения физической стены.

## Три ранее заблокированные сцены

| Игровая сцена | Original source XNB SHA256 | Доказанный результат |
| --- | --- | --- |
| `Challenges/chs_osotc_s3.xml` | `98F5228CC6861BF5AC7426C4F3DC5B89A8D78624FCAB4D14E8D6D474CDD3C4FE` | 9 `AnimatedLevelPart`, 3 `ForceField`, 6 shared resources; 3 заполненных корневых collision-слота, 919 треугольников; CameraMesh 54 |
| `Challenges/chs_volcano_hideout.xml` | `B4E076DAA33FA35F3958BB2878858650751E0D30923A5C8F8618C114BDA47849` | 11 `AnimatedLevelPart`, 1 `ForceField`, 9 shared resources; 1 заполненный корневой collision-слот, 292 треугольника; CameraMesh 4 |
| `Tsar/Tsar_Rlyeh/tr_s8.xml` | `8A3465273559285B970F1793956672618279AF72BD2FCED0AAA1420BAB0C1BAA` | 0 `AnimatedLevelPart`, 1 `ForceField`, 0 shared resources; 1 заполненный корневой collision-слот, 1 018 треугольников; CameraMesh 37 |

Для каждой модели независимо подтверждены все 11 корневых mesh records и точный EOF. `AnimatedLevelPart.CollisionSkin` и `ForceField` разобраны как предшествующие секции, но **не экспортируются в корневые OBJ и не входят в статистику 238 191 корневых collision-треугольников**. В `chs_osotc_s3` и `chs_volcano_hideout` decoder насчитал по 3 вложенных animated collision mesh. Это диагностическая граница результата, а не утверждение об отсутствии анимированной физики.

## Основные артефакты

Всё находится в `research/r8_native_collision_all/`:

- `results/all142_native_collision_20261110/scene_native_collision_matrix_142.csv` — все 142 сцены, SHA, 10 слотов и CameraMesh, water count, collision counts и safety status.
- `results/all142_native_collision_20261110/physical_mesh_scene_instances.csv` — 1 562 source slot records по сценам.
- `results/all142_native_collision_20261110/water_to_levelmodel_bbox_candidates.csv` — 189 предварительных AABB-кандидатов.
- `results/all142_native_collision_20261110/summary.json` — итоговая статистика 131/131 и 142/142.
- `final_verified_sources.tsv`, `final_verified_meshes.tsv` — 131 XNB и 1 441 нативная запись геометрии.
- `final_independent_with_obj.tsv` — независимая побайтная проверка и SHA 131 OBJ.
- `collider_obj_y_up/` — 131 source-pinned корневой физический OBJ.
- `r8_fail3_decode_20261124/final_decode/sequential_report.json`, `sequential_proof_pins.tsv`, `independent_sequential_proof_final.tsv` — три root-to-EOF proofs.
- `results/blender_native_collider_qa_final/` и `results/blender_native_collider_qa_p3_recheck_20261124/` — два успешных прогона Blender QA: 131 XNB, 434 объекта, 0 failures.
- `results/all142_native_collision_20261110/validation_20261123T214440006Z.json` и повторный `validation_20261123T215854158Z.json` — завершённые независимые проверки `completed_without_errors=true`.

## Повторная проверка без запуска игры

Из рабочего каталога `FirstPersonMod`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r8_native_collision_all\Verify-AllR8.ps1
```

Скрипт компилирует read-only C# проверяющий код внутри r8, повторно читает все оригинальные XNB, проверяет 1 441 mesh record, три sequential proofs, SHA 131 OBJ, отчёты Blender и hashes оригинальных игровых бинарников. Результаты пишутся только внутрь r8.

Повторный Blender import:

```powershell
blender --background --python .\research\r8_native_collision_all\blender_verify_colliders.py -- "D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod" .\research\r8_native_collision_all\final_independent_with_obj.tsv .\research\r8_native_collision_all\final_verified_meshes.tsv .\research\r8_native_collision_all\results\blender_native_collider_qa_NEW
```

Завершённая проверка:

```
PASS verified=131 unverified=0 slots=1441
PASS independent sequential proofs=3 mesh_records=33 exact_eof=3
PASS native XNB 131/131 exact, zero fail-closed
PASS 142/142 scenes physically verified
PASS 131 OBJ SHA and 434 Blender-imported source-topology matches
PASS original Magicka/PolygonHead/JigLibX hashes; no collision mutation
```

Ни один исходный XNB, игровая физика, DLL либо прежний отчёт r7 не модифицирован. Крыши/roofs не создавались.
