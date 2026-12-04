"""Independent source framing survey; no original assets written or distributed."""
import collections, hashlib, math, struct as s, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
root=Path(sys.argv[1]); models={}
for f in sorted(root.glob('ddon-*.zip')):
    with zipfile.ZipFile(f) as z:
        for name in z.namelist():
            if name.endswith('.arc'):
                for (path,magic),b in unpack(z.read(name)).items():
                    if magic==b'MOD\0': models[hashlib.sha256(b).digest()]=b
for f in [root/'unitymt-research-0.4.14.zip',Path(sys.argv[2])]:
    with zipfile.ZipFile(f) as z:
        for name in z.namelist():
            if name.endswith(('.mod','.mtmod')):
                b=z.read(name);models[hashlib.sha256(b).digest()]=b
counts=collections.Counter(); layouts=collections.Counter()
known={0xa7d7d036:20,0x207d6037:24,0xd8297028:24,0xa14e003c:28,0x49b4f029:28,0x5e7f202c:28,0x926fd02e:32,0x9399c033:32}
for b in models.values():
    counts['resources']+=1
    if len(b)<132 or b[:4]!=b'MOD\0':continue
    version,bones,groups,mats=s.unpack_from('<4H',b,4)
    if version!=210:continue
    counts['v210']+=1
    bo,go,no,mo,vo,io,end=s.unpack_from('<7I',b,36)
    if bones and 132<=bo<=go<=len(b) and go-bo==152*bones+256:
        counts['skeletal framed']+=1;counts['bones']+=bones
        assert len(s.unpack_from(f'<{32*bones}I',b,bo+24*bones))==32*bones
    if not(132<=no<=no+128*mats<=mo<=mo+48*groups<=vo<=io<=end<=len(b)):continue
    counts['table framed']+=1;counts['groups']+=groups
    for i in range(groups):
        p=mo+i*48;cnt=s.unpack_from('<H',b,p+2)[0];stride,decl=b[p+10:p+12];first,off,h,ix,ic,base=s.unpack_from('<6I',b,p+12)
        v=off+(first+base)*stride
        if ix*2+ic*2<=end-io:counts['index windows']+=1
        if not(stride and v+cnt*stride<=io-vo):continue
        counts['vertex windows']+=1; layouts[(h,stride)]+=1
        if not bones and known.get(h)==stride:counts['known static groups']+=1
        elif bones and (h,stride) in [(0xa8fab018,20),(0xb0983013,12)]:counts['known rigid word groups']+=1
        else:counts['opaque layout groups']+=1
print('PASS source framing survey:',dict(counts));print('distinct bounded layout/stride pairs:',len(layouts))
assert counts['table framed']>0 and counts['skeletal framed']>0 and counts['known static groups']>0 and counts['known rigid word groups']>0
