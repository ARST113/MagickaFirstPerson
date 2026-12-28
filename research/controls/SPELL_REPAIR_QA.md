# FINAL независимый QA: selective body-queue repair и сохранение native magic

**Дата / срез:** 2026-11-08, staged EXE SHA-256 `391CE95269B02E3D8CB296F7E204F48A8F6620EB62E0F05713E774FF94048DD1`, точно совпадает по SHA-256 с установленным `Magicka.exe`; оригинальный backup `Magicka.exe.before_firstperson_v11042`: `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3`. Runtime DLL: `6D3C6199D00AB8BFCDC4D0D24137A3827B7E9C3FD26329FCAAA05A673B8AFF19`; `tools/PatchMagicka.cs`: `8B7FAACA11ED6C8E26CEA2757194CFA05CE5590EE57875E4376A77283AE6117D`. Исследованы оба исполняемых модуля Mono.Cecil, текущий production patcher и оригинальные декомпилированные `Character`, `KeyboardMouseController`. **Работающей игре, production-исходникам, EXE, DLL и процессу ничего не записывалось.** Все указанные ниже IL-смещения взяты непосредственно из соответствующего файла; они отличаются между original и staged.

## Вердикт по границам исправления

**PASS: новый метод не прекращает `Character.UpdateRenderData` целиком.** В `tools/PatchMagicka.cs:111–154` инъекция ограничена двумя исходными вызовами, которые непосредственно потребляют именно `V_1 = Character/RenderData`:

- original `IL_090B`: `Scene.AddRenderableAdditiveObject(DataChannel, IRenderableAdditiveObject)` — прозрачная/ethereal версия тела;
- original `IL_0926`: `Scene.AddRenderableObject(DataChannel, IRenderableObject)` — обычная версия тела.

Проверка сериализованного stage показывает соответственно `IL_091B` и `IL_0943`; непосредственно перед ними стоят два вызова `RuntimeHooks.HideThirdPersonBody(object)` (`IL_090F`, `IL_0937`), и всего в методе ровно **два** таких хука. Оригинальный `Character.UpdateRenderData` начинался с проверки `mDoNotRender`; staged метод также начинает с этой же проверки, без прежнего раннего `ret` от FPS-мода.

Индекс `bodyLocal=Variables[1]` обоснован реальными метаданными: original и staged имеют по **45 локальных переменных** и `V_1: Magicka.GameLogic.Entities.Character/RenderData`. `PatchMagicka.cs:123–139` требует ровно два вызова `PolygonHead.Scene` с непосредственным предшествующим `ldloc V_1`, одним additive и одним ordinary; проверка здесь fail-closed для неожиданного оригинального IL. Прочие `Scene.AddRenderable*` применяют другие local-переменные, поэтому selection не распространяется на щиты, highlight, ауры.

## Формальная проверка CFG и глубины operand stack

Проведён независимый **worklist data-flow по всем инструкциям** оригинального и staged методов: исходящая глубина = входящая − число снимаемых + число помещаемых элементов; для `call/callvirt/newobj` число аргументов и наличие `this` вычислялись по `MethodReference`, для `ret` — по возвращаемому типу. Для conditional branch проверялись обе дуги, для unconditional — целевой адрес, для `switch` — все цели. Каждая инструкция получает одну согласованную глубину; проверялись underflow, несовпадение глубины в точках слияния, ненулевой стек на `ret`, отсутствие внешних/недействительных целевых инструкций. Метод `UpdateRenderData` не имеет exception handlers.

| Проверка | original `Character.UpdateRenderData` | staged `Character.UpdateRenderData` |
|---|---:|---:|
| Инструкций IL | 1 145 | **1 159 (+14)** |
| Достижимых инструкций CFG | 1 145 / 1 145 | **1 159 / 1 159** |
| Ошибок underflow / merge / ret-stack | 0 | **0** |
| Максимальная вычисленная глубина | 9 | **9** |
| Объявленное `MaxStack` | 9 | **9** |
| Exception handlers | 0 | **0** |
| Недействительных branch-target references | 0 | **0** |

В staged обнаружено **32 уникальных явных целевых инструкции переходов**, все принадлежат тому же `MethodBody.Instructions`. Нет внешнего перехода непосредственно в середину участка `pop/pop/pop`; оба `callvirt Scene.AddRenderable*` имеют входящий `brfalse.s` из соответствующего нового guard. Исходные переходы на общий последующий блок корректно пересчитаны.

### Доказательство локального stack balance двух новых развилок

До оригинального `callvirt` на стеке лежат **ровно три аргумента**, снизу вверх: `PolygonHead.Scene` (receiver), `PolygonHead.DataChannel`, `Character/RenderData`. Метод `HideThirdPersonBody(object)` — реально скомпилированный **`static bool(object)`**, вызывается с отдельным `ldarg.0` поверх этих аргументов. После `call` остаются эти три аргумента плюс результат `bool`; `brfalse.s` потребляет `bool`, оставляя исходные три.

| Путь / offset stage | Стек на входе → на выходе | Реальное назначение |
|---|---|---|
| `IL_090E ldarg.0` / `IL_0936 ldarg.0` | 3 → 4 | `this` для guard |
| `IL_090F call Hide...` / `IL_0937 call Hide...` | 4 → 4 | объект → bool |
| `IL_0914 brfalse.s IL_091B` / `IL_093C brfalse.s IL_0943` | 4 → 3 | Если не скрываем, передать три исходных аргумента нативному callvirt |
| `IL_0916–0918 pop ×3` / `IL_093E–0940 pop ×3` | 3 → 0 | Если скрываем, удалить RenderData, DataChannel, Scene |
| `IL_0919 br.s IL_0920` / `IL_0941 br.s IL_0948` | 0 → 0 | Перейти к оригинальному продолжению |
| `IL_091B callvirt AddRenderableAdditiveObject` / `IL_0943 callvirt AddRenderableObject` | 3 → 0 | Нативный путь рисования тела |
| Merge `IL_0920` / `IL_0948` | **0 с обоих путей** | Далее неизменённая логика метода |

**PASS:** отсутствие лишних аргументов/потери receiver, корректная глубина на обеих ветках; `callvirt` не исполняется для скрываемого локального тела и исполняется с прежними аргументами для остальных персонажей. Оставшаяся часть метода продолжает исполняться в обоих случаях.

### Строгий original ↔ staged structural diff

Из staged в **памяти анализа, без переписывания файлов** были исключены ровно 14 вновь вставленных инструкций: `ldarg.0; call Hide...; brfalse; pop; pop; pop; br` на каждой из двух точек. Получилась последовательность **1 145 инструкций**, совпадающая с оригиналом по индексу, метаданным operands (`MethodReference`, `FieldReference`, locals, branches) и адресатам переходов. Единственное различие — эквивалентное расширение кодировки `br.s` → `br` на индексе 683 (original `IL_08BA` → original `IL_092B`; staged `IL_08BA` → staged `IL_0948`). Это opcode-encoding adjustment при изменении длины метода, а целевая инструкция и семантика прежние. **Других семантических различий нет.**

## Self-shield / post-effects и другие VFX

**PASS: код регистрации эффектов сохранён, управление до него доходит.** После selective bypass последовательность проходит к `SelfShield.Active` и дальнейшим добавлениям `Scene`. Точки в original / staged:

| Эффект / назначение | Original | Stage | Состояние |
|---|---|---|---|
| Highlight additive (V_21) | `IL_07B8` | `IL_07B8` | Нативный call сохранён |
| Invisibility normal distortion `AddPostEffect` (V_22) | `IL_07FD` | `IL_07FD` | Нативный call сохранён |
| Lightning zap `AddPostEffect` (V_23) | `IL_08B5` | `IL_08B5` | Нативный call сохранён |
| **Body ethereal additive (V_1)** | **`IL_090B`** | **`IL_091B`** | **Единственный additive body queue call пропускается для локального avatar** |
| **Body opaque (V_1)** | **`IL_0926`** | **`IL_0943`** | **Единственный opaque body queue call пропускается для локального avatar** |
| Self-shield additive (V_24) | `IL_0AEA` | `IL_0B07` | Нативный call сохранён |
| Self-barrier (V_30) | `IL_0BD6` | `IL_0BF3` | Нативный call сохранён |
| Focused shield additive (V_31) | `IL_0D3B` | `IL_0D58` | Нативный call сохранён |
| Halo/buff aura additive (V_37) | `IL_0E97` | `IL_0EB4` | Нативный call сохранён |

В обоих файлах **девять исходных** вызовов сцены этих видов (5 × `AddRenderableAdditiveObject`, 2 × `AddRenderableObject`, 2 × `AddPostEffect`); именно **два** вызова тела являются conditional, оставшиеся **семь** не изменены. `SelfShield.Active` проверяется после общего merge `IL_0948` — stage `IL_0949 ldflda mSelfShield`, `IL_094E get_Active`, `IL_0953 brfalse`. Другие оригинальные conditions (invisible, zap timer, self-shield active/type, focused, aura count) сохраняются; прохождение условно в точности как в vanilla. Формулировка «preserved» относится к **наличию, достижимости, стековой корректности и оригинальным условиям** VFX, а не к уже подтверждённому визуальному результату GPU.

## Native spell/controller input: не заменён пользовательской симуляцией

**PASS: исходная логика `KeyboardMouseController.Update(DataChannel,float)` сохранена структурно.** Исходный файл — 1 931 IL-инструкция, staged — 1 948. Если из staged in-memory исключить **17** инъекций (две инструкции `ldarg.0; call BeforeInput` на входе, по три `ldarg.0; ldarg.2; call AfterInput` перед каждым из 5 `ret`) и нормализовать ret-branch redirect на ближайший surviving `ret`, остаются **1 931 инструкция**, **0 отличий** по opcode, семантическим operands и destination indices переходов. Дополнительно полный worklist-CFG для input: **original 1 931/1 931 reachable, stage 1 948/1 948 reachable, по 0 underflow/merge/ret errors, MaxObserved=MaxDeclared=5, EH=0**. Все 5 вызовов `AfterInput(object,float)` получают 2 аргумента на стеке, `BeforeInput(object)` — 1.

Совпадающие с оригиналом callsite counts в input:

- `Avatar.ConjureWater`, `ConjureLightning`, `ConjureLife`, `ConjureArcane`, `ConjureShield`, `ConjureEarth`, `ConjureCold`, `ConjureFire`: **по одному** в original и stage;
- `Avatar.Attack`: **два**; `Avatar.Special`, `Avatar.ForcePressed`, `Avatar.AreaPressed`, `Avatar.Boost`, `TutorialManager.RemoveDialogHint`: **по одному**;
- `RuntimeHooks.AfterInput` в production `src/RuntimeHooks.cs:382–455` управляет движением, желаемым направлением тела, прыжком и состоянием нарисованных рук; не вызывает `Conjure*`, `ForcePressed`, `AreaPressed`, `Attack`, `CastSpell` или `Special`. `RemapBindings` (`:277–301`) меняет статические клавиши через оригинальный `SetKey` и не создаёт альтернативного обработчика заклинаний.

При FPS ON сохраняются исходные проверки `KeyboardMouseController.IsPressed`, `ElementManager.CanCast/Cooldown`, `TutorialManager` и `Avatar.HandleCombo/ForcePressed/Attack` (см. `research/KeyboardMouseController.decompiled.cs:614–813`, `research/controls/Avatar.decompiled.cs:1444–1499,1582–1628,1774–1875`). Действующие клавиши: Fire **F**, Water **Q**, Life **Z**, Lightning **X**, Arcane **C**, Earth **V**, Shield **E**, Cold **R**; затем **RMB** (force), **Shift+RMB** (area), **MMB** (self), **Shift+LMB** (weapon), Boost **G**. Эти действия по-прежнему могут быть запрещены текущим уроком, отсутствием staff в настоящем `Equipment[1]`, заполнением очереди или другим нативным условием. Из этого QA не следует, что каждая магия сработает в классе/обучении; доказано, что патч не вырезал стандартный input/cast path.

## Остаточные риски и точная граница утверждений

1. **Рантайм-тест не проводился.** Cecil/CFG/stack-height проверка подтверждает структуру, branch references и глубину; это не эквивалент полноценной проверки типов на уровне CLR JIT, реального GraphicsDevice, визуальной корректности, учебных триггеров и эффективности атак. Тип receiver `Scene`, channel и RenderData на двух original callsites идентичен исходному, а новые два guard callsites ссылаются на существующий скомпилированный `static bool(object)`.
2. `HideThirdPersonBody` в `RuntimeHooks.cs:80–84` основан на `sEnabled && sRemapped && ReferenceEquals(sAvatar,character)` и не проверяет эффективный FPS-кадровый pose. Возможен один кадр скрытого персонажа при menu/cutscene/transition, если camera уже обычная, а remap ещё активен. Это **визуальный** недочёт predicate, не ошибка CFG.
3. Оба пути теперь могут вычислить receiver `Scene` до вызова guard (такова исходная последовательность), даже когда body queue подавляется. Это сохраняет прежние операции построения renderData; исключена только отправка `V_1` в сцену.
4. Остались ранее подтверждённые ограничения исходной FPS-адаптации: `GetMousePick` пересекает плоскость ног, crosshair/window resolution может расходиться, угол `sPitch` не проходит автоматически в vanilla spell direction, HUD-посох лишь временная геометрия, W/A/S/D стихии переназначены. Данный production repair исправляет **локальные shield/status rendering omissions**, но не эти независимые причины жалобы.

## Прицельный live QA после разрешённой установки

Проверять одинаковые комбинации на F8 ON/OFF: после завершения tutorial hint **F→RMB** для native queue/cast, **E→MMB** для self-shield и сравнения эффекта, **E→Shift+RMB** для area shield, **Shift+LMB** для slot-0 weapon. Затем наблюдать `LightningZap`, `Invisible`, aura, shield и cast VFX на локальном игроке, одновременно сверяя, что NPC/второй персонаж остался видимым. В случае исчезновения одного эффекта проверять его собственные `SelfShield.Active`, `IsFocused`, `mZapTimer`, tutor gate прежде чем менять IL. Игра не запускалась в рамках данного QA.
