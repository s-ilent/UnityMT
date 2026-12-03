"""Audit fixed tree LOD previews and grass quantisation against original resource samples.
Usage: python check_vegetation_preview.py /path/to/probe-zips
No game data is written. Collision comparison is a diagnostic, not a guarantee of render-surface alignment.
"""
import json, re, struct as s, sys, zipfile
from pathlib import Path
from collections import Counter, defaultdict
import numpy as np
from ddon_inn_probe import unpack
from ddon_scene_probe import collision
from check_props import check_model
root=Path(sys.argv[1]); resources={}
with zipfile.ZipFile(root/'ddon-mysree-probe.zip') as z:
    for path in z.namelist():
        if path.endswith('.arc'):
            resources.update(unpack(z.read(path)))
placements=Counter()
for (p,m),b in resources.items():
    if m==b'plt\0':
        ng=s.unpack_from('<I',b,8)[0]; o=16
        for _ in range(ng):
            oid,n=s.unpack_from('<II',b,o); o+=8+36*n
            if n:placements[oid]+=n
        assert o==len(b)
assert sum(placements.values())==1096
rows={}; aggregate=np.zeros(4,dtype=np.int64); fallbacks=Counter(); masks=Counter()
with zipfile.ZipFile(root/'ddon-mysree-trees.zip') as z:
    for path in z.namelist():
        if not path.endswith('.arc'):continue
        r=unpack(z.read(path)); oid=int(Path(path).stem[2:]); _,b=next((p,b) for (p,m),b in r.items() if m==b'MOD\0')
        model,_=check_model(b); off=s.unpack_from('<I',b,48)[0]; g=[(b[off+48*i+7],x[-1]//3) for i,x in enumerate(model['groups'])]
        available=0
        for mask,t in g:
            assert 0<mask<=15;available|=mask;masks[mask]+=1
        values=[sum(t for _,t in g)];bits=[]
        for i in range(3):
            bit=1<<i
            while bit>1 and not available&bit:bit>>=1
            assert available&bit
            if bit!=1<<i:fallbacks[i]+=placements[oid]
            bits.append(bit); values.append(sum(t for mask,t in g if mask&bit))
        rows[str(oid)]={'instances':placements[oid],'masks':[m for m,_ in g],'bits_selected':bits,'triangles':values};aggregate+=np.array(values)*placements[oid]
assert len(rows)==10
# Compare decoded anchor Y to nearest vertically intersected collision surface (not a nearest-vertex estimate).
# Use E collision, including non-ground objects; report only the closest vertical hit, not a terrain classification.
tri=[]
for (p,m),b in resources.items():
    if m==b'SBC\xff' and '_e' in p:
        v,t,_=collision(b);tri.append(v[t].astype(np.float64))
tri=np.concatenate(tri);a=tri[:,0];u=tri[:,1]-a;v=tri[:,2]-a;den=u[:,0]*v[:,2]-u[:,2]*v[:,0];good=np.abs(den)>1e-6
tri=tri[good];a=a[good];u=u[good];v=v[good];den=den[good]
minxz=tri[:,:,[0,2]].min(1);maxxz=tri[:,:,[0,2]].max(1)
# Sample evenly across each GRS, at most 300 points per resource. Explicit deterministic selection.
grass={};samples=[];templates=[]
for (p,m),b in sorted(resources.items()):
    if m!=b'GRS\0':continue
    nv=s.unpack_from('<I',b,13)[0];o=25+8*nv;n=s.unpack_from('<I',b,o)[0];f=np.ndarray((n,11),'<f4',b,o+4);ints=f.view('<u4');raw=np.frombuffer(b,np.uint8,nv*8,25).reshape(-1,4,8); cell=np.repeat(np.arange(n),ints[:,1]//4); assert len(cell)==nv//4
    ix=np.linspace(0,len(raw)-1,min(300,len(raw)),dtype=int);q=raw[ix,0,:3].astype(float);origin=f[cell[ix],7:10].astype(float);extent=f[cell[ix],3:6].astype(float);samples.append((q,origin,extent));tail=b[o+4+n*44:]
    paths=[x.group().decode('ascii') for x in re.finditer(rb'scr\\[A-Za-z0-9_\\]+_BM',tail)];assert paths and all((x,b'TEX\0') in resources for x in paths)
    assert np.all(raw[:,:,4]==raw[:,0:1,4]) and np.all(raw[:,:,5]==205) and np.all(raw[:,:,6]==255) and np.all(raw[:,0,7]==raw[:,1,7]) and np.all(raw[:,2:,7]==255)
    grass[p]={'quads':nv//4,'cells':n,'texture_paths':sorted(set(paths)),'byte4_range':[int(raw[:,:,4].min()),int(raw[:,:,4].max())],'bottom_byte7_range':[int(raw[:,:2,7].min()),int(raw[:,:2,7].max())],'tail_first_u32':s.unpack_from('<I',tail)[0]}
q,origin,extent=map(np.concatenate,zip(*samples));
def compare(points):
    hits=[]
    for x,y,z in points:
        j=np.flatnonzero((minxz[:,0]<=x)&(maxxz[:,0]>=x)&(minxz[:,1]<=z)&(maxxz[:,1]>=z))
        if not len(j):continue
        dx=x-a[j,0];dz=z-a[j,2];k=(dx*v[j,2]-dz*v[j,0])/den[j];l=(u[j,0]*dz-u[j,2]*dx)/den[j];ok=(k>=-1e-6)&(l>=-1e-6)&(k+l<=1+1e-6); ys=a[j,1]+k*u[j,1]+l*v[j,1]
        if ok.any():hits.append(float(np.min(np.abs(ys[ok]-y)))/100)
    return {'samples':len(points),'vertical_hits':len(hits),'median_absolute_error_m':round(float(np.median(hits)),5),'p90_absolute_error_m':round(float(np.percentile(hits,90)),5),'within_0_25m':sum(h<=.25 for h in hits)}
quant={'origin_plus_unorm8_extent':compare(origin+q/255*extent),'origin_plus_byte256_extent':compare(origin+q/256*extent),'centered_signed_extent':compare(origin+(q/255*2-1)*extent)}
print(json.dumps({'tree_lod':{'models':rows,'mask_counts':dict(masks),'expanded_triangles':dict(zip(['all','near','middle','far_with_fallback'],map(int,aggregate))),'fallback_counts':dict(fallbacks)},'grass':grass,'grass_position_comparison':quant},indent=2))
