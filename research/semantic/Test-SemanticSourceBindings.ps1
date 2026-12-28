param([string]$BridgePath)
$ErrorActionPreference = 'Stop'
if (-not $BridgePath) {
    $BridgePath = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'src\SemanticBridge.cs'
}
$sourcePath = Resolve-Path -LiteralPath $BridgePath
if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) { throw "Missing prerequisite: $sourcePath" }
$tempRoot = Join-Path $PSScriptRoot '.tmp'
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
$env:TMP = $tempRoot
$env:TEMP = $tempRoot
$source = [System.IO.File]::ReadAllText($sourcePath)
$script:checks = 0

function Get-BalancedBlock {
    param([string]$Text, [string]$Signature)
    $start = $Text.IndexOf($Signature, [System.StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Signature not found in SemanticBridge.cs: $Signature" }
    $open = $Text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Body not found in SemanticBridge.cs: $Signature" }
    $depth = 0
    for ($i = $open; $i -lt $Text.Length; $i++) {
        if ($Text[$i] -ceq '{') { $depth++ }
        elseif ($Text[$i] -ceq '}') {
            $depth--
            if ($depth -eq 0) { return $Text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Body is not balanced in SemanticBridge.cs: $Signature"
}

function Assert-Source {
    param([string]$Text, [string]$Pattern, [string]$Name)
    $options = [System.Text.RegularExpressions.RegexOptions]::Singleline
    if (-not [regex]::IsMatch($Text, $Pattern, $options)) { throw "SOURCE GUARD FAILED: $Name" }
    $script:checks++
    Write-Host "PASS: $Name"
}

function Assert-Absent {
    param([string]$Text, [string]$Pattern, [string]$Name)
    $options = [System.Text.RegularExpressions.RegexOptions]::Singleline
    if ([regex]::IsMatch($Text, $Pattern, $options)) { throw "SOURCE GUARD FAILED: $Name" }
    $script:checks++
    Write-Host "PASS: $Name"
}

function Assert-Order {
    param([string]$Text, [string[]]$Tokens, [string]$Name)
    $previous = -1
    foreach ($token in $Tokens) {
        $position = $Text.IndexOf($token, [System.StringComparison]::Ordinal)
        if ($position -lt 0 -or $position -le $previous) {
            throw "SOURCE GUARD FAILED: $Name (missing or out of order: $token)"
        }
        $previous = $position
    }
    $script:checks++
    Write-Host "PASS: $Name"
}

$getMember = Get-BalancedBlock -Text $source -Signature 'private static object GetMember(object target, string name)'
$validate = Get-BalancedBlock -Text $source -Signature 'private static void ValidateActionParameters(Hashtable parameters, string method)'
$execute = Get-BalancedBlock -Text $source -Signature 'private Response ExecuteAction(object id, Hashtable parameters)'
$ownership = Get-BalancedBlock -Text $source -Signature 'private static string InputOwnershipReason()'
$requireOwnership = Get-BalancedBlock -Text $source -Signature 'private static void RequireInputOwnership()'
$dialog = Get-BalancedBlock -Text $source -Signature 'private static Hashtable DialogInputAction(Hashtable parameters)'
$menu = Get-BalancedBlock -Text $source -Signature 'private static MenuContext RequireMenuContext(string direction)'
$menuTakes = Get-BalancedBlock -Text $source -Signature 'private static bool MenuTakesInput(object menuState, object tome, object dialogs, object currentMenu)'
$findDialog = Get-BalancedBlock -Text $source -Signature 'private static object FindDialogInteractor(object dialogs)'
$tutorial = Get-BalancedBlock -Text $source -Signature 'private static Hashtable TutorialSnapshot()'
$conjure = Get-BalancedBlock -Text $source -Signature 'private static Hashtable ConjureNative(Avatar avatar, string element)'
$fingerprint = Get-BalancedBlock -Text $source -Signature 'private static string QueueFingerprint(object queue)'
$combat = Get-BalancedBlock -Text $source -Signature 'private void CombatButton(string button, bool pressed, GameContext context)'
$cast = Get-BalancedBlock -Text $source -Signature 'private Hashtable CastSpellAction(Hashtable parameters, GameContext context)'
$audioStart = $source.IndexOf('private static Hashtable AudioSnapshot()', [System.StringComparison]::Ordinal)
$audioEnd = $source.IndexOf('private static Hashtable BodySnapshot(object body)', [System.StringComparison]::Ordinal)
if ($audioStart -lt 0 -or $audioEnd -le $audioStart) { throw 'Audio snapshot source region not found' }
$audio = $source.Substring($audioStart, $audioEnd - $audioStart)

Assert-Source -Text $getMember -Pattern 'property\.GetIndexParameters\(\)\.Length == 0 &&\s*property\.GetGetMethod\(true\) != null\)\s*return property\.GetValue\(target, null\);' -Name 'GetMember checks a non-public getter with GetGetMethod(true)'
Assert-Absent -Text $getMember -Pattern 'property\.CanRead' -Name 'GetMember does not use the public-only CanRead shortcut'
Assert-Source -Text $validate -Pattern 'case "stop_move":\s*case "jump":\s*case "startup_continue":\s*case "interact":\s*RequireFields\(parameters, "type"\);' -Name 'jump and stop_move accept only type'
Assert-Source -Text $execute -Pattern 'case "interact":\s*context\.Avatar\.Interact\(\);\s*result\["accepted"\] = true;' -Name 'interact binds directly to Avatar.Interact()'
Assert-Absent -Text $execute -Pattern 'InvokeNative\s*\(\s*context\.Avatar,\s*"Interact"' -Name 'interact avoids reflection overload lookup'

Assert-Source -Text $source -Pattern 'private const string NativePdxLoginTypeName = "Magicka\.Achievements\.PdxLoginWindow";' -Name 'Pdx login native type is exact'
Assert-Source -Text $source -Pattern 'private const string NativePdxWidgetTypeName = "Magicka\.Achievements\.PdxWidget";' -Name 'Pdx widget native type is exact'
Assert-Source -Text $source -Pattern 'private const string NativePersistentStateTypeName = "Magicka\.GameLogic\.GameStates\.Persistent\.PersistentGameState";' -Name 'persistent ownership native type is exact'
Assert-Source -Text $ownership -Pattern 'ExistingNativeSingletonField\(NativePdxLoginTypeName, "sSingelton"\)' -Name 'Pdx login uses the native sSingelton field'
Assert-Source -Text $ownership -Pattern 'ExistingNativeSingletonField\(NativePdxWidgetTypeName, "sSingelton"\)' -Name 'Pdx widget uses the native sSingelton field'
Assert-Source -Text $ownership -Pattern 'RequiredNativeFlag\(login, "Visible", "Pdx login visibility"\)' -Name 'Pdx login visibility owns input when visible'
Assert-Source -Text $ownership -Pattern 'RequiredNativeFlag\(widget, "Visible", "Pdx widget visibility"\)' -Name 'Pdx widget visibility owns input when visible'
Assert-Source -Text $ownership -Pattern 'object persistent = Read\(manager, "PersistentState"\);' -Name 'persistent ownership comes from GameStateManager.PersistentState'
Assert-Source -Text $ownership -Pattern 'bool\? isolated = InvokeNative\(persistent, "IsolateControls"\) as bool\?;' -Name 'persistent ownership invokes native IsolateControls'
Assert-Order -Text $ownership -Tokens @('NativeNetworkOffline()', 'NativePdxLoginTypeName', 'NativePdxWidgetTypeName', 'NativeCompanyStateTypeName', 'Read(manager, "PersistentState")', 'InvokeNative(persistent, "IsolateControls")') -Name 'ownership checks Pdx before persistent and fails closed'
Assert-Source -Text $requireOwnership -Pattern 'string reason = InputOwnershipReason\(\);\s*if \(reason != null\) throw new SemanticException\("action_rejected", reason\);' -Name 'RequireInputOwnership propagates the exact ownership refusal'

Assert-Source -Text $dialog -Pattern 'bool messagebox = RequiredNativeFlag\(dialogs, "MessageBoxActive", "messagebox state"\);\s*bool holdoff = RequiredNativeFlag\(dialogs, "HoldoffInput", "dialog holdoff"\);' -Name 'dialog reads messagebox and holdoff before PlayState'
Assert-Source -Text $dialog -Pattern 'if \(messagebox\)\s*\{.*?\}\s*else\s*\{\s*PlayState state = RequireUiPlayState\(\);' -Name 'messagebox routes before RequireUiPlayState'
Assert-Order -Text $dialog -Tokens @('ExistingNativeSingleton(NativeDialogManagerTypeName)', 'RequiredNativeFlag(dialogs, "MessageBoxActive"', 'if (messagebox)', 'RequireUiPlayState()') -Name 'messagebox ownership precedes story PlayState validation'
Assert-Source -Text $dialog -Pattern 'if \(holdoff && \(!messagebox \|\| direction != "back"\)\)' -Name 'dialog holdoff permits back only for an active messagebox'
Assert-Source -Text $dialog -Pattern 'if \(direction != "confirm"\)\s*throw new SemanticException\("action_rejected", "Story dialogs accept only confirm"\);' -Name 'story dialogs are confirm-only'
Assert-Source -Text $dialog -Pattern 'controller = FindDialogInteractor\(dialogs\);\s*if \(controller == null \|\| !\(bool\)InvokeNative\(dialogs, "CanAdvance", controller\)\)' -Name 'story advance rechecks CanAdvance for the selected controller'
Assert-Source -Text $findDialog -Pattern 'Array active = Read\(dialogs, "mActiveInteracts"\) as Array;.*?object controller = Read\(interact, "Interactor"\);\s*if \(controller != null && \(bool\)InvokeNative\(dialogs, "CanAdvance", controller\)\)\s*return controller;' -Name 'FindDialogInteractor selects only a CanAdvance owner'
Assert-Absent -Text $findDialog -Pattern 'return\s+interact;' -Name 'FindDialogInteractor never returns the interact wrapper'

Assert-Source -Text $menu -Pattern 'if \(messageboxHoldoff && direction != "back"\)' -Name 'Tome messagebox holdoff permits back'
Assert-Source -Text $menu -Pattern 'if \(IsNativeType\(currentMenu, NativeIntroMenuTypeName\)\)\s*\{\s*if \(tomeStateName != NativeTomeOpenStateTypeName\)' -Name 'intro requires Tome OpenState'
Assert-Source -Text $menu -Pattern 'if \(direction != "confirm"\)\s*throw new SemanticException\("action_rejected", "Native intro accepts only confirm"\);' -Name 'intro is confirm-only'
Assert-Source -Text $menu -Pattern 'bool\? finishing = MenuFlag\(currentMenu, "mFinish"\);\s*if \(!finishing\.HasValue \|\| finishing\.Value\)' -Name 'intro rejects missing or finished mFinish state'
Assert-Order -Text $menu -Tokens @('if (IsNativeType(currentMenu, NativeIntroMenuTypeName))', 'NativeTomeOpenStateTypeName', 'Native intro accepts only confirm', 'MenuFlag(currentMenu, "mFinish")', 'else if (IsCutsceneMenu(currentMenu))') -Name 'intro-specific validation precedes generic cutscene rejection'
Assert-Source -Text $menuTakes -Pattern 'if \(IsNativeType\(currentMenu, NativeIntroMenuTypeName\)\)\s*\{\s*if \(tomeStateName != NativeTomeOpenStateTypeName\) return false;.*?if \(!finishing\.HasValue \|\| finishing\.Value\) return false;' -Name 'menu snapshot applies intro OpenState and finish guards'

Assert-Source -Text $tutorial -Pattern 'ReadStaticMember\(NativeType\(NativeTutorialManagerTypeName\), "mSingelton"\)' -Name 'TutorialSnapshot uses native mSingelton'
Assert-Absent -Text $tutorial -Pattern 'NativeTutorialManagerTypeName\), "Instance"' -Name 'TutorialSnapshot does not bind a nonexistent Instance property'
Assert-Source -Text $tutorial -Pattern 'string\[\] elementNames = new string\[\] \{ "earth", "water", "cold", "fire", "lightning", "arcane", "life", "shield" \};.*?int\[\] elementBits = new int\[\] \{ 1, 2, 4, 8, 16, 32, 64, 128 \};' -Name 'tutorial element names retain native bit order'
Assert-Source -Text $tutorial -Pattern 'castTypes == null \|\| castTypes\.Length != 6' -Name 'tutorial cast state requires six native slots'
Assert-Source -Text $tutorial -Pattern 'string\[\] castNames = new string\[\] \{ "none", "blast", "force", "area", "self", "weapon", "magick" \};' -Name 'tutorial cast names retain semantic order'
Assert-Source -Text $tutorial -Pattern 'int index = i <= 1 \? 0 : i - 1;' -Name 'none/blast share slot zero and remaining cast types shift by one'

Assert-Source -Text $audio -Pattern 'ReadStaticMember\(NativeType\(NativeAudioManagerTypeName\), "instance"\)' -Name 'AudioSnapshot binds native lowercase instance'
Assert-Absent -Text $audio -Pattern '\b(SetValue|InvokeNative|InvokeStaticNative|Play|Stop|Pause|Resume|Dispose)\s*\(' -Name 'audio snapshot region is read-only'
Assert-Source -Text $audio -Pattern 'value\["engine"\] = AudioEngineSnapshot\(Read\(manager, "engine"\)\);.*?value\["sound_banks"\] = AudioBankArraySnapshot\(Read\(manager, "soundBank"\), false\);.*?value\["wave_banks"\] = AudioBankArraySnapshot\(Read\(manager, "waveBank"\), true\);' -Name 'audio engine and bank bindings use native member names'
Assert-Source -Text $audio -Pattern 'object disposed = Read\(cue, "IsDisposed"\);.*?if \(disposed is bool && \(bool\)disposed\) return value;' -Name 'disposed cues stop before state getters'
Assert-Source -Text $audio -Pattern 'active\.Count < 32' -Name 'active cue snapshots remain bounded'

Assert-Source -Text $fingerprint -Pattern 'IEnumerable sequence = queue as IEnumerable;.*?object element = Read\(spell, "Element"\);.*?object spellType = Read\(spell, "SpellType"\);.*?if \(!\(element is int\) \|\| !\(spellType is int\)\) return null;.*?value\.Append\(\(int\)element\)\.Append\('"'"':'"'"'\)\.Append\(\(int\)spellType\)\.Append\('"'"'\|'"'"'\);' -Name 'QueueFingerprint encodes element and spell type in order'
Assert-Order -Text $conjure -Tokens @('int chantedBefore = NativeIntMember(avatar, "mChantedSpells", -1);', 'string fingerprintBefore = QueueFingerprint(avatar.SpellQueue);', 'InvokeNative(avatar, "Conjure" + Capitalize(element));', 'int chantedAfter = NativeIntMember(avatar, "mChantedSpells", -1);', 'string fingerprintAfter = QueueFingerprint(avatar.SpellQueue);') -Name 'conjure captures queue fingerprint and chant evidence around the native call'
Assert-Source -Text $conjure -Pattern 'bool queueChanged = fingerprintBefore != null && fingerprintAfter != null &&\s*!string\.Equals\(fingerprintBefore, fingerprintAfter, StringComparison\.Ordinal\);' -Name 'conjure detects same-count queue replacements'
Assert-Source -Text $conjure -Pattern 'int chantedDelta = chantedBefore < 0 \|\| chantedAfter < 0 \? 0 : chantedAfter - chantedBefore;' -Name 'conjure computes native mChantedSpells delta'
Assert-Source -Text $conjure -Pattern 'if \(!queueChanged && chantedDelta <= 0\)\s*throw new SemanticException\("action_rejected", "Native conjure " \+ element \+\s*" did not change the queue \(state/equipment/tutorial/blocked input\)"\);' -Name 'conjure rejects only when both evidence channels are unchanged'
Assert-Source -Text $cast -Pattern 'for \(int i = 0; i < elements\.Length; \+\+i\)\s*conjureSteps\.Add\(ConjureNative\(context\.Avatar, elements\[i\]\)\);' -Name 'cast_spell uses native conjure for every element'
Assert-Absent -Text $cast -Pattern 'InvokeNative\s*\(\s*context\.Avatar,\s*"CastSpell"' -Name 'cast_spell never synthesizes a direct CastSpell call'
Assert-Source -Text $cast -Pattern 'case "force": InvokeNative\(context\.Avatar, "ForcePressed"\); pressed = CastButton\(context\.Avatar, "Force"\);' -Name 'force cast activates ForcePressed and verifies Force'
Assert-Source -Text $cast -Pattern 'case "area": InvokeNative\(context\.Avatar, "AreaPressed"\); pressed = CastButton\(context\.Avatar, "Area"\);' -Name 'area cast activates AreaPressed and verifies Area'
Assert-Source -Text $cast -Pattern 'case "self": InvokeNative\(context\.Avatar, "Special"\); pressed = CastButton\(context\.Avatar, "Self"\);' -Name 'self cast activates Special and verifies Self'
Assert-Source -Text $cast -Pattern 'case "magick":.*?InvokeNative\(context\.Avatar, "Boost"\);\s*pressed = context\.Avatar\.CastType\.ToString\(\) == "Magick";' -Name 'magick cast activates Boost and verifies Magick'
Assert-Source -Text $cast -Pattern 'default:\s*InvokeNative\(context\.Avatar, "Attack"\);\s*pressed = CastButton\(context\.Avatar, "Weapon"\);' -Name 'normal/weapon cast activates Attack and verifies Weapon'

Assert-Source -Text $combat -Pattern 'case "attack": InvokeNative\(context\.Avatar, "AttackRelease"\);.*?case "force": InvokeNative\(context\.Avatar, "ForceReleased"\);.*?case "area": InvokeNative\(context\.Avatar, "AreaReleased"\);.*?case "self": InvokeNative\(context\.Avatar, "SpecialRelease"\);.*?case "magick": break;' -Name 'combat release methods match all five native buttons'
Assert-Source -Text $combat -Pattern 'bool castBefore = CastButton\(context\.Avatar, "Weapon"\);.*?InvokeNative\(context\.Avatar, "Attack"\);.*?bool castEngaged = !castBefore && CastButton\(context\.Avatar, "Weapon"\);.*?bool meleeEngaged = attackingAfter &&\s*\(!attackingBefore \|\| !object\.Equals\(nextAnimationBefore, nextAnimationAfter\)\);.*?if \(!castEngaged && !meleeEngaged\)' -Name 'attack requires cast transition or melee animation evidence'
Assert-Source -Text $combat -Pattern 'bool forceBefore = CastButton\(context\.Avatar, "Force"\);\s*InvokeNative\(context\.Avatar, "ForcePressed"\);\s*if \(forceBefore \|\| !CastButton\(context\.Avatar, "Force"\)\)' -Name 'force requires a false-to-true native transition'
Assert-Source -Text $combat -Pattern 'bool areaBefore = CastButton\(context\.Avatar, "Area"\);\s*InvokeNative\(context\.Avatar, "AreaPressed"\);\s*if \(areaBefore \|\| !CastButton\(context\.Avatar, "Area"\)\)' -Name 'area requires a false-to-true native transition'
Assert-Source -Text $combat -Pattern 'bool selfBefore = CastButton\(context\.Avatar, "Self"\);\s*InvokeNative\(context\.Avatar, "Special"\);\s*if \(selfBefore \|\| !CastButton\(context\.Avatar, "Self"\)\)' -Name 'self requires a false-to-true native transition'
Assert-Source -Text $combat -Pattern 'int boostsBefore = NativeIntMember\(context\.Avatar, "mBoosts", -1\);.*?InvokeNative\(context\.Avatar, "Boost"\);.*?bool magickEngaged = context\.Avatar\.CastType\.ToString\(\) == "Magick";.*?bool boostEngaged = boostsBefore >= 0 && boostsAfter > boostsBefore;.*?bool stateChanged = stateBefore != NativeTypeName\(Read\(context\.Avatar, "CurrentState"\)\);.*?if \(!magickEngaged && !boostEngaged && !stateChanged\)' -Name 'magick requires cast type, boost count, or state evidence'

Write-Host "RESULT: $script:checks source-binding guards passed, 0 failed"
