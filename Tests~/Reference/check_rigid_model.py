"""Independent NumPy audit of candidate rigid MOD position/bind encoding. External corpus only."""
import sys, zipfile, struct as s
from pathlib import Path
import numpy as np
from ddon_inn_probe import unpack
root=Path(sys.argv[1]); models={}
for f in sorted(root.glob('ddon-*.zip')):
    with zipfile.ZipFile(f) as z:
        for m in z.namelist():
            if m.endswith('.arc'):
                for (p,k),b in unpack(z.read(m)).items():
                    if k==b'MOD\0' and s.unpack_from('<H',b,6)[0]: models[p]=b
with zipfile.ZipFile(root/'unitymt-research-0.4.14.zip') as z:
    for p in z.namelist():
        if p.endswith('.mod'):
            b=z.read(p)
            if s.unpack_from('<H',b,6)[0]: models[p]=b
base_count=len(models)
if len(sys.argv)>2:
    with zipfile.ZipFile(sys.argv[2]) as z:
        models["om513051"] = z.read("mod/om513051_skeletal.mtmod")
counts=np.zeros(4,dtype=int); max_matrix=0; max_bounds=0
for p,b in sorted(models.items()):
    n,g,nm=s.unpack_from('<3H',b,6); nv,ni,nt,vs=s.unpack_from('<4I',b,12); bo,go,no,mo,vo,io,end=s.unpack_from('<7I',b,36)
    assert s.unpack_from('<H',b,4)[0]==210 and 0<n<256 and go==bo+152*n+256 and 132<=bo<=go<=no<=mo<=vo<=io<=end<=len(b)
    assert mo>=no+128*nm and vo>=mo+48*g and io-vo==vs and ni==nt*3 and (end-io==2*ni or ni%2 and end-io==2*ni+2 and b[end-2:end]==b'\0\0')
    d=np.frombuffer(b,'<f4',n*32,bo+24*n).astype(float).reshape(2,n,4,4); assert np.isfinite(d).all() and np.all(d[:,:,:,3]==[0,0,0,1]); assert np.max(np.abs(d[0,:,:3,:3]@d[0,:,:3,:3].transpose(0,2,1)-np.eye(3)))<1e-5 and np.max(np.abs(np.linalg.det(d[0,:,:3,:3])-1))<1e-5
    parents=[b[bo+24*i+1] for i in range(n)]; ids=[b[bo+24*i] for i in range(n)]; lookup=b[go-256:go]; assert len(set(ids))==n and all(lookup[x]==i for i,x in enumerate(ids)) and all(v==255 or v<n and ids[v]==i for i,v in enumerate(lookup)); assert parents.count(255)>=1
    world={}
    def get(i,seen=frozenset()):
        assert i not in seen and 0<=i<n
        if i not in world: world[i]=d[0,i] if parents[i]==255 else d[0,i]@get(parents[i],seen|{i})
        return world[i]
    r=parents.index(255); decomp=d[1,r]@get(r); scale=decomp[0,0]; assert scale>0; expected=np.diag([scale,scale,scale,1]); expected[3,:3]=s.unpack_from('<3f',b,80); tol=max(1e-5,scale*1e-6)
    residual=max(np.abs(d[1,i]@get(i)-expected).max() for i in range(n)); assert residual<=tol
    ranges=[]; vertices=[]; index_cursor=0; textured=0; other=0
    for i in range(g):
        o=mo+48*i; cnt=s.unpack_from('<H',b,o+2)[0]; stride,decl=b[o+10:o+12]; first,off,h,start,ic,base=s.unpack_from('<6I',b,o+12); mat=(s.unpack_from('<I',b,o+4)[0]>>12)&4095
        assert cnt>0 and mat<nm and start==index_cursor and ic>0 and ic%3==0 and start+ic<=ni
        assert (h==0xa8fab018 and stride==20 and decl in (3,67)) or (h==0xb0983013 and stride==12 and decl==195)
        v=off+(base+first)*stride; assert 0<=v<=vs-cnt*stride; ranges.append((v,v+cnt*stride)); a=np.ndarray((cnt,4),'<u2',b,vo+v,(stride,2)); assert np.all(a[:,:3]<=32767) and np.all(a[:,3]<n)
        vertices.extend(a[:,:3]*(scale/32767)+expected[3,:3]); idx=np.frombuffer(b,'<u2',ic,io+start*2); assert np.all((idx>=first)&(idx<first+cnt)); index_cursor+=ic
        if stride==20: assert np.isfinite(np.ndarray((cnt,2),'<f2',b,vo+v+16,(stride,2))).all(); textured+=cnt
        else: other+=cnt
    ranges.sort(); assert ranges[0][0]==0 and ranges[-1][1]==vs and all(a[1]==c[0] for a,c in zip(ranges,ranges[1:])) and index_cursor==ni and len(vertices)==nv and textured>0
    a=np.array(vertices); bounds=np.array([s.unpack_from('<3f',b,80),s.unpack_from('<3f',b,96)]); err=np.abs(np.array([a.min(0),a.max(0)])-bounds).max(); assert err<=scale/32767+tol
    max_matrix=max(max_matrix,residual); max_bounds=max(max_bounds,err/(scale/32767)); counts+=[n,g,textured,other]; print(p, 'matrix residual',format(residual,'.9g'),'bounds error / quantum',format(err/(scale/32767),'.6f'))
assert base_count==8 and len(models)==8+(len(sys.argv)>2) and counts[0]==65+2*(len(sys.argv)>2) and counts[1]==119+6*(len(sys.argv)>2)
print('PASS',len(models),'models; bones/groups/textured/other:',*counts,'max matrix residual',max_matrix,'max bounds error / quantum',max_bounds)
