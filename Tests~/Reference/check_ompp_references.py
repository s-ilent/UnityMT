"""Audit OMPP v69 path/type pairs against actual encrypted ARC index entries."""
from collections import Counter
from pathlib import Path
import struct as s, sys, zipfile, zlib
from ddon_inn_probe import unpack, decryptor
from check_auto_rigid_props import compatible

SLOTS={12:(0x58a15856,67),20:(0x199c56c0,13),28:(0x76820d81,2),36:(0x4ca26828,2),60:(0x12191ba1,15),68:(0x1bcc4966,14),112:(0x257d2f7c,10),128:(0x2a4f96a8,3),136:(0x2a4f96a8,5),144:(0x58a15856,5),160:(0x6aff2211,3),337:(0x51fc779f,20),353:(0x51fc779f,24)}
def hash_path(p):return zlib.crc32(p.replace('/','\\').encode())^0xffffffff

def matches(ref, entries):
    h,t=ref
    return [p for p,k in entries if h and h==hash_path(p) and t==k]

def main(root):
    seen=set(); counts=Counter(); motion_count=0; negatives=0; dec=decryptor()
    for f in sorted(Path(root).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for p in z.namelist():
                if not p.endswith('.arc') or not Path(p).name.startswith('om'):continue
                a=z.read(p); resources=unpack(a); entries=[]
                for i in range(s.unpack_from('<H',a,6)[0]):
                    h=dec(a[8+80*i:88+80*i]); entries.append((h[:64].split(b'\0')[0].decode(),s.unpack_from('<I',h,64)[0]))
                for (_,k),b in resources.items():
                    if k!=b'OMPP' or b in seen:continue
                    seen.add(b); assert len(b)==406 and s.unpack_from('<I',b,4)[0]==69
                    for off,(typ,_) in SLOTS.items():
                        ref=s.unpack_from('<II',b,off)
                        if not ref[0]:continue
                        assert ref[1]==typ and len(matches(ref,entries))==1,(p,off,ref)
                        counts[off]+=1
                    ref=s.unpack_from('<II',b,28)
                    if not ref[0]:continue
                    path,=matches(ref,entries); model_path,=matches(s.unpack_from('<II',b,12),entries)
                    data=resources[path,b'LMT\0']; model=resources[model_path,b'MOD\0']
                    assert compatible(model,[(path,data)])==(path,1)
                    assert matches(ref,entries+[(path+'_unrelated',ref[1])])==[path]
                    assert not matches((0,ref[1]),entries)
                    assert not matches((ref[0],0),entries)
                    assert not matches(ref,[(path+'_wrong',ref[1])])
                    assert len(matches(ref,entries+[(path,ref[1])]))==2
                    negatives+=5; motion_count+=1
    assert len(seen)==69 and motion_count==2 and negatives==10
    assert counts==Counter({o:n for o,(_,n) in SLOTS.items()}),counts
    print('PASS',len(seen),'OMPP definitions;',sum(counts.values()),'typed references;',motion_count,'authored compatible LMTs;',negatives,'selection cases')
    print(sorted(counts.items()))
if __name__=='__main__':main(sys.argv[1])
