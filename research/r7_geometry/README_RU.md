# R7 wc_s1 geometry: безопасный runtime guard и source-proof handoff

Исследование 2026-11-10, Magicka 1 Steam 1.10.4.2, исходные координаты **Y-up**. Изменения сделаны только в `src/SceneEnclosureGeometry.cs`, `src/SceneEnclosureSource.cs` и новой `research/r7_geometry/`. Исходные игровые `Magicka.exe`, `PolygonHead.dll`, `Content/**/*.xnb`, текущий stage, `RuntimeHooks.cs`, общие сборочные скрипты, `dist/` и старые Blender/MENC результаты не изменены. Игра и Blender не запускались. Для интеграции нужен prime; готовая игровая сборка не публиковалась.

## Что воспроизведено

В `research/r3_integration/INTEGRATION_NOTE_RU.md` (строки 70–90, 205–211) зафиксированы реальные игровые симптомы в `wc_s1`: чёрные пустоты в FPS, лишняя стена в FPS и изометрии, z-fighting/разрывы UV, чёрные половые заплатки и исчезновение реконструированной стенки при разговоре. Изображение `research/r6b_live_qa_20261110/25_fps_back.jpg` визуально показывает крупную чёрную пустоту при `reconstructed_ceilings=false`. Это связано с отсутствием законченной исходной архитектурной оболочки под камерой FPS; исходная игра была построена под изометрию. В `wc_s1` прежний `wc_s1_reconstruction.bin` был загружен в игре (7 MENC mesh, 3 493 triangles) и продемонстрировал дефекты. Поэтому config `reconstructed_ceilings=false` остаётся обязательным.

Проверены сохранённые source-pinned доказательства:

| Материал | SHA-256 / доказанный результат |
| --- | --- |
| Оригинальный `Content/Levels/WizardCastle/wc_s1.xnb` | `68e8024872ecec93353e63788ba239cd3f54e565de5a3151ec34f0ede76e3d50` |
| Source `rebuild_all/exports/wc_s1.obj` | `d986382011f91d8bd6164fdd9997319453c38f1c1b2e300006a146bb1b744683` |
| Предыдущая полная реконструкция `rooms_20261109/wc_s1/wc_s1_reconstruction.bin` | `d9bb7fcec62e287112cd25b1e2428491f2ad3d647a7180cd478be484cbc9fab6`; **REJECTED_LIVE_QA** |
| Старый pilot 2-triangle ceiling `manual_review_wc_s1/wc_s1_local_ceiling_review.bin` | `97598601d508d55f05ccf4d995f43cc4da3e3cfe4935b936a2f16e6b16192d17`; **REJECTED_AS_SOURCE_UNSUPPORTED** |
| `ceilings/all142_complete_blender/roof_candidate_manifest.json` для wc_s1 | 230 wall upper edges, 10 замкнутых циклов, **0** контуров прошли source-safe size/planarity, **0** разрешённых roof candidates |
| `auto_eye_clearance_preflight/results_final/summary.json` для wc_s1 | 9 original XNB affine-locators; все 9 геометрических eyes с **UNVERIFIED native floor opacity** |
| `native_floor_opacity_47/validation_report.json` | 204 спорных eyes во всех 47 сценах, **0** подтверждённых native render/depth pass bindings, **0** строгих непрозрачных floor promotions |

Отдельный независимый `manual_review_wc_s1_roof_validation/README_RU.md` доказал, что четыре кромки старого малого потолка лежат на расстоянии минимум 3.72759 единицы от ближайшей исходной поверхности на 36 проверенных пробах, при этом для трёх точек нет поверхности даже в радиусе 5. Геометрической опоры не обнаружено. Этот пилот нельзя сохранять как безопасный локальный вариант. Исходный roof manifest указывает, что даже десять замкнутых циклов не прошли отдельный тест подходящего безопасного контура.

В native `wc_s1` используемые прежней полной реконструкцией donor roots **44, 47, 49, 50, 51, 52, 81** имеют `alpha_disabled=false`, `alpha_mask=false`. Исходный шейдер может использовать diffuse texture alpha и соответствующую shader/depth-ветку. Присваивание generated MENC вершинам `Color.a=1` не устраняет возможность отброса пикселя. Нельзя считать `RenderDeferredEffect` на другом pass эквивалентом разобранного `ps_006`. Без привязки конкретного native pixel/depth pass, SHA/alpha исходной текстуры и подтверждённой интерполяции Color0 визуальная непрозрачность новых потолков **остаётся недоказанной**. Эти ограничения не разрешают автоматически перекрыть чёрные пустоты большими плоскостями или закрыть открытые арки.

## Реально внесённые исправления runtime

1. `SceneEnclosureSource.HasApprovedOverlay(sceneName)` возвращает `false` для всех сцен, поскольку ни для одного опубликованного MENC overlay пока не получено сочетание доказательств нативного render/depth pass, безопасных source rims, игровой проходимости и отсутствия побочных эффектов. Пустые имена также отклоняются. `SceneEnclosureGeometry.TryCreate` вызывает этот gate **до чтения бинарного файла и создания GPU-ресурсов**. Даже если в staging ошибочно поставить `reconstructed_ceilings=true`, прежний `wc_s1` MENC и остальные пока неутверждённые overlays не будут показаны. Это сознательное предотвращение ранее наблюдавшихся регрессий в геометрии; в r6 текущий флаг и без того `false`.
2. `SceneEnclosureGeometry.Mesh.Draw` теперь сохраняет и восстанавливает оригинальный `native.GraphicsDevice.RenderState.ReferenceStencil`. Раньше он безусловно сбрасывался в ноль, что могло нарушать последующие нативные deferred passes в случае, когда исходный stencil reference был ненулевым. Установленный `ReferenceStencil=1` во время самого Draw сохраняется. Поскольку overlay gate закрыт, этот код выполняется только после будущего отдельного разрешения проверенного кандидата.

Прежние `SceneEnclosureSource.Matches` и source XNB model path binding сохранены. Никаких изменений физической коллизии, camera hooks, отсечения natively-authored граней, тайминга draw или cutscene логики в данном изменении нет. После временного включения обобщённого `reconstructed_ceilings=true` новый guard блокирует все несертифицированные mesh. Для допуска конкретной локации потребуется source-pinned positive allowlist, внедряемый после независимого доказательства и новой серии тестов.

## Независимый research QA-пакет

`qa_candidate_manifest.json` фиксирует точные исходные XNB/OBJ SHA, идентичность двух отклонённых кандидатов, 10 найденных исходных замкнутых контуров и отсутствие допустимого roof candidate. Статус **`FAIL_CLOSED_NO_SOURCE_BOUNDED_RENDER_DEPTH_VERIFIED_ROOF`**; поля `candidate_binary=null`, `approved_triangles=0`, `candidate_is_installable=false`. Это **исследовательский кандидат для передачи prime перед staged QA проверки guard**, а не готовая поверхность, устраняющая чёрные проёмы. Иначе файл MENC дал бы ложное впечатление завершённой и безопасной реконструкции.

`Validate-R7Geometry.ps1` в read-only режиме проверяет pinned original source hashes, отклонённые binary SHA, root/triangle roof audit, native-first-layer flags, 9 локаторов и 204-eye opacity report, затем независимо компилирует текущий `SceneEnclosureSource.cs` вместе с `GeometryGateRegression.cs` и запускает 10 сценариев: блокировка wc_s1 в обоих регистрах, пустого имени, других неподтверждённых комнат, корректная привязка XNB и отклонение чужой модели. `-CompileRuntime` дополнительно компилирует все актуальные C# runtime sources через C# 2.0/x86 в `research/r7_geometry/offline_validation/`, не изменяя игровой DLL, `build` или `dist`. `Test-R7Negative.ps1` подменяет один source SHA только во временном собственном JSON и требует `FAIL_CLOSED`; временный файл удаляется. Дополнительно проверен неизменённый старый тест `research/input_fix/OwnershipAndSource.Tests.cs` — 11 проверок.

Запуск из корня `/magicka/FirstPersonMod`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r7_geometry\Validate-R7Geometry.ps1 -CompileRuntime
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r7_geometry\Test-R7Negative.ps1
```

При успешном исходном proof, runtime gate возвращает `PASS_RUNTIME_QUARANTINE_AND_SOURCE_PROVENANCE_FAIL_CLOSED`. Все компиляционные `.exe` и `.dll` помещены исключительно в исследовательский `offline_validation/` и не предназначены для прямого копирования в игру. На 2026-11-10 полная компиляция runtime с csc2 x86 прошла с единственным прежним предупреждением CS0414 о `RuntimeHooks.sMouseCentered`; новый runtime gate тест прошёл. Указанные результаты не являются тестом реального GPU stencil pass и не свидетельствуют, что большие чёрные пустоты уже закрыты.

## Что нужно для фактической реконструкции `wc_s1`

Следующее моделирование имеет смысл выполнять с новым source-pinned локальным доказательством на **исходных** треугольниках, подтверждёнными координатами кромок верхних стен, замкнутыми безопасными контурами, свободными проходами к `start0..start3`/`move0..move3`/`exit`, отдельной проверкой верхнего/нижнего уровня и лестниц, а также конкретными native render/depth shader passes каждого донора. Край проектируемой крыши обязан опираться на геометрию исходных стен, иметь непрерывную границу и не пересекать двери, подвижные объекты или исходный маршрут. Для каждого MENC должен быть независимый source SHA/UV/orientation/alpha validator и проверка полного маршрута с sphere clearance и ray cast. Текущие результаты исключают крупный старый MENC и старый двухтреугольный pilot как подходящие базовые поверхности.

Дополнительная игровая QA должна отдельно подтвердить: исходный рендер/глубинный проход верно отображает overlay; нативный stencil не изменяется после Draw; новые стены не возникают в проёмах/камерах в FPS и изометрии; cutscene/пауза/переход не оставляют артефактов; `reconstructed_ceilings=false` сохраняет исходное поведение. Перечень и порядок интеграции координирует prime. Пока эти условия не выполнены, status нового геометрического кандидата **FAIL_CLOSED** и пользовательские чёрные проёмы остаются видимыми.
