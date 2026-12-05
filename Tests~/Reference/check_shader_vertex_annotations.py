"""Correlate original input structures and input layouts without changing projection.
Usage: python -B check_shader_vertex_annotations.py DDOShaderPackage.mfx
"""
from pathlib import Path
# Reuse independently checked structure parser; stop before its corpus loop.
exec(Path(__file__).with_name('check_shader_structure_members.py').read_text().split('schemas={};')[0])

def key(n):return n.replace('_','').casefold()
structures={};layouts=[]
for slot,(p,q,k,n) in enumerate(records[1:],1):
    if k==8:structures.setdefault(key(n),[]).append((slot,n,structure(p,q)))
    elif k==137:
        count=u(p+24)&65535;stride=u(p+24)>>16
        assert p+32+8*count==q
        layouts.append((n,stride,[(name_at(u(a)),u(a+4)>>22&511,u(a+4)>>31,u(a+4)&0x3fffff) for a in range(p+32,q,8)]))

def bind(layout, candidates):
    if len(candidates)!=1:return None
    _,_,members=candidates[0]
    if len(layout)!=len(members):return None
    out=[]
    for (name,offset,alternate,fmt),(member,ct,ty,sem,ann) in zip(layout,members):
        byname={}
        for a,v in ann:
            assert a not in byname
            byname[a]=v
        if not isinstance(byname.get('Format'),str) or byname.get('Offset')!=offset or bool(byname.get('Instance',0))!=bool(alternate):return None
        out.append((name,member,byname['Format'],offset,byname.get('Start',-1),ty))
    return out

matched={};negative=0;unmatched=[];formats=c.Counter()
for n,stride,els in layouts:
    candidates=structures.get(key(n),[]);binding=bind(els,candidates)
    if binding is None:unmatched.append(n);continue
    matched[n]=binding;formats.update(r[2] for r in binding)
    # Independently reject offset, alternate-stream, count and ambiguous-name mutations.
    for j in (0,len(els)-1):
        nm,off,alt,fmt=els[j]
        for bad in [(nm,off+1,alt,fmt),(nm,off,1-alt,fmt)]:
            changed=els.copy();changed[j]=bad;assert bind(changed,candidates) is None;negative+=1
    assert bind(els[:-1],candidates) is None;negative+=1
    assert bind(els,candidates+candidates) is None;negative+=1
assert len(matched)==109 and sum(map(len,matched.values()))==762
assert len(unmatched)==9
assert matched['IASkinTB1wt'][0][:4]==('Position','qposition','S16N',0)
assert matched['IASkinTB1wt'][1][:4]==('Joint','joints','S16',6)
assert [(x[2],x[3],x[4]) for x in matched['IASkinTB8wt'] if x[0]=='Weight']==[('S16N',6,0),('U8N',12,1),('F16',28,5)]
assert [(x[2],x[3]) for x in matched['IASkinTBN2wt'] if x[0]=='Joint']==[('F16',20)]
assert [(x[2],x[3]) for x in matched['IANonSkinBCA'] if x[0] in ('UV_Primary','UV_Extend')]==[('F16',16),('F16',20)]
print('PASS',len(matched),'layout correspondences,',sum(map(len,matched.values())),'original members;',negative,'rejected correspondence mutations')
print('Unmatched layouts:',', '.join(unmatched));print('Format counts:',dict(formats))
