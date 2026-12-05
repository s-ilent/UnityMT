"""Audit original declaration-backed token types and the skinning input path.
Usage: python -B check_shader_token_declarations.py DDOShaderPackage.mfx
No shader execution, inferred operator types or MOD projection.
"""
from pathlib import Path
exec(Path(__file__).with_name('check_shader_skinning.py').read_text().split('counts=c.Counter();calls=')[0])

def dtype(z):
    cls=u(z+4)>>19&7; v=u(z+8)
    if 2<=cls<=4:
        dt,col,row,count=v&15,v>>4&15,v>>8&15,v>>20
        if 1<=dt<=8 and 1<=col<=4 and 1<=row<=4 and count>0:return cls,dt,col,row,count,0
    elif cls==5:
        slot=v&4095
        if 0<slot<len(records) and records[slot][2]==8:return cls,0,0,0,0,slot
    return None

def target(p,w):
    k=w&15
    if k==1:
        slot=w>>4&65535; i=w>>20
        if not slot:return 'local',u(p+36)+28*i
        r=records[slot];a=r[0]
        if r[2]==0 and i<u(a+24)>>16:return 'buffer',u(a+32)+28*i
    if k==11:
        slot=w>>16;i=w>>4&4095;a,_,typ,_=records[slot]
        if typ==8 and i<(u(a+24)>>10&4095):return 'structure',u(a+28)+28*i
    if k==5:return 'return',records[w>>16][0]+56
    return None

counts=c.Counter();ref=c.Counter();shapes=c.Counter();cases={};negative=0
for p,q,k,n in records[1:]:
    if k!=2:continue
    _,_,tree,tokens=parse(p,q)
    for z,w in tokens:
        t=target(p,w)
        if t:
            category,a=t;ref[category]+=1
            if (ty:=dtype(a)) is not None:counts[category]+=1;shapes[ty[0]]+=1
            if category=='buffer':
                bad=(w&0xfffff)|(4095<<20);assert target(p,bad) is None;negative+=1
            if category=='structure':
                bad=(w&0xffff000f)|(4095<<4);assert target(p,bad) is None;negative+=1
        if w&15==1 and (slot:=w>>4&65535):
            r=records[slot]
            assert (r[2]==0 and t and t[0]=='buffer') or (r[2] in (1,3,10) and w>>20==0)
    if n in ('FWorldMatrix','VS_MaterialNull','FWorldCoordinate','FJointMatrix','FJointMatrixPF','FJointMatrixFromCBuf','FJointMatrixPFFromCBuf','FJointMatrixExFromCBuf'):
        cases[n]=[expression(p,[u(z+4+4*j) for j in range(u(z)>>4)]) for z,(_,_,typ,_) in tree.items() if typ==3]

# All three intermediate input structures already hold float[8] arrays.
for struct_name in ('SKINNING_INPUT','MATERIAL_INPUT','WORLD_COORDINATE_INPUT'):
    a,_,k,_=next(r for r in records[1:] if r[3]==struct_name)
    members={name_at(u(z)):z for z in range(u(a+28),u(a+28)+28*(u(a+24)>>10&4095),28)}
    for name in ('weights','joints'):assert dtype(members[name])==(2,1,1,1,8,0)

def member(var,name):return ('member',('local',var),name)
def copy(dst,src,name):return ((2,61,member(dst,name),member(src,name)),)
assert all(copy('in_skin','param',m) in cases['FWorldMatrix'] for m in ('weights','joints'))
assert cases['FWorldMatrix'][-1]==(('call','FSkinning',('local','in_skin')),)
assert all(copy('W','I',m) in cases['VS_MaterialNull'] for m in ('weights','joints','position'))
assert (('call','FWorldMatrix',('local','param')),) in cases['FWorldCoordinate']
for n,buffer in [('FJointMatrixFromCBuf','CBJointMatrix'),('FJointMatrixPFFromCBuf','CBJointMatrixPF'),('FJointMatrixExFromCBuf','CBJointMatrixEx')]:
    slot=next(i for i,r in enumerate(records) if r and r[3]==buffer)
    assert cases[n]==[((2,91,('package',slot,0),('local','index')),)]
for n,texture in [('FJointMatrix','tMatrixMap'),('FJointMatrixPF','tMatrixPFMap')]:
    slot=next(i for i,r in enumerate(records) if r and r[3]==texture)
    sampler=next(i for i,r in enumerate(records) if r and r[3]=='SSPoint')
    skin=next(i for i,r in enumerate(records) if r and r[3]=='CBSkinning')
    swizzle=(3,4608,('package',skin,1))
    expected=[((10,4627,(2,43,(2,42,('local','index'),('package',skin,0)),swizzle),swizzle),)]
    for i in range(3):
        expected.append(((2,61,(2,91,('local','mat'),('constant',4,i)),(6,101,('package',slot,0),('package',sampler,0),('local','uv'),('constant',4,0),(10,4675,('constant',4,i),('constant',4,0)))),))
    assert cases[n]==expected+[(('local','mat'),)],n
assert ref=={'local':24047,'buffer':3145,'structure':5453,'return':2294}
assert counts=={'local':23799,'buffer':3145,'structure':5453,'return':2294}
assert shapes=={3:18092,4:1008,2:7654,5:7937} and negative==8598
print('Declaration references',dict(ref),'resolved type shapes',dict(counts),'classes',dict(shapes),'invalid member indices',negative)
print('PASS original material-to-skinning input and five joint-matrix lookup functions')
