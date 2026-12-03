"""Reference checks for MOD skeletons and selected-region LOT projection. No game data shipped."""
import collections, json, math, re, struct as s, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
root=Path(sys.argv[1]); models={}; joints=None; layouts={}
for file in sorted(root.glob('ddon-*.zip')):
    with zipfile.ZipFile(file) as z:
        for member in z.namelist():
            if not member.endswith('.arc'):continue
            for (p,k),b in unpack(z.read(member)).items():
                if k==b'MOD\0' and s.unpack_from('<H',b,6)[0]:models[p]=b
                if k==b'sja\0' and p.endswith('st0100'):joints=b
                if file.name=='ddon-mysree-probe.zip' and '/lot/' in member and k==b'lot\0':layouts[p]=b
with zipfile.ZipFile(root/'unitymt-research-0.4.14.zip') as z:
    for p in z.namelist():
        if p.endswith('.mod'):
            b=z.read(p)
            if s.unpack_from('<H',b,6)[0]:models[p]=b
assert joints is not None
rows=[]
for path,b in sorted(models.items()):
    version,count,groups,mats=s.unpack_from('<4H',b,4);start,end,no,mo,vo,io,stop=s.unpack_from('<7I',b,36)
    assert version==210 and end-start==152*count+256 and 132<=start<end<=len(b)
    desc=[list(b[start+24*i:start+24*i+4]) for i in range(count)]
    lookup=b[end-256:end]; assert len(set(x[0] for x in desc))==count
    for i,(ident,parent,_,_) in enumerate(desc):
        assert lookup[ident]==i
        seen=set();j=i
        while j!=255:
            assert 0<=j<count and j not in seen;seen.add(j);j=desc[j][1]
    assert all(v==255 or (v<count and desc[v][0]==i) for i,v in enumerate(lookup))
    matrices=s.unpack_from(f'<{count*32}f',b,start+count*24)
    assert all(map(math.isfinite,matrices))
    assert all(matrices[i+3]==matrices[i+7]==matrices[i+11]==0 and matrices[i+15]==1 for i in range(0,len(matrices),16))
    assert mo+48*groups<=vo<=io<=stop<=len(b)
    rows.append(dict(path=path,bones=count,groups=groups,materials=mats,ids=[x[0] for x in desc],parents=[x[1] for x in desc],matrix_count=2*count))
x,z,dx,dz,w,h=s.unpack_from('<4f2I',joints,8);grid=s.unpack_from(f'<{w*h}b',joints,32)
def region(px,pz):
    a=math.floor((px-x)/dx);b=math.floor((pz-z)/dz)
    return grid[b*w+a] if 0<=a<w and 0<=b<h else -1
results=[];selected_ids=set()
for path,b in sorted(layouts.items()):
    assert s.unpack_from('<I',b,4)[0]==138
    count=s.unpack_from('<I',b,96)[0];pos=100;decoded=[];types=collections.Counter()
    for i in range(count):
        if pos+8>len(b):break
        idx,t=s.unpack_from('<II',b,pos)
        if t not in (40,8,6):break
        size,no={40:(100,47),8:(104,51),6:(193,140)}[t]
        if pos+size>len(b):break
        ident=b[pos+no:pos+no+8]
        if idx!=i or not re.fullmatch(rb'om[0-9]{6}',ident) or b[pos+no-12]!=3 or b[pos+no+8]!=0 or s.unpack_from('<I',b,pos+size-4)[0]!=0xffffffff or s.unpack_from('<I',b,pos+no+9)[0]!=int(ident[2:]):break
        transform=s.unpack_from('<9f',b,pos+no+13);assert all(map(math.isfinite,transform))
        decoded.append((ident.decode(),region(transform[0],transform[2])));types[t]+=1;pos+=size
    supported=len(decoded)==count and pos==len(b) and all(s.unpack_from('<I',b,i)[0]==types.get({20:40,24:8,88:6}.get(i,-1),0) for i in range(8,96,4))
    selected=[ident for ident,r in decoded if r==5] if supported else []
    selected_ids.update(selected)
    results.append(dict(path=path,supported=supported,prefix=len(decoded),prefix_end=pos,selected=len(selected),global_layout='00m00n' in path))
assert sum(r['selected'] for r in results)==115
assert len(selected_ids)==20
print(json.dumps(dict(skeletons=rows,layouts=results,selected_ids=sorted(selected_ids)),indent=2))
