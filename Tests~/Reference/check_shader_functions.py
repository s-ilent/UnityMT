"""Audit MFX function directories and technique passes against original package.
Usage: python -B check_shader_functions.py DDOShaderPackage.mfx
Program-like section data remains opaque; no opcode or GPU API interpretation.
"""
import collections, struct as s, sys, zlib
from pathlib import Path
b=Path(sys.argv[1]).read_bytes(); assert b[:4]==b'MFX\0'
u=lambda data,p:s.unpack_from('<I',data,p)[0]
n,st=s.unpack_from('<2I',b,12); offsets=s.unpack_from(f'<{n-1}I',b,24)
def name(data,rel):
    assert 0<rel<len(data)-st
    end=data.index(0,st+rel); assert 0<end-st-rel<=4096
    return data[st+rel:end].decode('utf8')
records={}; byname={}
for slot,(p,end) in enumerate(zip(offsets,offsets[1:]+(st,)),1):
    label=name(b,u(b,p)); assert u(b,p+12)>>16==slot
    typ=u(b,p+8)&255; h=(~zlib.crc32(label.encode())&0xfffff)<<12|slot
    records[h]=(label,typ,p,end,slot); byname[label]=records[h]
def function(data,p,end):
    assert end-p>=84
    table,next_,a,c,d=s.unpack_from('<5I',data,p+36)
    assert table-p in (84,116,148)
    assert all(table<=x<=end and x%4==0 for x in (table,next_,a,c,d))
    count=(u(data,p+24)>>8)&255
    assert table+28*count<=next_<=min(a,c,d)
    labels=[name(data,u(data,p+56))]+[name(data,u(data,table+28*j)) for j in range(count)]
    return labels,(table,next_,a,c,d)
def technique(data,p,end,slot):
    count,extras=s.unpack_from('<2H',data,p+24)
    assert count>0 and end-p==28+40*count+32*extras
    passes=[]
    for j in range(count):
        w=s.unpack_from('<10I',data,p+28+40*j)
        assert w[7]==slot and w[0] and w[1]
        assert all(x==0 or x in records and records[x][1]==2 for x in w[:6])
        passes.append((name(data,w[8]),tuple(records[x][0] for x in w[:6] if x)))
    extra=[]
    for j in range(extras):
        q=p+28+40*count+32*j; assert u(data,q+24)==q+28
        extra.append((name(data,u(data,q)),u(data,q+28)))
    return passes,extra
counts=collections.Counter(); ts={}; mutated=bytearray(b)
def reject(parser,p,end,slot,offset,value):
    old=u(mutated,offset);s.pack_into('<I',mutated,offset,value)
    try:
        try:parser(mutated,p,end,*slot)
        except (AssertionError,ValueError,UnicodeError,IndexError):return
        raise AssertionError(('accepted mutation',offset,value))
    finally:s.pack_into('<I',mutated,offset,old)
for label,k,p,end,slot in records.values():
    if k==2:
        desc,sections=function(b,p,end); counts['functions']+=1;counts['additional descriptors']+=len(desc)-1
        counts['first descriptors']+=1
        for offset,value in [(p+36,p),(p+40,p),(p+44,end+4),(p+48,end+4),(p+52,end+4),(p+56,0)]:
            reject(function,p,end,(),offset,value);counts['function mutations']+=1
    elif k==7:
        passes,extras=technique(b,p,end,slot);ts[label]=(passes,extras)
        counts['techniques']+=1;counts['passes']+=len(passes);counts['function links']+=sum(len(x[1]) for x in passes);counts['extra descriptors']+=len(extras)
        for offset,value in [(p+24,0),(p+28,0),(p+28,u(b,p+28)^0x1000),(p+28+28,0),(p+28+32,0)]:
            reject(technique,p,end,(slot,),offset,value);counts['technique mutations']+=1
        if extras:
            reject(technique,p,end,(slot,),end-8,0);counts['technique mutations']+=1
assert counts=={'functions':1815,'additional descriptors':8931,'first descriptors':1815,'function mutations':10890,'techniques':70,'passes':248,'function links':519,'extra descriptors':7,'technique mutations':357},counts
assert ts['TSystem'][0][0]==('Copy',('VS_System','PS_SystemCopy'))
assert ts['TMaterialStd'][1]==[('Segmentation',1)]
print('PASS MFX function directories and techniques:',dict(counts))
