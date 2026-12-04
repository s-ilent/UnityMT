"""Independent PC archive audit; typed EFL slots, exact path/type/magic; no extracted assets."""
import struct as s, sys, zipfile, zlib
from pathlib import Path
from collections import Counter, defaultdict
from ddon_inn_probe import decryptor
from check_effect_parameters import audit
TYPES={'TEX':0x241f5deb,'MOD':0x58a15856,'EAN':0x4e397417,'MRL':0x2749c8a8}
def slots(b):
    n,m=s.unpack_from('<HH',b,16); rows=list(s.iter_unpack('<4I',b[48:48+n*16]));sec=s.unpack_from(f'<{m}I',b,48+16*n)
    offsets=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}));sizes=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:])]))
    def path(p,k,prefix):
        raw=b[p+k:p+k+64];v=raw.split(b'\0')[0];return v.decode().lower() if b'\0' in raw and v.startswith(prefix) and all(32<=x<127 for x in v) else None
    for typ,off in sorted({(r[1]&255,r[1]>>8) for r in rows}):
        p=48+off;sz=sizes[off];fields=[];tex=b'effect\\tex\\'
        if typ==5:fields=[(80,b'effect\\mod\\','MOD')]
        if typ==7:fields=[(160,tex,'EAN'),(224,tex,'TEX')]
        if typ==8:fields=[(96,tex,'EAN'),(160,tex,'TEX')]
        if typ in (0,1,2,23,6,20) and sz>=368 and path(p,112,tex) and path(p,304,tex):fields=[(112,tex,'TEX'),(176,tex,'TEX'),(240,tex,'TEX'),(304,tex,'EAN')]
        for k,pre,kind in fields:
            if sz>=k+64:
                v=path(p,k,pre)
                if v:yield v,kind

def select(index,path,kind,read):
    hits=[e for e in index.get(path,[]) if e[0]==TYPES[kind]]
    return len(hits)==1 and read(hits[0])[:4]==kind.encode()+b'\0'

def main(root):
    dec=decryptor();seen=set();counts=Counter();unique=defaultdict(set);global_index=defaultdict(set);needs=[];neg=0
    for f in sorted(Path(root).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for name in z.namelist():
                if not name.endswith('.arc'):continue
                raw=z.read(name)
                if raw[:4]!=b'ARCC':continue
                index=defaultdict(list)
                for i in range(s.unpack_from('<H',raw,6)[0]):
                    h=dec(raw[8+80*i:88+80*i]);p=h[:64].split(b'\0')[0].decode().lower();t,sz,flags,o=s.unpack_from('<4I',h,64);index[p].append((t,sz,flags,o));global_index[p].add(t)
                def read(e):
                    t,sz,flags,o=e;b=zlib.decompress(dec(raw[o:o+sz]));assert len(b)==flags&0x1fffffff;return b
                for p,es in index.items():
                    for e in es:
                        if e[0]!=0x6d5ae854:continue
                        b=read(e)
                        if b[:4]!=b'EFL\0' or p in seen:continue
                        seen.add(p);audit({p:b})
                        for path,kind in slots(b):
                            counts[kind,'references']+=1;unique[kind].add(path);needs.append((path,kind))
                            if select(index,path,kind,read):
                                counts[kind,'local']+=1
                                if kind=='MOD':
                                    assert select(index,path,'MRL',read);counts['MRL','local']+=1
                            # Same path but wrong type, duplicate correct type, or wrong magic.
                            fake=(TYPES[kind],0,0,0);other=(TYPES[kind]^1,0,0,0)
                            for idx,magic in [({path:[other]},kind),({path:[fake,fake]},kind),({path:[fake]},'BAD')]:
                                assert not select(idx,path,kind,lambda _:magic.encode()+b'\0');neg+=1
    assert len(seen)==31
    global_counts=Counter(k for p,k in needs if TYPES[k] in global_index[p]);print('local',dict(counts),'unique paths',{k:len(v) for k,v in unique.items()},'corpus index hits',dict(global_counts),'negative cases',neg)
    assert global_counts=={'EAN':239,'MOD':23},global_counts
    assert counts['TEX','references']==239 and counts['EAN','references']==239 and counts['MOD','references']==23
    assert counts['EAN','local']==239 and counts['MOD','local']==23 and counts['TEX','local']==0 and counts['MRL','local']==23
    assert neg==1503
if __name__=='__main__':main(sys.argv[1])
