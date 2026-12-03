"""Independent fixture audit for UnityMT's first DDON importer tranche.
Usage: python check_reference.py /path/to/ddon-inn-probe.zip [/path/to/ddon-stage-probe.zip ...]
Uses the earlier diagnostic decoder; the C# code is NOT executed by this script.
"""
import json, sys, zipfile, hashlib, struct, zlib, re
from pathlib import Path
from ddon_inn_probe import unpack, model, materials, decryptor

def audit(path):
 with zipfile.ZipFile(path) as z:
  for n in z.namelist():
   if not n.lower().endswith('.arc'): continue
   b=z.read(n); r=unpack(b); dec=decryptor(); results=[]
   for i in range(struct.unpack_from('<H',b,6)[0]):
    h=dec(b[8+80*i:88+80*i]); name=h[:64].split(b'\0')[0].decode(); typ,sz,flags,off=struct.unpack_from('<4I',h,64)
    q=dec(b[off:off+sz]); data=zlib.decompress(q); adler=zlib.adler32(data); assert any(q[len(q)-p-4:len(q)-p]==adler.to_bytes(4,'big') for p in range(8))
    e={'path':name.replace('\\','/'),'type':f'{typ:08x}','bytes':len(data),'sha256':hashlib.sha256(data).hexdigest()}
    if data[:4]==b'TEX\0' and data[12]==1:
     x=struct.unpack_from('<I',data,8)[0]; w=x>>6&8191; ht=x>>19; m=x&63; fmt=data[13]; pos=16+m*4
     if fmt in (20,24,25,31):
      for j in range(m):
       assert struct.unpack_from('<I',data,16+j*4)[0]==pos
       pos+=(max(1,w>>j)+3)//4*((max(1,ht>>j)+3)//4)*(8 if fmt in (20,25) else 16)
      assert pos==len(data);e['texture']=[w,ht,m,fmt]
    if data[:4]==b'MOD\0':
     try:
      v,uv,names,groups=model(data); mats=materials(r[(name,b'MRL\0')],names);e['model']={'vertices':len(v),'groups':len(groups),'triangles':sum(len(g[1]) for g in groups),'materials':len(mats)}
     except (AssertionError, KeyError, ValueError):pass
    results.append(e)
   yield {'archive':n.replace('\\','/').split('/')[-1],'entries':results}
if __name__=='__main__':
 print(json.dumps([a for p in sys.argv[1:] for a in audit(p)],indent=2))
