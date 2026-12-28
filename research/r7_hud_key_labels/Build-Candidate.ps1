param(
    [switch]$SkipCompilation
)
$ErrorActionPreference = 'Stop'

$researchRoot = $PSScriptRoot
$modRoot = (Resolve-Path -LiteralPath (Join-Path $researchRoot '..\..')).Path
$gameRoot = (Resolve-Path -LiteralPath (Join-Path $modRoot '..')).Path
$sourcePath = Join-Path $modRoot 'src\RuntimeHooks.cs'
$candidatePath = Join-Path $researchRoot 'RuntimeHooks.hudlabels.candidate.cs'

function ReplaceExactlyOnce([string]$whole, [string]$original, [string]$replacement, [string]$label) {
    $first = $whole.IndexOf($original, [StringComparison]::Ordinal)
    if ($first -lt 0) { throw "Missing source anchor: $label" }
    if ($whole.IndexOf($original, $first + 1, [StringComparison]::Ordinal) -ge 0) {
        throw "Ambiguous source anchor: $label"
    }
    return $whole.Replace($original, $replacement)
}

$source = [IO.File]::ReadAllText($sourcePath)
$nl = if ($source.Contains("`r`n")) { "`r`n" } else { "`n" }

$anchor = @(
    '        private static void ChangeBinding(string action, Keys key)',
    '        {',
    '            object binding = Enum.Parse(sBindingType, action, false);',
    '            sSetKey.Invoke(sController, new object[] { binding, key });',
    '        }'
) -join $nl

$helper = @(
    '',
    '        // This is the original keyboard-options menu HUD refresh API.',
    '        // KeyboardHUD.UpdateControls rereads the live native Binding array.',
    '        private static void RefreshNativeElementKeyLabels()',
    '        {',
    '            try',
    '            {',
    '                // HasInstance avoids constructing a graphics HUD from input.',
    '                // A HUD constructed later reads the then-current bindings.',
    '                if (Magicka.Misc.Singleton<Magicka.CoreFramework.GameSystem.HUDCustomisation.HUDManager>.HasInstance)',
    '                    Magicka.Misc.Singleton<Magicka.CoreFramework.GameSystem.HUDCustomisation.HUDManager>',
    '                        .Instance.UpdateControls();',
    '            }',
    '            catch (Exception error) { LogError(error); }',
    '        }'
) -join $nl

$candidate = ReplaceExactlyOnce $source $anchor ($anchor + $nl + $helper) 'ChangeBinding/method insertion'
$originalCopy = @(
    '                Array active = sBindingsField.GetValue(null) as Array;',
    '                if (active != null && active.Length == sOriginalBindings.Length)',
    '                    Array.Copy(sOriginalBindings, active, active.Length);'
) -join $nl
$newCopy = @(
    '                Array active = sBindingsField.GetValue(null) as Array;',
    '                if (active != null && active.Length == sOriginalBindings.Length)',
    '                {',
    '                    Array.Copy(sOriginalBindings, active, active.Length);',
    '                    RefreshNativeElementKeyLabels();',
    '                }'
) -join $nl
$candidate = ReplaceExactlyOnce $candidate $originalCopy $newCopy 'RestoreBindings Array.Copy'

$remapAnchor = @(
    '                sRemapped = true;',
    '            }',
    '            catch',
    '            {',
    '                // SetKey is invoked through reflection.'
) -join $nl
$remapUpdated = @(
    '                sRemapped = true;',
    '                RefreshNativeElementKeyLabels();',
    '            }',
    '            catch',
    '            {',
    '                // SetKey is invoked through reflection.'
) -join $nl
$candidate = ReplaceExactlyOnce $candidate $remapAnchor $remapUpdated 'RemapBindings commit'

if ($candidate -eq $source) { throw 'No candidate modifications detected' }
[IO.File]::WriteAllText($candidatePath, $candidate, (New-Object Text.UTF8Encoding($false)))

$sourceHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $sourcePath).Hash
$candidateHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $candidatePath).Hash
Write-Output "Source SHA256: $sourceHash"
Write-Output "Candidate SHA256: $candidateHash"
Write-Output "Candidate: $candidatePath"

if ($SkipCompilation) { return }
$csc2 = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
$xna = Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll'
$xnaGame = Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll'
$originalExe = Join-Path $gameRoot 'Magicka.exe.before_firstperson_v11042'
$polygonHead = Join-Path $gameRoot 'PolygonHead.dll'
$jiglib = Join-Path $gameRoot 'JigLibX.dll'
foreach ($required in @($csc2, $xna, $xnaGame, $originalExe, $polygonHead, $jiglib)) {
    if (-not (Test-Path -LiteralPath $required)) { throw "Missing prerequisite: $required" }
}
$sources = @(Get-ChildItem -LiteralPath (Join-Path $modRoot 'src') -Filter '*.cs' |
    Where-Object { $_.Name -ne 'RuntimeHooks.cs' } | ForEach-Object FullName) + $candidatePath
$output = Join-Path $researchRoot 'MagickaFirstPerson.HudKeyLabels.Candidate.dll'
$args2 = @('/nologo', '/target:library', '/platform:x86', "/out:$output",
    "/reference:$originalExe", "/reference:$polygonHead", "/reference:$jiglib",
    "/reference:$xna", "/reference:$xnaGame") + $sources
& $csc2 @args2
if ($LASTEXITCODE -ne 0) { throw "CLR2 candidate compile failed: $LASTEXITCODE" }
Write-Output "PASS_CLR2_HUD_CANDIDATE: $output"
