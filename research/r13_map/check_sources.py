"""Read all indexed scenes without writing a game file or requesting focus."""
import csv
import math
import subprocess
import sys
from pathlib import Path
from collections import Counter

root=Path(__file__).parent
sys.stdout.reconfigure(errors='backslashreplace')
exe=root/'SceneMap.exe'
manifest=root.parent/'r8_native_collision_all/final_verified_meshes.tsv'
models={Path(r['xnb_path']).stem:r for r in csv.DictReader(manifest.read_text(encoding="utf-8-sig").splitlines(),delimiter='\t')}
listed=subprocess.check_output([exe,'--list']).decode('utf-8').splitlines()
assert set(listed)==set(models)
flags=subprocess.BELOW_NORMAL_PRIORITY_CLASS|subprocess.CREATE_NO_WINDOW
failed=[]
for s in listed:
    result=subprocess.run([exe,s],capture_output=True,creationflags=flags)
    if result.returncode:
        failed.append((s,result.stderr.decode('utf-8',errors='replace')[:600]))
        continue
    rows=list(csv.DictReader(result.stdout.decode('utf-8-sig').splitlines(),delimiter='\t'))
    kinds=Counter(r['type'] for r in rows)
    assert kinds['area']==int(models[s]['trigger_count']) and kinds['point']==int(models[s]['locator_count']),(s,kinds)
    for r in rows:
        assert None not in r and all(v is not None for v in r.values()),(s,r)
        assert all(math.isfinite(float(r[k])) for k in 'xyz')
        if r['type']!='area':continue
        for k in 'xyz':
            v=float(r[k])
            mid=float(r['base_'+k])+.5*sum(float(r[a+'_'+k]) for a in 'uvw')
            assert abs(v-mid)<.001 and float(r['min_'+k])<=v<=float(r['max_'+k]),(s,r)
print(len(listed)-len(failed),'/',len(listed),'scene models verified')
for k,msg in failed:print(k,msg)
if failed:raise SystemExit(1)

