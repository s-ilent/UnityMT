"""Verify PC MFX texture declarations, annotation spans and raw encoded strings.
Usage: python -B check_shader_texture_declarations.py DDOShaderPackage.mfx
No texture allocation, colour-space inference or image decoding.
"""
from pathlib import Path
import collections as c, struct as s, sys
b=bytearray(Path(sys.argv[1]).read_bytes());u=lambda p:s.unpack_from('<I',b,p)[0]
assert b[:4]==b'MFX\0' and u(4)==0x214035
st=u(16);ends=list(s.unpack_from(f'<{u(12)-1}I',b,24))+[st]
def string(off):
    assert 0<off<len(b)-st
    start=st+off;end=b.index(0,start);assert 0<end-start<=4096
    return bytes(b[start:end])
def record(p,q):
    assert q-p>=44
    h=s.unpack_from('<11I',b,p);n=h[2]>>22;a=h[5];tail=p+44+28*n
    assert tail<=q and (a==p+44 if n else a==0)
    used=set(range(p,tail,4));annotations=[]
    for z in range(p+44,tail,28):
        d=s.unpack_from('<7I',b,z);name=string(d[0]).decode();ct=d[1]>>19&7;dt=d[2]&15;cols=d[2]>>4&15;rows=d[2]>>8&15;count=d[2]>>20
        assert (ct,dt,cols,rows,count) in ((2,7,1,1,1),(3,1,4,1,1)) and d[4]>>24==0 and not d[5]
        ip=d[6];size=4*cols;assert tail<=ip<=q-size and ip%4==0
        span=set(range(ip,ip+size,4));assert not used&span;used|=span
        words=s.unpack_from(f'<{cols}I',b,ip)
        annotations.append((name,words,string(words[0]) if dt==7 else None))
    assert used==set(range(p,q,4))
    return h[6]&255,h[7:11],annotations

def reject(p,q,pos,value):
    old=u(pos);s.pack_into('<I',b,pos,value)
    try:
        try:record(p,q)
        except (AssertionError,ValueError,IndexError,s.error):return 1
        raise AssertionError(('accepted malformed texture',p,pos,value))
    finally:s.pack_into('<I',b,pos,old)
counts=c.Counter();names=c.Counter();strings={};negative=0;bytes_total=0
for p,q in zip(ends,ends[1:]):
    if b[p+8]!=1:continue
    name=string(u(p)).decode();kind,default,anns=record(p,q);counts[kind]+=1;bytes_total+=q-p
    for key,words,raw in anns:
        names[key]+=1
        if key=='NullValue':assert words==default and raw is None
        if raw is not None:strings[name,key]=raw.decode('cp932');assert strings[name,key].encode('cp932')==raw
    negative+=reject(p,q,p+20,p+40)
    if anns:
        negative+=reject(p,q,p+44+24,q)
        negative+=reject(p,q,p+44+8,0xffffffff)
        # Name offset outside string table.
        negative+=reject(p,q,p+44,0)
assert counts=={2:159,6:19,1:16,3:2}
assert names=={'NullValue':168,'SasUiDescription':15,'SasUIDescription':2,'SasResourceAddress':1}
assert strings['tEnvMap','SasResourceAddress']==r'system\texture\DefaultCube_CM.dds'
assert len(strings)==18 and sum(not v.isascii() for v in strings.values())==17
print('PASS texture declarations:',dict(counts),bytes_total,'record bytes;',dict(names),len(strings),'exact string round trips;',negative,'malformed boundaries rejected')
