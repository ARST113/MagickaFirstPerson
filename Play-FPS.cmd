@echo off
setlocal
set "STAGE=%~dp0dist\manual_test_20261128_01"
if not exist "%STAGE%\game_test\MagickaFirstPerson.dll" (
    echo Magicka FPS test installation is missing.
    pause
    exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%STAGE%\Launch-Preview.ps1" -StagePath "%STAGE%\game_test" -Profile window -Monitor 0
if errorlevel 1 (
    pause
    exit /b 1
)
