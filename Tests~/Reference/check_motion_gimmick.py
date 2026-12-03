"""Independent LMT v67 / GPL v70 structural checks. Source payloads not shipped."""
import json, struct, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
r={}
for f in sorted(Path(sys.argv[1]).glob('ddon-*.zip')):
    with zipfile.ZipFile(f) as z:
        for n in z.namelist():
            if n.endswith('.arc'):r.update(unpack(z.read(n)))
out=[]
for (path,magic),b in sorted(r.items()):
    if magic==b'LMT\0':
        version,n=struct.unpack_from('<HH',b,4);assert version==67
        tracks=keyed=keybytes=0
        for off in struct.unpack_from(f'<{n}I',b,8):
            if not off:continue
            t,c,frames=struct.unpack_from('<III',b,off);assert off>=8+4*n and t>=off+60 and t+36*c<=len(b)
            tracks+=c
            for j in range(c):
                size,p=struct.unpack_from('<II',b,t+36*j+8);aux=struct.unpack_from('<I',b,t+36*j+32)[0]
                assert bool(size)==bool(p) and (not size or t+36*c<=p<=len(b)-size) and (not aux or aux<len(b))
                keyed+=bool(size);keybytes+=size
        out.append(dict(path=path,kind='LMT',slots=n,tracks=tracks,keyed=keyed,keybytes=keybytes))
    elif magic==b'gpl\0':
        version,n=struct.unpack_from('<II',b,4);assert (version,n)==(70,512)
        words=struct.unpack_from('<512I',b,12);flagged=sum(w>>31 for w in words);assert flagged==struct.unpack_from('<I',b,2060)[0]
        out.append(dict(path=path,kind='GPL',slots=n,flagged=flagged,tail=len(b)-2064))
print(json.dumps(out,indent=2,sort_keys=True))
