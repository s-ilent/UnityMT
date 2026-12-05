"""PS4 shader-key arithmetic and explicitly hypothetical PC-state traversal.
Usage: python -B check_shader_key_research.py MFX SPKG [PS4_ELF] [PC_EXE]
No PC runtime key reconstruction claimed. No original assets written.
"""
import collections, hashlib, struct, sys, zlib
from pathlib import Path
mfx,spk=map(lambda p:Path(p).read_bytes(),sys.argv[1:3]); U=lambda b,p:struct.unpack_from('<I',b,p)[0]
assert mfx[:4]==b'MFX\0' and spk[:4]==b'SPK\0' and U(mfx,8)==U(spk,4)
mask=0xffffffff; namemask=0xfffff000
# Reference implementation uses zlib for the CRC and explicit byte packing for FNV.
def reduce(words):
    assert len(words)<=256
    crc=~zlib.crc32(b''.join(struct.pack('>I',w) for w in words))&mask
    h=0x811c9dc5
    for v in words:
        for c in struct.pack('<I',v^0x14da14da):h=((h*0x01000193)&mask)^c
    return crc<<32|h
# Independent table reducer models the actual assembly's per-byte shifts.
table=[]
for i in range(256):
    v=i
    for _ in range(8):v=(v>>1)^(0xedb88320 if v&1 else 0)
    table.append(v)
def table_reduce(words):
    crc=mask;h=0x811c9dc5
    for w in words:
        for shift in (24,16,8,0):crc=(crc>>8)^table[(crc^(w>>shift))&255]
        for shift in (0,8,16,24):h=(h*16777619&mask)^((w^0x14da14da)>>shift&255)
    return crc<<32|h
vectors=[([],0xffffffff811c9dc5),([0],0xdebb20e356fd02c5),([0x12345678],0xb5f6f16724938d65),([0x12345678,0x90abcdef],0xcd96d2aa581bd2f8),([0xa7d7d000,0x11111000,0x22222000,0x33333333],0xeea69ec2f42a87cd)]
for w,k in vectors:assert reduce(w)==table_reduce(w)==k
if len(sys.argv)>3:
    elf=Path(sys.argv[3]); assert hashlib.file_digest(elf.open('rb'),'sha256').hexdigest()=='4236f598acc8f15893181455ed195e39dfa4dbfda4eeda8b56fcbd82312c63c0'
    with elf.open('rb') as f:
        f.seek(0x1c1af20+0x4000);assert list(struct.unpack('<256I',f.read(1024)))==table
        # Actual VA, not stale ELF symbol labels (reported labels are +0xa0).
        signatures={0x127e170:'554889e54157415641554154534881ec08040000',0x127e31a:'b9c59d1c8131d285c0745e41b8da14da1441b90808000041ba10080000',0x127e340:'8bb495d0fbffff4431c6400fb6fec4e230f7dec46228f7dec1ee1869c99301000131f969c99301000131d969c9930100014431d969c99301000131f1',0x127d746:'e8250a0000898558feffff8b8d8cfeffff48898d50feffff48c1e1204189c54909cd',0x127c290:'89c6488b5f580fb73473498b1cf3488b5b104883e33f4883fb0275124489e941ffc5664189344e488b4f288b5730ff',0x127c2e0:'89c1488b77580fb70c4e498b34cb488b76104883e63f4883fe02741b4489ea41ffc56641890c568b4f30c1e116488b572848c1ea2a09',0x127f067:'488b572889f181e100f0ffff740689084883c00481e6ff0f000048c1e6044889',0x127f2b0:'410fb774550048c1e6048b74330885f6740a89304883c004418b0c2489cec1',0x127e1aa:'81e600f0ffff488d85d4fbffff89b5d0fb',0x127e202:'81e100f0ffff83c90389084883c00444',0x127e211:'4489004883c004'}
        for va,h in signatures.items():
            b=bytes.fromhex(h);f.seek(va+0x4000);assert f.read(len(b))==b
    print('PASS PS4 CRC table and',len(signatures),'original instruction signatures')
if len(sys.argv)>4:
    pe=Path(sys.argv[4]).read_bytes();assert hashlib.sha256(pe).hexdigest()=='01dc41a962ea93a66b28bde36a9c61eec18d38e9d8d91cdb3139a0cb24c784f6'
    print('PC executable literal counts: salt',pe.count(struct.pack('<I',0x14da14da)),'FNV basis',pe.count(struct.pack('<I',0x811c9dc5)))
# Raw MFX definitions, not the deduplicated source graph.
st=U(mfx,16);records=[None];passes=[]
for i in range(1,U(mfx,12)):
    p=U(mfx,20+4*i);name=mfx[st+U(mfx,p):].split(b'\0',1)[0].decode();h=(~zlib.crc32(name.encode())&0xfffff)<<12|i;k=U(mfx,p+8)&255
    deps=struct.unpack_from(f'<{U(mfx,p+28)>>10&511}H',mfx,U(mfx,p+52)) if k==2 else ()
    records.append((name,h,k,deps))
    if k==7:
        for j in range(U(mfx,p+24)&65535):
            w=struct.unpack_from('<10I',mfx,p+28+40*j);passes.append((name,mfx[st+w[8]:].split(b'\0',1)[0].decode(),w[:6]))
so=lambda p:36+U(spk,p)
key_variants={lo|hi<<32:v for lo,hi,_,v in struct.iter_unpack('<4I',spk[so(56):U(spk,32)]) if lo or hi}
keys=set(key_variants)
variants=list(struct.iter_unpack('<9I',spk[0x4040:so(36)]))
assert len(variants)==4876
matched=set()
inputs=list(struct.iter_unpack('<6I',spk[so(44):so(48)]));assert (len(records)-1,len(passes),len(inputs),len(keys))==(2904,248,76,5568)
parts={i:([d for d in r[3] if records[d][2]==2],[d for d in r[3] if records[d][2]!=2]) for i,r in enumerate(records) if i and r[2]==2}
assert (sum(len(a) for a,b in parts.values()),sum(len(b) for a,b in parts.values()),max(len(a) for a,b in parts.values()),max(len(b) for a,b in parts.values()))==(1565,826,21,16)
# Three explicitly hypothetical default state arrays; no inference of live state.
# In particular an MRL selection handle need not equal the runtime hash word.
def stream(roots,layout,state,encode_targets):
    out=[v|i for i,v in enumerate(layout[:4]) if v]
    out.append(encode_targets)
    def visit(h,active):
        if not h:return
        i=h&4095;assert i in parts and i not in active
        if h&namemask:out.append(h&namemask)
        fn,res=parts[i]
        for d in fn:visit(state[d],active+(i,))
        for d in res:
            if state[d]:out.append(state[d])
    for j in (0,3,4,2,1,5):
        h=roots[j]
        if h:assert records[h&4095][1]==h;visit(h,())
    assert len(out)<=256
    return out
for mode in range(3):
    state=[0]+[r[1] if r[2]==2 else (0 if mode==0 else r[1] if mode==1 else r[1]&namemask) for r in records[1:]]
    attempts=hits=lowhits=highhits=maxwords=0
    lows={k&mask for k in keys};highs={k>>32 for k in keys}
    for tn,pn,roots in passes:
        for layout_index,layout in enumerate(inputs):
            words=stream(roots,layout,state,0);k=reduce(words);assert k==table_reduce(words)
            attempts+=1;hits+=k in keys;lowhits+=(k&mask) in lows;highhits+=(k>>32) in highs;maxwords=max(maxwords,len(words))
            if k in keys:
                variant=key_variants[k]
                assert variants[variant][6]==layout_index
                matched.add((tn,pn,layout_index,k,variant))
            if mode==1 and tn=='TSystem' and pn=='Copy' and layout==inputs[0]:
                assert words==[0xa7d7d000,0,0x90bc8000,0xee329000,0x95184000,0x0af34338] and k==0x729d91624b74292e
    assert (attempts,hits,lowhits,highhits)==(18848,[4,4,7][mode],[4,4,7][mode],[4,4,7][mode]),(mode,attempts,hits,lowhits,highhits)
    print('PASS candidate mode',mode,attempts,'streams;',hits,'full key matches;',lowhits,'low-half matches;',highhits,'high-half matches; max words',maxwords)
print('PASS 1565 function and 826 non-function dependency partition entries; 56544 explicitly hypothetical PC candidates with encode_targets=0')

# Seven distinct positive keys; all 15 mode-specific hits share the original input index.
expected={
    ('TSky','StarrySkyColor',47,0x3294302464ec52be,1091),
    ('TSoftBody','InitPosition',65,0x316128481f4d2a91,1068),
    ('TSoftBody','SolveEdgeConst2',65,0xce46faa098f90637,4021),
    ('TSoftBody','ToLocalSpace',65,0xf03edd0dc339ec64,4600),
    ('TSystem','Clear',73,0xc52789ac77752161,3865),
    ('TSystem','ClearMRT2',73,0xab80c8eeabaf0102,3385),
    ('TSystem','ClearStencilRouting',47,0xafea2039626e522,256),
}
assert matched==expected,(matched,expected)
for tn,pn,li,k,vi in sorted(matched):
    print(f"PASS {tn}/{pn}: layout {li}, key {k:016x}, variant {vi}")
