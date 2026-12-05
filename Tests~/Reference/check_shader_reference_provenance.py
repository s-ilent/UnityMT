"""Cross-check original object/dependency slots and direct calls; no substitution evaluation."""
from pathlib import Path
exec(Path(__file__).with_name('check_shader_ast.py').read_text().split('counts=c.Counter();')[0])
counts=c.Counter();extra=[];flags=c.Counter()
for p,q,k,n in records[1:]:
    if k!=2:continue
    _,_,tree,tokens=parse(p,q);d=u(p+28)
    objects=s.unpack_from(f'<{d&1023}H',b,u(p+48));deps=s.unpack_from(f'<{d>>10&511}H',b,u(p+52))
    direct=[w>>16 for _,w in tokens if w&15==5];calls=set(direct)
    assert len(objects)==len(set(objects)) and len(deps)==len(set(deps))
    assert calls|set(deps)<=set(objects)
    counts.update({'functions':1,'object links':len(objects),'dependency links':len(deps),'call sites':len(direct),'unique direct pairs':len(calls),'direct pairs absent from dependencies':len(calls-set(deps)),'texture dependencies':sum(records[x][2]==1 for x in deps)})
    for x in calls:flags[(x in deps,bool(u(records[x][0]+8)&0x40000))]+=1
    for x in set(deps)-calls:
        if records[x][2]==2:extra.append((n,records[x][3]))
assert counts=={'functions':1815,'object links':6027,'dependency links':2391,'call sites':2294,'unique direct pairs':1839,'direct pairs absent from dependencies':278,'texture dependencies':826},counts
assert flags=={(True,False):1391,(False,True):278,(True,True):170},flags
assert sorted(extra)==sorted([('HS_MaterialPN','HS_PNTrianglesConstant'),('HS_MaterialPH','HS_PHTrianglesConstant'),('HS_MaterialDM','HS_DMTrianglesConstant'),('HS_PrimitiveTessellate','PrimitiveConstHS')])
print('PASS distinct reference provenance',dict(counts),'header flag correlations',dict(flags),'non-call function dependencies',extra)
