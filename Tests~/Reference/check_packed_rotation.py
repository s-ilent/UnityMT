"""LMT rotation-channel timing audit; no quaternion semantics assumed."""
import sys, zipfile, struct, collections
from pathlib import Path
from ddon_inn_probe import unpack
STRIDES={6:8,7:4,11:4,12:4,14:6,15:5}
def frames(data,enc,n):
    stride=STRIDES[enc]
    if not data or len(data)%stride or n<=0: raise ValueError('span')
    shift=0 if enc==6 else 4
    deltas=[data[i]>>shift for i in range(stride-1,len(data),stride)]
    if deltas[-1]!=0 or not all(deltas[:-1]) or sum(deltas)!=n-1: raise ValueError('timing')
    return len(deltas)
def main():
    resources={}
    for f in sorted(Path(sys.argv[1]).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for name in z.namelist():
                if name.endswith('.arc'):resources.update(unpack(z.read(name)))
    counts=collections.Counter(); keys=collections.Counter(); rejected=0
    for (path,magic),b in sorted(resources.items()):
        if magic!=b'LMT\0':continue
        for off in struct.unpack_from('<%dI'%struct.unpack_from('<H',b,6)[0],b,8):
            if not off:continue
            t,c,n=struct.unpack_from('<3I',b,off)
            for q in range(t,t+36*c,36):
                enc,ch=b[q:q+2];size,p=struct.unpack_from('<II',b,q+8)
                if enc not in STRIDES or ch!=0 or not size:continue
                raw=b[p:p+size]; assert len(raw)==size
                keys[enc]+=frames(raw,enc,n);counts[enc]+=1
                for bad,nn in [(raw[:-1],n),(raw,n+1),(raw[:-1]+bytes([raw[-1]|128]),n)]:
                    try:frames(bad,enc,nn)
                    except ValueError:rejected+=1
                    else:raise AssertionError('accepted malformed record')
    assert set(counts)==set(STRIDES)
    print('tracks',dict(sorted(counts.items())),'keys',dict(sorted(keys.items())),'total',sum(keys.values()),'rejected',rejected)
if __name__=='__main__':main()
