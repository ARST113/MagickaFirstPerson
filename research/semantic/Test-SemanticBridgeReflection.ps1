param([string]$BridgePath)
$ErrorActionPreference = 'Stop'
if (-not $BridgePath) {
    $BridgePath = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'src\SemanticBridge.cs'
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
foreach ($path in @($BridgePath, $compiler)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing prerequisite: $path" }
}
$tempRoot = Join-Path $PSScriptRoot '.tmp'
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
$env:TMP = $tempRoot
$env:TEMP = $tempRoot
$source = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $BridgePath))
$interactBinding = [regex]::Match($source, 'case "interact":\s*context\.Avatar\.Interact\(\);\s*result\["accepted"\] = true;')
if (-not $interactBinding.Success -or $source.Contains('InvokeNative(context.Avatar, "Interact")')) {
    throw 'Semantic interact must bind directly to Avatar.Interact() without reflection overload lookup'
}
Write-Host 'PASS: interact uses the exact Avatar.Interact() native binding.'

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

$blocks = @()
foreach ($signature in @(
    'private static object GetMember(object target, string name)',
    'private static object Read(object target, string name)',
    'private static bool HasOnlyFields(Hashtable value, params string[] allowed)',
    'private static bool ContainsName(string[] names, string selected)',
    'private static void RequireFields(Hashtable value, params string[] required)',
    'private static void ValidateActionParameters(Hashtable parameters, string method)',
    'private static string RequiredSemanticName(Hashtable parameters, string key)',
    'private static string StringValue(Hashtable value, string key, string fallback)',
    'private static bool RequiredBool(Hashtable value, string key)',
    'private static float RequiredNumber(Hashtable value, string key, float min, float max)',
    'private static int RequiredInt(Hashtable value, string key, int min, int max)',
    'private static string RequiredChoice(Hashtable value, string key, params string[] choices)',
    'private static string[] RequiredElements(Hashtable value)',
    'private static string Capitalize(string value)',
    'private static int QueueCount(Avatar avatar)',
    'private static string QueueFingerprint(object queue)',
    'private static int NativeIntMember(object target, string name, int fallback)',
    'private static bool NativeBoolMember(object target, string name, bool fallback)',
    'private static Hashtable ConjureNative(Avatar avatar, string element)',
    'private void CombatButton(string button, bool pressed, GameContext context)',
    'private static Hashtable TutorialSnapshot()',
    'private static Hashtable AudioSnapshot()',
    'private static Hashtable AudioEngineSnapshot(object engine)',
    'private static ArrayList AudioBankArraySnapshot(object source, bool waveBank)',
    'private static Hashtable AudioThreadSnapshot(object tracked)',
    'private static Hashtable CueSnapshot(object cue)',
    'private static Hashtable CueAggregateSnapshot(object source)',
    'private static object ReadStaticMember(Type type, string name)',
    'private static string SafeMessage(Exception error)',
    'private static bool? MenuFlag(object target, string name)',
    'private static bool RequiredNativeFlag(object target, string name, string description)',
    'private static object ExistingNativeSingletonField(string typeName, string fieldName)',
    'private static string InputOwnershipReason()',
    'private static void RequireInputOwnership()',
    'private static object FindDialogInteractor(object dialogs)',
    'private static Hashtable DialogInputAction(Hashtable parameters)',
    'private sealed class MenuContext',
    'private static MenuContext RequireMenuContext(string direction)',
    'private static bool MenuTakesInput(object menuState, object tome, object dialogs, object currentMenu)',
    'private static bool IsStableTomeState(string name)',
    'private static bool IsCutsceneMenu(object menu)',
    'internal sealed class SemanticException : Exception'
)) {
    $blocks += Get-BalancedBlock -Text $source -Signature $signature
}
foreach ($match in [regex]::Matches($source, 'private const string Native[A-Za-z0-9]+ = "[^"]+";')) {
    $blocks += $match.Value
}
$capacity = [regex]::Match($source, 'private const int NativeSpellQueueCapacity = [0-9]+;')
if (-not $capacity.Success) { throw 'NativeSpellQueueCapacity not found in SemanticBridge.cs' }
$blocks += $capacity.Value

$harness = @'
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Threading;

internal class SemanticBridgeReflectionTests
{
    private class FakeNative
    {
        internal string NativeName;
        internal FakeNative(string name) { NativeName = name; }
    }

    private class ReadableBase
    {
        private int hidden;
        public ReadableBase() { hidden = 23; }
        public virtual int Value { get { return 17; } set { } }
        public int this[int index] { get { return index; } set { } }
        private int Hidden { get { return hidden; } }
    }

    private sealed class WriteOnlyDerived : ReadableBase
    {
        public new int Value { set { } }
    }

    private sealed class WriteOnlyOnly
    {
        public int Value { set { } }
    }

    private sealed class SpellItem
    {
        internal int Element;
        internal int SpellType;
        internal SpellItem(int element, int spellType) { Element = element; SpellType = spellType; }
    }

    private sealed class Avatar
    {
        internal ArrayList SpellQueue = new ArrayList();
        internal int mChantedSpells;
        internal int mBoosts;
        internal bool mAttacking;
        internal object mNextAttackAnimation = "idle";
        internal FakeNative CurrentState = new FakeNative("Idle");
        internal string CastTypeValue = "None";
        internal string CastType { get { return CastTypeValue; } }
        internal Dictionary<string, bool> CastStates = new Dictionary<string, bool>();
        internal List<string> Calls = new List<string>();
        internal string ConjureMode = "none";
        internal string AttackMode = "none";
        internal bool ForceEngages;
        internal bool AreaEngages;
        internal bool SelfEngages;
        internal string BoostMode = "none";

        internal Avatar()
        {
            CastStates["Weapon"] = false;
            CastStates["Force"] = false;
            CastStates["Area"] = false;
            CastStates["Self"] = false;
        }

        public void ConjureEarth() { Conjure("earth"); }
        public void ConjureWater() { Conjure("water"); }
        public void ConjureCold() { Conjure("cold"); }
        public void ConjureFire() { Conjure("fire"); }
        public void ConjureLightning() { Conjure("lightning"); }
        public void ConjureArcane() { Conjure("arcane"); }
        public void ConjureLife() { Conjure("life"); }
        public void ConjureShield() { Conjure("shield"); }

        private void Conjure(string element)
        {
            Calls.Add("Conjure" + Capitalize(element));
            if (ConjureMode == "append") SpellQueue.Add(new SpellItem(SpellQueue.Count + 1, SpellQueue.Count + 2));
            else if (ConjureMode == "replace" && SpellQueue.Count != 0)
                SpellQueue[SpellQueue.Count - 1] = new SpellItem(90, 91);
            else if (ConjureMode == "chant") mChantedSpells++;
            else if (ConjureMode == "invalid_chant")
            {
                SpellQueue.Add(new object());
                mChantedSpells++;
            }
        }

        public void Attack()
        {
            Calls.Add("Attack");
            if (AttackMode == "cast") CastStates["Weapon"] = true;
            else if (AttackMode == "melee")
            {
                mAttacking = true;
                mNextAttackAnimation = new object();
            }
        }
        public void AttackRelease() { Calls.Add("AttackRelease"); CastStates["Weapon"] = false; }
        public void ForcePressed() { Calls.Add("ForcePressed"); if (ForceEngages) CastStates["Force"] = true; }
        public void ForceReleased() { Calls.Add("ForceReleased"); CastStates["Force"] = false; }
        public void AreaPressed() { Calls.Add("AreaPressed"); if (AreaEngages) CastStates["Area"] = true; }
        public void AreaReleased() { Calls.Add("AreaReleased"); CastStates["Area"] = false; }
        public void Special() { Calls.Add("Special"); if (SelfEngages) CastStates["Self"] = true; }
        public void SpecialRelease() { Calls.Add("SpecialRelease"); CastStates["Self"] = false; }
        public void Boost()
        {
            Calls.Add("Boost");
            if (BoostMode == "cast") CastTypeValue = "Magick";
            else if (BoostMode == "count") mBoosts++;
            else if (BoostMode == "state") CurrentState = new FakeNative("Boost");
        }
    }

    private sealed class GameContext
    {
        internal Avatar Avatar;
        internal GameContext(Avatar avatar) { Avatar = avatar; }
    }

    private sealed class FakeTutorialManager
    {
        internal static FakeTutorialManager mSingelton;
        internal object mEnabledElements;
        internal Array mEnabledCastTypes;
        internal object mPushEnabled;
    }

    private sealed class FakeAudioManager
    {
        internal static FakeAudioManager instanceValue;
        internal static FakeAudioManager instance { get { return instanceValue; } }
        internal FakeAudioEngine engine;
        internal Array soundBank;
        internal Array waveBank;
        internal IDictionary mDictSound;
        internal float mSoundVolume;
        internal float mMusicVolume;
        internal object mInitializedBanks;
        internal FakeTrackedThread mInitThread;
        internal ArrayList mActiveCues;
        internal ArrayList mGroupPause;
        internal FakeCue currentMusic;
        internal FakeCue oldMusic;
    }

    private sealed class FakeAudioEngine { internal bool IsDisposed; }
    private sealed class FakeAudioBank { internal bool IsInUse; internal bool IsDisposed; }
    private sealed class FakeWaveBank { internal bool IsInUse; internal bool IsDisposed; internal bool IsPrepared; }
    private sealed class FakeTrackedThread { internal Thread mThread; }
    private sealed class FakeCue
    {
        internal bool disposed;
        internal bool playedValue;
        internal bool created;
        internal bool preparing;
        internal bool prepared;
        internal bool playing;
        internal bool stopping;
        internal bool stopped;
        internal bool paused;
        internal bool throwAfterDisposed;
        internal string cueName = "cue";
        internal bool IsDisposed { get { return disposed; } }
        internal string Name { get { return cueName; } }
        internal bool played { get { return playedValue; } }
        internal bool IsCreated { get { Guard(); return created; } }
        internal bool IsPreparing { get { Guard(); return preparing; } }
        internal bool IsPrepared { get { Guard(); return prepared; } }
        internal bool IsPlaying { get { Guard(); return playing; } }
        internal bool IsStopping { get { Guard(); return stopping; } }
        internal bool IsStopped { get { Guard(); return stopped; } }
        internal bool IsPaused { get { Guard(); return paused; } }
        private void Guard() { if (throwAfterDisposed) throw new InvalidOperationException("disposed cue getter must not run"); }
    }

    private sealed class GameStateManager
    {
        internal static GameStateManager Instance;
        internal object CurrentState;
        internal object PersistentState;
    }

    private sealed class FakePdxLogin
    {
        internal static FakePdxLogin sSingelton;
        internal bool? Visible;
    }

    private sealed class FakePdxWidget
    {
        internal static FakePdxWidget sSingelton;
        internal bool? Visible;
    }

    private sealed class FakeCompanyState : FakeNative
    {
        internal FakeCompanyState() : base(NativeCompanyStateTypeName) { }
    }

    private sealed class FakePersistentGameState : FakeNative
    {
        internal bool? Isolated;
        internal FakePersistentGameState() : base(NativePersistentStateTypeName) { }
        public bool? IsolateControls() { return Isolated; }
    }

    private sealed class FakeMenuState : FakeNative
    {
        internal bool? TomeTakesInput;
        internal bool? mStoreShowing;
        internal bool? StoreTakesInput;
        internal FakeMenuState() : base(NativeMenuStateTypeName) { }
    }

    private sealed class FakeIntroMenu : FakeNative
    {
        internal bool? mFinish;
        internal FakeIntroMenu() : base(NativeIntroMenuTypeName) { }
    }

    private sealed class FakeCutsceneMenu { }

    private sealed class FakeTomeState : FakeNative
    {
        internal FakeTomeState(string name) : base(name) { }
    }

    private class FakeTome
    {
        internal object CurrentState;
        internal object CurrentMenu;
        internal bool? mInputLocked;
        internal List<string> Calls = new List<string>();
        public void ControllerA(object controller) { Calls.Add("ControllerA"); }
        public void ControllerB(object controller) { Calls.Add("ControllerB"); }
        public void ControllerMovement(object controller, object direction) { Calls.Add("ControllerMovement"); }
    }

    private sealed class FakeController { internal bool CanAdvance = true; }
    private sealed class FakeInteract
    {
        internal object Interactor;
        internal FakeInteract() { }
        internal FakeInteract(object interactor) { Interactor = interactor; }
    }

    private class FakeDialogManager
    {
        internal bool? MessageBoxActive;
        internal bool? HoldoffInput;
        internal bool? IsDialogActive;
        internal bool? AwaitingInput;
        internal Array mActiveInteracts = new object[0];
        internal Queue<bool> CanAdvanceResults = new Queue<bool>();
        internal List<string> Calls = new List<string>();
        public bool CanAdvance(object controller)
        {
            if (CanAdvanceResults.Count != 0) return CanAdvanceResults.Dequeue();
            FakeController selected = controller as FakeController;
            return selected != null && selected.CanAdvance;
        }
        public void ControllerSelect(object controller) { Calls.Add("ControllerSelect"); }
        public void ControllerEsc(object controller) { Calls.Add("ControllerEsc"); }
        public void ControllerMove(object controller, object direction) { Calls.Add("ControllerMove"); }
        public void Advance(object controller) { Calls.Add("Advance"); }
    }

    private sealed class PlayState
    {
        internal bool IsPaused;
        internal bool IsInCutscene;
    }

    __METHODS__

    private static bool networkOffline;
    private static FakeTome currentTome;
    private static FakeDialogManager currentDialogs;
    private static FakeController currentController;
    private static PlayState currentPlayState;
    private static bool playStateAvailable;
    private static int playStateRequests;
    private static readonly List<string> errors = new List<string>();
    private static readonly SemanticBridgeReflectionTests runner = new SemanticBridgeReflectionTests();

    private static int passed;
    private static int failed;

    private static int Main()
    {
        Run("write-only override falls back to readable base", delegate
        {
            object value = GetMember(new WriteOnlyDerived(), "Value");
            if (!(value is int) || (int)value != 17) Fail("Expected 17, got " + value);
        });
        Run("write-only-only property returns null", delegate
        {
            if (GetMember(new WriteOnlyOnly(), "Value") != null) Fail("Expected null");
        });
        Run("missing member returns null", delegate
        {
            if (GetMember(new ReadableBase(), "Missing") != null) Fail("Expected null");
        });
        Run("indexer is not read as a parameterless property", delegate
        {
            if (GetMember(new ReadableBase(), "Item") != null) Fail("Expected null");
        });
        Run("non-public getter remains readable", delegate
        {
            object value = GetMember(new ReadableBase(), "Hidden");
            if (!(value is int) || (int)value != 23) Fail("Expected 23, got " + value);
        });
        Run("jump accepts only type", delegate { ValidateActionParameters(Parameters("jump"), "jump"); });
        Run("stop_move accepts only type", delegate { ValidateActionParameters(Parameters("stop_move"), "stop_move"); });
        Run("interact accepts only type", delegate { ValidateActionParameters(Parameters("interact"), "interact"); });
        Run("jump and stop_move reject scene and area", delegate
        {
            foreach (string method in new string[] { "jump", "stop_move" })
            {
                Hashtable value = Parameters(method);
                value["scene"] = "wc_s3";
                value["area"] = "start2";
                ExpectInvalid(value, method, "Unknown params field");
            }
        });
        Run("jump and stop_move reject pressed", delegate
        {
            foreach (string method in new string[] { "jump", "stop_move" })
            {
                Hashtable value = Parameters(method);
                value["pressed"] = true;
                ExpectInvalid(value, method, "Unknown params field");
            }
        });
        Run("jump and stop_move require a params object", delegate
        {
            ExpectInvalid(null, "jump", "params must be an object");
            ExpectInvalid(null, "stop_move", "params must be an object");
        });
        Run("load_scene accepts type scene and area", delegate
        {
            Hashtable value = Parameters("load_scene");
            value["scene"] = "wc_s3";
            value["area"] = "start2";
            ValidateActionParameters(value, "load_scene");
        });
        Run("load_scene requires scene", delegate
        {
            Hashtable value = Parameters("load_scene");
            value["area"] = "start2";
            ExpectInvalid(value, "load_scene", "Missing params field: scene");
        });
        Run("load_scene requires area", delegate
        {
            Hashtable value = Parameters("load_scene");
            value["scene"] = "wc_s3";
            ExpectInvalid(value, "load_scene", "Missing params field: area");
        });
        Run("load_scene rejects traversal syntax", delegate
        {
            Hashtable value = Parameters("load_scene");
            value["scene"] = "../wc_s3";
            value["area"] = "start2";
            ExpectInvalid(value, "load_scene", "scene contains an unsupported character");
        });
        Run("combat_button accepts all five native buttons", delegate
        {
            foreach (string button in new string[] { "attack", "force", "area", "self", "magick" })
            {
                Hashtable value = Parameters("combat_button");
                value["button"] = button;
                value["pressed"] = true;
                ValidateActionParameters(value, "combat_button");
            }
        });
        Run("combat_button rejects an unknown button", delegate
        {
            Hashtable value = Parameters("combat_button");
            value["button"] = "invalid";
            value["pressed"] = true;
            ExpectInvalid(value, "combat_button", "Unsupported button: invalid");
        });
        Run("cast_spell accepts all semantic modes and queue capacity", delegate
        {
            foreach (string mode in new string[] { "normal", "force", "area", "self", "magick", "weapon" })
            {
                Hashtable value = Parameters("cast_spell");
                value["mode"] = mode;
                value["elements"] = new ArrayList(new string[] { "earth", "water", "cold", "fire", "lightning" });
                ValidateActionParameters(value, "cast_spell");
            }
            Hashtable tooMany = Parameters("cast_spell");
            tooMany["mode"] = "normal";
            tooMany["elements"] = new ArrayList(new string[] { "earth", "water", "cold", "fire", "lightning", "arcane" });
            ExpectInvalid(tooMany, "cast_spell", "elements must contain 1..5 entries");
        });
        Run("QueueFingerprint rejects null and non-sequences", delegate
        {
            if (QueueFingerprint(null) != null || QueueFingerprint(new object()) != null) Fail("Expected null fingerprints");
        });
        Run("QueueFingerprint encodes an empty queue", delegate
        {
            if (QueueFingerprint(new ArrayList()) != "") Fail("Expected an empty fingerprint");
        });
        Run("QueueFingerprint preserves element, type and order", delegate
        {
            ArrayList queue = new ArrayList();
            queue.Add(new SpellItem(1, 2));
            queue.Add(new SpellItem(3, 4));
            if (QueueFingerprint(queue) != "1:2|3:4|") Fail("Unexpected fingerprint: " + QueueFingerprint(queue));
        });
        Run("QueueFingerprint fails closed on unreadable spells", delegate
        {
            ArrayList queue = new ArrayList();
            queue.Add(new object());
            if (QueueFingerprint(queue) != null) Fail("Expected null fingerprint");
        });
        Run("conjure accepts an appended native queue entry", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.ConjureMode = "append";
            Hashtable result = ConjureNative(avatar, "earth");
            if (!(bool)result["queue_changed"] || (int)result["queue_before"] != 0 || (int)result["queue_after"] != 1)
                Fail("Append evidence was not reported");
        });
        Run("conjure detects a same-count queue replacement", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.SpellQueue.Add(new SpellItem(1, 1));
            avatar.ConjureMode = "replace";
            Hashtable result = ConjureNative(avatar, "fire");
            if (!(bool)result["queue_changed"] || (int)result["queue_after"] != 1)
                Fail("Replacement evidence was not reported");
        });
        Run("conjure accepts chant-only native evidence", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.ConjureMode = "chant";
            Hashtable result = ConjureNative(avatar, "water");
            if ((bool)result["queue_changed"] || (int)result["chanted_delta"] != 1)
                Fail("Chant evidence was not reported");
        });
        Run("conjure rejects when queue and chant evidence are unchanged", delegate
        {
            ExpectRejected(delegate { ConjureNative(NewAvatar(), "cold"); },
                "Native conjure cold did not change the queue (state/equipment/tutorial/blocked input)");
        });
        Run("conjure accepts chant evidence when fingerprints are unavailable", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.ConjureMode = "invalid_chant";
            Hashtable result = ConjureNative(avatar, "arcane");
            if ((bool)result["queue_changed"] || (int)result["chanted_delta"] != 1)
                Fail("Expected chant-only fallback evidence");
        });
        Run("conjure maps every element to its exact native method", delegate
        {
            string[] elements = new string[] { "earth", "water", "cold", "fire", "lightning", "arcane", "life", "shield" };
            foreach (string element in elements)
            {
                Avatar avatar = NewAvatar();
                avatar.ConjureMode = "append";
                ConjureNative(avatar, element);
                string expected = "Conjure" + Capitalize(element);
                if (avatar.Calls.Count != 1 || avatar.Calls[0] != expected) Fail("Expected " + expected);
            }
        });
        Run("attack accepts a native cast transition", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.AttackMode = "cast";
            runner.CombatButton("attack", true, new GameContext(avatar));
            if (!avatar.CastStates["Weapon"]) Fail("Weapon cast did not engage");
        });
        Run("attack accepts native melee animation evidence", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.AttackMode = "melee";
            runner.CombatButton("attack", true, new GameContext(avatar));
            if (!avatar.mAttacking) Fail("Melee attack did not engage");
        });
        Run("attack rejects missing or already-engaged cast evidence", delegate
        {
            Avatar idle = NewAvatar();
            ExpectRejected(delegate { runner.CombatButton("attack", true, new GameContext(idle)); },
                "Native attack did not engage (cooldown/state/equipment/input)");
            Avatar held = NewAvatar();
            held.CastStates["Weapon"] = true;
            ExpectRejected(delegate { runner.CombatButton("attack", true, new GameContext(held)); },
                "Native attack did not engage (cooldown/state/equipment/input)");
        });
        Run("force, area and self accept false-to-true transitions", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.ForceEngages = avatar.AreaEngages = avatar.SelfEngages = true;
            runner.CombatButton("force", true, new GameContext(avatar));
            runner.CombatButton("area", true, new GameContext(avatar));
            runner.CombatButton("self", true, new GameContext(avatar));
            if (!avatar.CastStates["Force"] || !avatar.CastStates["Area"] || !avatar.CastStates["Self"])
                Fail("A native cast button did not engage");
        });
        Run("force, area and self reject absent transitions", delegate
        {
            ExpectRejected(delegate { runner.CombatButton("force", true, new GameContext(NewAvatar())); }, "Native force button did not engage");
            ExpectRejected(delegate { runner.CombatButton("area", true, new GameContext(NewAvatar())); }, "Native area button did not engage");
            ExpectRejected(delegate { runner.CombatButton("self", true, new GameContext(NewAvatar())); }, "Native self button did not engage");
        });
        Run("force, area and self reject already-held buttons", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.CastStates["Force"] = avatar.CastStates["Area"] = avatar.CastStates["Self"] = true;
            avatar.ForceEngages = avatar.AreaEngages = avatar.SelfEngages = true;
            ExpectRejected(delegate { runner.CombatButton("force", true, new GameContext(avatar)); }, "Native force button did not engage");
            ExpectRejected(delegate { runner.CombatButton("area", true, new GameContext(avatar)); }, "Native area button did not engage");
            ExpectRejected(delegate { runner.CombatButton("self", true, new GameContext(avatar)); }, "Native self button did not engage");
        });
        Run("magick accepts native cast-type evidence", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.BoostMode = "cast";
            runner.CombatButton("magick", true, new GameContext(avatar));
            if (avatar.CastTypeValue != "Magick") Fail("Magick cast type did not engage");
        });
        Run("magick accepts native boost-count evidence", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.BoostMode = "count";
            runner.CombatButton("magick", true, new GameContext(avatar));
            if (avatar.mBoosts != 1) Fail("Boost count did not change");
        });
        Run("magick accepts native state-change evidence", delegate
        {
            Avatar avatar = NewAvatar();
            avatar.BoostMode = "state";
            runner.CombatButton("magick", true, new GameContext(avatar));
            if ((string)avatar.CurrentState.NativeName != "Boost") Fail("Native state did not change");
        });
        Run("magick rejects when all activation evidence is absent", delegate
        {
            ExpectRejected(delegate { runner.CombatButton("magick", true, new GameContext(NewAvatar())); },
                "Native boost did not engage (state/equipment/tutorial/input)");
        });
        Run("combat release routes match native methods", delegate
        {
            string[] buttons = new string[] { "attack", "force", "area", "self", "magick" };
            string[] methods = new string[] { "AttackRelease", "ForceReleased", "AreaReleased", "SpecialRelease", null };
            for (int i = 0; i < buttons.Length; ++i)
            {
                Avatar avatar = NewAvatar();
                runner.CombatButton(buttons[i], false, new GameContext(avatar));
                if (methods[i] == null)
                {
                    if (avatar.Calls.Count != 0) Fail("Magick release must be a no-op");
                }
                else if (avatar.Calls.Count != 1 || avatar.Calls[0] != methods[i]) Fail("Wrong release method for " + buttons[i]);
            }
        });
        Run("TutorialSnapshot reports an unavailable manager", delegate
        {
            Hashtable snapshot = TutorialSnapshot();
            if ((bool)snapshot["available"] || (string)snapshot["unavailable_reason"] != "Native tutorial manager has not been created")
                Fail("Unexpected unavailable snapshot");
        });
        Run("tutorial element mask keeps native bit order", delegate
        {
            FakeTutorialManager manager = new FakeTutorialManager();
            manager.mEnabledElements = 1 | 4 | 16 | 128;
            manager.mEnabledCastTypes = new bool[] { true, true, true, true, true, true };
            FakeTutorialManager.mSingelton = manager;
            Hashtable snapshot = TutorialSnapshot();
            Hashtable elements = (Hashtable)snapshot["elements"];
            ArrayList names = (ArrayList)snapshot["enabled_element_names"];
            if (!(bool)elements["earth"] || !(bool)elements["cold"] || !(bool)elements["lightning"] || !(bool)elements["shield"] ||
                (bool)elements["water"] || names.Count != 4) Fail("Unexpected tutorial element mask mapping");
        });
        Run("tutorial cast mapping shares none/blast and shifts the rest", delegate
        {
            FakeTutorialManager manager = new FakeTutorialManager();
            manager.mEnabledElements = 255;
            manager.mEnabledCastTypes = new bool[] { true, false, true, true, false, true };
            FakeTutorialManager.mSingelton = manager;
            Hashtable casts = (Hashtable)TutorialSnapshot()["cast_types"];
            if (!(bool)casts["none"] || !(bool)casts["blast"] || (bool)casts["force"] || !(bool)casts["area"] ||
                !(bool)casts["self"] || (bool)casts["weapon"] || !(bool)casts["magick"]) Fail("Unexpected tutorial cast mapping");
        });
        Run("tutorial snapshot fails closed on malformed native state", delegate
        {
            FakeTutorialManager manager = new FakeTutorialManager();
            manager.mEnabledElements = "invalid";
            FakeTutorialManager.mSingelton = manager;
            if ((string)TutorialSnapshot()["snapshot_error"] != "Native tutorial element mask is unavailable") Fail("Missing mask error");
            manager.mEnabledElements = 255;
            manager.mEnabledCastTypes = new bool[5];
            if ((string)TutorialSnapshot()["snapshot_error"] != "Native tutorial cast-type state is unavailable") Fail("Missing cast-state error");
        });
        Run("AudioSnapshot reports an unavailable lowercase instance", delegate
        {
            Hashtable snapshot = AudioSnapshot();
            if ((bool)snapshot["available"] || (string)snapshot["unavailable_reason"] != "Native audio manager has not been created")
                Fail("Unexpected unavailable audio snapshot");
        });
        Run("audio snapshot reads engine, banks, volumes and music", delegate
        {
            FakeAudioManager manager = new FakeAudioManager();
            manager.engine = new FakeAudioEngine();
            manager.soundBank = new object[] { new FakeAudioBank(), null };
            manager.waveBank = new object[] { new FakeWaveBank() };
            ((FakeWaveBank)manager.waveBank.GetValue(0)).IsPrepared = true;
            manager.mDictSound = new Hashtable();
            manager.mDictSound["a"] = new object();
            manager.mDictSound["b"] = new object();
            manager.mSoundVolume = 0.5f;
            manager.mMusicVolume = 0.25f;
            manager.mInitializedBanks = "ready";
            manager.mInitThread = new FakeTrackedThread();
            manager.mInitThread.mThread = Thread.CurrentThread;
            manager.mActiveCues = new ArrayList();
            manager.mGroupPause = new ArrayList();
            manager.currentMusic = new FakeCue();
            manager.currentMusic.playing = true;
            FakeAudioManager.instanceValue = manager;
            Hashtable snapshot = AudioSnapshot();
            ArrayList sounds = (ArrayList)snapshot["sound_banks"];
            ArrayList waves = (ArrayList)snapshot["wave_banks"];
            Hashtable music = (Hashtable)snapshot["current_music"];
            if (!(bool)snapshot["available"] || !(bool)snapshot["manager_present"] || sounds.Count != 2 ||
                (bool)((Hashtable)sounds[1])["available"] || !(bool)((Hashtable)waves[0])["prepared"] ||
                (int)snapshot["sound_map_count"] != 2 || (float)snapshot["sound_volume"] != 0.5f ||
                !(bool)((Hashtable)snapshot["init_thread"])["alive"] || !(bool)music["playing"]) Fail("Unexpected audio snapshot");
        });
        Run("disposed audio cues stop before state getters", delegate
        {
            FakeCue cue = new FakeCue();
            cue.disposed = true;
            cue.throwAfterDisposed = true;
            Hashtable snapshot = CueSnapshot(cue);
            if (!(bool)snapshot["disposed"] || snapshot["IsCreated"] != null || errors.Count != 0)
                Fail("Disposed cue getters ran or snapshot was wrong");
        });
        Run("audio cue aggregates count state and cap active entries", delegate
        {
            ArrayList cues = new ArrayList();
            for (int i = 0; i < 40; ++i)
            {
                FakeCue cue = new FakeCue();
                cue.playing = true;
                cue.playedValue = true;
                cues.Add(cue);
            }
            FakeCue paused = new FakeCue();
            paused.paused = true;
            cues.Add(paused);
            FakeCue disposed = new FakeCue();
            disposed.disposed = true;
            cues.Add(disposed);
            Hashtable snapshot = CueAggregateSnapshot(cues);
            if ((int)snapshot["count"] != 42 || (int)snapshot["playing_count"] != 40 ||
                (int)snapshot["paused_count"] != 1 || (int)snapshot["disposed_count"] != 1 ||
                ((ArrayList)snapshot["active"]).Count != 32) Fail("Unexpected cue aggregate");
        });
        Run("ownership fails closed when offline state is unavailable", delegate
        {
            networkOffline = false;
            if (InputOwnershipReason() != "Semantic UI actions are available only offline") Fail("Wrong offline reason");
        });
        Run("ownership requires the native game state manager", delegate
        {
            GameStateManager.Instance = null;
            if (InputOwnershipReason() != "Native game state manager is unavailable") Fail("Wrong manager reason");
        });
        Run("visible Pdx login owns input before widget and persistent state", delegate
        {
            GameStateManager.Instance.CurrentState = null;
            FakePdxLogin.sSingelton.Visible = true;
            FakePdxWidget.sSingelton.Visible = true;
            if (InputOwnershipReason() != "Pdx login owns native input") Fail("Wrong Pdx precedence");
        });
        Run("visible Pdx widget owns input", delegate
        {
            GameStateManager.Instance.CurrentState = null;
            FakePdxWidget.sSingelton.Visible = true;
            if (InputOwnershipReason() != "Pdx widget owns native input") Fail("Wrong widget reason");
        });
        Run("missing Pdx visibility fails closed", delegate
        {
            GameStateManager.Instance.CurrentState = null;
            FakePdxLogin.sSingelton.Visible = null;
            ExpectRejected(delegate { RequireInputOwnership(); }, "Native Pdx login visibility is unavailable");
        });
        Run("Company screen owns native input", delegate
        {
            GameStateManager.Instance.CurrentState = new FakeCompanyState();
            if (InputOwnershipReason() != "Company screen owns native input") Fail("Wrong company reason");
        });
        Run("persistent ownership requires the exact native type", delegate
        {
            GameStateManager.Instance.CurrentState = null;
            GameStateManager.Instance.PersistentState = new object();
            if (InputOwnershipReason() != "Native persistent input state is unavailable") Fail("Wrong persistent type reason");
        });
        Run("persistent ownership invokes IsolateControls and fails closed", delegate
        {
            GameStateManager.Instance.CurrentState = null;
            ((FakePersistentGameState)GameStateManager.Instance.PersistentState).Isolated = null;
            if (InputOwnershipReason() != "Native persistent control ownership is unavailable") Fail("Missing isolate result was accepted");
            ((FakePersistentGameState)GameStateManager.Instance.PersistentState).Isolated = true;
            if (InputOwnershipReason() != "Persistent game UI owns native input") Fail("Isolated controls were accepted");
            ((FakePersistentGameState)GameStateManager.Instance.PersistentState).Isolated = false;
            if (InputOwnershipReason() != null) Fail("Non-isolated persistent state should release input");
        });
        Run("messagebox routes before MenuState validation", delegate
        {
            GameStateManager.Instance.CurrentState = null;
            currentDialogs.MessageBoxActive = true;
            MenuContext context = RequireMenuContext("confirm");
            if (!context.MessageboxActive || context.MenuState != null) Fail("Messagebox did not own input first");
        });
        Run("Tome messagebox holdoff permits back", delegate
        {
            currentDialogs.MessageBoxActive = true;
            currentDialogs.HoldoffInput = true;
            MenuContext context = RequireMenuContext("back");
            if (!context.MessageboxActive) Fail("Back did not reach the messagebox");
        });
        Run("Tome messagebox holdoff rejects confirm", delegate
        {
            currentDialogs.MessageBoxActive = true;
            currentDialogs.HoldoffInput = true;
            ExpectRejected(delegate { RequireMenuContext("confirm"); }, "Native messagebox input is in its holdoff period");
        });
        Run("intro requires OpenState and confirm-only input", delegate
        {
            FakeIntroMenu intro = new FakeIntroMenu();
            intro.mFinish = false;
            currentTome.CurrentMenu = intro;
            RequireMenuContext("confirm");
            ExpectRejected(delegate { RequireMenuContext("back"); }, "Native intro accepts only confirm");
            currentTome.CurrentState = new FakeTomeState(NativeTomeClosedStateTypeName);
            ExpectRejected(delegate { RequireMenuContext("confirm"); }, "Native intro confirm requires an open Tome");
        });
        Run("intro rejects a missing or finished transition", delegate
        {
            FakeIntroMenu intro = new FakeIntroMenu();
            currentTome.CurrentMenu = intro;
            ExpectRejected(delegate { RequireMenuContext("confirm"); }, "Native intro is already finishing");
            intro.mFinish = true;
            ExpectRejected(delegate { RequireMenuContext("confirm"); }, "Native intro is already finishing");
        });
        Run("ClosedBack Tome accepts only confirm", delegate
        {
            currentTome.CurrentState = new FakeTomeState(NativeTomeClosedBackTypeName);
            RequireMenuContext("confirm");
            ExpectRejected(delegate { RequireMenuContext("back"); }, "ClosedBack Tome accepts only confirm to return to its menu");
        });
        Run("open Tome without a menu and store-owned input are rejected", delegate
        {
            currentTome.CurrentMenu = null;
            ExpectRejected(delegate { RequireMenuContext("confirm"); }, "Open Tome has no current native menu");
            currentTome.CurrentMenu = new object();
            ((FakeMenuState)GameStateManager.Instance.CurrentState).mStoreShowing = true;
            ExpectRejected(delegate { RequireMenuContext("confirm"); }, "Store owns native menu input");
        });
        Run("menu snapshot applies intro OpenState and finish guards", delegate
        {
            FakeIntroMenu intro = new FakeIntroMenu();
            intro.mFinish = false;
            currentTome.CurrentMenu = intro;
            FakeMenuState state = (FakeMenuState)GameStateManager.Instance.CurrentState;
            if (!MenuTakesInput(state, currentTome, currentDialogs, intro)) Fail("Open intro should take input");
            currentTome.CurrentState = new FakeTomeState(NativeTomeClosedStateTypeName);
            if (MenuTakesInput(state, currentTome, currentDialogs, intro)) Fail("Closed intro should not take input");
            currentTome.CurrentState = new FakeTomeState(NativeTomeOpenStateTypeName);
            intro.mFinish = true;
            if (MenuTakesInput(state, currentTome, currentDialogs, intro)) Fail("Finishing intro should not take input");
        });
        Run("dialog messagebox confirm routes before PlayState", delegate
        {
            GameStateManager.Instance.CurrentState = null;
            playStateAvailable = false;
            currentDialogs.MessageBoxActive = true;
            Hashtable result = DialogInputAction(ParametersDirection("dialog_input", "confirm"));
            if ((string)result["route"] != "messagebox" || currentDialogs.Calls[0] != "ControllerSelect" || playStateRequests != 0)
                Fail("Messagebox incorrectly required PlayState");
        });
        Run("dialog messagebox holdoff permits back", delegate
        {
            playStateAvailable = false;
            currentDialogs.MessageBoxActive = true;
            currentDialogs.HoldoffInput = true;
            Hashtable result = DialogInputAction(ParametersDirection("dialog_input", "back"));
            if ((string)result["native_method"] != "ControllerEsc" || currentDialogs.Calls[0] != "ControllerEsc" || playStateRequests != 0)
                Fail("Back did not bypass holdoff and PlayState");
        });
        Run("dialog messagebox holdoff rejects confirm", delegate
        {
            currentDialogs.MessageBoxActive = true;
            currentDialogs.HoldoffInput = true;
            ExpectRejected(delegate { DialogInputAction(ParametersDirection("dialog_input", "confirm")); },
                "Native dialog input is in its holdoff period");
        });
        Run("FindDialogInteractor skips null and non-advancing owners", delegate
        {
            FakeController ready = new FakeController();
            FakeController blocked = new FakeController();
            blocked.CanAdvance = false;
            currentDialogs.mActiveInteracts = new object[]
            {
                null,
                new FakeInteract(),
                new FakeInteract(blocked),
                new FakeInteract(ready)
            };
            if (!object.ReferenceEquals(FindDialogInteractor(currentDialogs), ready)) Fail("Wrong dialog interactor selected");
        });
        Run("story dialog advances the selected CanAdvance controller", delegate
        {
            FakeController ready = new FakeController();
            currentDialogs.mActiveInteracts = new object[] { new FakeInteract(ready) };
            Hashtable result = DialogInputAction(ParametersDirection("dialog_input", "confirm"));
            if ((string)result["route"] != "story" || (string)result["native_method"] != "Advance" ||
                currentDialogs.Calls.Count != 1 || currentDialogs.Calls[0] != "Advance") Fail("Story dialog did not advance");
        });
        Run("story dialog rechecks CanAdvance before Advance", delegate
        {
            FakeController ready = new FakeController();
            currentDialogs.mActiveInteracts = new object[] { new FakeInteract(ready) };
            currentDialogs.CanAdvanceResults.Enqueue(true);
            currentDialogs.CanAdvanceResults.Enqueue(false);
            ExpectRejected(delegate { DialogInputAction(ParametersDirection("dialog_input", "confirm")); },
                "No native dialog is awaiting this controller");
            if (currentDialogs.Calls.Count != 0) Fail("Advance ran after the ownership recheck failed");
        });
        Run("story dialog rejects missing owners and non-confirm input", delegate
        {
            FakeController blocked = new FakeController();
            blocked.CanAdvance = false;
            currentDialogs.mActiveInteracts = new object[] { new FakeInteract(blocked) };
            ExpectRejected(delegate { DialogInputAction(ParametersDirection("dialog_input", "confirm")); },
                "No native dialog is awaiting this controller");
            ExpectRejected(delegate { DialogInputAction(ParametersDirection("dialog_input", "back")); },
                "Story dialogs accept only confirm");
        });
        Run("pause and cutscene own story dialog input", delegate
        {
            currentPlayState.IsPaused = true;
            ExpectRejected(delegate { DialogInputAction(ParametersDirection("dialog_input", "confirm")); }, "Pause menu owns dialog input");
            currentPlayState.IsPaused = false;
            currentPlayState.IsInCutscene = true;
            ExpectRejected(delegate { DialogInputAction(ParametersDirection("dialog_input", "confirm")); }, "Cutscene owns story dialog input");
        });
        Console.WriteLine("RESULT: " + passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    private static void Reset()
    {
        networkOffline = true;
        GameStateManager.Instance = new GameStateManager();
        FakeMenuState menuState = new FakeMenuState();
        menuState.TomeTakesInput = true;
        menuState.mStoreShowing = false;
        menuState.StoreTakesInput = false;
        GameStateManager.Instance.CurrentState = menuState;
        GameStateManager.Instance.PersistentState = new FakePersistentGameState();
        ((FakePersistentGameState)GameStateManager.Instance.PersistentState).Isolated = false;
        FakePdxLogin.sSingelton = new FakePdxLogin();
        FakePdxLogin.sSingelton.Visible = false;
        FakePdxWidget.sSingelton = new FakePdxWidget();
        FakePdxWidget.sSingelton.Visible = false;
        currentTome = new FakeTome();
        currentTome.CurrentState = new FakeTomeState(NativeTomeOpenStateTypeName);
        currentTome.CurrentMenu = new object();
        currentTome.mInputLocked = false;
        currentDialogs = new FakeDialogManager();
        currentDialogs.MessageBoxActive = false;
        currentDialogs.HoldoffInput = false;
        currentDialogs.IsDialogActive = true;
        currentDialogs.AwaitingInput = true;
        currentController = new FakeController();
        currentPlayState = new PlayState();
        playStateAvailable = true;
        playStateRequests = 0;
        FakeTutorialManager.mSingelton = null;
        FakeAudioManager.instanceValue = null;
        errors.Clear();
    }

    private static Avatar NewAvatar() { return new Avatar(); }

    private static Hashtable Parameters(string type)
    {
        Hashtable value = new Hashtable(StringComparer.Ordinal);
        value["type"] = type;
        return value;
    }

    private static Hashtable ParametersDirection(string type, string direction)
    {
        Hashtable value = Parameters(type);
        value["direction"] = direction;
        return value;
    }

    private static void ExpectInvalid(Hashtable value, string method, string message)
    {
        try { ValidateActionParameters(value, method); }
        catch (SemanticException error)
        {
            if (error.Code != "invalid_params" || error.Message != message)
                Fail("Expected invalid_params/" + message + ", got " + error.Code + "/" + error.Message);
            return;
        }
        Fail("Expected invalid_params/" + message);
    }

    private static void ExpectRejected(TestBody body, string message)
    {
        try { body(); }
        catch (SemanticException error)
        {
            if (error.Code != "action_rejected" || error.Message != message)
                Fail("Expected action_rejected/" + message + ", got " + error.Code + "/" + error.Message);
            return;
        }
        Fail("Expected action_rejected/" + message);
    }

    private static void Run(string name, TestBody body)
    {
        try { Reset(); body(); passed++; Console.WriteLine("PASS: " + name); }
        catch (Exception error) { failed++; Console.Error.WriteLine("FAIL: " + name + ": " + error.Message); }
    }

    private static void Fail(string message) { throw new InvalidOperationException(message); }
    private delegate void TestBody();

    private static Type NativeType(string name)
    {
        if (name == NativeTutorialManagerTypeName) return typeof(FakeTutorialManager);
        if (name == NativeAudioManagerTypeName) return typeof(FakeAudioManager);
        if (name == NativePdxLoginTypeName) return typeof(FakePdxLogin);
        if (name == NativePdxWidgetTypeName) return typeof(FakePdxWidget);
        throw new SemanticException("action_rejected", "Native type is unavailable: " + name);
    }

    private static bool NativeNetworkOffline() { return networkOffline; }
    private static string NativeKeyboardInputReason() { return null; }
    private static object NativeSingleton(string typeName, string propertyName)
    {
        if (typeName == NativeTomeTypeName) return currentTome;
        return currentDialogs;
    }
    private static object ExistingNativeSingleton(string typeName) { return currentDialogs; }
    private static object ResolveMenuController() { return currentController; }
    private static object ResolveMenuController(out string source) { source = "test"; return currentController; }
    private static object MenuDirection(string direction) { return direction; }
    private static PlayState RequireUiPlayState()
    {
        playStateRequests++;
        if (!playStateAvailable) throw new SemanticException("action_rejected", "Native PlayState is required");
        return currentPlayState;
    }
    private static Hashtable SceneAudioSnapshot()
    {
        Hashtable value = new Hashtable(StringComparer.Ordinal);
        value["available"] = false;
        return value;
    }
    private static void RecordError(string location, Exception error) { errors.Add(location + ": " + SafeMessage(error)); }

    private static bool IsNativeType(object value, string fullName)
    {
        FakeNative fake = value as FakeNative;
        return value != null && (fake == null ? value.GetType().FullName : fake.NativeName) == fullName;
    }

    private static string NativeTypeName(object value)
    {
        if (value == null) return null;
        FakeNative fake = value as FakeNative;
        return fake == null ? value.GetType().FullName : fake.NativeName;
    }

    private static object InvokeNative(object target, string method, params object[] args)
    {
        if (target == null) throw new SemanticException("action_rejected", "Native target is unavailable for " + method);
        MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        int count = args == null ? 0 : args.Length;
        if (info == null || info.GetParameters().Length != count)
            throw new SemanticException("action_rejected", "Native method is unavailable: " + target.GetType().FullName + "." + method);
        try { return info.Invoke(target, args); }
        catch (TargetInvocationException error)
        {
            throw new SemanticException("action_rejected", "Native " + method + " failed: " + SafeMessage(error.InnerException ?? error));
        }
    }

    private static bool CastButton(Avatar avatar, string type)
    {
        bool engaged;
        return avatar.CastStates.TryGetValue(type, out engaged) && engaged;
    }
}
'@
$harness = $harness.Replace('__METHODS__', ($blocks -join "`r`n`r`n"))
$temp = Join-Path $tempRoot 'semantic_bridge_reflection'
New-Item -ItemType Directory -Path $temp -Force | Out-Null
$generated = Join-Path $temp 'SemanticBridgeReflection.Tests.cs'
$executable = Join-Path $temp 'SemanticBridgeReflection.Tests.exe'
[System.IO.File]::WriteAllText($generated, $harness, (New-Object System.Text.UTF8Encoding($false)))
try {
    & $compiler /nologo /target:exe /platform:x86 "/out:$executable" $generated
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $executable -PathType Leaf)) {
        throw 'CLR2 reflection test compilation failed'
    }
    & $executable
    if ($LASTEXITCODE -ne 0) { throw 'CLR2 reflection test failed' }
} finally {
    foreach ($path in @($generated, $executable)) {
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
    }
}
