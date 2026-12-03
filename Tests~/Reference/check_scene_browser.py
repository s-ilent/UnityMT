"""Independent source-data gate for browser archive selection, not execution of Unity.
Usage: python check_scene_browser.py /directory/containing/the/six/probe/zips
"""
import json, sys, zipfile
from collections import Counter
from pathlib import Path
from ddon_inn_probe import unpack
from check_scene import stage, run
from ddon_sja_probe import parse
from check_props import audit
from ddon_scene_probe import scheduler

root=Path(sys.argv[1])
fixtures={}
for name in ['ddon-research','ddon-stage-probe','ddon-inn-probe','ddon-mysree-probe']:
    with zipfile.ZipFile(root/(name+'.zip')) as z:
        for n in z.namelist():
            if not n.endswith('.arc'):continue
            basename=n.replace('\\','/').rsplit('/',1)[-1]
            if basename in fixtures:assert fixtures[basename]==z.read(n)
            fixtures[basename]=z.read(n)

def resource(data,magic):
    return [(n,b) for (n,m),b in data.items() if m==magic]

def plan(stage_id, region=None):
    main=unpack(fixtures[stage_id+'.arc']); sti,=resource(main,b'sti\0'); d=stage(sti[1]); prefix=stage_id
    paths={prefix+'.arc'}
    def stage_archives(prefix):
        for suffix in ['.arc','_nonfreq.arc','_sbc.arc']:
            n=prefix+suffix
            if n in fixtures:paths.add(n)
    stage_archives(prefix)
    if region is not None:
        sja,=resource(main,b'sja\0'); r=parse(sja[1])['regions'][region]; stage_archives(prefix+f'_{region:02d}'); model=r['model']; refs=[(r['light'],b'SDL\0'),(r['metadata_path'],b'plt\0')]+[(x,b'SBC\xff') for x in r['collisions'] if x]; model_arc=model.split('\\')[-1]+'.arc';paths.add(model_arc)
    else:
        model=d['model']; refs=[(d['filter'],b'SDL\0'),(d['light'],b'SDL\0')]+[(x,b'SBC\xff') for x in d['collisions'] if x]; model_arc=model.split('\\')[-1]+'.arc';paths.add(model_arc)
        paths.update(n for n in fixtures if n.startswith(prefix+'_') and n.endswith('n.arc') and 'm' in n)
    allowed={b'sti\0',b'sja\0',b'SDL\0',b'SBC\xff',b'MOD\0',b'MRL\0',b'TEX\0',b'lot\0',b'plt\0',b'GRS\0'}
    resources={}
    for p in sorted(paths):
        for k,b in unpack(fixtures[p]).items():
            if k[1] not in allowed or k[0].startswith('effect\\'):continue
            assert k not in resources or resources[k]==b,(p,k)
            resources[k]=b
    assert (model,b'SDL\0') in resources
    assert all((n,m) in resources for n,m in refs if n),refs
    tracks=scheduler(resources[model,b'SDL\0']); render=[t['value']['path'] for t in tracks if t['name']=='mpModel' and isinstance(t.get('value'),dict)]
    assert render and all((p,b'MOD\0') in resources for p in render),render
    return {'archives':sorted(paths),'resources':len(resources),'render_models':len(render),'collision_refs':sum(m==b'SBC\xff' for n,m in refs)}

inn=plan('st0322'); outdoor=plan('st0100',5)
trees=audit(root/'ddon-mysree-trees.zip'); counts={int(a['id'][2:]):a for a in trees['archives']}; assert len(counts)==10 and all(a['status']=='static' for a in counts.values())
import struct
r=unpack(fixtures['st0100_05.arc']); _,blob=next((n,b) for (n,m),b in r.items() if m==b'plt\0'); groups=struct.unpack_from('<I',blob,8)[0]; pos=16; placements=Counter()
for _ in range(groups):
    id,n=struct.unpack_from('<II',blob,pos);pos+=8+n*36
    if n:placements[id]+=n
assert pos==len(blob) and set(placements)==set(counts) and sum(placements.values())==1096
print(json.dumps({'inn':inn,'mysree':outdoor,'trees':{'archives':len(counts),'instances':sum(placements.values()),'vertices':sum(a['model']['vertices'] for a in counts.values()),'triangles':sum(a['model']['triangles'] for a in counts.values()),'expanded_triangles':sum(placements[i]*a['model']['triangles'] for i,a in counts.items())}},indent=2))

# Prop integration gate: previously this only checked the architectural scheduler.
# Resolve every indoor LOT placement against the actual OMPP/model archive audit.
prop_status={a['id']:a['status'] for a in audit(root/'ddon-inn-props.zip')['archives']}
layout_counts={}; ids=set(); aggregate=Counter()
for (path,magic),blob in unpack(fixtures['st0322_00m00n.arc']).items():
    if magic!=b'lot\0' or path.rsplit('_',1)[-1].startswith('n'):continue
    count=struct.unpack_from('<I',blob,96)[0]; offset=100; local=Counter()
    for index in range(count):
        ix,kind=struct.unpack_from('<II',blob,offset); assert ix==index
        size,name_offset={40:(100,47),8:(104,51),6:(193,140)}[kind]
        oid=blob[offset+name_offset:offset+name_offset+8].decode('ascii'); ids.add(oid); local[prop_status[oid]]+=1; offset+=size
    assert offset==len(blob);layout_counts[path.rsplit('_',1)[-1]]=dict(local);aggregate.update(local)
assert len(layout_counts)==8 and len(ids)==59 and aggregate=={'static':95,'skeletal':2,'no-model':3}
assert {k:v.get('static',0) for k,v in layout_counts.items()}=={'p00':17,'s02':31,'s03':17,'p21':0,'p20':0,'s12':19,'s04':8,'p200':3}
print('PASS indoor props: 8 layouts, 59 IDs, 100 placements, 95 static',file=sys.stderr)
