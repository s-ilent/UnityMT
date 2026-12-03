"""Independent non-audio structural audit; never interprets unknown effect commands."""
import collections, json, re, struct, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
def navigation_structure(b):
    assert b[:8]==b'NAV\0\x21\0\0\0'
    p=16
    def read(fmt):
        nonlocal p
        result=struct.unpack_from('<'+fmt,b,p);p+=struct.calcsize('<'+fmt);return result
    n,=read('I');assert n<=255 and b[p+n]==0;p+=n+1
    nv,nt,ni,extra=read('3IB');assert extra in (0,1);p+=nv*(12+3*extra)
    tri=[];adj=[]
    for i in range(nt):
        ident,n=read('2I');assert ident==i;p+=4*n
        read('B4f');a,=read('B');p+=4*a
        n,=read('I');assert n==3;corn=read('3I');assert all(v<nv for v in corn);tri.append(corn)
        n,=read('I');ls=[read('3I3f') for _ in range(n)];assert all(x[0]<nt and x[2]<3 and x[3]>0 for x in ls);adj.append(ls)
    mismatch=sum(not {tri[i][edge],tri[i][(edge+1)%3]}.issubset(tri[j]) for i,ls in enumerate(adj) for j,_,edge,*rest in ls)
    assert p<=len(b)
    return nv,nt,sum(map(len,adj)),mismatch,p

def u(b,p): return struct.unpack_from('<I',b,p)[0]
def main(root):
    resources={}
    for f in sorted(root.glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for n in z.namelist():
                if n.endswith('.arc'): resources.update(unpack(z.read(n)))
    counts=collections.Counter(); entries=frames=vertices=triangles=links=paths=resolved=non_edge=0
    rx=re.compile(rb'^(effect[\\/](efl|mod|tex)[\\/]|scr[\\/]sky[\\/])[A-Za-z0-9_./\\-]+$',re.I)
    index={p.replace('\\','/').lower() for p,k in resources}
    for (p,k),b in sorted(resources.items()):
        if k==b'EAN\0':
            assert u(b,4)==0x20120224 and u(b,8)==len(b)-16
            n=u(b,12); end=32*n; entries+=n
            for i in range(n):
                offset,count=struct.unpack_from('<II',b,16+32*i)
                assert offset==end; end+=count*24; assert 16+end<=len(b);frames+=count
            assert end==len(b)-16
        elif k in (b'EFL\0',b'EFS\0'):
            header=48 if k==b'EFL\0' else 32
            assert u(b,4)==(0x20120306 if header==48 else 0x20080912) and u(b,8)==len(b)-header
        elif k==b'NAV\0':
            nv,nt,nl,nm,end=navigation_structure(b);vertices+=nv;triangles+=nt;links+=nl;non_edge+=nm
        elif k==b'OMPP':
            assert u(b,4)==69 and len(b)==406 and 100000<=u(b,8)<=999999
        elif k not in (b'epv\0',b'wep\0',b'WSI_',b'LMT\0',b'SWM\0',b'COL\0',b'RBD\0',b'gpl\0'): continue
        counts[k.rstrip(b'\0').decode()]+=1
        if k in (b'epv\0',b'EFL\0',b'EFS\0',b'WSI_'):
            start={b'epv\0':8,b'EFL\0':48,b'EFS\0':32,b'WSI_':8}[k]
            for m in re.finditer(rb'[ -~]+\0',b[start:]):
                s=m.group()[:-1]
                if rx.fullmatch(s): paths+=1;resolved+=s.decode().replace('\\','/').lower() in index
    result=dict(counts=counts,ean_entries=entries,ean_records=frames,nav_vertices=vertices,nav_triangles=triangles,nav_links=links,nav_non_shared_edge_links=non_edge,path_candidates=paths,candidates_present_in_sample=resolved)
    print(json.dumps(result,indent=2,sort_keys=True))
if __name__=='__main__':main(Path(sys.argv[1]))
