#!/usr/bin/env python3
"""Read DDON SJA v19, tested against st0100 and st0101. Input: extracted .sja.
Output JSON preserves unknown fields as hex; axes inferred from field landmarks.
No game assets or third-party dependencies included.
"""
import argparse, json, math, struct
from pathlib import Path

def parse(data):
    def require(cond, msg):
        if not cond: raise ValueError(msg)
    require(len(data)>=36 and data[:8]==b'sja\0\x13\0\0\0','Not SJA v19')
    x,z,dx,dz,w,h=struct.unpack_from('<4f2I',data,8)
    require(all(map(math.isfinite,(x,z,dx,dz))) and dx>0 and dz>0 and w>0 and h>0 and 32+w*h+4<=len(data),'Invalid grid')
    grid=list(struct.unpack_from(f'<{w*h}b',data,32))
    p=32+w*h; n,=struct.unpack_from('<I',data,p); p+=4
    require(0<n<=128 and all(-1<=v<n for v in grid),'Invalid region index')
    def readstr():
        nonlocal p
        e=data.find(b'\0',p)
        require(e>=p,'Unterminated path')
        val=data[p:e].decode('ascii');p=e+1
        require(all(32<=ord(c)<127 for c in val),'Invalid path bytes')
        return val
    regions=[]
    for i in range(n):
        start=p
        fields=[readstr() for _ in range(11)]
        require(p+20<=len(data),'Truncated link table')
        links=[k for k in data[p:p+16] if k!=255]
        require(len(set(links))==len(links) and all(k<n and k!=i for k in links),'Invalid neighbour')
        unknown=data[p+16:p+20].hex();p+=20
        effect=readstr();require(p+85<=len(data),'Truncated region tail')
        tail=data[p:p+85].hex();p+=85
        regions.append(dict(id=i,offset=start,end=p,model=fields[0],collisions=fields[1:7],light=fields[7],navigation=fields[8],metadata_path=fields[9],sound=fields[10],links=links,effect=effect,unknown4=unknown,unknown85=tail,occupied_cells=grid.count(i)))
    require(len(data)-p==117,'Unexpected trailing section size')
    # Some links are directional; preserve them rather than inventing reverse links.
    return dict(version=19,origin_cm=[x,z],cell_size_cm=[dx,dz],width=w,height=h,grid=grid,regions=regions,unknown_footer=data[p:].hex())

def lookup(d,x,z):
    ix=math.floor((x-d['origin_cm'][0])/d['cell_size_cm'][0]);iz=math.floor((z-d['origin_cm'][1])/d['cell_size_cm'][1])
    if not(0<=ix<d['width'] and 0<=iz<d['height']): return -1
    return d['grid'][iz*d['width']+ix]

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('file',type=Path);p.add_argument('--out',type=Path,default=Path('stage-joints.json'));p.add_argument('--lookup',nargs=2,type=float,metavar=('X_CM','Z_CM'));a=p.parse_args()
    d=parse(a.file.read_bytes());a.out.write_text(json.dumps(d,indent=2)+'\n');print(f"{d['width']} x {d['height']}, {len(d['regions'])} regions; wrote {a.out}")
    if a.lookup:print('Region:',lookup(d,*a.lookup))
