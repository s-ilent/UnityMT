"""Independent PC LOT structural audit; strict environmental projection framing."""
import sys, zipfile, struct as s, math, re, collections
from pathlib import Path
from ddon_inn_probe import unpack
root=Path(sys.argv[1]); counts=collections.Counter(); complete=0; total=0
spec={5:(104,51,64),7:(109,56,69),40:(100,47,60),8:(104,51,64),6:(193,140,153),4:(109,56,69),3:(86,8,34),1:(82,29,42)}
accepted=collections.Counter(); baseline=collections.Counter()
slots={40:20,8:24,6:88,4:48,5:64,7:52}
def walk(b):
    global complete,total
    total+=1;o=100; local=collections.Counter()
    for i in range(s.unpack_from('<I',b,96)[0]):
        if o+8>len(b):break
        idx,t=s.unpack_from('<II',b,o)
        if idx!=i or t not in spec:break
        size,n,v=spec[t];r=b[o:o+size]
        if len(r)!=size:break
        if t==3:
            if r[8:30]!=b'cGeneralPointLifeArea\0' or r[70:74]!=b'\xff'*4:break
        else:
            if not re.fullmatch((b'em' if t==1 else b'om')+rb'\d{6}\x00',r[n:n+9]) or r[-4:]!=b'\xff'*4:break
            if t!=1 and (r[n-12]!=3 or s.unpack_from('<I',r,n+9)[0]!=int(r[n+2:n+8])):break
        if not all(map(math.isfinite,s.unpack_from('<9f',r,v))):break
        counts[t]+=1;local[t]+=1;o+=size
    complete+=o==len(b)
    if o==len(b) and sum(local.values())==s.unpack_from("<I",b,96)[0] and set(local)<=set(slots) and all(s.unpack_from("<I",b,j)[0]==sum(local[t] for t in slots if slots[t]==j) for j in range(8,96,4)):
        accepted.update(resources=1,placements=sum(local.values()))
        if not set(local)&{4,5,7}:baseline.update(resources=1,placements=sum(local.values()))
        else:accepted.update(new_variants=sum(local[t] for t in (4,5,7)))
for name in ('ddon-stage-probe.zip','ddon-mysree-probe.zip'):
    with zipfile.ZipFile(root/name) as z:
        for n in z.namelist():
            if 'lot' in n and n.endswith('.arc'):
                for (_,k),b in unpack(z.read(n)).items():
                    if k==b'lot\0':walk(b)
with zipfile.ZipFile(root/'unitymt-research-0.4.14.zip') as z:walk(z.read('lot/st0124_00m00n_e10.lot'))
print(total,complete,dict(sorted(counts.items())))


assert (total,complete)==(261,152)
assert counts=={1:1,3:104,4:65,5:3,6:111,7:15,8:1,40:5509}

print("baseline",baseline,"expanded",accepted)
assert baseline=={'resources':120,'placements':4237}
assert accepted=={'resources':130,'placements':4436,'new_variants':77}
