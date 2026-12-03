"""Payload-free independent regression summary for Codex's research pack."""
import sys,zipfile,struct as s,json,hashlib
from collections import Counter
import numpy as np
from check_props import check_model
from check_scene import stage

def sha(b):return hashlib.sha256(b).hexdigest()
rows=[]
with zipfile.ZipFile(sys.argv[1]) as z:
 for p in sorted(z.namelist()):
  b=z.read(p)
  if p.endswith('.mtmod'):
   info,_=check_model(b); n=s.unpack_from('<H',b,8)[0];mo,vo=s.unpack_from('<II',b,48); groups=[];uvs=[];old_fail=0
   for i in range(n):
    o=mo+48*i;st,d=b[o+10:o+12];v=s.unpack_from('<H',b,o+2)[0];f,base=s.unpack_from('<II',b,o+12);window=s.unpack_from('<I',b,o+32)[0];h=s.unpack_from('<I',b,o+20)[0];start=vo+base+(f+window)*st
    offset={0xa7d7d036:16,0x207d6037:16,0xd8297028:20,0xa14e003c:20,0x49b4f029:20,0x926fd02e:20,0x9399c033:20}[h]
    old=np.ndarray((v,2),'<f2',b,start+min(st,24)-4,(st,2));old_fail+=not np.isfinite(old).all()
    a=np.ndarray((v,2),'<f2',b,start+offset,(st,2)).astype('<f4');assert np.isfinite(a).all();uvs.append(a)
    if st==32:assert np.isfinite(np.ndarray((v,2),'<f2',b,start+24,(st,2))).all()
    groups.append(dict(hash=f'{h:08x}',stride=st,declaration=d,uv_offset=offset,vertices=v))
   rows.append(dict(path=p,sha256=sha(b),kind='MOD',vertices=info['vertices'],triangles=info['triangles'],groups=groups,uv_sha256=sha(np.concatenate(uvs).tobytes()),old_rejected_groups=old_fail))
  elif p.endswith('.sti'):
   d=stage(b);fields=b[8:].split(b'\0');oc=fields[fields.index(b'rOccluderEx')+1].decode() if b'rOccluderEx' in fields else ''
   rows.append(dict(path=p,sha256=sha(b),kind='STI',**d,occluder=oc))
  elif p.endswith('.tex'):
   x=s.unpack_from('<I',b,8)[0];w=x>>6&8191;h=x>>19;m=x&63;faces,fmt=b[12:14];table=124 if faces==6 else 16;off=table+4*faces*m;payload=off;offsets=[];sizes=[]
   for face in range(faces):
    for i in range(m):
     assert s.unpack_from('<I',b,table+4*(face*m+i))[0]==off
     a=max(1,w>>i);c=max(1,h>>i);size=a*c*4 if fmt in (0x28,0x0e) else ((a+3)//4)*((c+3)//4)*(8 if fmt in (0x13,0x14) else 16)
     offsets.append(off);sizes.append(size);off+=size
   assert off==len(b)
   row=dict(path=p,sha256=sha(b),kind='TEX',width=w,height=h,mips=m,faces=faces,format=fmt,offsets=offsets,sizes=sizes,payload_sha256=sha(b[payload:]))
   if fmt==0x0e:
    a=np.frombuffer(b[payload:],'<f4');assert np.isfinite(a).all() and a.min()==0 and a.max()==1;row.update(float_count=len(a),float_min=float(a.min()),float_max=float(a.max()))
   rows.append(row)
assert Counter(x['kind'] for x in rows)=={'MOD':8,'STI':4,'TEX':6}
print(json.dumps(rows,indent=2))
