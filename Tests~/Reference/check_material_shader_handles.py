"""Check exact shader handle identities against original PC resources and optionally PS4 DWARF.
Usage: python -B check_material_shader_handles.py probe-dir env-research.zip [DDOORBIS.elf]
The ELF check is pinned to the supplied 2016-12-21 executable; it reads named DIEs, not strings alone.
"""
import bisect, collections, hashlib, mmap, re, struct as s, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
source=Path(__file__).resolve().parents[2]/'Editor/Formats/MaterialSourceGraph.cs'
rows={int(h,16):(int(k),name,int(die,16)) for h,k,name,die in re.findall(r'case 0x([0-9a-f]+)u: if\(c.kind==(\d+)\)\{c.shaderObjectName="(\w+)";c.shaderObjectDwarfOffset=0x([0-9a-f]+);',source.read_text())}
assert len(rows)==40
root=Path(sys.argv[1]); resources={}
for f in sorted(root.glob('ddon-*.zip')):
    with zipfile.ZipFile(f) as z:
        for p in z.namelist():
            if p.endswith('.arc'):
                for (_,magic),b in unpack(z.read(p)).items():
                    if magic==b'MRL\0':resources[hashlib.sha256(b).digest()]=b
for f in [root/'unitymt-research-0.4.14.zip',Path(sys.argv[2])]:
    with zipfile.ZipFile(f) as z:
        for p in z.namelist():
            if p.lower().endswith('.mrl'):
                b=z.read(p);resources[hashlib.sha256(b).digest()]=b
counts=collections.Counter();handles=set();known=set()
def identify(tag,h):
    x=rows.get(h)
    return x if x and x[0]==tag&15 and h&4095==tag>>20 else None
for b in resources.values():
    nm,nt,_,to,mo=s.unpack_from('<5I',b,8)
    for i in range(nm):
        r=s.unpack_from('<15I',b,mo+60*i)
        for j in range(r[6]&4095):
            t,v,h=s.unpack_from('<3I',b,r[13]+12*j);assert h&4095==t>>20
            counts['commands']+=1;handles.add(h)
            if identify(t,h):
                counts['named']+=1;counts['kind '+str(t&15)]+=1;known.add(h)
                assert not identify(t^0x100000,h) and not identify(t^1,h)
                counts['negative guards']+=2
assert (len(resources),len(handles),len(known),counts['commands'],counts['named'])==(78,64,40,5919,5118)
print('PASS PC shader handle audit:',dict(counts),'distinct handles',len(handles),'named',len(known))
if len(sys.argv)>3:
    with open(sys.argv[3],'rb') as f, mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ) as m:
        assert hashlib.sha256(m).hexdigest()=='4236f598acc8f15893181455ed195e39dfa4dbfda4eeda8b56fcbd82312c63c0'
        I,A,S,E=0x294177e,0x2b995b42,0x2eb4dd2e,0x294177e+0x28081f4b
        def u(p,n):return int.from_bytes(m[p:p+n],'little')
        def leb(p):
            v=shift=0
            while True:
                b=m[p];p+=1;v|=(b&127)<<shift;shift+=7
                if b<128:return v,p
        units=[];p=I
        while p<E:units.append(p);p+=4+u(p,4)
        for h,(kind,name,offset) in rows.items():
            p=I+offset;cu=units[bisect.bisect_right(units,p)-1];code,p=leb(p);a=A+u(cu+6,4)
            while True:
                c,a=leb(a);assert c
                tag,a=leb(a);child=m[a];a+=1;attrs=[]
                while True:
                    attr,a=leb(a);form,a=leb(a)
                    if not attr:break
                    attrs.append((attr,form))
                if c==code:break
            assert tag==0x34 and not child
            vals={}
            for attr,form in attrs:
                if form==15:v,p=leb(p)
                else:
                    n={5:2,6:4,7:8,11:1,14:4,19:4}[form];v=u(p,n);p+=n
                vals[attr]=v
            assert m[S+vals[3]:m.find(b'\0',S+vals[3])].decode()==name and vals[28]==h
        print('PASS PS4 DWARF exact named constant identities:',len(rows))
