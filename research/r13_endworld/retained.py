"""Assert retained transforms by direct comparison to the checked-in source."""
from pathlib import Path
here=Path(__file__).parent.resolve()
def read(path):
 return dict(s.split('\n',1)for s in path.read_text().split('scene=')[1:])
old=read(here/'matrices.txt')
new=read(here/'matricesCandidate.txt')
assert new.keys()==old.keys()|{'ew_s4'}
for name,rows in old.items():
 assert rows==new[name],name
print('Compared with src directly. All',len(old),'source layouts have identical matrices and ranges.')

