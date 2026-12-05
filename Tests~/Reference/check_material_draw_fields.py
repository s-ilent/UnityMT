"""Audit MRL authored draw fields and MFX pass state slots.
Usage: python -B check_material_draw_fields.py probe-dir env.zip MFX [PS4 ELF]
No claim about active runtime passes or override precedence.
"""
import collections as c, struct as s, sys, zlib
from pathlib import Path
elf=Path(sys.argv.pop(4)) if len(sys.argv)>4 else None
b=Path(sys.argv.pop(3)).read_bytes()
import check_material_shader_handles as base
u=lambda p:s.unpack_from('<I',b,p)[0]
st=u(16);name=lambda p:b[st+p:].split(b'\0',1)[0].decode()
slots={i:(name(u(p)),u(p+8)&255,p) for i in range(1,u(12)) for p in [u(20+4*i)]}
fields=[('state_num',0,12),('reserved1',12,1),('id',13,16),('fog',29,1),('tangent',30,1),('half_lambert',31,1),('stencil_ref',32,8),('alphatest_ref',40,8),('polygon_offset',48,4),('alphatest',52,1),('alphatest_func',53,3),('draw_pass',56,5),('layer_id',61,2),('deferred_lighting',63,1)]
if elf:
    # Original PS4 material loader copies draw_pass into runtime bits 26..30.
    # setDrawState uses caller pass if < MAX_PASS (25), else material pass.
    with elf.open('rb') as f:
        def read(addr,n):f.seek(addr+0x4000);return f.read(n)
        assert read(0x11d4211,11)==bytes.fromhex('48c1e91e4881e10000007c')
        assert read(0x1168a86,17)==bytes.fromhex('b81a050000c44278f7f683fb19440f4cf3')
    print('PASS PS4 authored pass transfer and draw-state selection instructions')
counts={n:c.Counter() for n,_,_ in fields}; materials=0
for m in base.resources.values():
    nm,nt,_,to,mo=s.unpack_from('<5I',m,8)
    for i in range(nm):
        r=s.unpack_from('<15I',m,mo+60*i); word=r[6]|r[7]<<32; rebuilt=0
        for n,shift,width in fields:
            v=word>>shift&((1<<width)-1);counts[n][v]+=1;rebuilt|=v<<shift
        assert rebuilt==word;materials+=1
assert materials==237
assert counts['draw_pass']=={12:171,13:55,17:9,15:2}
assert counts['alphatest']=={0:169,1:68} and counts['alphatest_ref']=={0:182,128:46,120:9}
assert counts['alphatest_func']=={4:237} and counts['fog']=={1:237} and counts['deferred_lighting']=={1:226,0:11}
print('PASS material draw fields:',materials,'all 64 bits accounted for;', {n:dict(counts[n]) for n in ('draw_pass','alphatest','alphatest_ref','alphatest_func','deferred_lighting')})
# PS4 PASS states at +24, blend [9:0], rasterizer [19:10], depthstencil [31:20].
# Exact record kind required, zero unspecified. Invalid nonzero stays unresolved.
def resolve(slot,kind):return slot if slot and slot in slots and slots[slot][1]==kind else 0
state_counts=c.Counter();stage_counts=c.Counter();pcount=0;negative=0;zero_dd=0
for i,(n,k,p) in slots.items():
    if k!=7:continue
    for j in range(u(p+24)&65535):
        w=s.unpack_from('<10I',b,p+28+40*j);pcount+=1
        for q,h in enumerate(w[:6]):
            if h:
                stage_counts[q]+=1;slot=h&4095;target=slots[slot];assert target[1]==2 and (((~zlib.crc32(target[0].encode())&0xfffff)<<12)|slot)==h
        for q,(idx,kind,width) in enumerate(((w[6]&1023,4,10),(w[6]>>10&1023,6,10),(w[6]>>20,5,12))):
            state_counts[(kind,bool(idx))]+=1
            assert idx==0 or resolve(idx,kind)==idx
            # wrong kind and highest representable slot; no state of requested kind there
            wrong=next(slot for slot,(_,t,_) in slots.items() if t!=kind)
            assert resolve(wrong,kind)==0 and resolve((1<<width)-1,kind)==0;negative+=2
        if n.startswith('TDDMaterial'):
            assert w[6]==0;zero_dd+=1
assert pcount==248 and stage_counts=={0:248,1:248,2:3,3:10,4:10}
assert state_counts=={(k,True):75 for k in (4,5,6)}|{(k,False):173 for k in (4,5,6)}
print('PASS technique stage and state fields:',pcount,'passes;',dict(stage_counts),'225 resolved, 519 zero state references;',zero_dd,'DD material passes with zero state word;',negative,'invalid slot/kind guards')
