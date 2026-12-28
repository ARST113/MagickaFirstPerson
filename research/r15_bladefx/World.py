from pathlib import Path
import difflib,subprocess
D=Path(__file__).parent
M=D.parents[1]
patch=''
def process(src,mods):
 global patch
 src='FirstPersonMod/'+src+'.cs'
 orig=(D.parent/'r13_run/R15s-sources'/Path(src).name).read_text('utf-8-sig')
 result=orig
 for old,new in mods:
  assert result.count(old)==1,old
  result=result.replace(old,new)
 dest=D/src
 dest.parent.mkdir(exist_ok=True,parents=True)
 dest.write_bytes((D.parent/'r13_run/R15s-sources'/Path(src).name).read_bytes())
 patch+=''.join(difflib.unified_diff(orig.splitlines(True),result.splitlines(True),'a/'+src,'b/'+src))
marker='        // Called only at visual submission sites. Collision, damage,'
process('src/RuntimeHooks',[(marker,'''        // A foreground melee weapon already has its own bladeElements strip.
        public static bool HideHandCharge(object candidate)
        {
            GameItem item = candidate as GameItem;
            Avatar actor = sAvatar;
            return item != null && actor != null && HandsRenderAllowed &&
                FirstPersonMod.Research.Hands.NativeHandsCandidate.Ready &&
                !actor.WieldingGun && HideEquippedWorldItem(item) &&
                Object.ReferenceEquals(item, FirstPersonMod.Research.Hands.NativeGeometryProbe.EquippedItem(actor,0));
        }

'''+marker)])
marker='    private static void InstallPistolAim(AssemblyDefinition game, AssemblyDefinition mod)'
verify='                VerifyAim(verified,AimItemType,"Update",2,"AimSpacePistol",1);'
process('tools/PatchMagicka',[(marker,(D/'World.inc').read_text('utf-8-sig')+'\n'+marker),
 ('''            m.Module.ImportReference(GetHook(mod,"AimSpacePistol",4))));''','''            m.Module.ImportReference(GetHook(mod,"AimSpacePistol",4))));
        InstallBladeGuard(game,mod,m);'''),(verify,verify+'''
                VerifyAim(verified,AimItemType,"Update",2,"HideHandCharge",2);
                VerifyAim(verified,AimItemType,"TryAddToQueue",2,"HideHandCharge",1);''')])
(D/'World.diff').write_text(patch,encoding='utf8',newline='\n')
subprocess.run(['git','apply','--whitespace=error-all','World.diff'],check=True,cwd=D)

