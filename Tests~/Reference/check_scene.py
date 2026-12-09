"""Generate independent scene expectations from original ZIP fixtures (no C# execution)."""
import hashlib,json,sys,zipfile,struct,re
import numpy as np
from ddon_scene_probe import collision,scheduler,navigation
from ddon_inn_probe import unpack
from check_props import check_model, check_material

def digest(a,dt):return hashlib.sha256(np.asarray(a,dtype=dt).tobytes()).hexdigest()
def stage(b):
    assert b[:8]==b'sti\0\x09\x01\0\0'
    fields=iter(b[8:].split(b'\0')); model=next(fields);ft=next(fields)
    assert ft in (b'',b'rScheduler');filter=next(fields) if ft else b''
    cols=[next(fields) for _ in range(6)];nt=next(fields)
    assert nt in (b'',b'rNavigationMesh');nav=next(fields) if nt else b''
    ot=next(fields);assert ot in (b'',b'rOccluderEx');occ=next(fields) if ot else b''
    assert next(fields)==b'rStartPos'
    start=b.find(b'rStartPos\0')
    assert start>0
    lights=re.findall(rb'rScheduler\0([^\0]+)\0',b[start:])
    assert len(lights)<=1
    return dict(model=model.decode(),filter=filter.decode(),collisions=[x.decode() for x in cols],navigation=nav.decode(),light=lights[0].decode() if lights else '')

def run(files):
    rows=[]
    for file in files:
        with zipfile.ZipFile(file) as z:
            for n in z.namelist():
                if not n.lower().endswith('.arc'):continue
                for (p,m),b in unpack(z.read(n)).items():
                    r=dict(path=p.replace('\\','/'),archive=n.replace('\\','/').split('/')[-1])
                    if m==b'SBC\xff':
                        v,t,a=collision(b);r.update(kind='sbc',vertices=len(v),triangles=len(t),parts=len(a['parts']),positions=digest(v,'<f4'),indices=digest(t,'<i4'),materials=digest(a['material_indices'],'<i4'),attributes=digest(a['attributes'],'<u4'))
                    elif m==b'SDL\0' and p.split('\\')[-1].startswith('rm000_'):
                        ts=scheduler(b);r.update(kind='sdl',tracks=ts)
                    elif m==b'lot\0':
                        # Independently locate named records, require exact record boundaries and header counts.
                        nrec=struct.unpack_from('<I',b,96)[0]; matches=list(re.finditer(rb'om[0-9]{6}\0',b)); placements=[]; ends=[]; starts=[]; types=[]
                        for match in matches:
                            for typ,no,size in [(40,47,100),(8,51,104),(6,140,193)]:
                                start=match.start()-no
                                if start>=100 and struct.unpack_from('<I',b,start+4)[0]==typ and start+size==match.end()+44:
                                    assert struct.unpack_from('<I',b,match.end())[0]==int(match.group()[2:8]); assert b[start+size-4:start+size]==b'\xff'*4
                                    vals=struct.unpack_from('<9f',b,match.end()+4); placements.append(dict(id=match.group()[:-1].decode(),type=typ,index=struct.unpack_from('<I',b,start)[0],position=vals[:3],rotation=vals[3:6],scale=vals[6:9]));starts.append(start);ends.append(start+size);types.append(typ);break
                        supported=len(placements)==nrec and starts==[100]+ends[:-1] and ends[-1:]==[len(b)] and all(types.count(t)==struct.unpack_from('<I',b,off)[0] for t,off in [(40,20),(8,24),(6,88)])
                        r.update(kind='lot',supported=supported,count=nrec,placements=placements if supported else [])
                    elif m==b'MOD\0' and p.endswith('dv000_00_md00'):
                        model,names=check_model(b);check_material(unpack(z.read(n))[p,b'MRL\0'],names,unpack(z.read(n)));r.update(kind='distant',**model)
                    elif m[:3]==b'sti':r.update(kind='sti',**stage(b))
                    else:continue
                    rows.append(r)
    return rows
if __name__=='__main__':print(json.dumps(run(sys.argv[1:]),indent=2,allow_nan=False))
