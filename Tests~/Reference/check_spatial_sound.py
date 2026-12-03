"""Independent reference for XFS schema envelopes, ZON, SAR, REVR and STQR. Metadata only."""
import json, struct as s, hashlib, re, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack

def u(b,p):return s.unpack_from('<I',b,p)[0]
def sha(b):return hashlib.sha256(b).hexdigest()
def refs(b,start):
    pattern=rb'(rSoundSequenceSe|rSoundStreamRequest|rSoundRequest|rSoundReverb|rZone)\0(sound[\\/][ -~]+)\0'
    return [[m.group(1).decode(),m.group(2).decode().replace('\\','/'),m.start()] for m in re.compile(pattern).finditer(b,start)]
def schema(b,x=0):
    assert b[x:x+4]==b'XFS\0';v,flags,count,zero,n,sz=s.unpack_from('<HH4I',b,x+4);assert v==15 and zero==0
    base=x+24;end=base+sz;assert 0<n and base+4*n<=end<=len(b);prev=base+4*n;rows=[];names=[]
    for i in range(n):
        p=base+u(b,base+4*i);h,k=s.unpack_from('<II',b,p);assert prev<=p and p+8+24*k<=end;prev=p+8+24*k;fields=[]
        for j in range(k):
            q=p+8+24*j;o=base+u(b,q);assert base<=o<end;z=b.index(0,o,end);assert z>o;names.append(o);fields.append([b[o:z].decode(),sha(b[q:q+24])])
        rows.append([h,fields])
    assert all(p>=prev for p in names)
    return {'offset':x,'value_offset':end,'flags':flags,'declared_count':count,'types':rows}
def parse(b,k):
    if k==b'XFS\0':
        a=schema(b);a['references']=refs(b,a['value_offset']);return a
    if k==b'zon\0':
        n=u(b,12);p=16+n;x=b.index(b'XFS\0',p+12);a=schema(b,x);a.update(category=b[16:p].decode(),category_hash=u(b,p),layout_count=u(b,p+8),references=refs(b,a['value_offset']));return a
    if k==b'sar\0':
        assert u(b,4)==17;return {'stage':u(b,8),'area':u(b,12),'flags':[b[i] for i in (16,29,30,43)],'bgm':[s.unpack_from('<i',b,i)[0] for i in (17,21,25,31,35,39,44,48,52)],'eq':list(s.unpack_from('<4f',b,56)),'references':refs(b,72)}
    if k==b'REVR':
        v,n,stride=s.unpack_from('<HHI',b,4);assert v==1 and stride==56 and len(b)==12+64*n
        a=[[u(b,p),sha(b[p+4:p+60]),s.unpack_from('<f',b,p+60)[0]] for p in range(12,len(b),64)];assert len(set(x[0] for x in a))==n;return {'presets':a}
    if k==b'STQR':
        v,n,m,*h=s.unpack_from('<13I',b,4);assert v==2 and h[:4]==[0]*4;start,req,names=h[4:7];assert start==56 and req==start+36*n and names==(req+140*m+15)&~15 and h[6:]==[names]*4;assert not any(b[req+140*m:names])
        a=[]
        for p in range(start,req,36):
            o=u(b,p);assert names<=o<len(b);path=b[o:b.index(0,o)].decode().replace('\\','/');assert path.startswith('sound/');a.append([path,sha(b[p:p+36])])
        return {'waves':a,'requests':[sha(b[p:p+140]) for p in range(req,req+140*m,140)]}
    raise AssertionError(k)
def main(root):
    resources={}
    for p in sorted(root.glob('ddon-*.zip')):
        if not any(x in p.name for x in ('probe','props','trees','research')):continue
        with zipfile.ZipFile(p) as z:
            for name in z.namelist():
                if name.endswith('.arc'):
                    for (path,k),b in unpack(z.read(name)).items():
                        if k in (b'XFS\0',b'zon\0',b'sar\0',b'REVR',b'STQR'):resources[path.replace('\\','/'),k]=b
    result={k.decode().rstrip('\0'):{} for k in (b'XFS\0',b'zon\0',b'sar\0',b'REVR',b'STQR')}
    for (p,k),b in sorted(resources.items()):result[k.decode().rstrip('\0')][p]=parse(b,k)
    assert [len(v) for v in result.values()]==[33,10,2,1,4]
    print(json.dumps(result,indent=2))
if __name__=='__main__':main(Path(sys.argv[1]))
