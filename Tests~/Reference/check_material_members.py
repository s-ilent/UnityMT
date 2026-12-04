"""Audit candidate PC MRL member windows; optionally verify PS4 accessor evidence.
Usage: python -B check_material_members.py probe-dir env-research.zip [DDOORBIS.elf]
No game data is exported. Member names are PS4 evidence, not PC reflection.
"""
import bisect, collections, hashlib, math, mmap, re, struct as s, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
ROOT=Path(__file__).resolve().parents[2]
# Named handle, original DWARF DIE, explicit PS4 call-site address, call target.
MEMBERS=[('fAlbedoColor',0x5b801801,0x1dfdebd,0x8754f,0x116ac60,4,3),
 ('fAlbedoBlendColor',0x5b804c01,0x1dfdeab,0x88301,0x116ad30,16,4),
 ('fDetailNormalPower',0x5b808001,0x1dfdf16,0x8f6bf,0x116ace0,32,1),
 ('fSpecularColor',0x5b828801,0x1dfde99,0x87482,0x116ac60,160,3),
 ('fShininess',0x5b82b001,0x1dfdf28,0x8f6d9,0x116ace0,172,1),
 ('fEmissionColor',0x5b82c801,0x1dfddfa,0x87526,0x116ac60,176,3)]
MATERIAL_MEMBERS=[('fDiffuseColor',0x83800801,0x1dfde87,0,3),
 ('fReflectiveColor',0x83804801,0x1dfddd6,16,3)]
source=(ROOT/'Editor/Formats/MaterialSourceGraph.cs').read_text()
actual=[(n,int(h,16),int(d,16)) for n,h,d in re.findall(r'Local\("(\w+)",0x([0-9a-f]+)u,0x([0-9a-f]+)\);',source)]
assert actual==[x[:3] for x in MEMBERS]
for _,h,_,_,_,off,n in MEMBERS:assert ((h>>12)&1023)*4==off and ((h>>10)&3)+1==n
actual_material=[(name,int(h,16),int(d,16),int(off),int(n)) for name,h,off,n,d in re.findall(r'Add\("(f\w+)",0x([0-9a-f]+)u,(\d+),(\d+),0x([0-9a-f]+),',source)]
assert actual_material==MATERIAL_MEMBERS
for _,h,_,off,n in MATERIAL_MEMBERS:assert ((h>>12)&1023)*4==off and ((h>>10)&3)+1==n

def members(handles,length):
    if not handles or len(set(handles))!=1:return []
    if handles[0]==0x7b2c216e and length==352:return [(x[0],x[5],x[6]) for x in MEMBERS]
    if handles[0]==0x6c80120e and length==128:return [('BaseColor (accessor)',0,4)]+[(x[0],x[3],x[4]) for x in MATERIAL_MEMBERS]
    return []

root=Path(sys.argv[1]);resources={}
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
counts=collections.Counter()
for b in resources.values():
    nm,nt,_,to,mo=s.unpack_from('<5I',b,8)
    for i in range(nm):
        r=s.unpack_from('<15I',b,mo+60*i);o,size=r[13],r[2];refs=collections.defaultdict(list)
        for j in range(r[6]&4095):
            t,v,h=s.unpack_from('<3I',b,o+12*j)
            if t&15==1:
                assert h&4095==t>>20 and v%16==0 and 12*(r[6]&4095)<=v<size
                refs[v].append(h)
        starts=sorted(refs)
        for a,z in zip(starts,starts[1:]+[size]):
            fields=members(refs[a],z-a)
            if not fields:continue
            counts['CBLocal' if refs[a][0]==0x7b2c216e else 'CBMaterial']+=1
            for name,off,n in fields:
                assert off>=0 and off+4*n<=z-a and o+z<=len(b)
                vals=s.unpack_from('<'+'f'*n,b,o+a+off)
                counts['fields']+=1;counts['components']+=n
                counts['nonfinite components']+=sum(not math.isfinite(x) for x in vals)
            for bad in (z-a-4,z-a+4):assert not members(refs[a],bad);counts['negative size cases']+=1
            assert not members(refs[a]+[0x12345678],z-a);counts['negative alias cases']+=1
assert len(resources)==78 and counts['CBLocal']==232 and counts['CBMaterial']==232 and counts['fields']==2088 and counts['components']==5800 and counts['nonfinite components']==0
print('PASS PC MRL candidate member windows:',dict(counts))

if len(sys.argv)>3:
    with open(sys.argv[3],'rb') as f,mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ) as m:
        assert hashlib.sha256(m).hexdigest()=='4236f598acc8f15893181455ed195e39dfa4dbfda4eeda8b56fcbd82312c63c0'
        # Exact instruction sequences: buffer fetch, BEXTR offset and vector width,
        # and direct first-four-float CBMaterial accessor. Addresses are .text VAs,
        # not the inconsistent symbol labels printed by objdump on this ELF.
        code=lambda a,n:m[a+0x4000:a+0x4000+n]
        for a,h in [(0x116ac1d,'be6e212c7be869bdffff4885c07414b90c0a0000c4e270f7cb'),
                    (0x116ac6d,'be6e212c7be819bdffff4885c07439b90a020000c4c270f7ceffc1ba0c0a0000c4c268f7d6'),
                    (0x116ace8,'be6e212c7be89ebcffffc5f857c04885c0740fb90c0a0000c4e270f7cb'),
                    (0x1166949,'be0e12806ce83d0000004885c07426c5fa1003c5fa1100c5fa104304c5fa114004c5fa104308c5fa114008c5fa10430cc5fa11400c'),
                    (0x1166aab,'be0e12806c4889c7e8d8feffff4885c07408c5f81000c5f81103')]:
            expected=bytes.fromhex(h);assert code(a,len(expected))==expected,hex(a)
        I,A,S,E=0x294177e,0x2b995b42,0x2eb4dd2e,0x294177e+0x28081f4b
        def u(p,n):return int.from_bytes(m[p:p+n],'little')
        def leb(p):
            v=shift=0
            while True:
                b=m[p];p+=1;v|=(b&127)<<shift;shift+=7
                if b<128:return v,p
        units=[];p=I
        while p<E:units.append(p);p+=4+u(p,4)
        for name,h,offset,site,target,_,_ in MEMBERS:
            assert code(site,5)==b'\xbe'+s.pack('<I',h)
            assert any(code(a,1)==b'\xe8' and a+5+s.unpack('<i',code(a+1,4))[0]==target for a in range(site+5,site+20))
        for a,h in [
            (0x88120,'be0e12806c4c89ffe863e80d01'),
            (0x88147,'c78534ffffff01088083'),
            (0x88163,'c5fa1003c5fa118540ffffffc5fa104304c5fa118544ffffffc5fa104308c5fa118548ffffff'),
            (0x88208,'c78574ffffff01488083'),
            (0x88219,'c5fa104310c5fa114580c5fa104314c5fa114584c5fa104318c5fa114588'),
            (0x116ad38,'be6e212c7be84ebcffff4885c07410b90c0a0000c4e270f7cb488d0488'),
            (0x8839e,'b80a020000c4e278f7c6ffc0b90c0a0000c4e270f7ce4c89ea660f1f840000000000c5fa100289cec5fa1104b3ffc14883c204ffc875eb')]:
            expected=bytes.fromhex(h);assert code(a,len(expected))==expected,hex(a)
        for name,h,offset in [x[:3] for x in MEMBERS]+[x[:3] for x in MATERIAL_MEMBERS]:
            p=I+offset;cu=units[bisect.bisect_right(units,p)-1];c,p=leb(p);a=A+u(cu+6,4)
            while True:
                ac,a=leb(a);assert ac
                tag,a=leb(a);child=m[a];a+=1;attrs=[]
                while True:
                    attr,a=leb(a);form,a=leb(a)
                    if not attr:break
                    attrs.append((attr,form))
                if c==ac:break
            assert tag==0x34 and not child
            vals={}
            for attr,form in attrs:
                if form==15:v,p=leb(p)
                else:
                    n={5:2,6:4,7:8,11:1,14:4,19:4}[form];v=u(p,n);p+=n
                vals[attr]=v
            assert m[S+vals[3]:m.find(b'\0',S+vals[3])].decode()==name and vals[28]==h
        print('PASS PS4 eight named member DIEs, six direct accessor call sites and CBMaterial read/write instruction sequences')
