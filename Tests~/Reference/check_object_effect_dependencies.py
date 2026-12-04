"""Independent original-ARC audit of the authored OMPP -> EPV -> EFL chain."""
from collections import Counter
from pathlib import Path
import struct, sys, zipfile
from ddon_inn_probe import unpack, decryptor
from check_effect_weather import decode
from check_ompp_references import matches

PROVIDER=0x12191ba1
EFL=0x6d5ae854

def select(entries, path, kind):
    hits=[p for p,t in entries if t==kind and p.replace('\\','/').lower()==path.replace('\\','/').lower()]
    return hits[0] if len(hits)==1 else None

def main(root):
    seen=set(); lists=set(); counts=Counter(); dec=decryptor(); all_providers={}; all_lists=set()
    for f in sorted(Path(root).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for name in z.namelist():
                if not name.endswith('.arc'):continue
                raw=z.read(name); resources=unpack(raw); entries=[]
                for i in range(struct.unpack_from('<H',raw,6)[0]):
                    h=dec(raw[8+80*i:88+80*i]); entries.append((h[:64].split(b'\0')[0].decode(),struct.unpack_from('<I',h,64)[0]))
                for (p,k),data in resources.items():
                    if k==b'epv\0':all_providers[p]=decode(p,k,data)['provider_paths']
                    if k==b'EFL\0':all_lists.add(p.replace('\\','/'));assert select(entries,p,EFL)==p
                    if k!=b'OMPP' or data in seen:continue
                    seen.add(data);ref=struct.unpack_from('<II',data,60)
                    if not ref[0]:continue
                    assert ref[1]==PROVIDER
                    provider,=matches(ref,entries);counts['providers']+=1
                    if not struct.unpack_from('<I',data,12)[0]:counts['model_less']+=1
                    for path in decode(provider,b'epv\0',resources[provider,b'epv\0'])['provider_paths']:
                        counts['entries']+=1
                        target=select(entries,path,EFL);assert target is not None and (target,b'EFL\0') in resources
                        decode(target,b'EFL\0',resources[target,b'EFL\0']);lists.add(target)
                        assert select(entries,path,PROVIDER) is None
                        assert select(entries+[(target,EFL)],path,EFL) is None
                        assert select([(target+'_different',EFL)],path,EFL) is None
                        assert select([(target,0)],path,EFL) is None
                        counts['negative']+=4
    assert len(seen)==69 and counts['providers']==15 and counts['entries']==16 and len(lists)==13 and counts['negative']==64,counts
    assert len(all_providers)==18 and sum(map(len,all_providers.values()))==34
    assert all(p in all_lists for paths in all_providers.values() for p in paths)
    print('PASS',dict(counts),'unique object effect lists',len(lists),'; full probe providers',len(all_providers),'entries',34)
if __name__=='__main__':main(sys.argv[1])
