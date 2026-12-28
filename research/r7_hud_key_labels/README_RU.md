# R7: подписи клавиш восьми элементов в FPS HUD и обучении

**Дата:** 10.11.2026. **Платформа:** Magicka 1.10.4.2, оригинальный `Magicka.exe.before_firstperson_v11042`, SHA-256 `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3`. **Статус:** точная причина найдена по исходной декомпиляции; подготовлен компилируемый изолированный кандидат, проверен статически. **Игра не запускалась.** Исходный `src/RuntimeHooks.cs`, `tools`, общие стадии, игровые EXE/DLL/XNB, SaveData не изменялись.

## 1. Корневая причина: `KeyboardHUD` кэширует подписи до FPS-переназначения

На изображении `research/r7_release/r7_11_rmb_cast.jpg` слева внизу видны Q W E R / A S D F, несмотря на то, что r7 переназначает элементы в `RuntimeHooks.RemapBindings` на **Q Z E R / X C V F**. Это не спрайты с нарисованными в текстуре буквами: сам оригинальный рендер `Magicka.GameLogic.UI.KeyboardHUD.RenderData.DrawIcon(...)` выводит текст через `mKeyTexts[iElementIndex].Draw(...)` (`KeyboardHUD.original.decompiled.cs:69–98`).

`KeyboardHUD` создаёт восемь `Text` и единожды вызывает `UpdateControls()` в конструкторе (`KeyboardHUD.original.decompiled.cs:308–321`). `UpdateControls()` (`:337–347`) берёт **все восемь** подписей через `KeyboardMouseController.KeyToString(KeyboardBindings.<элемент>)` и кладёт их в `mKeyTexts[0..7]`. Последующее обычное `KeyboardHUD.Update(...)` (`:349–383`) обновляет cooldown, saturation и GUI render data, **не перечитывая** привязки.

Сам исходный `KeyboardMouseController.KeyToString(...)` (`research/KeyboardMouseController.decompiled.cs:1470–1488`) читает живой `mKeyboardBindings[(int)iKey]`, а затем преобразует код клавиши через `MapVirtualKey`/`Keys.ToString`, либо возвращает локализованное имя мышиной кнопки. Следовательно, для исправления достаточно штатно попросить HUD **перечитать текущие назначения**; не требуется рисовать собственные буквы, менять `KeyboardBindings`, текстуры и оригинальную логику заклинаний.

Проверенный исходный API для этого существует: `Magicka.CoreFramework.GameSystem.HUDCustomisation.HUDManager.UpdateControls()` публичный (`HUDManager.original.decompiled.cs:149–155`), при оригинальном HUD он вызывает `mOriginalHUD.UpdateControls()`. Оригинальная страница назначения клавиш сама вызывает **тот же** метод в `SubMenuOptionsKeyboard.OnExit()` сразу после копирования обновлённых биндингов в настройки (`SubMenuOptionsKeyboard.original.decompiled.cs:530–537`). `Magicka.Misc.Singleton<T>.HasInstance` (`Singleton.original.decompiled.cs:15–35`) проверяет наличие живого singleton **без его создания**.

## 2. Готовый патч: две точки синхронизации, без изменения input dispatch

Артефакт для ведущего агента: **`RuntimeHooks.hudlabels.patch`**. Он меняет исключительно `src/RuntimeHooks.cs` и добавляет небольшой метод `RefreshNativeElementKeyLabels()`:

```csharp
private static void RefreshNativeElementKeyLabels()
{
    try
    {
        if (Magicka.Misc.Singleton<Magicka.CoreFramework.GameSystem.HUDCustomisation.HUDManager>.HasInstance)
            Magicka.Misc.Singleton<Magicka.CoreFramework.GameSystem.HUDCustomisation.HUDManager>
                .Instance.UpdateControls();
    }
    catch (Exception error) { LogError(error); }
}
```

Вызывается в двух конкретных местах существующего FPS-переключения:

1. **После успешного `sRemapped = true`** в `RemapBindings` (внутри существующего `try`), чтобы после `SetKey` HUD отобразил действующие Q/Z/E/R/X/C/V/F. При ошибке обновления HUD все исключения перехватываются отдельно и не меняют уже установленные родные назначения, элементные cooldown и защиту `RemapBindings`.
2. **После `Array.Copy(sOriginalBindings, active, active.Length)`** в `RestoreBindings`, чтобы F8 OFF показывал в HUD исходную сохранённую пользовательскую схему, включая стандартные W/A/S/D, когда применимы. Вызов выполняется только при совпадении длины двух массивов, после фактического восстановления.

Перед обращением к `HUDManager.Instance` проверяется `HasInstance`: это исключает создание graphics HUD в момент FPS-input callback. Если экземпляра пока нет, будущий `KeyboardHUD` самостоятельно прочитает актуальный массив при создании. `HUDManager.UpdateControls()` уже ограничивает обновление оригинальным HUD (`OriginalHUDActive`); логика других HUD, смена управления WASD и `Mouse.GetState` не затрагиваются.

Патч можно применить через стандартную операцию `apply_patch` к `src/RuntimeHooks.cs` после завершения работы со staging. Он также был **отдельно применён на копии исходника** `RuntimeHooks.patch_smoke.cs` внутри этого исследовательского каталога; после удаления комментариев исходный код совпал с независимо сгенерированным и успешно скомпилированным `RuntimeHooks.hudlabels.candidate.cs`. Готовый для review скомпилированный артефакт: **`MagickaFirstPerson.HudKeyLabels.Candidate.dll`**.

## 3. Обучающие подсказки: уже динамические пиктограммы, отдельный путь текста

Исходный `TutorialManager.HintRenderData.RenderIconKeyBoard(...)` (`TutorialManager.original.decompiled.cs:268–588`) читает `KeyboardMouseController.KeyToString` **непосредственно при отрисовке**. Для групповых подсказок `HintAnimations.Conjure` видны вызовы для молнии, арканы и огня (`:400–408`); для отдельных подсказок всех восьми элементов `HintAnimations.ConjureWater` … `ConjureFire` используются `KeyToString` (`:445–473`). Эти пиктограммы должны уже показывать актуальные Z/X/C/V после remap без нового hook, при условии что именно данная анимация отображается.

Текст обучающих диалогов имеет иной путь: `TutorialManager.SetElementHint(..., string iText, ...)` (`:1871–1906`) добавляет локализованное имя элемента к **переданному уровнем тексту**, а `DialogHintRenderData.SetInfo` показывает этот текст. Уровень/локализация могут содержать статически написанную клавишу; это **не устранено и не доказано по каждому уровню**. Пиктограммы `HintAnimations.CastForce/Area/Self` рисуются из координат статической текстуры `UI/HUD/Tutorial` (`:480–588`), поэтому необязательная старая опция `swap_cast_move_buttons=true` может сделать подсказку для ПКМ вновь неточной. В r7 по умолчанию сохранено native RMB casting, что согласуется со штатной пиктограммой.

Также существуют **альтернативные стили HUD** (Gold/Iron/Moba). Они используют `ElementWidget.SetElement()` (`ElementWidget.original.decompiled.cs:71–81`), который единожды присваивает `mKeyText.Text = GetKeyboardBinding()`; `GetKeyboardBinding()` (`:120–133`) тоже считывает нативный `KeyToString`. `HUDManager.UpdateControls()` явно не обновляет такой `CurrentHUD`. Настоящий патч исправляет **подтверждённый original `KeyboardHUD` со скриншота**, а сохранение нового состояния букв на альтернативных стилях требует отдельного проверенного hook для их собственных элементов и игрового тестирования. Запуск `CurrentHUD.Initialise()` или повторный `ElementWidget.SetElement()` без аудита неприемлем: второй метод подписывается на `OnEnabledStateChanged`, что может дублировать обработчики.

## 4. Воспроизводимая офлайн-проверка

Из каталога `/magicka`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\research\r7_hud_key_labels\Run-OfflineVerification.ps1
```

`Build-Candidate.ps1` проверяет три точных строковых якоря текущего `RuntimeHooks.cs` (по одному экземпляру), записывает модифицированную копию только сюда, компилирует полную DLL по текущему списку `src/*.cs` с подменой единственного файла `RuntimeHooks` под **CLR2/x86/XNA3.1**. Входная исходная версия остаётся в неизменном виде.

`VerifyHudLabelIL.cs` через **Mono.Cecil** сравнивает реальные IL-методы чистой Magicka с кандидатом: SHA исходной игры, singleton `HasInstance` без конструкции HUD, ровно 8 `KeyToString`/8 `Text.SetText` в `KeyboardHUD.UpdateControls`, native `UpdateControls` в меню, 11+ динамических учебных глифов, проверку `OriginalHUDActive`, одиночные refresh-вызовы после remap и restore, `Array.Copy` родных привязок, девять исходных `SetKey` (8 элементов + Boost), наличие native конъюгации всех восьми элементов и отсутствие дублирующих Conjure* в моде. По завершении скрипт дополнительно перепроверяет SHA исходного `RuntimeHooks.cs` и чистого `Magicka.exe`.

**Последний реальный результат:**

```text
PASS_CLR2_HUD_CANDIDATE
PASS_R7_HUD_LABELS: 62 assertions
PASS_ISOLATED_HUD_LABELS_OFFLINE_ONLY
```

CLR2 компиляция выдаёт только ранее имевшееся предупреждение `CS0414` (`sMouseCentered` не используется); ошибок сборки нет. SHA-256 прочитанного `src/RuntimeHooks.cs` во время последней проверки: `D41F5B6F68B9831D505C29B74A1A3420463091349A1F9DA27A15AA84912AEF8A`. SHA-256 созданного `RuntimeHooks.hudlabels.candidate.cs`: `0AF271307F50EBAF6DEEDB146B0A406B183E638975926477469FF1FDB5C27B97`.

## 5. Необходимый игровой тест в следующей staging-сессии

При оригинальном HUD зайти на уровень с восьмью элементами. Включённый FPS должен показывать сверху над иконками **Q Z E R / X C V F** без задержки, при этом ввод Z/X/C/V в движении должен пополнять штатную очередь. Однократно выключить FPS клавишей F8: над иконками должна вернуться исходная нативная схема пользователя (при стандартных настройках **Q W E R / A S D F**). Включить FPS вновь и подтвердить повторное обновление; отдельно проверить подсказку для Life и Lightning и применение F + ПКМ. Проверить выход из катсцены и смену сцены, не создаёт ли HUD Manager ошибку. Дополнительно в альтернативном HUD удостовериться, что при F8 переключении не возникает регрессов, и зафиксировать, нужны ли собственные события обновления глифов.

Состояние **QA_PLAYED_VERIFIED не присвоено**: запущенную игру контролирует ведущий агент. Интеграция предлагаемого двухточечного патча допускается в новую изолированную сборку, после чего понадобится live A/B тест.
