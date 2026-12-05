"""Original MRL state handles and selection-rooted candidate MFX closure.
Usage: python -B check_material_shader_closure.py probe-dir env-research.zip MFX
No game data written. Direct object-table edges, not runtime pass execution.
"""
import collections as c, struct as s, sys, zlib
from pathlib import Path
mfx=Path(sys.argv.pop(3)).read_bytes()
import check_material_shader_handles as base
u=lambda p:s.unpack_from('<I',mfx,p)[0]
st=u(16); slots={}; handles={}
for i in range(1,u(12)):
    p=u(20+4*i);name=mfx[st+u(p):].split(b'\0',1)[0].decode();kind=u(p+8)&255
    h=(~zlib.crc32(name.encode())&0xfffff)<<12|i
    refs=s.unpack_from(f'<{u(p+28)&1023}H',mfx,u(p+48)) if kind==2 else ()
    slots[i]=(name,kind,refs);handles[h]=i

def resolve(h,kind):
    i=handles.get(h,0)
    return i if i and slots[i][1]==kind else 0

def selections(cmds):
    candidates=c.defaultdict(list)
    for t,v,h in cmds:
        if t&15 or h&4095!=t>>20:continue
        i=resolve(h,2)
        if i:candidates[i].append(resolve(v,2))
    return {i:xs[0] if len(xs)==1 else 0 for i,xs in candidates.items()}

def closure(sel):
    visited=set();edges=[]
    def visit(i):
        if not i or i in visited:return
        visited.add(i)
        for x in slots[i][2]:
            y=sel.get(x,x) if slots[x][1]==2 else x
            edges.append((i,x,y));visit(y)
    for i in sel.values():visit(i)
    return visited,edges

counts=c.Counter();states=c.Counter();changed=c.Counter();mutations=0
for m in base.resources.values():
    nm,nt,_,to,mo=s.unpack_from('<5I',m,8)
    for i in range(nm):
        r=s.unpack_from('<15I',m,mo+60*i);cmds=[s.unpack_from('<3I',m,r[13]+12*j) for j in range(r[6]&4095)]
        for j in range(3,6):
            slot=resolve(r[j],j+1);assert slot
            states[slots[slot][0]]+=1
            assert not resolve(r[j]^0x1000,j+1) and not resolve(r[j],j+2);mutations+=2
        sel=selections(cmds);assert all(sel.values()) and len(sel)==sum(t&15==0 for t,v,h in cmds)
        seen,edges=closure(sel);bound={h&4095 for t,v,h in cmds}
        counts.update({'materials':1,'roots':len(sel),'self':sum(a==v for a,v in sel.items()),'nodes':len(seen),'edges':len(edges),'changed':sum(x!=y for a,x,y in edges),'function nodes':sum(slots[x][1]==2 for x in seen),'nonfunction nodes':sum(slots[x][1]!=2 for x in seen),'bound nonfunction nodes':sum(slots[x][1]!=2 and x in bound for x in seen)})
        changed.update((slots[a][0],slots[x][0],slots[y][0]) for a,x,y in edges if x!=y)
        for t,v,h in cmds:
            if t&15:continue
            slot=h&4095
            assert selections([(t,v,h),(t,v,h)])[slot]==0
            assert selections([(t,v^0x1000,h)])[slot]==0
            assert not selections([(t^0x100000,v,h)])
            mutations+=3
assert counts=={'materials':237,'roots':4543,'self':3097,'nodes':13320,'edges':17459,'changed':740,'function nodes':6561,'nonfunction nodes':6759,'bound nonfunction nodes':1367},counts
assert states=={'BSSolid':224,'BSBlendAlpha':13,'DSZTestWrite':235,'DSZTest':2,'RSMesh':214,'RSMeshCN':23},states
assert changed['FAlbedoMap','FUVAlbedoMap','FUVPrimary']>0
assert mutations==15051,mutations
print('PASS material shader closure',dict(counts),'state references',dict(states),'negative guards',mutations)
print('Most frequent changed reference triples:',changed.most_common(8))
