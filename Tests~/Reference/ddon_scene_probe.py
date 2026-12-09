#!/usr/bin/env python3
"""White Deer Inn offline collision, NAV geometry and SDL static-value probe.
Format reference: https://github.com/Nyrquellts/Riftstone/blob/main/docs/formats.md
All output generated locally from user-supplied assets; no game assets included.
"""
import argparse, json, struct as s, zipfile, subprocess, sys, math, re
from pathlib import Path, PureWindowsPath
import numpy as np
from ddon_inn_probe import unpack, model

def require(cond,msg):
    if not cond: raise ValueError(msg)

def collision(b):
    require(b[:8]==b'SBC\xff\xd8\x43\xdf\x77','SBC revision')
    npart,nmat,nleaf,nt,nv,modify=s.unpack_from('<HH4I',b,16)
    require(s.unpack_from('<2I',b,8)==(0,0),'unsupported division')
    parts=[s.unpack_from('<6I',b,84+i*80+44) for i in range(npart)]
    o=84+80*npart
    for i in range(npart+1):
        require(b[o:o+4]==b'BVHC','tree magic')
        ver,kind=s.unpack_from('<2I',b,o+4); n=s.unpack_from('<I',b,o+48)[0]
        require(ver==0x77b17b24 and kind in (1,2),'tree revision')
        o+=64+n*{1:112,2:80}[kind]
    require(o+nt*32+nv*16+nmat*32+nleaf*10==len(b),'SBC length')
    t=np.ndarray((nt,3),'<u2',b,o+12,(32,2)).astype('i4')
    normal=np.ndarray((nt,3),'<f4',b,o,(32,4))
    mats=np.ndarray(nt,'<u2',b,o+18,(32,)).copy()
    attr=np.ndarray(nt,'<u4',b,o+20,(32,)).copy()
    v=np.ndarray((nv,3),'<f4',b,o+nt*32,(16,4)).copy()
    tcov=np.zeros(nt,np.int32); vcov=np.zeros(nv,np.int32);lcov=np.zeros(nleaf,np.int32)
    for i,(ls,lc,ts,tc,vs,vc) in enumerate(parts):
        require(ls+lc<=nleaf and ts+tc<=nt and vs+vc<=nv,'part range')
        require(not tc or t[ts:ts+tc].max()<vc,'part-local index')
        tcov[ts:ts+tc]+=1;vcov[vs:vs+vc]+=1;lcov[ls:ls+lc]+=1
        t[ts:ts+tc]+=vs
    require(np.all(tcov==1) and np.all(vcov==1) and np.all(lcov==1),'partition coverage')
    require(np.isfinite(v).all() and np.isfinite(normal).all() and np.all(mats<nmat),'SBC finite/materials')
    cross=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); lens=np.linalg.norm(cross,axis=1)
    require(np.all(lens>0),'degenerate collision triangle')
    cosine=(cross*normal).sum(1)/lens
    require(np.allclose(cosine,1,atol=1e-5),'normal agreement')
    require(np.array_equal(v.min(0),np.array(s.unpack_from('<3f',b,48))) and np.array_equal(v.max(0),np.array(s.unpack_from('<3f',b,64))),'SBC bounds')
    return v,t,dict(parts=[list(x) for x in parts],material_indices=mats.tolist(),attributes=attr.tolist(),normal_min_dot=float(cosine.min()),material_records=[b[o+nt*32+nv*16+i*32:o+nt*32+nv*16+(i+1)*32].hex() for i in range(nmat)])

def navigation(b):
    require(b[:8]==b'NAV\0\x21\0\0\0','NAV revision')
    o=16
    def rd(fmt):
        nonlocal o
        r=s.unpack_from('<'+fmt,b,o);o+=s.calcsize('<'+fmt);return r[0] if len(r)==1 else r
    def name():
        nonlocal o
        n=rd('I');require(n<=255 and b[o+n]==0,'NAV string');v=b[o:o+n].decode('ascii');o+=n+1;return v
    title=name();nv,nt,ni,extra=rd('3IB');require(extra in (0,1),'NAV extras')
    v=np.ndarray((nv,3),'<f4',b,o,(12+3*extra,4)).copy();o+=nv*(12+3*extra)
    tri=[];links=[];attrs=[];areas=[]
    for i in range(nt):
        require(rd('i')==i,'NAV triangle id');attrs.append([rd('I') for _ in range(rd('I'))]);flag=rd('B');rd('4f')
        areas.append([rd('I') for _ in range(rd('B'))]);require(rd('I')==3,'NAV triangle corners');corn=rd('3i');require(min(corn)>=0 and max(corn)<nv,'NAV index');tri.append(corn);links.append([rd('3I3f') for _ in range(rd('I'))])
    t=np.array(tri,dtype=np.int32);c=v[t].mean(1);errs=[]
    for i,ll in enumerate(links):
        for j,_,edge,cost,_,_ in ll:
            require(j<nt and edge<3 and cost>0,'NAV link')
            require(set([t[i,edge],t[i,(edge+1)%3]]).issubset(t[j]),'NAV shared edge')
            require(any(x[0]==i for x in links[j]),'NAV reciprocal link')
            errs.append(abs(float(np.linalg.norm(c[i]-c[j]))/100-cost)/cost)
    require(max(errs,default=0)<.001,'NAV link cost disagrees with cm scale')
    # Geometry and graph only: retain remaining hierarchy/quadtree in original file.
    return v,t,dict(name=title,links=links,attributes=attrs,areas=areas,geometry_end_offset=o,unparsed_tail_bytes=len(b)-o,max_link_relative_error=max(errs,default=0))

def scheduler(b):
    require(b[:6]==b'SDL\0\x16\0','SDL revision')
    n=s.unpack_from('<H',b,6)[0];strings=s.unpack_from('<I',b,20)[0];end=24+32*n
    require(end<=strings<=len(b),'SDL bounds')
    def string(off):
        require(0<=off<len(b)-strings,'SDL string pointer');return b[strings+off:b.index(0,strings+off)].decode('cp932',errors='replace')
    tracks=[]
    for i in range(n):
        flag,parent,no,h,x,y,key,val=s.unpack_from('<8I',b,24+32*i);kind=flag&255;count=flag>>16;name=string(no)
        t=dict(index=i,name=name,kind=kind,flags=hex(flag),parent_or_object_count=parent,hash=hex(h),unknown=[x,y],key_offset=key,value_offset=val,key_count=count)
        if key or val:
            require(end<=key<strings and end<=val<strings,'SDL key/value offset')
        # Only single-key values in known inn track kinds; others remain explicitly unresolved.
        if count==1 and key and val:
            t['key_word']=s.unpack_from('<I',b,key)[0]
            if kind in (6,8,9,11,13):
                fmt={6:'I',8:'3f',9:'f',11:'B',13:'I'}[kind];require(val+s.calcsize('<'+fmt)<=strings,'SDL value range');v=s.unpack_from('<'+fmt,b,val)
                if kind==13:
                    off=v[0];require(off+4<len(b)-strings,'SDL resource pointer');t['value']={'type_hash':hex(s.unpack_from('<I',b,strings+off)[0]),'path':string(off+4)}
                else: t['value']=list(v) if len(v)>1 else v[0]
        tracks.append(t)
    return tracks

def write_obj(path,v,t):
    with path.open('w') as f:
        f.write('# Diagnostic geometry; source axes, centimetres converted to metres\n');np.savetxt(f,v*.01,fmt='v %.8g %.8g %.8g');np.savetxt(f,t.astype(np.int64)+1,fmt='f %d %d %d')

def main():
    a=argparse.ArgumentParser(description=__doc__);a.add_argument('stage_zip',type=Path);a.add_argument('inn_zip',type=Path);a.add_argument('--out',type=Path,default=Path('ddon-inn-scene'));a=a.parse_args();a.out.mkdir(parents=True,exist_ok=True)
    resources={}
    for source in (a.stage_zip,a.inn_zip):
        with zipfile.ZipFile(source) as z:
            for f in z.namelist():
                if f.lower().endswith('.arc') and ('st0322' in f or 'rm000_m00' in f):resources.update(unpack(z.read(f)))
    report={'scale':.01,'coordinate_conversion':'source axes preserved; Unity handedness pending','collision':{},'navigation':{},'schedulers':{},'lights':[]}
    for (name,magic),b in resources.items():
        stem=PureWindowsPath(name).name
        if magic in (b'SBC\xff',b'NAV\0'):
            v,t,meta=collision(b) if magic==b'SBC\xff' else navigation(b);write_obj(a.out/(stem+'.obj'),v,t)
            group='collision' if magic==b'SBC\xff' else 'navigation';report[group][stem]=dict(vertices=len(v),triangles=len(t),bounds_cm=[v.min(0).tolist(),v.max(0).tolist()],**meta)
        elif magic==b'SDL\0' and stem.startswith('rm000_'):
            tracks=scheduler(b);report['schedulers'][stem]=tracks
            if re.search(r'_l[0-9]{2}$',stem):
                for tr in tracks:
                    if tr['kind']!=2:continue
                    props={t['name']:t['value'] for t in tracks if t['kind'] not in (1,2,3) and t['parent_or_object_count']==tr['index'] and 'value' in t}
                    if all(k in props for k in ('mPos','mColor','mStart','mEnd')):
                        report['lights'].append(dict(name=tr['name'],position_m=[x*.01 for x in props['mPos']],rgb=props['mColor'],start_m=props['mStart']*.01,end_m=props['mEnd']*.01,properties=props))
    (a.out/'scene.json').write_text(json.dumps(report,indent=2,allow_nan=False))
    print('Collision:',[(k,v['triangles']) for k,v in report['collision'].items()]);print('NAV:',[(k,v['triangles']) for k,v in report['navigation'].items()]);print('SDL:',[(k,len(v)) for k,v in report['schedulers'].items()]);print('Lights:',len(report['lights']))
    subprocess.run([sys.executable,str(Path(__file__).with_name('ddon_inn_probe.py')),str(a.inn_zip),'--out',str(a.out/'render'),'--scale','0.01'],check=True)
if __name__=='__main__':main()
