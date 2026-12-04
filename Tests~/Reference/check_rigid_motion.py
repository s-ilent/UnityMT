"""Independent audit of complete, explicitly paired rigid MOD/LMT local TRS previews."""
import math, struct as s, sys, zipfile
from pathlib import Path
import numpy as np
from ddon_inn_probe import unpack
from check_rotation_values import decode, angle, norm
from check_packed_rotation import STRIDES, frames

def check(mod,lmt):
    n=s.unpack_from('<H',mod,6)[0]; bo=s.unpack_from('<I',mod,36)[0]
    ids={mod[bo+24*i]:i for i in range(n)}
    mats=np.frombuffer(mod,'<f4',16*n,bo+24*n).reshape(n,4,4)
    slots=s.unpack_from('<H',lmt,6)[0]; result=[]
    assert lmt[:4]==b'LMT\0' and s.unpack_from('<H',lmt,4)[0]==67
    for slot,off in enumerate(s.unpack_from('<%dI'%slots,lmt,8)):
        assert off>=8+4*slots and off+60<=len(lmt)
        t,c,nf=s.unpack_from('<3I',lmt,off); assert t>=off+60 and t+c*36<=len(lmt) and c==3*(n+1) and nf>0 and (slot!=0 or nf==1)
        seen=set(); keyed=keys=0; max_angle=0
        for p in range(t,t+c*36,36):
            enc,ch,flag,target=lmt[p:p+4]; size,data=s.unpack_from('<II',lmt,p+8); aux=s.unpack_from('<I',lmt,p+32)[0]; v=s.unpack_from('<4f',lmt,p+16)
            assert flag==0 and s.unpack_from('<f',lmt,p+4)[0]==1 and all(math.isfinite(x) for x in v)
            assert (target==255 and 3<=ch<=5) or (target in ids and ch<=2)
            ch=ch%3; assert (target,ch) not in seen; seen.add((target,ch))
            if ch==0: assert abs(norm(v)-1)<.001
            if size:
                assert target!=255 and ch==0 and enc in STRIDES and data>=t+36*c and data+size<=len(lmt) and ((aux==0)==(enc==6))
                assert not aux or (aux>=t+36*c and aux+32<=len(lmt))
                stride=STRIDES[enc]; raw=lmt[data:data+size]; count=frames(raw,enc,nf)
                a=s.unpack_from('<8f',lmt,aux) if aux else None
                vals=[decode(raw[k:k+stride],enc,a) for k in range(0,size,stride)]
                assert all(abs(norm(q)-1)<.001 for q in vals) and angle(vals[0],v)<.1
                keyed+=1; keys+=count; max_angle=max(max_angle,angle(vals[0],vals[-1]))
            else: assert data==aux==0 and enc==(2 if ch==0 else 1)
            if target==255:
                assert size==0 and np.max(np.abs(np.array(v[:3])-(1 if ch==2 else 0)))<.0001
                if ch==0: assert abs(abs(v[3])-1)<.0001
            elif slot==0:
                assert size==0; mat=mats[ids[target]]
                if ch==1: assert np.max(np.abs(np.array(v[:3])-mat[3,:3]))<.001
                elif ch==2: assert np.max(np.abs(np.array(v[:3])-1))<.0001
                else:
                    x,y,z,w=np.array(v)/norm(v)
                    rot=np.array([[1-2*(y*y+z*z),2*(x*y+z*w),2*(x*z-y*w)],[2*(x*y-z*w),1-2*(x*x+z*z),2*(y*z+x*w)],[2*(x*z+y*w),2*(y*z-x*w),1-2*(x*x+y*y)]])
                    assert np.max(np.abs(rot-mat[:3,:3]))<.001
        result.append((slot,nf,keyed,keys,max_angle))
    return result

def main(root):
    resources={}
    for f in sorted(Path(root).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for p in z.namelist():
                if p.endswith('.arc'): resources.update(unpack(z.read(p)))
    total=[0,0,0]; rejected=0
    for name,model in [('om510280','om510280'),('om522120','om522121')]:
        base='obj\\om\\'+name
        mod=resources[(base+'\\model\\'+model,b'MOD\0')]; lmt=resources[(base+'\\motion\\'+name,b'LMT\0')]
        rows=check(mod,lmt)
        print(name,rows)
        total[0]+=len(rows);total[1]+=sum(r[2] for r in rows);total[2]+=sum(r[3] for r in rows)
        first=s.unpack_from('<I',lmt,8)[0];t=s.unpack_from('<I',lmt,first)[0]
        for offset,value in [(t+2,1),(t+3,254),(t+4,255)]:
            bad=bytearray(lmt);bad[offset]=value
            try: check(mod,bad)
            except (AssertionError,ValueError): rejected+=1
            else: raise AssertionError('Malformed track accepted')
    assert total==[11,6,275],total
    print('PASS',total,'clips/keyed tracks/keys;',rejected,'malformed cases')
if __name__=='__main__': main(sys.argv[1])
