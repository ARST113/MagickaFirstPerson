from pathlib import Path
import difflib,subprocess
D=Path(__file__).parent
patch=''
def process(src,base,mods):
 global patch
 src='FirstPersonMod/src/'+src+'.cs'
 orig=(D/base).read_text('utf-8-sig')
 result=orig
 for old,new in mods:
  assert result.count(old)==1,old
  result=result.replace(old,new)
 dest=D/src
 dest.parent.mkdir(exist_ok=True,parents=True)
 dest.write_bytes((D/base).read_bytes())
 patch+=''.join(difflib.unified_diff(orig.splitlines(True),result.splitlines(True),'a/'+src,'b/'+src))
marker='        private void SubmitPart(Part part)'
process('NativeStaffTrial','Staff.base',[('using System.Collections.Generic;','using System.Collections.Generic;\nusing System.Reflection;'),
 (marker,(D/'Charge.inc').read_text('utf-8-sig')+marker),
 ('            parts.Clear();','''            parts.Clear();
            if (glow != null) glow.Dispose();
            if (glowLayout != null) glowLayout.Dispose();''')])
marker='''                SetColorPassState(render, oldScissorRect, true);
                DrawViewmodelGeometry(device, projection, staffVisual,
                    weaponVisual, leftView, rightView, staff, weapon,
                    sAnimationPose.Visibility);'''
process('NativeHandsCandidate','Hands.base',[(marker,marker+'''
                if (swordHand && weapon != null && !avatar.Dead && avatar.NormalizedHitPoints > 0f &&
                    (!IsGungnir(weapon) || weapon.Visible))
                    sWeapon.DrawCharge(weapon, weaponVisual, projection, sAnimationPose.Visibility);''')])
(D/'Blade.diff').write_text(patch,encoding='utf8',newline='\n')
subprocess.run(['git','apply','--whitespace=error-all','Blade.diff'],check=True,cwd=D)

