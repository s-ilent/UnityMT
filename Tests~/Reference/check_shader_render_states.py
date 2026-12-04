"""Audit original MFX state payload framing and name-correlated candidates.
Usage: python -B check_shader_render_states.py DDOShaderPackage.mfx
No original game content is written. No API enum translation is asserted.
"""
import collections, struct as s, sys
from pathlib import Path
b=Path(sys.argv[1]).read_bytes()
assert b[:4]==b'MFX\0'
n,st=s.unpack_from('<2I',b,12);offs=s.unpack_from(f'<{n-1}I',b,24)
records={};counts=collections.Counter()
for i,(p,end) in enumerate(zip(offs,offs[1:]+(st,)),1):
    rel,_,ty,slot,_,_=s.unpack_from('<6I',b,p);assert slot>>16==i
    k=ty&255
    if k not in (3,4,5,6,10):continue
    assert end-p in ({4:(40,),5:(32,),6:(40,)}.get(k,(56,88,120)))
    name=b[st+rel:b.index(0,st+rel)].decode();w=s.unpack_from(f'<{(end-p-24)//4}I',b,p+24)
    records[name]=(k,w);counts[k]+=1
    if k==4:assert all((word>>shift)&255<=15 for word in w[2:] for shift in (0,8,16,24))
    if k in (3,10):counts['sampler extras']+=len(w)-8
assert counts=={3:56,4:138,5:40,6:21,10:1,'sampler extras':120},counts
for name,enable,src,dst,op in [('BSSolid',0,1,0,0),('BSAdd',1,1,1,0),('BSBlendAlpha',1,4,5,0),('BSBlendInvAlpha',1,5,4,0),('BSBlendRevSub',1,1,1,2)]:
    w=records[name][1][0];assert (w>>1&1,w>>9&127,w>>17&127,w>>25&127)==(enable,src,dst,op)
assert records['BSAlphaToCoverage'][1][0]&1
for name,mask in [('BSAddRWrite',1),('BSAddGWrite',2),('BSAddBWrite',4),('BSAddAWrite',8),('BSAddRGB',7)]:assert records[name][1][2]&255==mask
for name,bits in [('DSZTest',1),('DSZWrite',3),('DSZTestWrite',3),('DSStencilWrite',2)]:assert records[name][1][0]&3==bits
# Depth-write-only still has the test bit: don't label it disabled in engine terms.
for i in range(1,13):
    w=records[f'RSMeshBias{i}'][1][1];signed=s.unpack('<i',s.pack('<I',w))[0];assert signed<0
print('PASS state framing:',dict(counts),'; named blend/mask/depth/bias comparisons')
