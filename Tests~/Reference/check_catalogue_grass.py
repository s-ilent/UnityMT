"""Audit StageId joins and grass preview topology/texture paths from supplied assets."""
import csv,json,re,struct as s,sys,zipfile,collections
from pathlib import Path
import numpy as np
from ddon_inn_probe import unpack
root=Path(sys.argv[1]);pkg=Path(__file__).resolve().parents[2]
code=(pkg/'Editor/Tools/StageCatalogue.cs').read_text();mapping={int(a):int(b) for a,b in re.findall(r'\{(\d+),(\d+)\}',code)}
with zipfile.ZipFile(root/'ddon-research.zip') as z:
    name=next(n for n in z.namelist() if n.endswith('stage_list.csv'));rows=list(csv.DictReader(z.read(name).decode('utf-8-sig').splitlines()))
ids={int(r['key'].split('_')[-1]) for r in rows};assert ids==mapping.keys() and len(set(mapping.values()))==len(mapping)==561
stack=[];installed=set()
for line in (root/'dir.txt').read_text(encoding='utf-8-sig').splitlines():
    m=re.match(r'^( *)\[([^]]+)\]\\\s*$',line)
    if m:
        level=len(m[1])//2;stack=stack[:level]+[m[2]];continue
    m=re.match(r'^( *)(st\d{4})\.arc\s+\d+',line)
    if m and stack[:len(m[1])//2][-4:]==['nativePC','rom','stage',m[2]]:installed.add(int(m[2][2:]))
assert len(installed)==508 and len(installed&set(mapping.values()))==479
with zipfile.ZipFile(root/'ddon-mysree-probe.zip') as z:r=unpack(z.read(next(n for n in z.namelist() if n.endswith('ma005_m00.arc'))))
from ddon_scene_probe import scheduler
tracks=next(scheduler(b) for (p,m),b in r.items() if m==b'SDL\0');refs={t['value']['path'] for t in tracks if t['name']=='mpGrass' and isinstance(t.get('value'),dict)}
quads=tiles=0;detail={}
for (p,m),b in r.items():
    if m!=b'GRS\0':continue
    nv=s.unpack_from('<I',b,13)[0];o=25+8*nv;n=s.unpack_from('<I',b,o)[0];tail=b[o+4+44*n:];textures=set(re.findall(rb'scr\\[A-Za-z0-9_\\]+_BM(?=\x00)',tail));assert len(textures)==1 and (next(iter(textures)).decode(),b'TEX\0') in r
    v=np.frombuffer(b,np.uint8,nv*8,25).reshape(-1,4,8);buckets=collections.Counter()
    for j in range(n):
        first,count,_=s.unpack_from('<III',b,o+4+j*44);ext=np.array(s.unpack_from('<3f',b,o+4+j*44+12));origin=np.array(s.unpack_from('<3f',b,o+4+j*44+28));pts=(origin+v[first//4:(first+count)//4,0,:3].astype(float)/255*ext)*.01
        buckets.update(map(tuple,np.floor(pts[:,[0,2]]/32).astype(int)))
    k=sum((c+15999)//16000 for c in buckets.values());assert sum(buckets.values())==nv//4;quads+=nv//4;tiles+=k;detail[p]={'quads':nv//4,'chunks':k}
assert refs==set(detail) and quads==59775
print(json.dumps({'catalogue':{'entries':len(mapping),'installed':len(installed),'named':len(installed&set(mapping.values()))},'grass':{'quads':quads,'triangles':quads*2,'chunks':tiles,'resources':detail}},indent=2))
