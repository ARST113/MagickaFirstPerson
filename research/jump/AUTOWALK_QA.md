# Magicka FPS P0: постоянное движение/«камера сама бежит вперёд»

**Дата аудита:** 2026-11-08. **Зона изменений:** только этот документ; игра, сборки, модуль `src/` и игровое управление не менялись и не запускались. Источник штатных методов: `Magicka.exe.before_firstperson_v11042`, SHA-256 `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3`, и ранее подготовленные декомпиляции в `research/`. Установленные на момент прямой проверки файлы: `Magicka.exe` SHA-256 `391CE95269B02E3D8CB296F7E204F48A8F6620EB62E0F05713E774FF94048DD1`, `MagickaFirstPerson.dll` SHA-256 `6D3C6199D00AB8BFCDC4D0D24137A3827B7E9C3FD26329FCAAA05A673B8AFF19` (в `FirstPersonMod/dist/` та же DLL). **Исходник `src/RuntimeHooks.cs` в это время параллельно редактируется основным агентом; строки и SHA могут меняться.** Все ссылки на исходник ниже относятся к наблюдённым снимкам 512 строк (13:09), затем 527 строк (13:21), 579 строк (13:22:55).

## 1. Что действительно доказано исходным кодом

В установленной версии `RuntimeHooks.AfterInput` **нет безусловной команды «бежать вперёд»**. Формула движения была:

```csharp
Vector3 forward = new Vector3((float)Math.Sin(sYaw), 0f, (float)Math.Cos(sYaw));
Vector3 right   = new Vector3(-forward.Z, 0f, forward.X);
float f    = (keys.IsKeyDown(Keys.W) ? 1f : 0f) -
             (keys.IsKeyDown(Keys.S) ? 1f : 0f);
float side = (keys.IsKeyDown(Keys.D) ? 1f : 0f) -
             (keys.IsKeyDown(Keys.A) ? 1f : 0f);
Vector3 movement = forward * f + right * side;
if (movement.LengthSquared() > 0.0001f) movement.Normalize();
```

Затем через reflection вызывается сеттер `CharacterBody.Movement = movement`. Для не нажатых WASD `f=side=0`, вектор движения равен `Vector3.Zero`. `research/controls/CharacterBody.decompiled.cs:123-153` подтверждает: `Movement.set` при нулевом векторе устанавливает `mMovement=default(Vector3)` и `mMoving=false`; при ненулевом нормализует желаемое направление и ограничивает длину единицей. В `CharacterBody.AddExternalForces` (`:597-736`) на обычной сухой земле сбрасываются горизонтальные компоненты предыдущей скорости, из `mMovement` формируется новая скорость с учётом `MaxSpeed` и `SpeedMultiplier`, после чего `base.Velocity=value`. Поэтому **в устойчивом grounded-состоянии, если `AfterInput` успешно выставляет нулевой Movement каждый тик, физическое постоянное движение вперёд исключено этими методами**.

`Avatar.MouseMoveStop()` **сам по себе не останавливает физическую скорость и не обнуляет `mMovement`**: `research/Avatar.decompiled.cs:1519-1527` показывает, что метод только ставит `mMove=false`. В старой установленной DLL после этого вызывается `Avatar.UpdateMouseDirection(new Vector2(forward.X, forward.Z),false)`. По `research/Avatar.decompiled.cs:1297-1356`, при `mMove=false` этот метод временно может записать в `CharacterBody.Movement` положительный `value`, но затем обнуляет `value` и в обычном случае `!IsFeared` снова записывает его в Movement. Это **не подтверждает бесконечную ходьбу при нейтральном вводе**; однако двойная запись движения сложна, статусы/чары/скриптовые события меняют выполнение, а при ошибке перед окончательным `Movement=movement` штатный click-to-move остаётся активным. Поэтому отдельный вызов `UpdateMouseDirection(forward)` из `AfterInput` целесообразно удалить: он изменяет также `mDesiredInputDirection` и может вмешиваться в физическое движение. Основной агент уже удалил его в исходнике, но в установленной на момент проверки DLL этот старый вызов **есть** (подтверждено ILSpy непосредственно на `/magicka/MagickaFirstPerson.dll`).

**Установка исправления ещё не была подтверждена:** непосредственно декомпилированная установленная DLL использует `RenderManager.Instance.ScreenSize`, `Game.Instance.MouseState` и `avatar.UpdateMouseDirection(nonzero)`. Текущий редактируемый `src/RuntimeHooks.cs` уже заменил этот участок на `Game.Instance.Window.ClientBounds`, `Mouse.GetState()`, убрал ненулевой `UpdateMouseDirection`, а для нейтрального WASD добавил `StopMovement(avatar)`. Timestamp/хеши установленной DLL, указанные выше, относятся к **предыдущей** логике; нельзя объявлять исправление игровым результатом, пока новая DLL не собрана и не установлена основным агентом.

## 2. Четыре механизма, которые необходимо различить в реальной диагностике

### A. Постоянное вращение FPS-камеры из-за неправильного центра мыши — подтверждённая ошибка расчёта

В ранее установленной версии `BeforeInput` рассчитывал центр через `RenderManager.Instance.ScreenSize.X/Y` и сравнивал его с `Game.Instance.MouseState.X/Y`, затем вызывал `Mouse.SetPosition(centerX,centerY)`. `RenderManager.ScreenSize` относится к рендер-буферу, а XNA `Mouse.GetState/SetPosition` работают с координатами мыши относительно клиентской области окна. При отличиях размера backbuffer, клиентской области или масштабировании DPI курсор может быть телепортирован в неверную точку/ограничен границами окна. Тогда при **полностью неподвижной физической мыши** очередное сравнение возвращает ненулевой `dx`/`dy`, каждый тик выполняется `sYaw -= dx*sSensitivity`, `sPitch -= dy*sSensitivity`, и пользователь видит непрерывное движение изображения. Это **не означает автоматического изменения `Avatar.Position`**.

**Точное исправление уже появилось в исходнике:** использовать `Game.Instance.Window.ClientBounds` для центра, брать `Mouse.GetState()` непосредственно перед компенсацией, обнулять историю `sMouseCentered` при изменении клиентского размера и только после этого `Mouse.SetPosition` (см. исходник после 13:21, `BeforeInput`). Для систем с DPI/виртуализацией дополнительно проверить *фактически достигнутую позицию* после `SetPosition`; если warp не достигает целевого центра, не интегрировать постоянный ненулевой dx/dy в yaw, а диагностировать рассогласование координат. Сам механизм некорректного центра подтверждён кодом, но конкретный размер окна пользователя и то, является ли «бежит вперёд» именно вращением, **пока не измерены**.

### B. Реальное движение тела от штатного click-to-move — возможно при неуспешном postfix

`research/KeyboardMouseController.decompiled.cs:595-609,657-725`: оригинальный обработчик при удержании `KeyboardBindings.Move` (по умолчанию **LMB**, `:1260-1263`) вызывает `mAvatar.MouseMove()`, обрабатывает `mCursorPressedTarget/mLockedTarget` и на следующем тике `UpdateMouseDirection(iValue)` может задать направление движения. Даже в FPS `BeforeInput` и `AfterInput` только обрамляют неизменённый оригинальный `KeyboardMouseController.Update`: `FirstPersonMod/tools/PatchMagicka.cs:55-87` помещает один префикс и postfix перед каждым оригинальным `ret`, включая перенаправление переходов. Декомпиляция **текущего установленного EXE** подтверждает вызов `RuntimeHooks.AfterInput(this,iDeltaTime)` на всех пяти возвратах. Следовательно, если postfix доходит до записи `Movement=Vector3.Zero`, vanilla click-to-move подавляется на следующем физическом тике. Если postfix завершился исключением, ранним возвратом либо reflection не нашёл body/property, оригинальное `mMove/mMovement` способно сохраниться.

При этом `AfterInput` обёрнут в `try { ... } catch(Exception e) { LogError(e); }` (`RuntimeHooks.cs`): исключение только регистрируется с трёхсекундным rate-limit и **не гарантирует остановку**. При `sEnabled=false`, `!sRemapped`, `sController!=source`, `sAvatar==null` или `!TryGetPlayer` метод делает ранний `return`; часть штатного движения уже могла быть выполнена. `BeforeInput` содержит stop при отключении/потере управления, но эти два метода нужно диагностировать в паре. Отдельно: `KeyboardMouseController.SetKey` (`:1221-1225`) просто записывает биндинг, не удаляет конфликтующие пользовательские биндинги; нажатие LMB после ремапа продолжает направляться в native Move. Для корректной игры необходимо сохранить LMB-атаку/взаимодействие, но явно исключить именно **click-to-move** в FPS, сохраняя всю штатную логику заклинаний и меню.

### C. Устаревшее состояние клавиатуры между логическим и рендер-потоками — доказанный канал, фактическое зависание требует измерения

`research/Game.decompiled.cs:200-218` возвращает `Game.Instance.KeyboardState` из закрытого `mKeyboardState` под `mKBStateLock`. Реальное `Keyboard.GetState()` записывается в поле **в `Game.Draw`**, а не в `KeyboardMouseController.Update` (`research/Game.decompiled.cs:669-705`). Штатный контроллер и FPS-postfix читают это закэшированное поле. Если отрисовка/обновление клавиатурного снимка задерживается или новое состояние невозможно получить, последний снимок с нажатой W может продолжать интерпретироваться как `f=+1`, хотя физическая W уже отпущена. Это **условный**, но конкретно подтверждённый кодом источник ложного WASD; не следует утверждать, что рендер действительно завис у пользователя, без сопоставления `Game.Instance.KeyboardState` и прямого `Keyboard.GetState()` по тикам.

### D. Поступательное движение при нулевом Movement в специальных состояниях — обычная физика, требующая отдельного учёта

`CharacterBody.AddExternalForces` сохраняет или затухает предыдущую горизонтальную скорость во время прыжка (`mIsTouchingGround=false`), на льду/жире, при `mIsPushed` или `mAdditionalForce` (`CharacterBody.decompiled.cs:617-660,661-731`). `SpaceJumpBridge` специально переносит `Velocity.X/Z` в импульс перед `JumpState` (`src/SpaceJumpBridge.cs:108-122`). Поэтому после W→Space→отпустить W допустимо инерционное движение **в воздухе**, а после приземления на обычную сухую поверхность физика должна его погасить. Если персонаж сквозь недорендеренную геометрию падает в пустоту, вид «бежит бесконечно» может сопровождать реальное падение и унаследованную XZ-скорость. Не нужно безусловно обнулять `Body.Velocity`: это сломает импульсы, прыжки и атаки с отбрасыванием.

## 3. Конкретное исправление, предлагаемое для production после проверки с владельцем файла

**Изолировать команду движения, ввод и ориентацию.** Ниже точечный образец для `RuntimeHooks.AfterInput` (рекомендация, исходник не менялся этим worker). Важно сохранить native `Controller.Update` для элементов, Cast/Boost/Attack и cooldown:

```csharp
// Снимать реальное состояние WASD на logic thread один раз.
// Оставить Game.Instance.KeyboardState для native-контроллера и его edge-переходов.
KeyboardState physical = Keyboard.GetState();
bool w = physical.IsKeyDown(Keys.W);
bool s = physical.IsKeyDown(Keys.S);
bool a = physical.IsKeyDown(Keys.A);
bool d = physical.IsKeyDown(Keys.D);
float f = (w ? 1f : 0f) - (s ? 1f : 0f);
float side = (d ? 1f : 0f) - (a ? 1f : 0f);
Vector3 move = forward * f + right * side;
if (move.LengthSquared() > 1f) move.Normalize();

// В собственном AfterInput только StopMove flag и запись реальной команды.
avatar.MouseMoveStop();
PropertyInfo bodyProp = typeof(Character).GetProperty("CharacterBody",
    BindingFlags.Instance | BindingFlags.NonPublic);
if (bodyProp == null) throw new MissingMemberException("CharacterBody");
object body = bodyProp.GetValue(avatar, null);
if (body == null) throw new InvalidOperationException("CharacterBody null");
PropertyInfo movementProp = body.GetType().GetProperty("Movement",
    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
PropertyInfo facingProp = body.GetType().GetProperty("DesiredDirection",
    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
if (movementProp == null || !movementProp.CanWrite ||
    facingProp == null || !facingProp.CanWrite)
    throw new MissingMemberException("CharacterBody movement/facing");

movementProp.SetValue(body, move, null);           // даже при нулевом WASD
facingProp.SetValue(body, forward, null);         // строго ПОСЛЕ Movement
```

`Movement` и `DesiredDirection` — подлинные публичные свойства внутреннего типа `CharacterBody`; порядок их записи необходим, так как сеттер первого меняет `mDesiredDirection` (`CharacterBody.decompiled.cs:123-175`). На нулевой ввод писать `Movement=Vector3.Zero` **каждый тик**, включая после LMB, а не ограничиваться вызовом `MouseMoveStop`. **Не вызывать `avatar.UpdateMouseDirection(forward)`** при активном FPS: это штатная функция для mouse-to-ground движения, которая может изменять `Movement`. В текущем редактируемом исходнике эта рекомендация частично реализована; для нейтрального ввода присутствует дополнительный `StopMovement(avatar)`, который вызывает `UpdateMouseDirection(Vector2.Zero)` и **вновь сбрасывает только что установленный `DesiredDirection=forward` к физическому Orientation.Forward**. Это мешает персонажу поворачиваться на месте вслед за FPS-камерой. Лучше завершать нейтральный тик прямым `Movement=Zero; DesiredDirection=forward`; использовать `StopMovement` при F8/потере FPS/захвате UI и в аварийных ветках.

**Fail-closed при реальной ошибке:** `AfterInput` не должен проглатывать отражённую ошибку, оставив vanilla click-to-move. Поставить безопасный сброс команды:

```csharp
catch (Exception error)
{
    try { StopMovement(sAvatar); } catch { /* avatar may be disposed */ }
    sHandsMovementAmount = 0f;
    sDrawActive = false;
    LogError(error);
}
```

Для `!TryGetPlayer` и переключения контроллера сначала остановить **прежний сохранённый Avatar**, затем сбросить binding/camera-модификации, учитывая возможный уже уничтоженный объект. Если `CharacterBody` недоступен, fail-closed логировать ошибку с типом и `property == null`; не считать `movement.LengthSquared()==0` доказательством физической остановки. Выбор прямого `Keyboard.GetState()` как физического источника WASD нуждается в проверке на потокобезопасность/потерю фокуса и производительность под XNA 3.1; минимум для live диагностики — одновременно логировать оба состояния, а затем оставить один проверенный источник управления.

Для координат мыши оставить **клиентский центр**, а при неудачном `Mouse.SetPosition` не интегрировать фиктивный ненулевой dx/dy в yaw. На DPI-scaled оконной игре логировать `ClientBounds`, `RenderManager.ScreenSize`, `Mouse.GetState().X/Y`, требуемый центр и реальную дельту после warp. Не исправлять «побег» увеличением/уменьшением `sSensitivity` без доказательства совпадения координат.

## 4. Runtime regression и диагностические критерии

В течение первых 5–10 секунд воспроизведения (только после сборки/установки под управлением prime) записывать с частотой 5–10 Гц и обязательно на переходе W release:

```text
frame, dt, FPS, focused, controller, uiBlocked, AfterInput_enter/commit/fail,
rawW/rawS/rawA/rawD = Keyboard.GetState(), cachedW/cachedS/cachedA/cachedD = Game.KeyboardState,
LMB/RMB, mMove (если доступно), Body.Movement.XZ, Body.DesiredDirection.XZ,
Body.Velocity.XYZ, Body.IsTouchingGround, IsJumping, IsPushed, IsOnIce/IsOnGrease,
Avatar.Position.XYZ, Camera.Position.XYZ, sYaw, sPitch,
backbufferSize, clientBounds, sampledMouseXY, warpTargetXY, postWarpMouseXY
```

**Сценарий 1 — полный покой:** на сухом ровном полу FPS включён, все WASD, Space и кнопки мыши отпущены, мышь физически неподвижна 5 секунд. После первого успешно выполненного `AfterInput`: `Body.Movement.LengthSquared() <= 1e-6` на каждом тике; после двух штатных physics ticks на земле `abs(Velocity.X)+abs(Velocity.Z) <= 0.05` world units/s; перемещение `Position.XZ` за последние 2 секунды `<=0.05` world units (исключая внешние силы), изменение yaw/pitch при неизменном `Mouse.GetState()` не более 0.005 rad/2 s. Порог скорости является диагностическим допуском, требует адаптации к реальным масштабам/коллизиям, не утверждает, что штатный движок гарантирует конкретное абсолютное значение.

**Сценарий 2 — W release:** W 1 секунда, отпустить и не трогать мышь 3 секунды. Записать оба состояния W и `AfterInput` commit: на первом тике после `rawW=false` должно стать `mMovement=0`; `Moving` и горизонтальная скорость должны обнулиться после следующего grounded physics tick. Если `cachedW=true` при `rawW=false`, источник в устаревшем Game.KeyboardState; если оба false, но `Movement!=0`, postfix не дошёл или другой writer позже; если Movement=0, но `Velocity.XZ!=0`, проверить grounded/ice/pushed/airborne.

**Сценарий 3 — LMB native click-to-move:** на месте держать LMB 2 секунды без WASD; отдельно RMB cast, Shift+LMB attack. Статическая запись `Movement=0` должна перекрыть native click-to-move в каждом fps-тике, а взаимодействие/каст не должны исчезнуть. При удержании LMB в прыжке рассматривать XZ-инерцию отдельно. Если после штатного `KeyboardMouseController.Update` возникает MouseMove и `AfterInput` не commit, это P0 в маршрутизации/исключениях.

**Сценарий 4 — разные размеры окна/DPI:** сначала совпадающие backbuffer/client, затем оконный 125% и 150% DPI либо ручное изменение размера без смены игры; мышь не двигать. Проверить, что после warp физический cursorXY сходится с clientCenter (ошибка <=1–2 px), yaw/pitch не накапливают постоянную дельту и позиция персонажа остаётся постоянной. Если камера вращается, а Avatar.Position не меняется, это ошибка mouse-centering/camera pose, **не WASD/autowalk**.

**Сценарий 5 — переходы:** F8 FPS→vanilla→FPS, alt-tab во время W, открытие chat/menu/tutorial popup, потеря фокуса, смена сцены/уровня. Ни одна ветка раннего возврата или catch не должна оставлять `CharacterBody.Movement` со старым ненулевым вектором. Во время OverlayPause с `dt=0` запретить приём новой команды. На F8 проверить восстановление исходных привязок и отсутствие остаточной mMove-блокировки.

**Сценарий 6 — законная инерция:** W→Space→отпустить W, прыжок на сухой поверхности; повторить на льду, жире, после отбрасывания. `Movement=0` при отпущенной W, но `Velocity.XZ` некоторое время не равна нулю. На сухой поверхности после посадки должна затухнуть; нулевую скорость в середине прыжка навязывать нельзя.

**Ключевой критерий P0:** для реальной ошибки «сама бежит вперёд» предъявить одновременно `raw WASD=0`, `AfterInput commit`, `Movement` и `Velocity`, `Avatar.Position delta`, и `sYaw delta`. Эти пять наблюдений однозначно отделяют самопроизвольный ввод, физическую инерцию, ошибку postfix и вращение камеры.

## 5. Статус исправления

- **Исходный код** уже содержит изменения для mouse-centering и neutral movement, внесённые параллельно другим агентом. Этот аудит не менял их и не утверждает об их работоспособности до запуска.
- **Установленная DLL**, непосредственно проверенная ILSpy, ещё содержит старую логику `ScreenSize` и `UpdateMouseDirection(nonzero)` (хеш выше). Поэтому на момент аудита исправление пользователя не было продемонстрировано в game runtime.
- **IL-подключение postfix** присутствует на всех пяти возвратах установленного `KeyboardMouseController.Update`; добавление ещё одного общего postfix само по себе не исправит ошибку. Требуется проверка успешного выполнения, свежести input snapshot и реальных координат мыши.
- **Наивное объяснение** «AfterInput безусловно двигает вперёд» опровергается текущей формулой и `CharacterBody.Movement`. Для вывода о конкретной причине у пользователя необходим указанный короткий capture в live игре.
