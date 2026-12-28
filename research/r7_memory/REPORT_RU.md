# r7: увеличение адресного пространства x86 Magicka FPS staged через LAA

Дата: 2026-11-10. Статус: **изменение staging-конвейера реализовано; новая сборка с LAA проверена офлайн; игровой регрессионный тест не выполнялся**.

## Почему выполнено это изменение

В `research/r6b_live_qa_20261110/errorReport_2026.11.10-10.22.38_(1).txt:1-15` зафиксирован `OutOfMemoryException` на `LoaderThread` во время `ConditionCollection → MissileEntity → Avatar.InitializeCache → PlayState.Initialize` при переходе с главы 1 на главу 2. По `research/r6b_live_qa_20261110/REPORT_RU.md:28-43`, перед падением Private Bytes процесса составляли порядка **1,18 ГБ**, а новый процесс успешно загрузил то же сохранение с Private Bytes приблизительно **0,81–1,06 ГБ**. Это свидетельствует о зависимости от состояния процесса, но **не доказывает** утечку. У исходной и r6b staged `Magicka.exe` COFF `Characteristics=0x0102`, x86 PE32, CLR 2.5, `IMAGE_FILE_LARGE_ADDRESS_AWARE=0`.

Ещё один независимый OOM r5 описан в `research/r6_memory/REPORT_RU.md`: D3D `Texture2D.CreateTexture` при штатном `SubMenuCutscene.OnEnter` 10 ноября 01:10:06. Ни один из стеков не показывает, что именно ограничение виртуального адресного пространства было единственной причиной отказа.

Для x86 процесса **на 64-битной Windows** LAA снимает обычное ограничение пользовательского виртуального адресного пространства порядка 2 ГиБ, позволяя процессу адресовать до 4 ГиБ (теоретический предел, доступный диапазон меньше из-за системных областей и резервирования). CLR Flags `0x00000003` содержит 32BITREQUIRED: сам процесс остаётся 32-битным. Чтобы **включить** `IMAGE_FILE_LARGE_ADDRESS_AWARE`, необходимо **установить** бит COFF `0x0020`, а не очистить его. Результат `Characteristics=0x0122`.

## Реализовано

1. `stage_preview.ps1` после `PatchMagicka.exe` и `VerifyInputIL.exe` вызывает `research/r7_memory/Set-StagedLargeAddressAware.ps1`, меняющий **только** `dist/<новый-stage>/Magicka.FPS.staged.exe`; затем копирует изменённый EXE в `game_test/Magicka.exe` и немедленно проверяет оба `Verify-StagedLargeAddressAware.ps1`.
2. `PeLaa.Core.ps1` строго разбирает DOS/PE32/I386, таблицы секций, CLR-заголовок версии 2.x, метаданные, присутствие импортов и смещение checksum. Патч отказывается менять бинарник с CLR StrongNameSigned либо PE Authenticode-сертификатом. Отказ также следует при попытке указать любую папку вне **прямого дочернего каталога** `FirstPersonMod/dist` или junction вместо каталога.
3. Патч установки LAA меняет только два байта `IMAGE_FILE_HEADER.Characteristics` и четыре байта поля OptionalHeader CheckSum (если требуются изменения каждого байта); PE checksum пересчитывается, сохраняются CLR-метаданные, IL, импортируемые функции и всё содержимое секций. После записи выполняется повторный парсинг PE/CLR.
4. `Verify-StagedLargeAddressAware.ps1` проверяет флаг на обеих staged-копиях, полное SHA256-равенство `Magicka.FPS.staged.exe` и `game_test/Magicka.exe`, CLR/импорты, контрольные суммы **оригинального** Magicka.exe и backup; checksum проверяется независимо через Windows `imagehlp.dll` `MapFileAndCheckSumW`.
5. `Test-StagedLargeAddressAware.ps1` на временном клоне проверенной r6b staged EXE проверяет точечные byte-diffs, загрузку имени управляемой сборки через `AssemblyName.GetAssemblyName`, идемпотентность повторного патча, запрет пути к оригиналу и равенство обеих staged-копий. Временный тестовый каталог удаляется после теста.

## Проверки 10 ноября 2026 года

Изолированный проверочный stage: `dist/rooms_integration_20261110_r7_memory_laa_offline`. Выполнен полный `stage_preview.ps1` с шестью MENC r3, затем `research/r3_integration/FinalizeR6Preview.ps1` (в каталоге остались шесть MENC и индекс, `reconstructed_ceilings=false`, оригинальные SaveData не затрагивались), затем `research/ValidateOffline.ps1`. Последний завершился **`OFFLINE_CHECKS_PASSED`**: `VerifyInputIL` (сохранены 18 spell/action-путей), геометрический IL hook, native mouse ownership, CLR2 JIT `Game.Draw`, проверка прыжка, катсцен, sky, lifecycle графических ресурсов, 130 проверок vertex layout. Игра и её графический движок не запускались.

Отдельный тест на копии r6b: **`LAA_FUNCTIONAL_OFFLINE_PASS`**; изменены только **4 байта** PE-заголовка, повторное применение не изменяет SHA256, `AssemblyName.GetAssemblyName`: `Magicka, Version=1.10.4.2, PublicKeyToken=null`. Отдельный запуск `Verify-StagedLargeAddressAware.ps1`: **`STAGED_LAA_PE32_CLR2_PASS`**, checksum подтверждён `ImageHlp` (`header=computed=0x0035DFC2`).

| Объект | SHA256 |
|---|---|
| Оригинальный `Magicka.exe` и его резервная копия | `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3` |
| Оригинальный `PolygonHead.dll` и его резервная копия | `AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8` |
| r6b staged EXE **до** LAA | `6C3D61210A16FFF69CAE8E10C4402C01D6A1B65441DAB58B47C3573B1C6D2B89` |
| r7 staged `Magicka.FPS.staged.exe` **после** LAA | `6C276EE4454EA8375B15B4A40B6F4D6FF4AB13FF8B9293C6E3EBC29F926B855B` |
| r7 `game_test/Magicka.exe` **после** LAA | `6C276EE4454EA8375B15B4A40B6F4D6FF4AB13FF8B9293C6E3EBC29F926B855B` |
| r7 `PolygonHead.FPS.staged.dll` | `51ADA1A0A5E3964DD4D722423841FCADCF26748F5D1DCBF2351EE2BB3C144CC7` |

Проверенный PE: `PE32 x86, COFF Characteristics=0x0122, CLR runtime 2.5, CLR flags=0x00000003, import RVA=0x0034F6B0, PE checksum=0x0035DFC2`. Исходный EXE сохраняет `Characteristics=0x0102`. Исходные EXE/DLL, директории `src`, `tools`, оригинальные `Content/XNB` и оригинальный `SaveData` не изменялись в этой задаче. Единственный изменённый общий сценарий сборки — `stage_preview.ps1`.

## Риски и пределы утверждения

- **LAA — увеличение адресного бюджета, а не исправление доказанной утечки.** Недостаток видеопамяти или ресурсов D3D9, фрагментация managed heap/VA, ошибки выделения внутри runtime и накопление невысвобождённых объектов могут продолжаться. Наблюдавшиеся 1,18 ГБ Private Bytes сами по себе не доказывают достижение 2-ГиБ VA. На 32-битной Windows без специальных параметров загрузки выгода от LAA может отсутствовать.
- **Требуется реальное игровое QA.** XNA 3.1, Direct3D9, старые native DLL, XInput, Steam API и другой unmanaged код могут иметь допущения о 31-битных указателях/положительных адресах. Если приложение реально получает адреса выше `0x7FFFFFFF`, возможны новые дефекты или вылеты; тест IL/JIT не проверяет эту совместимость.
- **Изолированное внедрение и откат.** Предыдущий r6b stage и оригинальные EXE нетронуты; чтобы исключить LAA из нового test-run, используйте прежний проверенный r6b каталог, не изменяя реальные игровые файлы. Новую версию следует сравнивать с r6b на одной Windows x64 машине в одинаковом сценарии главы 1→2, измеряя Private Bytes, Virtual Bytes и динамику после переходов (`research/r6_memory/Sample-ProcessMemory.ps1`); при возможности использовать VMMap для Largest Free Block и журнал загрузки D3D-текстур. Отсутствие вылета за одну длительную сессию не подтверждает устранение первопричины.

Для повторения в **новом уникальном** каталоге `dist` (только офлайн, пользовательские разрешения на живой тест отдельно):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\research\r7_memory\Test-StagedLargeAddressAware.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\stage_preview.ps1 -Name r7_memory_new_offline -Enclosures .\dist\rooms_blender_20261109_r3\FirstPersonEnclosures
powershell -NoProfile -ExecutionPolicy Bypass -File .\research\r3_integration\FinalizeR6Preview.ps1 -StageDir .\dist\r7_memory_new_offline
powershell -NoProfile -ExecutionPolicy Bypass -File .\research\r7_memory\Verify-StagedLargeAddressAware.ps1 -StageDir .\dist\r7_memory_new_offline
powershell -NoProfile -ExecutionPolicy Bypass -File .\research\ValidateOffline.ps1 -StageDir .\dist\r7_memory_new_offline
```
