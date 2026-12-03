"""Independent audit of the EPV candidate vectors, EFL block ownership and SDL preview fields."""
import collections, json, math, re, struct as s, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
resources={}
for file in sorted(Path(sys.argv[1]).glob('ddon-*.zip')):
    with zipfile.ZipFile(file) as z:
        for p in z.namelist():
            if p.endswith('.arc'):resources.update(unpack(z.read(p)))
joints=next(b for (p,k),b in resources.items() if k==b'sja\0' and p.endswith('st0100'))
x,z,dx,dz,w,h=s.unpack_from('<4f2I',joints,8);grid=s.unpack_from(f'<{w*h}b',joints,32)
def region(v):
    a=math.floor((v[0]-x)/dx);b=math.floor((v[2]-z)/dz)
    return grid[b*w+a] if 0<=a<w and 0<=b<h else -1
providers=[];blocks=[];lights=[]
pat=re.compile(rb'^(effect[\\/](efl|mod|tex)[\\/]|scr[\\/]sky[\\/])[A-Za-z0-9_./\\-]+$',re.I)
for (path,k),b in sorted(resources.items()):
    u=lambda p:s.unpack_from('<I',b,p)[0]
    if k==b'epv\0':
        p=12;entries=[]
        for i in range(u(8)):
            n=u(p);p+=4
            for j in range(n):
                end=b.index(0,p+4);name=b[p+4:end].decode();p=end+1;v=s.unpack_from('<3f',b,p+32);assert all(map(math.isfinite,v));entries.append(dict(path=name,offset=p+32,position=v));p+=226
        assert p+8==len(b)
        providers.append(dict(path=path,entries=entries,regions=[region(e['position']) for e in entries] if path.endswith('p_ma005_00') else []))
    elif k==b'EFL\0':
        n,m=s.unpack_from('<HH',b,16);offsets={u(48+4*i)>>8 for i in range(4*n)}|{u(48+16*n+4*i) for i in range(m)}
        if u(44):offsets.add(u(44))
        boundaries=sorted(offsets|{len(b)-48});ranges=list(zip(boundaries,boundaries[1:]));paths=[]
        # Match the existing conservative ASCII-run scanner, then identify the containing offset span.
        for match in re.finditer(rb'[\x20-\x7e]+',b[48:]):
            a,e=match.start()+48,match.end()+48
            if e>=len(b) or b[e]!=0 or not 12<=e-a<=260 or not pat.fullmatch(match.group()):continue
            owners=[i for i,(l,r) in enumerate(ranges) if a>=48+l and e<48+r]
            assert len(owners)<=1;paths.append(dict(offset=a,owner=48+ranges[owners[0]][0] if owners else None,path=match.group().decode()))
        blocks.append(dict(path=path,paths=paths))
    elif k==b'SDL\0':
        n=s.unpack_from('<H',b,6)[0];st=u(20);rows=[s.unpack_from('<8I',b,24+32*i) for i in range(n)];names=[b[st+r[2]:].split(b'\0')[0].decode() for r in rows]
        for i,row in enumerate(rows):
            if row[0]&255!=2:continue
            props={names[j]:s.unpack_from('<3f' if r[0]&255==8 else '<f',b,r[-1]) for j,r in enumerate(rows) if r[1]==i and r[0]>>16==1 and r[0]&255 in (8,9)}
            name=names[i];fields={}
            if name in ('InfiniteLight','DayNightInfiniteLight'):
                direction=props.get('mDir',props.get('mLightDir'));color=props.get('mColor',props.get('mLightColor'))
                if direction and color and sum(v*v for v in direction)>1e-8:fields=dict(direction=direction,color=color)
            elif name=='HemiSphereLightExt' and 'mColor' in props and 'mRevColor' in props:fields=dict(top=props['mColor'],bottom=props['mRevColor'])
            elif name=='ColorFogExt' and all(f in props for f in ('mColor','mStart','mEnd')) and 0<=props['mStart'][0]<props['mEnd'][0]:fields=dict(color=props['mColor'],start=props['mStart'][0],end=props['mEnd'][0])
            if fields:lights.append(dict(path=path,index=i,name=name,fields=fields))
assert len(providers)==18 and sum(len(p['entries']) for p in providers)==34
print(json.dumps(dict(providers=providers,blocks=blocks,lights=lights),indent=2))
