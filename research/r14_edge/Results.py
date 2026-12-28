from pathlib import Path
import sys,csv
here=Path(__file__).resolve().parent
work=Path(sys.argv[1]).resolve()
assert work.parent==here and work.name.startswith("check-")
with (work/"contacts.tsv").open() as f:
    data=list(csv.DictReader(f,delimiter='\t'))
result={(r['key'],int(r['island'])):r for r in data}
def write(name,items):
    with (here/name).open("w",encoding='utf-8',newline="") as out:
        w=csv.DictWriter(out,delimiter='\t',fieldnames=items[0].keys(),lineterminator='\n')
        w.writeheader()
        w.writerows(items)
def n(r,key):return float(r[key])
def stamp(r):return int(r['key'][-5:])*.001
def contacts(name,j=2):return result[name,j]
def near(r):return abs(n(r,'maxDepth')-.001)<.0025
summary=[]
for d in range(8,14):
    group=[r for r in data if r['key'].startswith(f'D{d:02d}_t') and near(r)]
    valid=[]
    for r in group:
        other=result.get((r['key'],3-int(r['island'])))
        if other and n(other,'maxDepth')>.015:continue
        if d>=11 and stamp(r)<20.86:continue
        valid.append(r)
    assert valid
    summary+=valid
    print('D%d candidate times %s..%s count %d' % (d,valid[0]['key'][-5:],valid[-1]['key'][-5:],len(valid)))
write('phase.tsv',summary)
assert len([r for r in summary if r['key'].startswith('D11_t')])==1
edge=contacts('D11_t26805')
assert n(edge,'upCount')==2 and n(edge,'wallCount')==3
for key in ['ewRideD14','ewRideD15','ewRideD16','ewRideD17','ewBodyD1']:
    c=contacts(key)
    assert n(c,'upCount')==3 and n(c,'wallCount')==3 and abs(n(c,'maxDepth')-.001)<.0003
drop=contacts('ewBodyD2')
assert n(drop,'upCount')==0 and n(drop,'wallCount')>=1 and n(contacts('ewBodyD3'),'contacts')==0
cmd=[r for r in data if r['key'].startswith('W1_')]
print('D1 lateral obstructions with W, against requested direction %.4f..%.4f' %
    (min(n(r,'block') for r in cmd),max(n(r,'block') for r in cmd)))
assert all(n(r,'block')>.9 and n(r,'wallCount')>=1 for r in cmd)
centers=[r for r in data if r['key'].startswith('center')]
assert len(centers)==135 and all(n(r,'upCount')>=1 and n(r,'wallCount')==0 for r in centers)
print('PASS D11 lip, D14-17 and D1 wall and support, D2 side and no support, D3 clear, 135 arrival centres with no wall')
write('contacts.tsv',[r for r in data if not r['key'].startswith('D') or r['key'] in {'D11_t26805','D11_t24365','D12_t28170','D12_t30100','D13_t34250','D13_t36135','D13_phase'}])
