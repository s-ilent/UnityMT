"""PC LOT v138 reference: compare ordinal-only and sparse authored-ID framing.
Run on the five original probe ZIPs; output metadata only, no asset payloads.
"""
import argparse, collections, hashlib, json, math, re, struct as s, zipfile
from pathlib import Path
from ddon_inn_probe import decryptor

SPEC={5:(104,51,64),7:(109,56,69),40:(100,47,60),8:(104,51,64),6:(193,140,153),4:(109,56,69),3:(86,8,34),1:(82,29,42)}
SLOTS={20:40,24:8,88:6,48:4,64:5,52:7}
BUNDLES=('ddon-stage-probe.zip','ddon-mysree-probe.zip','ddon-mysree-trees.zip','ddon-inn-probe.zip','ddon-inn-props.zip')

def collect(root):
    dec=decryptor();seen=set()
    for bundle in BUNDLES:
        with zipfile.ZipFile(root/bundle) as z:
            for archive in z.namelist():
                if not archive.endswith('.arc'):continue
                a=z.read(archive)
                if a[:4]!=b'ARCC':continue
                assert s.unpack_from('<H',a,4)[0]==7
                for i in range(s.unpack_from('<H',a,6)[0]):
                    h=dec(a[8+80*i:88+80*i]);typ,size,flags,off=s.unpack_from('<4I',h,64)
                    if typ!=0x15302ef4:continue
                    import zlib
                    assert off+size<=len(a)
                    b=zlib.decompress(dec(a[off:off+size]));assert len(b)==flags&0x1fffffff
                    path=h[:64].split(b'\0')[0].decode();digest=hashlib.sha256(b).hexdigest()
                    if (path,digest) in seen:continue
                    seen.add((path,digest));yield path,digest,b

def walk(b,sparse):
    assert len(b)>=100 and b[:8]==b'lot\0'+s.pack('<I',138)
    n=s.unpack_from('<I',b,96)[0];o=100;ids=[];types=[]
    for i in range(n):
        if o+8>len(b):break
        idx,t=s.unpack_from('<II',b,o)
        if (idx!=i if not sparse else idx>0x7fffffff or (ids and idx<=ids[-1])) or t not in SPEC:break
        size,nm,tr=SPEC[t];r=b[o:o+size]
        if len(r)!=size:break
        if t==3:
            if r[8:30]!=b'cGeneralPointLifeArea\0' or r[70:74]!=b'\xff'*4:break
        else:
            if not re.fullmatch((b'em' if t==1 else b'om')+rb'\d{6}\x00',r[nm:nm+9]) or r[-4:]!=b'\xff'*4:break
            if t!=1 and (r[nm-12]!=3 or s.unpack_from('<I',r,nm+9)[0]!=int(r[nm+2:nm+8])):break
        if not all(map(math.isfinite,s.unpack_from('<9f',r,tr))):break
        ids.append(idx);types.append(t);o+=size
    full=len(ids)==n and o==len(b);counts=collections.Counter(types)
    projected=full and set(types)<=set(SLOTS.values()) and all(s.unpack_from('<I',b,j)[0]==(counts[SLOTS[j]] if j in SLOTS else 0) for j in range(8,96,4))
    return dict(records=len(ids),complete=full,projectable=projected,placements=len(ids) if projected else 0,nonordinal=sum(i!=v for i,v in enumerate(ids)))

def report(root):
    totals={k:collections.Counter() for k in ('ordinal','sparse')};rows=[]
    for path,digest,b in collect(root):
        old,new=walk(b,False),walk(b,True)
        for key,rec in [('ordinal',old),('sparse',new)]:totals[key].update(rec)
        rows.append(dict(path=path,sha256=digest,bytes=len(b),ordinal=old,sparse=new))
    return dict(resources=len(rows),totals={k:dict(v) for k,v in totals.items()},rows=sorted(rows,key=lambda x:(x['path'],x['sha256'])))

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('root',type=Path);p.add_argument('--expected',type=Path);a=p.parse_args()
    result=report(a.root)
    if a.expected:
        expected=json.loads(a.expected.read_text());assert result['resources']==expected['resources'] and result['totals']==expected['totals']
        for row in expected['examples']:assert row in result['rows'],row['path']
    print(json.dumps(result,indent=2))
