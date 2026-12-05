"""PC MRL class -> MFX technique and declared pass reachability.
Usage: python -B check_material_techniques.py probe-dir env-research.zip MFX [PS4 ELF]
Optional original ELF verifies constructor writes and DTI CRC implementation.
No claim about runtime pass selection or engine-global overrides.
"""
import collections as c, struct as s, sys, zlib
from pathlib import Path
elf=Path(sys.argv.pop(4)) if len(sys.argv)>4 else None
mfx=Path(sys.argv.pop(3)).read_bytes()
import check_material_shader_handles as base
u=lambda p:s.unpack_from('<I',mfx,p)[0]
st=u(16); slots={}; handles={}
for i in range(1,u(12)):
    p=u(20+4*i);name=mfx[st+u(p):].split(b'\0',1)[0].decode();kind=u(p+8)&255
    h=(~zlib.crc32(name.encode())&0xfffff)<<12|i
    refs=s.unpack_from(f'<{u(p+28)&1023}H',mfx,u(p+48)) if kind==2 else ()
    slots[i]=(name,kind,refs,p);handles[h]=i
# Original DTI class and constructor technique immediate, not name similarity.
classes=[('DDMrlStdEstObj','TDDMaterialStdEstObj',0xd8325b56,0x5b5676),
 ('DDMrlStdEstScr','TDDMaterialStdEstScr',0x67026b52,0x5b6c86),
 ('DDMrlStdEstVfx','TDDMaterialStdEstVfx',0xfaf96b57,0x5b6ec6),
 ('DDMrlStdEstScrVtxAlpBld','TDDMaterialStdScrVtxAlpBld',0xf5c0bb53,0x5b6da6),
 ('DDMrlStdEstScrWater','TDDMaterialStdEstScrWater',0x8cd93b55,0x5b71e6),
 ('MaterialNull','TMaterialNull',0x4af70b19,0x116b090)]
by_class={~zlib.crc32(('nDraw::'+name).encode())&0x7fffffff:(name,tech,h) for name,tech,h,addr in classes}
if elf:
    with elf.open('rb') as f:
        def read(addr,n):f.seek(addr+0x4000);return f.read(n)
        for name,tech,h,addr in classes:
            ins=read(addr,7 if name!='MaterialNull' else 5)
            assert ins==(b'\xc7\x43\x14'+s.pack('<I',h) if name!='MaterialNull' else b'\xbe'+s.pack('<I',h))
        assert read(0x11652f0,4)==bytes.fromhex('44897314') # base stores technique
        assert read(0xd616b6,5)==bytes.fromhex('beffffffff') # raw CRC seed
        assert read(0xd616c6,7)==bytes.fromhex('4181e0ffffff7f')
        table=s.unpack('<256I',read(0x1c1af20,1024))
        for name,_,_,_ in classes:
            crc=0xffffffff
            for byte in ('nDraw::'+name).encode():crc=(crc>>8)^table[(crc^byte)&255]
            assert crc&0x7fffffff in by_class
        assert read(0x11d40f9,5)==bytes.fromhex('e832d7b8ff') # MRL class lookup
    print('PASS six constructor writes, base constructor, class lookup and DTI CRC table')
def resolve(h,kind):
    i=handles.get(h,0);return i if i and slots[i][1]==kind else 0
def technique(h):
    i=resolve(h,7)
    if not i:return []
    p=slots[i][3];return [s.unpack_from('<10I',mfx,p+28+40*j) for j in range(u(p+24)&65535)]
def visit(roots,sel):
    seen=set();edges=set();todo=list(roots)
    while todo:
        i=todo.pop()
        if not i or i in seen:continue
        seen.add(i)
        for j,x in enumerate(slots[i][2]):
            y=sel.get(x,x) if slots[x][1]==2 else x
            edges.add((i,j,x,y));todo.append(y)
    return seen,edges
counts=c.Counter(); kinds=c.Counter(); passes=c.Counter(); unique_roots=set();mutations=0
for m in base.resources.values():
    nm,nt,_,to,mo=s.unpack_from('<5I',m,8)
    for i in range(nm):
        r=s.unpack_from('<15I',m,mo+60*i);name,tech,h=by_class[r[0]];kinds[name]+=1
        assert slots[resolve(h,7)][0]==tech
        assert not technique(h^0x1000) and not technique(h^1);mutations+=2
        cmds=[s.unpack_from('<3I',m,r[13]+12*j) for j in range(r[6]&4095)]
        sel={resolve(obj,2):resolve(val,2) for t,val,obj in cmds if t&15==0};assert all(sel) and all(sel.values())
        all_nodes=set();all_edges=set()
        for w in technique(h):
            passname=mfx[st+w[8]:].split(b'\0',1)[0].decode();passes[passname]+=1
            roots=[resolve(v,2) for v in w[:6] if v];assert all(roots)
            effective=[sel.get(x,x) for x in roots];assert all(effective)
            seen,edges=visit(effective,sel);all_nodes|=seen;all_edges|=edges;unique_roots.update(roots)
            counts.update({'passes':1,'root references':len(roots),'root replacements':sum(x!=y for x,y in zip(roots,effective)),'pass node memberships':len(seen),'pass edges':len(edges),'pass changed edges':sum(x!=y for a,j,x,y in edges)})
        counts.update({'materials':1,'union nodes':len(all_nodes),'union edges':len(all_edges),'union changed edges':sum(x!=y for a,j,x,y in all_edges)})
print('Class counts:',dict(kinds),'pass counts:',dict(passes),'unique roots:',len(unique_roots))
print('PASS candidate pass closure:',dict(counts),'negative guards',mutations)
assert counts=={'passes':924,'root references':1848,'root replacements':0,'pass node memberships':56349,'pass edges':99884,'pass changed edges':4146,'materials':237,'union nodes':24695,'union edges':48424,'union changed edges':2706},counts
assert kinds=={'DDMrlStdEstScr':200,'DDMrlStdEstVfx':9,'DDMrlStdEstScrVtxAlpBld':11,'MaterialNull':5,'DDMrlStdEstScrWater':3,'DDMrlStdEstObj':9},kinds
assert passes=={'Default':237,'GBufferPass':232,'GBufferPassMRT':232,'RSM':223} and len(unique_roots)==22 and mutations==474
