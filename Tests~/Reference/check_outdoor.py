"""Reference audit for the supplied outdoor probe. No game content is written."""
import collections, hashlib, json, struct as s, sys, zipfile
import numpy as np
from ddon_inn_probe import unpack
from check_props import check_model,check_material
from ddon_scene_probe import collision,scheduler

def audit(path):
    r={}; archives=0
    with zipfile.ZipFile(path) as z:
        for n in z.namelist():
            if not n.endswith('.arc'):continue
            archives+=1
            for k,b in unpack(z.read(n)).items():
                assert k not in r or r[k]==b
                r[k]=b
    out={'archives':archives,'resources':len(r),'models':{},'collisions':{},'trees':{},'grass':{},'scheduler':{},'textures':{}}
    for (n,m),b in r.items():
        if m==b'MOD\0' and n.startswith('scr\\fd\\model\\ma\\'):
            d,names=check_model(b);check_material(r[n,b'MRL\0'],names,r)
            out['models'][n]=d
            for gi,(stride,decl,first,base,vc,*_) in enumerate(d['groups']):
                if stride==32:
                    vo=s.unpack_from('<I',b,52)[0]
                    window=s.unpack_from("<I",b,s.unpack_from("<I",b,48)[0]+48*gi+32)[0]; uv2=np.ndarray((vc,2),'<f2',b,vo+base+(first+window)*stride+24,(stride,2));assert np.isfinite(uv2).all()
        if m==b'SBC\xff':
            v,t,_=collision(b);out['collisions'][n]={'vertices':len(v),'triangles':len(t),'positions_sha256':hashlib.sha256(v.astype('<f4').tobytes()).hexdigest(),'indices_sha256':hashlib.sha256(t.astype('<i4').tobytes()).hexdigest()}
        if m==b'plt\0':
            rev,ng=s.unpack_from('<II',b,4);assert rev==2;o=16;groups=[];ids=collections.Counter()
            for g in range(ng):
                id,c=s.unpack_from('<II',b,o);o+=8;v=np.frombuffer(b,'<f4',c*9,o).reshape(-1,9);assert np.isfinite(v).all();o+=c*36;groups.append([id,c]);ids[id]+=c
            assert o==len(b);out['trees'][n]={'groups':groups,'points':sum(ids.values()),'ids':dict(ids)}
        if m==b'GRS\0':
            assert s.unpack_from('<H',b,4)[0]==0xfd0 and s.unpack_from('<I',b,8)[0]==1 and s.unpack_from('<I',b,17)[0]==8
            nv=s.unpack_from('<I',b,13)[0];o=25+nv*8;c=s.unpack_from('<I',b,o)[0];a=np.ndarray((c,11),'<u4',b,o+4);f=a.view('<f4');v=np.frombuffer(b,np.uint8,nv*8,25).reshape(-1,4,8)
            assert np.all(v[:,:,3]==[0,17,34,51]) and np.all(v[:,:,:3]==v[:,0:1,:3]);assert np.array_equal(a[:,0],np.r_[0,np.cumsum(a[:,1])[:-1]]) and a[:,1].sum()==nv and np.all(a[:,1]%4==0) and np.all(a[:,1]*3==a[:,2]*2);assert np.isfinite(f[:,3:]).all() and np.all(f[:,3:6]>=0)
            tail=len(b)-(o+4+44*c);assert tail==6954;out['grass'][n]={'vertices':nv,'quads':nv//4,'cells':c,'tail_bytes':tail}
        if m==b'SDL\0' and n.endswith('ma005_m00'):
            t=scheduler(b);out['scheduler'][n]={'tracks':len(t),'models':[{'path':x['value']['path'],'parent':x['parent_or_object_count']} for x in t if x['name']=='mpModel' and isinstance(x.get('value'),dict)],'positions':[x['value'] for x in t if x['name']=='mPos' and 'value' in x]}
        if m==b'TEX\0' and b[12]==1:
            x=s.unpack_from('<I',b,8)[0];w=(x>>6)&8191;h=x>>19;nm=x&63;fmt=b[13];o=16+4*nm;assert fmt in (20,24,25,31)
            for i in range(nm):
                assert s.unpack_from('<I',b,16+4*i)[0]==o;o+=((max(1,w>>i)+3)//4)*((max(1,h>>i)+3)//4)*(8 if fmt in (20,25) else 16)
            assert o==len(b);out['textures'][n]=[w,h,nm,fmt]
    return out
if __name__=='__main__':print(json.dumps(audit(sys.argv[1]),indent=2))
