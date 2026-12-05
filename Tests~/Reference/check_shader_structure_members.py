"""Independent PC MFX structure/member/annotation and call-code audit.
Usage: python -B check_shader_structure_members.py DDOShaderPackage.mfx
The original packed words are authoritative; call names derive from PS4 DWARF
FUNCTION_TYPE (0x26d93d86), not inferred HLSL semantics.
"""
# Reuse the independently audited AST envelope/traversal, without its mutation run.
from pathlib import Path
exec(Path(__file__).with_name('check_shader_ast.py').read_text().split('counts=c.Counter();')[0])

def name_at(off):
    assert 0<off<len(b)-st
    z=b.index(0,st+off);assert z>st+off
    return bytes(b[st+off:z]).decode('utf-8')

def structure(p,q):
    h=u(p+24);n=h>>10&4095;start=u(p+28);tail=start+28*n
    assert n>0 and start==p+32 and tail<=q
    occupied=set(range(start,tail,4));members=[]
    def reserve(start,end):
        assert tail<=start<=end<=q and start%4==0
        words=set(range(start,end,4));assert not occupied&words;occupied.update(words)
    for a in range(start,tail,28):
        nm=name_at(u(a));ct=u(a+4)>>19&7;v=u(a+8);semantic=name_at(u(a+12)) if u(a+12) else None
        assert u(a+24)==0
        if ct==5:assert 0<(v&4095)<len(records) and records[v&4095][2]==8
        nann=u(a+16)>>24;ap=u(a+20);annotations=[]
        if nann:
            reserve(ap,ap+28*nann)
            for z in range(ap,ap+28*nann,28):
                aname=name_at(u(z));typ=u(z+8);dt=typ&15;ip=u(z+24)
                assert u(z+4)>>19&7==2 and typ>>4&15==1 and typ>>8&15==1 and typ>>20==1 and dt in (3,4,7)
                assert u(z+20)==0 and u(z+16)>>24==0
                reserve(ip,ip+4);value=u(ip)
                annotations.append((aname,name_at(value) if dt==7 else value))
        else:assert ap==0
        members.append((nm,ct,v,semantic,annotations))
    assert occupied==set(range(start,q,4))
    return members

def reject(p,q,pos,value):
    old=u(pos);s.pack_into('<I',b,pos,value)
    try:
        try:structure(p,q)
        except (AssertionError,ValueError,IndexError,s.error):return 1
        raise AssertionError(('accepted malformed structure',p,pos,value))
    finally:s.pack_into('<I',b,pos,old)

schemas={};counts=c.Counter();formats=c.Counter();annotations=c.Counter();calls=c.Counter();cases={};negative=0
for slot,(p,q,k,n) in enumerate(records[1:],1):
    if k!=8:continue
    ms=structure(p,q);schemas[slot]=ms;counts['structures']+=1;counts['members']+=len(ms)
    counts['nested']+=sum(ct==5 for _,ct,_,_,_ in ms)
    counts['semantic names']+=sum(semantic is not None for _,_,_,semantic,_ in ms)
    for _,_,_,_,anns in ms:
        for name,val in anns:
            annotations[name]+=1
            if name=='Format':formats[val]+=1
    negative+=reject(p,q,p+28,p+28)
    negative+=reject(p,q,p+24,u(p+24)&~(4095<<10))
    first=next((p+32+28*i for i,m in enumerate(ms) if m[4]),None)
    if first is not None:
        negative+=reject(p,q,first+20,p+32)
        negative+=reject(p,q,u(first+20)+24,q)
for p,q,k,n in records[1:]:
    if k!=2:continue
    _,_,tree,tokens=parse(p,q)
    for z,w in tokens:
        t=w&15;code=w>>16
        if t in (6,7):
            assert 0<=code<=109;calls[t,code]+=1
        if t==11:
            members=schemas[code];idx=w>>4&4095;assert idx<len(members);counts['member references']+=1
            if n=='FTransparencyAlpha':assert members[idx][0]=='transparency'
    if n in ('max4','FSystemCopy','FDistanceFogExp','GS_GSDOFFilter','FWindSinCosCurve'):
        cases[n]=[(w&15,w>>16,w>>4&4095) for z,w in tokens if w&15 in (6,7)]
assert counts=={'structures':247,'members':1485,'nested':13,'semantic names':1364,'member references':5453},counts
assert annotations=={'Format':794,'Offset':794,'Start':27,'Instance':3},annotations
assert formats=={'F16':298,'F32':129,'S8N':105,'U8N':63,'S16N':58,'S16':30,'U16':22,'COLOR4N':17,'SCMP3N':17,'U8':17,'S8':17,'U8NL':10,'f32':7,'f16':4},formats
assert sum(v for (t,_),v in calls.items() if t==6)==1585 and sum(v for (t,_),v in calls.items() if t==7)==2960
assert len([1 for t,_ in calls if t==6])==7 and len([1 for t,_ in calls if t==7])==41
assert cases=={'max4':[(7,45,2),(7,45,2)],'FSystemCopy':[(6,96,2)],'FWindSinCosCurve':[(7,60,3)],'FDistanceFogExp':[(7,25,1)],'GS_GSDOFFilter':[(6,108,1),(6,108,1),(6,108,1),(6,109,0)]},cases
print('PASS MFX structures and member references:',dict(counts));print('Annotations:',dict(annotations),'Formats:',dict(formats));print('Call codes:',sum(calls.values()),'distinct',len(calls));print('Rejected malformed structures:',negative)
