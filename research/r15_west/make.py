from west import *
import difflib
def once(src,key,text):
 assert src.count(key)==1,key
 return src.replace(key,text)
def diff(rel,old,new):
 path='FirstPersonMod/'+rel
 s='diff --git a/'+path+' b/'+path+'\n'
 if not old:s+='new file mode 100644\n'
 return s+''.join(difflib.unified_diff(old.splitlines(1),new.splitlines(1),'a/'+path if old else '/dev/null','b/'+path))


def base():
 p=here/'Base.cs'
 if not p.exists():p.write_bytes((here.parent/'r13_run/R15h-sources/CastleDungeon.cs').read_bytes())
 src=p.read_text(encoding="utf-8-sig")
 assert 'private sealed class AlcoveDraw' in src and 'tiled.IsDisposed' in src
 return src
def make(old):
 src=old
 key="                    else if (x>9 && x<20 && y> -2 && y<18 && z>1.8f && z<19)"
 src=once(src,key,'''                    else if (tree == 2 || tree == 5)
                    {
                        // mi_s3: the west cliff and secret ledge beyond the
                        // falling scaffold fade to zero in the overhead view.
                        // Keep the recessed niche and the drop much darker.
                        if (y< -11) continue;
                        float recess = MathHelper.Clamp((-x-75)*.011f,0,.22f);
                        floor = .565f - recess - .012f*Math.Max(0,y-8);
                        if (x< -75 && z> -6 && z<0 && y<4) floor *= .58f;
                        floor *= MathHelper.Clamp((y+11)/8,0,1);
                    }
                    else if (tree == 4 && x< -92 && z> -69 && z< -65 && y>18)
                    {
                        // High corner of the adjacent wall. Keep its foot black.
                        floor = .58f;
                    }
                    else if (tree == 4 && x> -11 && x<10 && z< -91 && y> -4)
                    {
                        // Recess behind the upper path, before the final bend.
                        floor = .49f;
                    }
'''+key)
 key='''            TunnelPart[] parts = drift ? new TunnelPart[]{ new TunnelPart() } :
                new TunnelPart[]{ new TunnelPart(),new TunnelPart(),new TunnelPart() };'''
 src=once(src,key,'''            TunnelPart[] parts = new TunnelPart[drift ? 1 : 5];
            for (int i=0; i<parts.Length; ++i) parts[i] = new TunnelPart();''')
 key='                    parts[2].PrepareTint(scene,72,3718))'
 src=once(src,key,'''                    parts[2].PrepareTint(scene,72,3718) && parts[3].PrepareTint(scene,2,109) &&
                    parts[4].PrepareTint(scene,5,476))''')
 return src
if __name__=="__main__":
 old=base();v=make(old)
 (here/'West.cs').write_bytes(v.encode('utf-8'))
 (here/'West.diff').write_bytes(diff('src/CastleDungeon.cs',old,v).encode('utf-8'))

