"""Independent audit of PC MFX AST framing, indices and corruption isolation.
Usage: python -B check_shader_ast.py DDOShaderPackage.mfx
No shader generation/evaluation. Original game data is not embedded.
"""
import collections as c, struct as s, sys
from pathlib import Path
b=bytearray(Path(sys.argv[1]).read_bytes())
u=lambda p:s.unpack_from('<I',b,p)[0]
assert b[:4]==b'MFX\0' and u(4)==0x00214035
st=u(16); ends=list(s.unpack_from(f'<{u(12)-1}I',b,24))+[st]
records=[None]+[(p,q,u(p+8)&255,b[st+u(p):].split(b'\0',1)[0].decode()) for p,q in zip(ends,ends[1:])]

def parse(p,q):
    a,d=u(p+24),u(p+28);args=a&255;lc=a>>8&4095;ic=a>>20;oc=d&1023;dc=d>>10&511
    l,im,root,obj,dep=s.unpack_from('<5I',b,p+36)
    assert p+84<=l<=im<=obj<=dep<=root<=q-4 and all(x%4==0 for x in (l,im,root,obj,dep))
    assert args<=lc and l+28*lc<=im and im+4*ic==obj and (obj+2*oc+3)&~3==dep and (dep+2*dc+3)&~3==root
    objects=s.unpack_from(f'<{oc}H',b,obj);deps=s.unpack_from(f'<{dc}H',b,dep)
    assert all(0<x<len(records) for x in objects+deps)
    pending=[(root,None,None)];seen={};spans=[];tokens=[];stats=c.Counter();kinds=c.Counter();links=0
    while pending:
        z,parent,slot=pending.pop();assert root<=z<=q-4 and z%4==0 and z not in seen
        w=u(z);k=w&15;kind_count=0;size=4
        if k==1:kind_count=w>>16
        elif k in (2,11):kind_count=1
        elif k==4:kind_count=3
        elif k in (5,7,8):kind_count=2
        elif k==6:kind_count=2+(w>>16&255)+(w>>24)
        elif k==3:size+=4*(w>>4)
        elif k==9:size=8
        else:assert k in (10,12,13)
        size+=4*kind_count;assert z+size<=q
        if k==2:assert w>>4&16383<lc
        if k==3:
            for pos in range(z+4,z+size,4):
                x=u(pos);t=x&15;assert 1<=t<=14;tokens.append((pos,x));kinds[t]+=1
                if t==1:
                    slot_=x>>4&65535;idx=x>>20;assert slot_<len(records) and (slot_!=0 or idx<lc)
                    stats['local references' if slot_==0 else 'package variable references']+=1
                elif t==11:assert 0<x>>16<len(records);stats['structure references']+=1
                elif t==4:
                    ct,dt,col,row=(x>>i&15 for i in (4,8,12,16));off=x>>20
                    if 2<=ct<=4 and dt in (1,4) and 1<=col<=4 and 1<=row<=4:assert off+col*row<=ic
                elif t==5:assert 0<x>>16<len(records) and records[x>>16][2]==2
                elif t==9:assert 0<(x>>8&65535)<len(records) and records[x>>8&65535][2]==8
        children=tuple(u(z+4+4*i) for i in range(kind_count));seen[z]=(parent,slot,k,children);spans.append((z,z+size));stats['statements']+=1
        for i,child in reversed(list(enumerate(children))):
            if child:pending.append((child,z,i));links+=1
    spans.sort();assert spans[0][0]==root and spans[-1][1]==q and all(a[1]==z[0] for a,z in zip(spans,spans[1:])) and seen[root][2]==1
    assert all(seen[child][:2]==(z,i) for z,(_,_,_,children) in seen.items() for i,child in enumerate(children) if child)
    stats.update({'functions':1,'body bytes':q-root,'arguments':args,'locals':lc,'immediates':ic,'object indices':oc,'dependencies':dc,'tokens':len(tokens),'statement edges':links})
    return stats,kinds,seen,tokens

def reject(p,q,pos,value,width=4):
    old=bytes(b[pos:pos+width]);b[pos:pos+width]=value.to_bytes(width,'little')
    try:
        try:parse(p,q)
        except (AssertionError,s.error,IndexError):return 1
        raise AssertionError(('accepted corruption',hex(pos),value))
    finally:b[pos:pos+width]=old

counts=c.Counter();kinds=c.Counter();negative=c.Counter();examples={};fields=c.Counter();token_negative=c.Counter();matrix=[]
for p,q,typ,name in records[1:]:
    if typ!=2:continue
    stats,tk,tree,tokens=parse(p,q);counts.update(stats);kinds.update(tk)
    root=u(p+44);negative['root kind']+=reject(p,q,root,(u(root)&~15)|15)
    negative['directory']+=reject(p,q,p+44,q)
    negative['immediate boundary']+=reject(p,q,p+40,u(p+40)+4)
    edges=[z+4+i*4 for z,(_,_,_,children) in tree.items() for i,child in enumerate(children) if child]
    if edges:
        negative['out of bounds']+=reject(p,q,edges[0],q)
        negative['cycle']+=reject(p,q,edges[0],root)
        negative['misalignment']+=reject(p,q,edges[0],u(edges[0])+1)
    if tokens:
        z,x=tokens[0];negative['token kind']+=reject(p,q,z,x&~15)
    local=next((z for z,x in tokens if x&15==1 and x>>4&65535==0),None)
    if local is not None:negative['local index']+=reject(p,q,local,1|(4095<<20))
    if stats['object indices']:negative['record index']+=reject(p,q,u(p+48),0,2)
    # Independently inspect the newly exposed fields and target classes.
    spans=[];first={}
    for pos,x in tokens:
        kind=x&15;first.setdefault(kind,(pos,x))
        if kind==3:
            n,*components,col,row=(x>>i&15 for i in range(4,32,4))
            assert 1<=n<=4 and 1<=col<=4 and 1<=row<=4
            fields['subscripts']+=1
        elif kind==4:
            ct,dt,col,row=(x>>i&15 for i in (4,8,12,16));off=x>>20
            assert (ct,dt,col,row) in ((2,1,1,1),(2,4,1,1),(4,1,4,4))
            spans.extend(range(off,off+col*row));fields['immediate tokens']+=1;fields['immediate words']+=col*row
            if col*row>1:matrix.append((name,x,off,col*row))
        elif kind==5:fields['function calls']+=1
        elif kind==6:fields['method codes']+=1
        elif kind==7:fields['intrinsic codes']+=1
        elif kind==8:fields['casts']+=1
        elif kind==9:fields['struct casts']+=1
        elif kind==10:fields['constructors']+=1
    assert sorted(spans)==list(range(stats['immediates']))
    for kind,(pos,x) in first.items():
        if kind==4:token_negative['immediate bounds']+=reject(p,q,pos,(x&0xfffff)|(4095<<20))
        elif kind==5:token_negative['function bounds']+=reject(p,q,pos,x&0xffff);token_negative['function kind']+=reject(p,q,pos,(x&0xffff)|(1<<16))
        elif kind==9:token_negative['struct bounds']+=reject(p,q,pos,x&0xff0000ff);token_negative['struct kind']+=reject(p,q,pos,(x&0xff0000ff)|(1<<8))
    if name=='FTransparencyAlpha':examples[name]=(tuple(x for _,x in tokens),tuple(records[x][3] for x in s.unpack_from('<2H',b,u(p+48))))
assert counts=={'functions':1815,'body bytes':488884,'arguments':3735,'locals':8931,'immediates':9195,'object indices':6027,'dependencies':2391,'tokens':77759,'statement edges':20889,'statements':22704,'local references':24047,'package variable references':6273,'structure references':5453},counts
assert examples['FTransparencyAlpha']==((1,0x008400fb,0x001020e1,0x002a0002),('MATERIAL_CONTEXT','CBMaterial'))
print('PASS MFX AST framing and references:',dict(counts));print('Token kinds:',dict(kinds));print('Rejected mutations:',sum(negative.values()),dict(negative))

assert fields=={'subscripts':7720,'immediate tokens':9180,'immediate words':9195,'function calls':2294,'method codes':1585,'intrinsic codes':2960,'casts':92,'struct casts':206,'constructors':2153},fields
assert matrix==[('easeIn',0x344144,3,16)],matrix
print('PASS MFX packed token fields:',dict(fields));print('Additional rejected token mutations:',sum(token_negative.values()),dict(token_negative))
