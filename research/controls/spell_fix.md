# Magicka FPS 1.10.4.2 — independent spell and staff failure investigation

**Evidence / scope.** Live user complaint: spells and the displayed staff do not work. Inspected existing screenshots in FirstPersonMod/research (qa-live-user.png, qa-f8-on.png, qa-f8-off.png, qa-after-w.png, qa-after-space.png), the original managed Magicka.exe and saved ILSpy extracts, FPS RuntimeHooks.cs, HandsOverlay.cs, PatchMagicka.cs. Process not touched, game not started/stopped, no production files edited. All method line numbers refer to original files beneath FirstPersonMod/research unless qualified; source snapshot RuntimeHooks.cs dated 2026-11-08 12:38. This is a source-backed differential diagnosis; screenshots do not prove the state of the spell queue or equipped item.

### Explicit IL provenance (Mono.Cecil, read-only)

The **installed** Magicka.exe is already patched (SHA-256 DD4DE2C9CF46AB72E4012AE342249598927CDCCEC92286B1E6B6943A08359AE3), byte-for-byte hash matching FirstPersonMod/dist/Magicka.FPS.staged.exe. Original backup Magicka.exe.before_firstperson_v11042 has SHA-256 D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3 and is the actual source for the **ORIGINAL** offsets below, not the installed executable. No executable was replaced or altered.

| Original Magicka 1.10.4.2 managed method | Exact original IL instruction / offset |
|---|---|
| KeyboardMouseController.SetKey(KeyboardBindings,Keys) | IL_0000 ldsfld mKeyboardBindings; IL_0006 ldelema Binding; IL_000C newobj Binding::.ctor(Keys); IL_0011 stobj Binding; IL_0016 ret |
| KeyboardMouseController.GetMousePick(Matrix&,Point&,MouseState&,Vector3&) | IL_0018 call Matrix.Invert; IL_0109 call Ray.Intersects(Plane&,Nullable float&) |
| KeyboardMouseController.Update(DataChannel,float) | IL_08BA callvirt TutorialManager.RemoveDialogHint; IL_1104 callvirt Avatar.AreaPressed; IL_1128 and IL_1165 callvirt Avatar.Attack; IL_11AA callvirt Avatar.ForcePressed; IL_136D callvirt Avatar.Special |
| Same native Update: conjuring | IL_14EF ConjureWater; IL_1520 ConjureLightning; IL_1552 ConjureLife; IL_1584 ConjureArcane; IL_15B9 ConjureShield; IL_15ED ConjureEarth; IL_161D ConjureCold; IL_164D ConjureFire (all callvirt on Avatar) |
| Character.UpdateRenderData(DataChannel,BoundingSphere,float) | Original begins IL_0000 ldarg.0; IL_0001 ldfld Character.mDoNotRender, without any FPS skip hook |

Current staged executable instead starts Character.UpdateRenderData with **IL_0000 ldarg.0; IL_0001 call RuntimeHooks.HideThirdPersonBody(object); IL_0006 brfalse.s IL_0009; IL_0008 ret**. KeyboardMouseController.Update includes **one BeforeInput + five AfterInput calls**, allowing original input branches and our movement postfix to diverge. These offsets and method signatures were extracted by Cecil from both existing files and provide a reproducible source pin independent of screenshots.

## Root cause A — P0 confirmed: WASD intentionally steals four vanilla spell bindings

Original KeyboardMouseController.LoadDefaults() at research/KeyboardMouseController.decompiled.cs:1232–1267 binds Q Water, W Life, E Shield, R Cold, A Lightning, S Arcane, D Earth, F Fire. RuntimeHooks.RemapBindings at src/RuntimeHooks.cs:255–279 executes these changes before the vanilla Update body:

    ChangeBinding("Life", Keys.Z);
    ChangeBinding("Lightning", Keys.X);
    ChangeBinding("Arcane", Keys.C);
    ChangeBinding("Earth", Keys.V);
    ChangeBinding("Boost", Keys.G);

This is real remapping, not a nominal key label: KeyboardMouseController.SetKey(KeyboardBindings,Keys) at decompiled.cs:1221–1225 assigns a new Binding to static mKeyboardBindings[(int)iIndex] (the field declared at line 80). It is restored when FPS is disabled via F8, using original cloned bindings. Holding W/A/S/D in FPS therefore moves but cannot queue Life/Lightning/Arcane/Earth; original tutorial graphics can still refer to QWER/ASDF. KeyboardMouseController.IsPressed at :1320–1348 is a **rising-edge** test, so press an element key once, then cast.

| Element or action | FPS ON (original defaults) | F8 FPS OFF |
|---|---|---|
| Water | Q | Q |
| Life | **Z** | W |
| Shield | E | E |
| Cold | R | R |
| Lightning | **X** | A |
| Arcane | **C** | S |
| Earth | **V** | D |
| Fire | F | F |
| Walking | W / A / S / D | LMB click-to-move |
| Jump | Space | No native jump binding |
| Magick/Boost | G | Space |
| Force-cast queued spell | RMB | RMB |
| Area-cast queued spell | **LeftShift + RMB** | LeftShift + RMB |
| Self-cast queued spell | **MMB** (click wheel) | MMB |
| Weapon attack / enchanted weapon | **LeftShift + LMB** | LeftShift + LMB |
| Equipped item special with empty queue | **MMB** | MMB |
| Interact / pick up | LMB, with FPS ray problem below | LMB |

Native proof: KeyboardMouseController.Update decompiled.cs:614–655 routes Shift+RMB to Avatar.AreaPressed, ordinary RMB to ForcePressed, Shift+LMB to Attack; plain LMB otherwise goes to PickUp, Action, Interact or MouseMove (:657–724); MMB routes to Special/SpecialRelease (:728–735). Magic and boost are handled :761–813. A user clicking the wooden staff with plain LMB should not expect a weapon attack.

**Minimal repair:** present an explicit FPS control guide; if a unified alternative layout is desired, remap eight elements to numeric keys 1–8 *transactionally* using native SetKey, preserving original bindings and native cooldown. Do not implement a duplicate Conjure* dispatch or let bare WASD also conjure.

## Root cause B — P0 confirmed visual misrepresentation: the staff on the screen is not the equipped staff

src/HandsOverlay.cs:116–127 builds a brown, wooden staff silhouette from 2D VertexPositionColor triangles. Its own comment calls it a placeholder pending a real item mesh. It never reads Avatar.Equipment, staff bones or special ability; visual rise with HandsAttacking is only an overlay parameter (:53–60). Seeing it onscreen is **no evidence** of an equipped staff.

Native Avatar.ForcePressed at research/controls/Avatar.decompiled.cs:1444–1460 and AreaPressed :1482–1499 require actual Equipment[1].Item.WeaponClass == WeaponClass.Staff, TutorialManager.IsCastTypeEnabled(Force/Area), queued spell or tutorial push enabled, and no competing cast-button state. Avatar.Attack :1774–1832 uses weapon slot 0 and a queued spell can instead enchant/cast via that weapon. Avatar.Special :1834–1875 with **no queued spell** calls actual mEquipment[mSourceOfSpellIndex].Item.ExecuteSpecialAbility() only if the equipped item has HasSpecialAbility and avatar is outside Cast/Charge states. Native MMB invokes Special at KeyboardMouseController.Update:728–735.

**Minimal repair:** label/disable the cosmetic staff unless actual slot-1 equipment is a staff; keep weapon/special activation within native Update. To diagnose, inspect slot 0 weapon, slot 1 staff, HasSpecialAbility, mSourceOfSpellIndex and SpellQueue.Count. Do not assume wood overlay is a staff capable of casting.

## Root cause C — strong tutorial explanation, current live gate not proven

qa-f8-on.png visibly shows an **Огонь / Fire** informational panel darkening the classroom; qa-after-space.png shows an **Изучить** interact prompt. Decompiled original Magicka.Graphics.TutorialManager.SetElementHint(Elements,string,int,float?,Vector2?) sets mIsActive=true, mTrigger and mHoldOffInputTimer=1 second, and darkens the screen. RemoveDialogHint() will only dismiss it after the holdoff; dismissal calls PlayState.Level.CurrentScene.ExecuteTrigger(mTrigger,null,false) to advance the teaching script. Original KeyboardMouseController.Update:419–422 invokes TutorialManager.RemoveDialogHint() on LMB or RMB press. If the hint has not been dismissed or the trigger has not advanced, the level may not allow the desired element or cast type. This can look like a broken mod.

TutorialManager has mEnabledElements and mEnabledCastTypes[6]; EnableElement/DisableElement affect Singleton<ElementManager>.Instance. Original KeyboardMouseController.Update:774–813 conjures only if IsPressed(binding) AND mElements.CanCast(element), followed by native Cooldown(element). Avatar.HandleCombo :1582–1588 refuses to conjure if IsInAEvent, Polymorphed or ChargeState; Avatar.IsInAEvent at :509–519 means an unfinished scripted AIEvent. Force/Area/Self/Weapon casting have separate IsCastTypeEnabled checks and prerequisites in Avatar at :1444,1482,1782,1842.

**Status:** these blocking pathways are verified, but the screenshot does not establish mEnabledElements, mEnabledCastTypes, IsInAEvent, equipment or queue. Do not force-enable all elements, short-circuit tutorial manager or call Conjure* directly: that would break progression, opposing-element rules and cooldown. First dismiss Fire info by clicking after its holdoff, let its scripted trigger run, then repeat key tests in FPS and vanilla.

## Root cause D — P1 aim/picking geometry incompatible with an eye-height FPS camera

Original KeyboardMouseController.GetMousePick(ref Matrix,ref Point,ref MouseState,out Vector3) at decompiled.cs:899–929 unprojects the cursor to a world ray and intersects a **horizontal plane at avatar.Position.Y**. If camera ray is parallel to that plane or pitched above it, ray.Intersects returns null and oPlanePosition stays camera.Position (:912–925). Game code uses this point and the resulting Segment for mouse direction, character/pickup/interactable selection and cursor locking in Update :441–500,595–605. The FPS camera is placed at avatar.Position plus 1.55 Y with arbitrary pitch, so the original assumption fails for horizontal/upward view. AfterInput only replaces Movement/DesiredDirection after the native selection and cannot undo an already missed interaction or cast target.

Mouse warp is also not guaranteed to correct a sampled cursor within the same frame: original Update snapshots Game.Instance.MouseState to its InputState at :166–174; RuntimeHooks.BeforeInput invokes Mouse.SetPosition at src/RuntimeHooks.cs:341–355 without changing that previously-polled state.

**Additional screenshot-based coordinate mismatch:** all window screenshots qa-live-user.png and qa-after-space.png measure 1541×882 including border, but visible overlay crosshair appears around x=960,y=550 rather than expected client center roughly x=768,y=447. HandsOverlay.cs:129–137 computes crosshair from GraphicsDevice.Viewport.Width/Height, and RuntimeHooks mouse warp / GetMousePick use RenderManager.Instance.ScreenSize. This is strong evidence of a logical ~1920×1080 backbuffer/viewport vs physical ~1536×864 window-client mismatch, but the exact runtime dimensions have NOT been logged. Verify with a future controlled diagnostic of GraphicsDevice.Viewport, Game.Window.ClientBounds, RenderManager.ScreenSize, Game.MouseState and actual rendered crosshair. Do not assert exact dimensions until measured.

**Safe fix concept:** establish correct physical-client → viewport coordinate transform; use one center for mouse warp and visible reticle; implement a FPS-only camera-forward Segment and valid interaction fallback rather than an impossible intersection with the avatar foot plane. Keep vanilla GetMousePick for all menus, tutorials, popups and F8 OFF. Be careful not to disrupt tutorial click-to-dismiss.

## Root cause E — P1 confirmed visual effects suppressed by whole Character.UpdateRenderData early-return

PatchMagicka.InstallBodyRenderHook at tools/PatchMagicka.cs:111–123 inserts an early ret at Character.UpdateRenderData(DataChannel,BoundingSphere,float) for sAvatar when HideThirdPersonBody is true (RuntimeHooks.cs:57–64). Original Character.UpdateRenderData at research/controls/Character.decompiled.cs:4350–4699 **also enqueues** status distortion AddPostEffect at :4476,4489, self-shield/barrier AddRenderableObject at :4503–4555, and focused shield projection around :4560 onward, after the main skinned-body submission :4501. Thus skipping the entire method hides real local player VFX. This can make some cast effects seem absent even if the element queue/cast transition succeeds. It does not prove externally spawned projectile magic is suppressed.

**Safe isolated future experiment (game closed, prime-authorized only):** compare staged test with HideThirdPersonBody false versus true while casting a self-shield. If the real shield reappears, move the suppression from method entry to the specific skinned-mesh Scene.AddRenderableObject call near original C# line 4501, keeping subsequent effect registration and preserving IL stack/branch behavior. No test build or production change made in this assignment.

## Crucial early-return subtlety: WASD can work while native spells never run

PatchMagicka.InstallInputHooks inserts BeforeInput at method entry and AfterInput at **all five ret locations** of KeyboardMouseController.Update. In original Update, early return occurs on focus loss (:181–189), AnyKeyPress subscribers (:190–201) and mCatchKeyActive control rebinding (:203–234). AfterInput can still set movement if its own guards pass although original gameplay branch and its conjure checks at :761–813 were never reached. Therefore **observing WASD movement does not prove the original element handler executed**. In a future controlled test, instrument whether original Update reaches IsPressed(KeyboardBindings.Fire) before adding another cast handler.

## First no-code test matrix (most discriminating)

1. Dismiss the Fire tutorial panel after >1 second using LMB/RMB, and wait for tutorial to advance. Try **F then RMB** with FPS F8 ON. Check native queue icon or conjure sound *before* judging projectile visuals; also test **Q then RMB**. Repeat with F8 OFF.
2. With F8 ON, tap **Z, X, C, V** in sequence (not W/A/S/D), confirm queue visuals/sounds, then RMB. Confirm F8 OFF gives vanilla W/A/S/D element input. A missing native queue even on F8 OFF points toward tutorial/event/input gating rather than FPS remap.
3. With a queued element, test RMB force, LeftShift+RMB area and MMB self (all can be disabled by tutorial); with **empty** queue, test MMB only if the actual equipped item has a special ability. Test LeftShift+LMB for slot-0 weapon swing. Remember the decorative overlay staff is not equipment.
4. Test the same queued spell at floor-level, level horizon and upward target. If cue and queue work but attacks miss, inspect FPS ray and character yaw/pitch, not the element bindings.
5. Compare a shield/self-effect with F8 OFF and ON; if only visual is missing in FPS, investigate Character.UpdateRenderData suppression. Compare window center and reticle center in a true client-sized screenshot.

## Minimal production patch order for prime, after game exits

**First:** provide explicit in-game controls and actual equipment status; optionally remap all eight elements to non-WASD numeric 1–8 via native SetKey and restore originals transactionally. Keep native ElementManager.CanCast/Cooldown, Avatar.HandleCombo and tutorial event gates. **Second:** fix window/client/viewport coordinate transform and FPS-specific target picking without changing native UI/menu input, then route camera pitch to effect aim where the particular spell implementation supports it. **Third:** narrow local body render suppression to the skinned mesh and keep shield/buff VFX. Do not do a broad skip of KeyboardMouseController.Update and do not bypass Level.CurrentScene tutorial triggers.

**Uncertainty:** screenshots show Fire hint, study prompt, fake staff and an off-center overlay crosshair. They do not reveal actual native SpellQueue, equipped staff, current tutorial controls, CastType or whether elemental effects emitted during the user's test. The precise live root could be a combination of the confirmed wrong key expectations, a legitimate tutorial lock, mouse/world target mismatch and suppressed local visual FX; controlled A/B above separates these without unsafe game edits.
