# Верхняя стена лестницы в замке

В комнате `sw_s6` над скошенным рядом кладки каждый узкий прямоугольник повторяет квадратный участок текстуры целиком, хотя высота полосы превышает 10 м. У [стены](../../src/StairWall.cs) берём координаты текстуры с нижнего ряда при совпадении позиции в плане. Выше продолжаем рисунок с тем же масштабом. Координаты вершин, освещение, нормали и касательные сохраняются. Дополнительно в [наборе граней](../../src/CastleMarsh.cs) восстановлен стык из двух треугольников 312–313.

[Проверка](Measure.cs) читает оригинал через XNA, проверяет контрольную сумму уровня и сравнивает копию буфера с исправленной. В результате (`result.txt`) 86 треугольников, совпали все 258 углов и проверены все 258 сторон. Изменены только вершины 641–812. Поверхности с совпадающими координатами вне стены сохранены. [Проверка границы окна](../r15_tower/README.md) выполнена отдельно.

Повторить из каталога игры в PowerShell

```powershell
$m = (Resolve-Path .\FirstPersonMod).Path
$dir="$m\research\r15_stairs"
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /main:Measure /platform:x86 "/out:$dir\Measure.exe" "/reference:$xna" "$m\research\r15_ch9\ColorSource.cs" "$dir\Measure.cs" "$m\src\StairWall.cs"
if($LASTEXITCODE){throw 'build'}
Copy-Item "$m\research\r15_ch9\Color.exe.config" "$dir\Measure.exe.config" -Force
 & "$dir\Measure.exe" "$pwd\Content\Levels\Swamp\sw_s6.xnb" | Tee-Object "$dir\result.txt"
 if($LASTEXITCODE){throw 'test failed'}
```
