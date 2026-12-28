# Magicka 1.10.4.2 — изолированный аудит нативного оружия и посоха для FPS

Статус 2026-11-10: **подтверждены корневые причины, собран и проверен автономный IL-прототип подавления world-render экипировки; интеграции, запуска игры и визуальной проверки нет**. Во второй итерации отдельно исправлен разрешённый `FirstPersonMod/src/HandsOverlay.cs`: гигантские тёмные плоские руки и условный посох F9 устранены на уровне исходника, сохранился прицел. Остальные новые файлы находятся исключительно в `FirstPersonMod/research/r6_weapon_viewmodel/`.

## Проверенная исходная сборка и первоисточники

- `/magicka/Magicka.exe` и `/magicka/Magicka.exe.before_firstperson_v11042`: одинаковый SHA256 `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3` в конце проверки.
- `Item.decompiled.cs` и `Pickable.decompiled.cs` получены локальным ILSpyCmd 9.1 из установленной `Magicka.exe`; исходные XNB, DLL игры и сохранения не изменялись.
- `../controls/Character.decompiled.cs`, `../controls/Avatar.decompiled.cs`, `../../src/RuntimeHooks.cs`, `../../tools/PatchMagicka.cs` были изучены только на чтение. Их строки могут измениться при параллельных правках; использовать указанные сигнатуры и контрольные инварианты IL.
- Оригинальные C#-объекты: `Magicka.GameLogic.Entities.Items.Item`, `Pickable`, `Attachment`; `Magicka.GameLogic.Entities.Avatar` и `Character`.

## Причины дефектов

1. `PatchMagicka.cs:263-305` подавляет **только** два вызова `Scene.AddRenderableObject/AddRenderableAdditiveObject` внутри `Character.UpdateRenderData(DataChannel, BoundingSphere, float)`. Его локальная переменная — `Character.RenderData` тела. Оружие и посох самостоятельные `Item` и не попадают под этот фильтр.
2. `Pickable.decompiled.cs:532-567` доказывает независимую очередь изображения предмета: в `Pickable.Update(DataChannel,float)` при `mVisible && !mIsInvisible && !HideModel` вызывается `Scene.AddRenderableObject` (стр. 550-553), и при `mHighlighted` вызывается `Scene.AddRenderableAdditiveObject` (стр. 554-563). `Item.decompiled.cs:884-954` вызывает `base.Update(...)` (стр. 932), после чего обновляет трансформ эффекта, игровую механику и иные состояния. Подавлять целиком `Item.Update` нельзя.
3. `Character.decompiled.cs:4116-4136` вычисляет `GetItemAttachOrientation(index)`, пишет `item.Transform` и выполняет `item.Update` для `!mDead`; на смерти этот блок перестаёт исполняться. Последняя pose/transform сохраняется в объекте. `Character.Die:5309-5433` устанавливает `mDead=true`; сам по себе `Die` не выполняет общее удаление или отвязку всех `mEquipment`. Точные условия повторной постановки предмета в рендер-очередь после смерти ещё требуют проверки игровых кадров, но имеющийся код допускает застывший предмет.
4. `RuntimeHooks.cs:419-423` скрывает world-body по локальному `sAvatar`. `RestoreBindings:614-635` сбрасывает `sAvatar=null`, в том числе при неуспешном `TryGetPlayer` (умерший `Avatar` возвращает false). `CameraPose:1033-1059` выключает `RenderActive` при `sAvatar.Dead`. Поэтому фильтр экипировки, основанный исключительно на `sAvatar` или `RenderActive`, теряет владельца во время смерти.
5. Нативная анимация оружия существует: `Character.Attack(Animations,bool):5449-5470` выставляет `mAttacking` и `mNextAttackAnimation`; `GoToAnimation:5155-5189` выбирает анимации с учётом `Item.WeaponClass`; `GetItemAttachOrientation:5272-5282` умножает bind-pose крепления на актуальную bone-transform. Однако весь этот цикл формирует предмет в системе координат world-body, а не FPS-камеры. Временный `src/HandsOverlay.cs` — рисование двухмерной условной руки/палочки, привязка к реальному `Item.Model` отсутствует.

## Изолированный прототип и что он доказывает

`WeaponWorldRenderGate.cs` — компилируемый под .NET 2.0/XNA 3.1 адаптер. `ObserveFrame(sceneIdentity, localAvatar, firstPersonEnabled)` хранит identity последнего **живого** локального аватара в пределах текущей сцены и сохраняет его на период смерти, даже если `RuntimeHooks.TryGetPlayer` уже вернул null. При выключении FPS или переходе в другую сцену lease освобождается. `SuppressWorldMesh(object)` возвращает true только после явного `SetNativeViewmodelVerified(true)`, причём по умолчанию он **всегда false**, и только для `Item`, у которого одновременно выполнены: `Owner` — тот же аватар, `Attached=true`, `AnimationDetached=false`, **тот же экземпляр** есть в `Avatar.Equipment[].Item`. Таким образом, оторванное/брошенное оружие, предметы другого игрока, взятый взамен предмет и неизвестные объекты сохраняют оригинальный путь отображения. `MayRenderViewmodel` выключает отображение на смерти.

`PatchPickableRenderQueueTrial.cs` — отдельный Mono.Cecil патчер **только для экспериментальной копии** Magicka.exe. Fail-closed проверяет точный SHA исходной сборки, существование `Pickable.Update`, одного native world-enqueue и одного highlight-enqueue, а также вызов `Pickable.Update` из `Item.Update`. Вставляет два статических `SuppressWorldMesh(object)` вызова непосредственно перед двумя `Scene.AddRenderable*`, сохраняя native update, эффекты, анимацию, действия, оригинальные вызовы `Scene` и стек аргументов. Проведена обратная верификация сформированной сборки.

Данные из реального offline-прогона:

```text
NATIVE PASS: Pickable.Update 1 mesh + 1 highlight enqueue; Item.Update calls base once
PATCH PASS: 2 gate calls verified; native queue calls retained
PROBE_SHA256=4DCDB4BB144415D45F7BFFDA5DBF8E5AC21A6E3F94142CE2823779DF79DF549C
PASS native item visibility scenarios=16
```

`WeaponWorldRenderGate.Tests.cs` использует без вызовов конструкторов изолированные объектные заготовки настоящих типов из установленной `Magicka.exe`, проверяя две экипированные позиции, отключённый FPS, другого игрока, animation-detached предмет, лежащий предмет, замену экипировки, смерть и исчезновение live-ссылки на игрока, смену сцены, возрождение, выключение FPS. Исполняется как x86 .NET 2.0 console и **не запускает игру**.

## Воспроизводимость

Команды ниже выполняются в каталоге `/magicka` (Windows PowerShell 5.1), вывод и исходники остаются в `research/r6_weapon_viewmodel/`:

```powershell
$d = 'FirstPersonMod/research/r6_weapon_viewmodel'
$xna = 'C:\Windows\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll'
$native = 'Magicka.exe.before_firstperson_v11042'
$csc2 = 'C:\Windows\Microsoft.NET\Framework\v2.0.50727\csc.exe'
$csc4 = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $csc2 /nologo /target:library /platform:x86 "/out:$d/WeaponWorldRenderGate.dll" "/reference:$native" /reference:PolygonHead.dll /reference:XNAnimation.dll "/reference:$xna" "$d/WeaponWorldRenderGate.cs"
& $csc2 /nologo /target:exe /platform:x86 "/out:$d/WeaponWorldRenderGate.Tests.exe" "/reference:$native" "/reference:$d/WeaponWorldRenderGate.dll" /reference:PolygonHead.dll /reference:XNAnimation.dll "/reference:$xna" "$d/WeaponWorldRenderGate.Tests.cs"
& "$d/WeaponWorldRenderGate.Tests.exe"
& $csc4 /nologo /target:exe "/out:$d/PatchPickableRenderQueueTrial.exe" "/reference:$d/Mono.Cecil.dll" "/reference:$d/Mono.Cecil.Rocks.dll" "$d/PatchPickableRenderQueueTrial.cs"
# Последний аргумент обязан быть НЕСУЩЕСТВУЮЩИМ новым путём.
& "$d/PatchPickableRenderQueueTrial.exe" $native "$d/WeaponWorldRenderGate.dll" "$d/Magicka.R6.WeaponQueue.newprobe.exe"
```

Файлы `Mono.Cecil.dll` и `Mono.Cecil.Rocks.dll` — локальные копии с `FirstPersonMod/dist/geometry_preview_20261108/`, требуются для работы автономного патчера; их копирование не меняет общую сборку. В тестах, запущенных из корня Magicka, отдельный `AssemblyResolve` разрешает родные игровые DLL с диска. Для x86 нативной `Magicka.exe` тест обязательно компилируется с `/platform:x86`.

## Предлагаемые точки подключения (для prime)

**Связать native world-item queue с отдельно захваченной session identity.** Prime может перенести `WeaponWorldRenderGate.cs` в мод или подключить его проверенный API в существующую сборку. Необходимо вызывать `ObserveFrame(currentGameScene, resolvedAvatarOrNull, sEnabled)` до early return `RuntimeHooks.BeforeInput`; критично сохранить `currentGameScene` и previous avatar при смерти и вызвать `Reset` при выключении F8, смене сцены и выгрузке мира. Нельзя гейтить одним `sRenderActive`: на смерти он падает в false. В `PatchMagicka.cs` повторить паттерн `InstallBodyRenderHook` для **двух** enqueue-вызовов `Pickable.Update`, импортировав статический метод gate после внедрения его в настоящий runtime; проверять реальное количество якорей до записи DLL. Не вызывать `SetNativeViewmodelVerified(true)` до подтверждённого native viewmodel, иначе герой окажется без оружия.

## R6b: изолированная интеграционная сборка и исправление F9

`src/HandsOverlay.cs` теперь ограничен четырьмя геометрическими прямоугольниками прицела (24 вершины, 8 треугольников). Раньше F9 строил крупные 2D sleeve/staff полигоны с цветами `Color(37,43,68)`, `Color(25,29,49)` и непроверенной схематичной палкой. Проблема воспроизведена по точному коду, а live r6b жалоба подтверждает внешний вид. Любой F9 больше не может инициировать отрисовку этих полигонов. В renderer-пути добавлены `Effect.Begin(SaveStateMode.SaveState)`, восстановление ресурса `Textures[0]`, `VertexDeclaration`, depth/write, alpha blending/testing, scissor, culling, fill и color-write маски с `try/finally`. `RuntimeHooks.HudEnabled` и нативные механики ввода сохраняются.

`F9` при отсутствии полноценного оригинального viewmodel сейчас **не отображает руки**. Это намеренная безопасная деградация: видимые руки могут быть включены после runtime доказательства соответствия native shader, материалов, весов костей и ориентации предмета. Не выдавать версию за окончательно реализованное оружие от первого лица.

Созданы два готовых к ревью патч-артефакта, **пока не применённые к общим файлам**:

- `PatchMagicka.world_item_integration.patch`: атомарное добавление двух хуков native `Pickable.Update` в существующий `PatchMagicka.cs`, с проверкой точного числа очередей и вызовов в финальном IL.
- `RuntimeHooks.world_item_integration.patch`: вызов из `BeforeInput` с сохранением владельца во время смерти и тонкий публичный мост `HideEquippedWorldItem(object)`; основан на моментальном снимке рабочего `RuntimeHooks.cs`, который редактируется другим исполнителем. При реальной интеграции обязательно согласовать текущий исходник. К нему подключается `WeaponWorldRenderGate.cs` и требуется добавить его в официальный список компиляции `build.ps1`.

`MakeIntegrationPreview.ps1` создаёт исключительно внутри этой папки полные копии `RuntimeHooks.integration.preview.cs` и `PatchMagicka.integration.preview.cs` по строгим якорям исходника; собраны `MagickaFirstPerson.integration.preview.dll` (CLR 2.0, x86) и `PatchMagicka.integration.preview.exe` (CLR 4, x86). Патчер создал только `Magicka.R6b.weapon.integration.preview.exe` в этой папке. В нём подтверждены оба новых item-hook плюс все прежние r6b input/camera/body/hands/geometry хуки, исходный исполняемый файл оставлен неизменным.

Выводы проверок:

```text
PASS CLR2 overlay IL: reticle-only=4 quads, synthetic hands=0, render-state restore hooks present
PASS native item visibility scenarios=16
RUNTIME_CSC_EXIT=0 (only existing CS0414 RuntimeHooks.sMouseCentered)
PATCHER_CSC_EXIT=0
Pickable.Update: local equipped native world/outline suppression hooks=2
Patched output SHA256: 5728E84545668C6CCF8909183C54BF3F7C3680D10BC5194DD29CCD2E758C0873
git apply --check PatchMagicka.world_item_integration.patch: PASS
git apply --check RuntimeHooks.world_item_integration.patch: PASS
```

`VerifyHandsOverlayIL.cs` проверяет **реально собранную** DLL через Mono.Cecil, отсутствие `SlantedQuad`, ровно четыре `Quad`, отсутствие прежнего `HandsEnabled` вызова в foreground и наличие вызовов управления жизненным циклом эффекта и сохранения render states. Прямое GPU-тестирование откладывается до разрешённого игрового запуска.

`research/hands/NativeHandsCandidate.cs` изучен повторно. Он уже реализует native `SkinnedModelBasicEffect.Technique.NonDeffered`, берёт `Avatar.Model` и `Equipment[1].Item.Model`, умеет получать `BlendIndices/BlendWeight` и фильтрует меши. Но `ProbeOnly=true`, GPU buffer readback и реальные треугольники двух рук не проверены, а `ViewmodelYawRadians=MathHelper.Pi` и `ViewmodelOffset=(0,-0.8,-1.6)` являются непроверенными значениями. У посоха `BasicEffect` передаёт только `DiffuseTexture0/DiffuseColor0` вместо полного deferred material. Исходники обеспечивают возможность исследовательского рендеринга, но включать это без native runtime probe нельзя.

**Создать отдельный камерный viewmodel, ориентированный актуальной камерой.** В `research/hands/` уже есть `NativeGeometryProbe`, `NativeArmSubsetTrial`, `NativeStaffTrial`, `NativeHandsCandidate`, собирающиеся против XNA 3.1; сначала безопасно запустить `ProbeOnly=true` в согласованном тестовом контуре. Использовать `Avatar.Model` и `AnimationController.SkinnedBoneTransforms` для настоящих рукавов и рук, `Avatar.Equipment[0].Item.Model` — оружие, `[1]` — посох, а `GetItemAttachOrientation`/actual `Item.Transform` — чтобы учитывать оригинальные движения, замахи и grip. Для перехода в camera space использовать world-to-actor inversion и **актуальные** yaw/pitch FPS-камеры; конкретный знак осей, угол захвата и depth occlusion требуют игровой калибровки. Подмена мыши синтетической `HandsAttacking` не доказывает native attack state; приоритет имеют `Avatar.Attacking`, `CurrentAnimation`, реальные skin bone matrices.

**На смерть и смену экипировки.** Viewmodel должен завершать отрисовку при `Avatar.Dead` и удалять созданные им GPU-ресурсы при смене avatar/item/model/device. При возрождении пересоздавать их по новому экземпляру, не менять `Item.Transform`, `Item.Visible` и `IsInvisible`, которые задействованы нативными эффектами и светом. Обязательно проверить dropped/throwing weapon: `Attached=false` или `AnimationDetached=true` должны снимать запрет world mesh.

## Не пройденные гейты

1. Никто не запускал игру и не получал скриншот после подключения нового фильтра. Подавление реальных кадров, смерть, респавн, атаки, смена экипировки и сетевые состояния остаются **runtime UNVERIFIED**. Успех IL proof показывает корректное расположение hook, а не видимость готового viewmodel.
2. Исходная версия `NativeHandsCandidate` является `ProbeOnly`; по её материалам не доказаны реальные веса костей, геометрия двух рук, экранная позиция, слои материалов, совместимость выбранного оружия. Без подтверждения не переводить на автоматическое рисование native mesh.
3. Глобальный state gating предметов добавляется к симметричному suppress-body и требует согласования жизненного цикла FPS во время смерти. После выключения FPS оригинальное тело и предметы могут снова появиться; при необходимости посмертное скрытие надо согласовать с политикой возврата камеры на third-person, а не делать безусловным.
4. Декомпиляция и проверка IL выполнены для SHA, указанного в начале; любые иные версии или повторные экспериментальные патчи должны падать на проверках anchor count или hash. Экспериментальный `Magicka.R6.WeaponQueue.probe.exe` нельзя использовать для замены оригинальной `Magicka.exe`.
