"""Independent offset and value checks for DDON effect/weather resources and SDL metadata."""
import collections, hashlib, json, math, struct, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack

def decode(path,k,b):
    u=lambda p:struct.unpack_from('<I',b,p)[0]
    if k==b'EFL\0':
        assert u(4)==0x20120306 and u(8)==len(b)-48
        n,m=struct.unpack_from('<HH',b,16);end=16*n+4*m
        rows=[struct.unpack_from('<4I',b,48+i*16) for i in range(n)]
        secondary=[u(48+16*n+4*i) for i in range(m)]
        pointers={x>>8 for row in rows for x in row}|set(secondary)
        assert n>0 and all(end<=x<len(b)-48 and x%16==0 for x in pointers)
        assert secondary==sorted(set(secondary))
        tail=u(44);assert not tail or tail>max(pointers) and tail<len(b)-48 and tail%16==0
        return dict(effect_entries=n,parameter_references=n*4,secondary_references=m,parameter_blocks=len(pointers),trailing_spans=int(bool(tail)))
    if k==b'epv\0':
        assert u(4)==22;groups=u(8);p=12;counts=[];paths=[]
        for i in range(groups):
            n=u(p);p+=4;counts.append(n)
            for j in range(n):
                p+=4;e=b.index(0,p);s=b[p:e].decode();assert s.startswith('effect\\efl\\');paths.append(s.replace('\\','/'));p=e+1+226
                assert p<=len(b)
        assert len(b)-p==8
        return dict(effect_groups=groups,provider_entries=sum(counts),provider_group_counts=counts,provider_paths=paths)
    if k==b'wep\0':
        assert u(4)==3;p=12;times=[]
        for i in range(6):
            n=u(p);p+=4;ts=[]
            for j in range(n):
                v=struct.unpack_from('<II4fI3f',b,p);ts.append(v[0]);assert v[0]<86400000 and all(math.isfinite(x) for x in v[2:6]+v[7:]);p+=40
            assert ts==sorted(set(ts));times.append(ts)
        assert p==len(b)
        return dict(weather_curves=6,weather_keys=sum(map(len,times)),weather_times=times)
    if k==b'WSI_':
        assert u(4)==7;end=b.index(0,12);assert b[12:end]==b'rTexture';p=b.index(0,end+1)+1;assert len(b)-p==45
        vals=struct.unpack_from('<11f',b,p+1);assert all(map(math.isfinite,vals))
        return dict(sky_values=len(vals),sky_path=b[end+1:p-1].decode().replace('\\','/'))
    if k==b'SDL\0':
        n=struct.unpack_from('<H',b,6)[0];strings=u(20);rows=[struct.unpack_from('<8I',b,24+32*i) for i in range(n)]
        offsets=sorted({p for row in rows for p in row[6:] if p}|{strings});spans=dict(zip(offsets,[b-a for a,b in zip(offsets,offsets[1:])]))
        names=[b[strings+row[2]:].split(b'\0')[0].decode() for row in rows];streams=0;refs=[];curves=commands=objects=0
        for i,(flags,parent,name,h,x,y,ko,vo) in enumerate(rows):
            kind=flags&255;count=flags>>16
            if not ko and not vo:continue
            assert ko>=24+32*n and vo>=24+32*n and ko in spans and vo in spans;streams+=1
            if kind==12 and count==1 and spans[vo]==4:
                objects+=1;target=u(vo)
                if names[i]=='mpTargetLight':assert 0<target<n and rows[target][0]&255==2;refs.append(target)
            if kind==16 and count==1 and spans[vo]==64:
                assert all(map(math.isfinite,struct.unpack_from('<16f',b,vo)));curves+=1
            if kind==15 and count==1 and spans[vo]==4:commands+=1
        return dict(scheduler_tracks=n,scheduler_streams=streams,scheduler_references=objects,scheduler_light_targets=refs,scheduler_curves=curves,scheduler_commands=commands)
    return None

def main(root):
    resources={}
    for f in sorted(root.glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for n in z.namelist():
                if n.endswith('.arc'):resources.update(unpack(z.read(n)))
    result=[]
    for (p,k),b in sorted(resources.items()):
        row=decode(p,k,b)
        if row is not None:result.append(dict(path=p.replace('\\','/'),magic=k.rstrip(b'\0').decode(),sha256=hashlib.sha256(b).hexdigest(),**row))
    print(json.dumps(result,indent=2,sort_keys=True))
if __name__=='__main__':main(Path(sys.argv[1]))
