"""MFX name, handle and two common constant-buffer layouts, checked against MRL.
Usage: python -B check_shader_package.py probe-dir env-research.zip DDOShaderPackage.mfx
No package data is written. Suffix sharing in the name table is intentional.
"""
import collections, hashlib, struct as s, sys, zlib
from pathlib import Path
# The old audit takes an optional ELF as argv[3]; don't pass the MFX as ELF.
package_path=Path(sys.argv.pop(3))
import check_material_shader_handles as base

def parse(b):
    assert b[:4]==b'MFX\0' and len(b)>=24
    rev,_,count,st,_=s.unpack_from('<5I',b,4)
    n=count-1
    assert rev==0x214035 and 0<n<=4095 and 24+4*n<=st<len(b) and b[st]==0
    offs=s.unpack_from(f'<{n}I',b,24)
    assert offs[0]==24+4*n
    def name(rel):
        assert 0<rel<len(b)-st
        end=b.index(0,st+rel)
        assert 0<end-st-rel<=4096
        return b[st+rel:end].decode('utf8')
    records={}; names=set()
    for slot,(p,end) in enumerate(zip(offs,offs[1:]+(st,)),1):
        assert p%4==end%4==0 and 24<=end-p and end<=st
        no,_,typ,slotword,_,_=s.unpack_from('<6I',b,p)
        assert slotword>>16==slot
        label=name(no);assert label not in names;names.add(label)
        h=(~zlib.crc32(label.encode())&0xfffff)<<12|slot
        members=[]; words=0
        if label in ('$Globals','CBMaterial'):
            words,nm,_,table,defaults=s.unpack_from('<HH3I',b,p+24)
            assert (words,nm)==((88,36) if label=='$Globals' else (32,7))
            assert table==p+40 and table+28*nm<=defaults and defaults+4*words==end
            last=0
            for j in range(nm):
                no,_,ty,_,layout,_,_=s.unpack_from('<7I',b,table+28*j)
                start=(layout>>8)&65535; cols=(ty>>4)&15;rows=(ty>>8)&15;arrays=ty>>20
                assert ty&15==1 and 1<=cols<=4 and 1<=rows<=4 and 1<=arrays<=16
                size=cols*rows*arrays;assert last<=start and start+size<=words;last=start+size
                members.append((name(no),start,size))
        records[h]=(label,typ&255,words,members)
    return records

b=package_path.read_bytes();print('MFX SHA256',hashlib.sha256(b).hexdigest()); records=parse(b);assert len(records)==2904
assert records[0x7b2c216e][0]=='$Globals' and records[0x6c80120e][0]=='CBMaterial'
assert ('fTransparency',3,1) in records[0x6c80120e][3]
assert ('fAlbedoColor',1,3) in records[0x7b2c216e][3]
counts=collections.Counter();objects=set();selections=set();pairs=set()
for m in base.resources.values():
    nm,nt,_,to,mo=s.unpack_from('<5I',m,8)
    for i in range(nm):
        r=s.unpack_from('<15I',m,mo+60*i); cmds=[s.unpack_from('<3I',m,r[13]+12*j) for j in range(r[6]&4095)]
        starts=sorted(set(v for t,v,h in cmds if t&15==1))
        for t,v,h in cmds:
            k=t&15;assert h&4095==t>>20 and records[h][1]==[2,0,3,1][k]
            counts['objects']+=1;objects.add(h)
            if k==0:
                assert records[v][1]==2;counts['selections']+=1;selections.add(v);pairs.add((h,v))
        for a,z in zip(starts,starts[1:]+[r[2]]):
            hs={h for t,v,h in cmds if t&15==1 and v==a}
            if len(hs)!=1:continue
            label,typ,words,mem=records[next(iter(hs))]
            if not mem:continue
            assert z-a==4*words
            counts[label+' spans']+=1;counts['member instances']+=len(mem);counts['member words']+=sum(n for _,_,n in mem)
            for _,start,n in mem:assert r[13]+a+4*(start+n)<=r[13]+z<=len(m)
assert (counts['objects'],counts['selections'],len(objects),len(selections),len(pairs))==(5919,4543,64,59,66)
assert counts['$Globals spans']==232 and counts['CBMaterial spans']==232
print('PASS MFX names and member layouts',dict(counts),'distinct handles',len(objects),len(selections))
for h in (0x7b2c216e,0x6c80120e):print(records[h][0],len(records[h][3]),'members',sum(n for _,_,n in records[h][3]),'of',records[h][2],'words')
# Invalid header, table boundary, slot, name bounds and truncation.
for off,val in [(4,0),(12,0),(16,len(b)),(24,0),(24,24+4*2904+4),(24+4*2904+12,0),(24+4*2904,len(b))]:
    bad=bytearray(b);s.pack_into('<I',bad,off,val)
    try:parse(bytes(bad))
    except (AssertionError,ValueError,UnicodeError,s.error):pass
    else:raise AssertionError(f'mutation accepted at {off}')
try:parse(b[:100])
except (AssertionError,ValueError,s.error):pass
else:raise AssertionError('truncation accepted')
print('PASS 8 malformed MFX cases')
