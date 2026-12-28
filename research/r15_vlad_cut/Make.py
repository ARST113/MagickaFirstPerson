from pathlib import Path
import difflib,subprocess
D=Path(__file__).parent
M=D.parents[1]
src='FirstPersonMod/src/RuntimeHooks.cs'
base=D/'Before.cs'
if not base.exists():base.write_bytes((M.parent/src).read_bytes())
original=base.read_text('utf-8-sig')
def replace(q,a,b):
 assert q.count(a)==1,a
 return q.replace(a,b)
marker='        private static void FrameCutscene(PlayState state, Magicka.Graphics.MagickCamera camera,'
q=replace(original,marker,'''        // sw_s7BF: boss_end pans to the original spawn point, but its
        // idle order leaves the defeated Vlad wherever the fight ended.
        // Both outro lines have no entity owner. Vlad has no unique ID.
        private static class VladFarewell
        {
            private static readonly Type Actor = typeof(PlayState).Assembly.GetType(
                "Magicka.GameLogic.Entities.Bosses.VladCharacter");
            // removePlayer1..4 send the wizards back to the entrance.
            private static readonly int[] Leave = { 1653713819, 1653713816, 1653713817, 1653713822 };

            internal static bool TryFocus(PlayState state, out Vector3 focus)
            {
                focus = Vector3.Zero;
                if (Actor == null || sAvatar == null || sAvatar.Player == null ||
                    state.EntityManager == null) return false;
                int player = sAvatar.Player.ID;
                Magicka.Levels.GameScene hall = state.Level.CurrentScene;
                Magicka.Levels.Triggers.Trigger end, gone;
                if (player < 0 || player >= Leave.Length ||
                    !hall.Triggers.TryGetValue(-1491781576, out end) || !end.HasTriggered ||
                    !hall.Triggers.TryGetValue(Leave[player], out gone) || gone.HasTriggered) return false;
                Magicka.StaticList<Entity> actors = state.EntityManager.Entities;
                for (int i = 0; i < actors.Count; ++i)
                {
                    Entity actor = actors[i];
                    if (actor == null || actor.GetType() != Actor) continue;
                    NonPlayerCharacter vlad = (NonPlayerCharacter)actor;
                    if (vlad.Dead || !vlad.CannotDieWithoutExplicitKill ||
                        !Object.ReferenceEquals(vlad.PlayState, state)) continue;
                    focus = vlad.Position;
                    focus.Y += MathHelper.Clamp(vlad.Capsule.Length * .5f +
                        vlad.Capsule.Radius - .24f, .25f, 2.5f);
                    return true;
                }
                return false;
            }
        }

'''+marker)
q=replace(q,'''            Vector3 focus;
            if (pan || !PreferSpeaker(state.Level.CurrentScene.Name, behaviour) || !TrySpeakerFocus(state, out focus))''','''            Vector3 focus = Vector3.Zero;
            bool vlad = !pan && state.GameType == GameType.Campaign &&
                String.Equals(state.Level.CurrentScene.Name, "sw_s7BF", StringComparison.OrdinalIgnoreCase) &&
                VladFarewell.TryFocus(state, out focus);
            if (!vlad && (pan || !PreferSpeaker(state.Level.CurrentScene.Name, behaviour) || !TrySpeakerFocus(state, out focus)))''')
q=replace(q,'if (!(flat > 2.25f) && !hole) return;','if (!(flat > (vlad ? .25f : 2.25f)) && !hole) return;')
q=replace(q,'float pitch = flat > 2.25f || Math.Abs(offset.Y) > 2f ?', 'float pitch = vlad || flat > 2.25f || Math.Abs(offset.Y) > 2f ?')
dest=D/src
dest.parent.mkdir(exist_ok=True,parents=True)
dest.write_bytes(base.read_bytes())
(D/'Vlad.diff').write_text(''.join(difflib.unified_diff(original.splitlines(True),q.splitlines(True),'a/'+src,'b/'+src)),encoding='utf8',newline='\n')
subprocess.run(['git','apply','--whitespace=error-all','Vlad.diff'],check=True,cwd=D)
assert dest.read_text('utf-8-sig')==q

