"""MFX input-layout framing and exact MOD handle/stride correlation.
Usage: python -B check_shader_input_layouts.py probe-dir env-research.zip DDOShaderPackage.mfx
Original resources are read only; no extracted data is emitted.
"""
import collections, struct as s, sys, zlib
from pathlib import Path
import check_model_source_graph as mod

def parse(b):
    assert b[:4]==b'MFX\0' and len(b)>=24
    n,st=s.unpack_from('<2I',b,12);n-=1
    assert 0<n<=4095 and 24+4*n<=st<len(b)
    offs=s.unpack_from(f'<{n}I',b,24)
    def name(rel):
        assert 0<rel<len(b)-st
        end=b.index(0,st+rel);assert 0<end-st-rel<=4096
        return b[st+rel:end].decode('utf8')
    layouts={}
    for slot,(p,end) in enumerate(zip(offs,offs[1:]+(st,)),1):
        assert 24<=end-p and end<=st
        no,_,typ,sw,_,_=s.unpack_from('<6I',b,p);assert sw>>16==slot
        if typ&255!=137:continue
        assert end-p>=32
        count,stride=s.unpack_from('<2H',b,p+24)
        assert count and stride and end-p==32+8*count
        elements=[]
        for j in range(count):
            sn,w=s.unpack_from('<2I',b,p+32+8*j);offset=(w>>22)&511
            assert offset<stride
            elements.append((name(sn),offset,w&0x3fffff,bool(w>>31)))
        label=name(no);h=(~zlib.crc32(label.encode())&0xfffff)<<12|slot
        assert h not in layouts
        layouts[h]=(label,stride,elements,p)
    return layouts

b=Path(sys.argv[3]).read_bytes(); layouts=parse(b)
assert len(layouts)==118 and sum(len(r[2]) for r in layouts.values())==791
assert sum(el[3] for r in layouts.values() for el in r[2])==3
counts=collections.Counter();models=0
for data in mod.models.values():
    version,bones,groups,mats=s.unpack_from('<4H',data,4);assert version==210
    mo=s.unpack_from('<I',data,48)[0]
    for i in range(groups):
        p=mo+48*i;stride=data[p+10];h=s.unpack_from('<I',data,p+20)[0]
        r=layouts[h];assert stride==r[1];counts[r[0]]+=1
    models+=1
assert models==93 and sum(counts.values())==559 and len(counts)==9
# Preserve the original distinction even when the established projection uses UV_Extend.
assert ('UV_Primary',16,0x1080,False) in layouts[0xa14e003c][2]
assert ('UV_Extend',20,0x1080,False) in layouts[0xa14e003c][2]
assert ('Joint',6,0x8c0,False) in layouts[0xa8fab018][2]
for r in layouts.values():
    p=r[3]
    for off,val in [(p+24,0),(p+32,0),(p+36,0x7fc00000)]:
        bad=bytearray(b);s.pack_into('<I',bad,off,val)
        try:parse(bad)
        except (AssertionError,ValueError,UnicodeError,s.error):pass
        else:raise AssertionError('accepted invalid layout mutation')
print('PASS',len(layouts),'input layouts, 791 descriptors,',models,'MOD files,',sum(counts.values()),'groups,',len(counts),'distinct handles; 354 mutations')
print(dict(sorted(counts.items())))
