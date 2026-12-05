"""Audit declared function types and original skinning AST arithmetic.
Usage: python -B check_shader_skinning.py DDOShaderPackage.mfx
No shader execution, MOD vertex decoding or inferred layout-to-function binding.
"""
from pathlib import Path
exec(Path(__file__).with_name('check_shader_ast.py').read_text().split('counts=c.Counter();')[0])
# Reuse the independent reverse-postfix graph builder, without running its CLI.
exec('UNARY ='+Path(__file__).with_name('check_shader_operands.py').read_text().split('UNARY =',1)[1].split('counts =',1)[0])

def name_at(offset):
    assert 0<offset<len(b)-st
    return bytes(b[st+offset:]).split(b'\0',1)[0].decode()

def declared(z):
    w,v=u(z+4),u(z+8);ct=w>>19&7
    if ct in (2,3,4):
        dt,col,row,count=v&15,v>>4&15,v>>8&15,v>>20
        assert 1<=dt<=8 and 1<=col<=4 and 1<=row<=4 and count>0
        return ct,dt,col,row,count
    if ct==5:
        slot=v&4095;assert 0<slot<len(records) and records[slot][2]==8
        return ct,slot
    assert ct==6
    return ct,v

def expression(p, words):
    roots,edges=graph(words);values=[]
    for i,w in enumerate(words):
        t=w&15;a=w>>4&4095;code=w>>16;args=tuple(values[j] for j in edges[i])
        if t==1:
            slot=w>>4&65535;idx=w>>20
            v=('local',name_at(u(u(p+36)+28*idx))) if not slot else ('package',slot,idx)
        elif t==4:
            assert (w>>12&15)*(w>>16&15)==1
            v=('constant',w>>8&15,u(u(p+40)+4*(w>>20)))
        elif t==11:
            v=('member',args[0],name_at(u(u(records[code][0]+28)+28*a)))
        elif t==5:v=('call',records[code][3],*args)
        else:v=(t,code,*args)
        values.append(v)
    return tuple(values[i] for i in roots)

def index(member,i):return (2,91,('member',('local','I'),member),('constant',4,i))
def weight(i):return index('weights',i)
def sum_weights(ids):
    result=weight(ids[0])
    for i in ids[1:]:result=(2,43,result,weight(i))
    return result

counts=c.Counter();calls=c.Counter();cases={}
for p,q,k,n in records[1:]:
    if k!=2:continue
    for z in [p+56]+[u(p+36)+28*i for i in range(u(p+24)>>8&4095)]:counts[declared(z)[0]]+=1
    _,_,tree,tokens=parse(p,q)
    for z,w in tokens:
        if w&15==5:calls[(w>>4&4095)-(u(records[w>>16][0]+24)&255)]+=1
    if not n.startswith('FSkinning'):continue
    if n in ('FSkinning','FSkinningNone','FSkinningPF','FSkinningPFNone'):continue
    pf=n.startswith('FSkinningPF');family=n.removeprefix('FSkinningPF' if pf else 'FSkinning');num=int(family[0]);branch=family.endswith('Branch')
    assert declared(p+56)==(4,1,4,3,1)
    exprs=[expression(p,[u(z+4+4*i) for i in range(u(z)>>4)]) for z,(_,_,typ,_) in tree.items() if typ==3]
    joint='FJointMatrixPF' if pf else 'FJointMatrix';implicit=0 if pf and branch else num-1
    if num==1:
        assert (('call',joint,index('joints',0)),) in exprs
    else:
        expected=[]
        for i in range(num):
            w=(2,45,('constant',1,0x3f800000),sum_weights([j for j in range(num) if j!=implicit])) if i==implicit else weight(i)
            expected.append(((2,61 if i==0 else 131,('local','mat'),(2,42,('call',joint,index('joints',i)),w)),))
        actual=[e for e in exprs if len(e)==1 and e[0][:2] in ((2,61),(2,131))]
        assert actual==expected,(n,actual,expected)
    assert exprs[-1]==(('local','mat'),)
    cases[n]=(num,implicit)
assert counts=={2:2758,3:5862,4:102,5:2009,6:15},counts
assert calls=={0:2262,-1:32},calls
assert len(cases)==12,cases
print('PASS declared function types:',dict(counts),'direct call arity differences:',dict(calls))
print('PASS original skinning arithmetic:',cases)
