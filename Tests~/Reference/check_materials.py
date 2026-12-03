"""Audit primary normal/cutout bindings and decoded texture channels.
Usage: python check_materials.py /directory/with/probe/zips
Requires numpy and Pillow; compares to materials_expected.json.
"""
import sys,struct as s,collections,zipfile,io,hashlib,json
import numpy as np
from PIL import Image
from ddon_inn_probe import unpack
from pathlib import Path
root=Path(sys.argv[1])
files=['ddon-inn-probe.zip','ddon-inn-props.zip','ddon-mysree-trees.zip','ddon-mysree-probe.zip']
seen=set(); result={'normal':[], 'cutout':[], 'slots':{}}
slots=collections.defaultdict(collections.Counter)
def decode(b):
 x=s.unpack_from('<I',b,8)[0];w=(x>>6)&8191;h=x>>19;fmt=b[13];off=s.unpack_from('<I',b,16)[0];bc1=fmt in (0x14,0x19);size=((w+3)//4)*((h+3)//4)*(8 if bc1 else 16)
 head=b'DDS '+s.pack('<7I',124,0x81007,h,w,size,0,1)+bytes(44)+s.pack('<II4s5I',32,4,b'DXT1' if bc1 else b'DXT5',0,0,0,0,0)+s.pack('<5I',0x1000,0,0,0,0)
 return np.array(Image.open(io.BytesIO(head+b[off:off+size])).convert('RGBA'))
for fn in files:
 with zipfile.ZipFile(root/fn) as z:
  for p in z.namelist():
   if not p.endswith('.arc'):continue
   for (name,magic),d in unpack(z.read(p)).items():
    if magic==b'TEX\0' and (name.endswith('_NM') or name.endswith('_NUKI')):
     key=(name,hashlib.sha256(d).hexdigest());
     if key in seen:continue
     seen.add(key);a=decode(d);entry={'path':name,'format':d[13],'sha256':key[1]}
     if name.endswith('_NM'):
      entry.update(red_white=bool(np.all(a[:,:,0]==255)),blue_white=bool(np.all(a[:,:,2]==255)),green_range=[int(a[:,:,1].min()),int(a[:,:,1].max())],alpha_range=[int(a[:,:,3].min()),int(a[:,:,3].max())]);result['normal'].append(entry)
     else:
      entry.update(alpha_min=int(a[:,:,3].min()),alpha_max=int(a[:,:,3].max()),transparent_pixels=int(np.count_nonzero(a[:,:,3]==0)));result['cutout'].append(entry)
    if magic!=b'MRL\0':continue
    nm,nt,_,to,mo=s.unpack_from('<5I',d,8);tex=[d[to+i*76+12:to+(i+1)*76].split(b'\0')[0].decode() for i in range(nt)]
    for i in range(nm):
     r=s.unpack_from('<15I',d,mo+60*i)
     for j in range(r[6]&0xfff):
      t,v,sh=s.unpack_from('<3I',d,r[13]+12*j)
      if t&15==3:slots[hex(t>>20)][tex[v-1].split('_')[-1]]+=1
result['slots']={k:dict(v) for k,v in sorted(slots.items())}
assert all(e['format']==0x1f and e['red_white'] and e['blue_white'] for e in result['normal'])
assert all(e['transparent_pixels']>0 for e in result['cutout'])
assert set(result['slots']['0x370'])=={'NM'}
assert set(result['slots']['0x36d'])=={'BM','NUKI'}
print(json.dumps(result,indent=2))
