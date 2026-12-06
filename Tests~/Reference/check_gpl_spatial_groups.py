"""Independent PC GPL v70 group/volume reference and original LOT name join.
Run with the five probe ZIPs and ddon-research.zip in one input directory.
No original payloads are included in the JSON report.
"""
import argparse, collections, hashlib, json, math, struct, zipfile, zlib
from pathlib import Path
from ddon_inn_probe import decryptor

BUNDLES=('ddon-stage-probe.zip','ddon-mysree-probe.zip','ddon-mysree-trees.zip',
         'ddon-inn-probe.zip','ddon-inn-props.zip','ddon-research.zip')

def collect(root):
    dec=decryptor(); lots=set(); groups={}
    for bundle in BUNDLES:
        with zipfile.ZipFile(root/bundle) as z:
            for archive in z.namelist():
                if not archive.endswith('.arc'):continue
                a=z.read(archive)
                if a[:4]!=b'ARCC':continue
                assert struct.unpack_from('<H',a,4)[0]==7
                for i in range(struct.unpack_from('<H',a,6)[0]):
                    h=dec(a[8+80*i:88+80*i]); typ,size,flags,off=struct.unpack_from('<4I',h,64)
                    if typ not in (0x15302ef4,0x2a37242d):continue
                    p=h[:64].split(b'\0')[0].decode()
                    assert off+size<=len(a)
                    b=zlib.decompress(dec(a[off:off+size]));assert len(b)==flags&0x1fffffff
                    if typ==0x15302ef4:
                        assert b[:4]==b'lot\0';lots.add(p);continue
                    assert b[:4]==b'gpl\0'
                    if p in groups:assert groups[p]==b
                    groups[p]=b
    return lots,groups

def parse(b):
    assert b[:12]==b'gpl\0'+struct.pack('<II',70,512)
    def u32(p):return struct.unpack_from('<I',b,p)[0]
    slots=[i for i in range(512) if u32(12+4*i)>>31]
    assert u32(2060)==len(slots)
    if not slots and len(b)==2064:return [],collections.Counter()
    counts=struct.unpack_from('<10I',b,2060);assert not any(counts[5:])
    assert counts[3]==counts[4] and counts[1]<=100000 and counts[2]<=100000 and counts[3]<=30000
    groups=[];tot=collections.Counter();p=2100
    def shapes(p):
        n=u32(p);p+=4;assert n<=counts[3]-tot['shapes'] and n<=(len(b)-p)//117
        spans=[]
        for _ in range(n):
            # Only the actually observed empty-name type-1 profile.
            assert b[p]==0 and u32(p+15)==1 and b[p+13] in (0,1) and b[p+14] in (0,1)
            d=p+19;end=d+98;assert end<=len(b) and b[d+4] in (0,1) and b[d+93] in (0,1)
            spans.append((p,d,end));p=end;tot['shapes']+=1
        return p,spans
    for slot in slots:
        start=p;ident,n=struct.unpack_from('<II',b,p);p+=8
        assert ident&511==slot and n<=65536 and n<=counts[1]-tot['children'] and p+16*n+81<=len(b)
        children=list(struct.iter_unpack('<4I',b[p:p+16*n]));p+=16*n;tot['children']+=n
        assert b[p+6:p+8]==b'\xcd\xcd';p,activation=shapes(p+45);p+=20
        ln=u32(p);p+=4;assert ln<=counts[2]-tot['lifeAreas'] and ln<=(len(b)-p)//4
        life=[]
        for _ in range(ln):p,a=shapes(p);life.append(a)
        tot['lifeAreas']+=ln
        kill_type=u32(p);p,kill=shapes(p+4)
        groups.append(dict(slot=slot,offset=start,end=p,children=children,activation=activation,life=life,kill=kill,killType=kill_type))
        tot.update(groups=1,activationShapes=len(activation),lifeShapes=sum(map(len,life)),killShapes=len(kill))
    assert p==len(b) and (tot['groups'],tot['children'],tot['lifeAreas'],tot['shapes'],tot['shapes'])==counts[:5]
    return groups,tot

def report(root):
    lots,files=collect(root);rows=[];tot=collections.Counter();joins=collections.defaultdict(collections.Counter);mut=collections.Counter()
    for path,b in sorted(files.items()):
        groups,c=parse(b);tot.update(c);stage=path.split('\\')[1];cat=path[-1];j=joins[stage]
        for g in groups:
            for area,gid,x,z in g['children']:
                target=f'scr\\st{area:04}\\etc\\st{area:04}_{z:02}m{x:02}n_{cat}{gid:02}'
                swapped=f'scr\\st{area:04}\\etc\\st{area:04}_{x:02}m{z:02}n_{cat}{gid:02}'
                j['children']+=1;j['matched']+=target in lots
                if x or z:
                    j['nonzero']+=1;j['nonzeroMatched']+=target in lots;j['swappedMatched']+=swapped in lots
                else:j['zero']+=1;j['zeroMatched']+=target in lots
        rows.append(dict(path=path,bytes=len(b),sha256=hashlib.sha256(b).hexdigest(),**dict(c)))
        def reject(bad):
            try:parse(bad)
            except (AssertionError,ValueError,IndexError,struct.error):return
            raise AssertionError('accepted malformed GPL '+path)
        for bad in (b[:-1],b+b'\0'):reject(bad);mut['length']+=1
        for off in range(2060,2100,4):
            bad=bytearray(b);struct.pack_into('<I',bad,off,struct.unpack_from('<I',b,off)[0]+1);reject(bad);mut['counts']+=1
        for g in groups:
            for a,_,_ in g['activation']+sum(g['life'],[])+g['kill']:
                bad=bytearray(b);struct.pack_into('<I',bad,a+15,99);reject(bad);mut['shapeTag']+=1
    return dict(resources=len(files),lotPaths=len(lots),totals=dict(tot),joins={k:dict(v) for k,v in joins.items()},mutations=dict(mut),rows=rows)

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('root',type=Path);p.add_argument('--expected',type=Path);a=p.parse_args()
    r=report(a.root)
    if a.expected:assert r==json.loads(a.expected.read_text())
    print(json.dumps(r,indent=2))
