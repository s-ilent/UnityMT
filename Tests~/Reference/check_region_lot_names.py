"""Verify the observed Lestania row/column archive naming against the source SJA."""
import re, struct, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
root=Path(sys.argv[1]);data=None
for f in sorted(root.glob('ddon-*.zip')):
    with zipfile.ZipFile(f) as z:
        for p in z.namelist():
            if p.endswith('st0100.arc'):
                for (name,k),b in unpack(z.read(p)).items():
                    if k==b'sja\0':data=b
assert data is not None
w,h=struct.unpack_from('<II',data,24);grid=struct.unpack_from(f'<{w*h}b',data,32)
expected={f'st0100_{i//w:02}m{i%w:02}n.arc' for i,r in enumerate(grid) if r==5}
with zipfile.ZipFile(root/'ddon-mysree-probe.zip') as z:
    actual={Path(p).name for p in z.namelist() if re.search(r'/lot/st0100_\d+m\d+n\.arc$',p)}
assert actual-{'st0100_00m00n.arc'}<=expected
assert len(actual-{'st0100_00m00n.arc'})==35
print(f'PASS: 35 selected-region LOT archives, {len(expected)} possible region cells, plus global layout')
