"""Independent PC SBKR/SRQR regression reference; no audio payloads exported."""
import json, struct as s, sys, zipfile, hashlib
from pathlib import Path
from ddon_inn_probe import unpack

def bank(b):
    v,n,m,k=s.unpack_from('<4I',b,4);assert v==4
    programs=[];cover=[];p=20+12*n
    for i in range(n):
        packed,first,flags=s.unpack_from('<III',b,20+12*i);count=(packed>>17)&127;assert first+count<=m
        programs.append([packed&65535,first,count,packed,flags]);cover.extend(range(first,first+count))
    assert sorted(cover)==list(range(m))
    elements=[]
    for _ in range(m):
        e=b.index(0,p);path=b[p:e].decode('ascii').replace('\\','/');p=e+1;raw=b[p:p+80];assert len(raw)==80;typ=s.unpack_from('<I',raw)[0];p+=80
        assert (path and typ==0x724df879) or (not path and typ==0)
        elements.append([path,typ,hashlib.sha256(raw).hexdigest()])
    assert p+8*k==len(b)
    return {'programs':programs,'elements':elements,'buses':hashlib.sha256(b[p:]).hexdigest()}

def request(b):
    v,n,*h=s.unpack_from('<12I',b,4);assert v==3 and not any(h[:5]);start,end=h[5:7];assert start==52+132*n and h[6:]==[len(b)]*4
    first=s.unpack_from('<I',b,start)[0];assert (first-start)%4==0 and start<first<=end
    offsets=s.unpack_from('<%dI'%((first-start)//4),b,start);names=[]
    for o in offsets:
        assert first<=o<end;names.append(b[o:b.index(0,o)].decode('ascii').replace('\\','/'))
    return {'records':[[s.unpack_from('<H',b,52+i*132)[0],hashlib.sha256(b[52+i*132:52+(i+1)*132]).hexdigest()] for i in range(n)],'banks':names}

def main(root):
    all={}
    for p in sorted(root.glob('ddon-*.zip')):
        if not any(x in p.name for x in ('probe','props','trees','research')):continue
        with zipfile.ZipFile(p) as z:
            for name in z.namelist():
                if name.endswith('.arc'):
                    for (path,magic),b in unpack(z.read(name)).items():
                        if magic in (b'SBKR',b'SRQR',b'RIFF'):all[path.replace('\\','/'),magic]=b
    banks={p:bank(b) for (p,k),b in sorted(all.items()) if k==b'SBKR'};requests={p:request(b) for (p,k),b in sorted(all.items()) if k==b'SRQR'};waves={p for p,k in all if k==b'RIFF'}
    refs=[e[0] for v in banks.values() for e in v['elements'] if e[0]];bankrefs=[p for v in requests.values() for p in v['banks']];missing=sorted(set(bankrefs)-banks.keys());assert set(refs)==waves and missing==['sound/se/mt/mt_wep_share/mt_wep_share']
    counts={'banks':len(banks),'programs':sum(len(v['programs']) for v in banks.values()),'element_slots':sum(len(v['elements']) for v in banks.values()),'wave_references':len(refs),'distinct_waves':len(waves),'requests':len(requests),'request_records':sum(len(v['records']) for v in requests.values()),'bank_references':len(bankrefs),'missing_banks':missing}
    assert list(counts.values())[:8]==[48,129,398,383,268,31,286,66]
    return {'counts':counts,'banks':banks,'requests':requests}
if __name__=='__main__':print(json.dumps(main(Path(sys.argv[1])),indent=2))
