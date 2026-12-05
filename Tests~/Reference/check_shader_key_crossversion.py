"""DD136: verify original DMC4SE PC shader-key symbols and instructions.
Usage: python -S -B check_shader_key_crossversion.py MASTER_DIR ROM_DIR [DDON_PC_EXE]
Inputs are extracted originals (MTF04/MTF05). No binaries are produced or distributed.
"""
import hashlib, math, re, struct, sys
from collections import Counter
from pathlib import Path

def sha(b): return hashlib.sha256(b).hexdigest()
def u32(b,p): return struct.unpack_from("<I",b,p)[0]

def pe_reader(b):
    p=u32(b,60)
    assert b[p:p+4]==b"PE\0\0"
    n=struct.unpack_from("<H",b,p+6)[0]
    opt=struct.unpack_from("<H",b,p+20)[0]
    assert struct.unpack_from("<H",b,p+24)[0]==0x10b
    base=u32(b,p+52)
    sections=[]
    for i in range(n):
        off=p+24+opt+40*i
        va,rs,ro=struct.unpack_from("<III",b,off+12)
        assert ro+rs<=len(b)
        sections.append((b[off:off+8].rstrip(b"\0"),va,ro,rs))
    def read(va,n):
        for _,rva,ro,rs in sections:
            off=va-base-rva
            if 0<=off and off+n<=rs: return b[ro+off:ro+off+n]
        raise ValueError(hex(va))
    return base,sections,read

def msf_reader(b):
    assert b.startswith(b"Microsoft C/C++ MSF 7.00")
    bs,_,_,dsz,_,bmap=struct.unpack_from("<6I",b,32)
    def pages(n): return (n+bs-1)//bs
    def join(pp,n): return b"".join(b[i*bs:(i+1)*bs] for i in pp)[:n]
    directory=join(struct.unpack_from("<%dI"%pages(dsz),b,bmap*bs),dsz)
    n=u32(directory,0)
    sizes=struct.unpack_from("<%dI"%n,directory,4)
    off=4+4*n
    streams=[]
    for size in sizes:
        k=0 if size==0xffffffff else pages(size)
        pp=struct.unpack_from("<%dI"%k,directory,off)
        streams.append((size,pp))
        off+=k*4
    return lambda i:join(streams[i][1],streams[i][0])

def shader_module(get):
    b=get(3)
    end=64+u32(b,24)
    p=64
    matches=[]
    while p<end:
        sid=struct.unpack_from("<H",b,p+34)[0]
        sz=u32(b,p+36)
        a=p+64
        e=b.index(0,a)
        n=b.index(0,e+1)
        if b"sshader2.obj" in b[a:e].lower():
            matches.append((sid,sz))
        p=(n+4)&~3
    assert p==end and len(matches)==1
    sid,sz=matches[0]
    s=get(sid)
    assert u32(s,0)==4 and sz<=len(s)
    records=[]
    p=4
    while p<sz:
        n,k=struct.unpack_from("<HH",s,p)
        assert n>=2 and p+2+n<=sz
        records.append((p,k,s[p+4:p+2+n]))
        p+=2+n
    assert p==sz
    return sid,records

def verify_params(records,name,expected_offset):
    matches=[i for i,(_,k,d) in enumerate(records)
             if k in (0x110f,0x1110) and d[35:].split(b"\0")[0]==b"sShader2::"+name.encode()]
    assert len(matches)==1
    i=matches[0]
    proc_off,_,proc=records[i]
    code_off=u32(proc,28)
    assert struct.unpack_from("<H",proc,32)[0]==1
    fields=[]
    for off,k,d in records[i+1:]:
        if k==6: break
        if k==0x110b and d[8:].split(b"\0")[0]==b"encode_targets":
            fields.append((off,*struct.unpack_from("<iI",d)))
    assert len(fields)==1 and fields[0][1:]==(expected_offset,0x75)
    return proc_off,code_off,fields[0][0]

# File identities and original VA anchors for the two supplied builds.
builds=[
 ("Master", "MasterReleaseDX10", "4f48492cb4a2576b96eff84399fd43f9988521e08a725cd015a51e2583ff2dbe",
  "f7d25dc0fcea2893a1cf650b9ac4e1edbca6c3108a667e2e7dd91cc2ce83ab8d",
  "135710fc62f1cee2d6ae31a72d84d3af6c3daacfef048650207acd63dd42ceb3",
  0xc2d520,0xc2acc0,0xf78f40,0xc2b980,0xc2e870),
 ("ROM", "ROMReleaseDX10", "ea54cfd40bf46beaa139ab68432709546a616859e6bc26e479ca1d69e0178fdd",
  "d472925b2c150b6e57d686eaa41cb4a7646bfe1e7ab633fac648d2351c17ccdf",
  "7757a68347f317b322e7017311a591094c4253d542db0e7c9171b85f66a03ad8",
  0xd4b4e0,0xd48720,0x11b2fd8,0xd493e0,0xd4c310)
]
# Verify the complete, identical machine-code FNV routine in both binaries.
fnv_code=bytes.fromhex("8b44240c568b74240cc1ee0233d285f6745853578b7c2410eb068d9b000000008b0c9769c09301000181f1da14da140fb6d933d869db930100018bc1c1e80825ff00000033d869db930100018bc1c1e81025ff00000033c369c093010001c1e9184233c13bd672b85f5b5ec20c00")
table=[]
for i in range(256):
    x=i
    for _ in range(8): x=(x>>1)^(0xedb88320 if x&1 else 0)
    table.append(x)
for folder,build in zip(sys.argv[1:3],builds):
    name,stem,exesha,pdbsha,mapsha,calc,hfun,crc,create,request=build
    folder=Path(folder)
    exe=(folder/"DevilMayCry4SpecialEdition.exe").read_bytes()
    pdb=(folder/("Devil4_"+stem+".pdb")).read_bytes()
    mp=(folder/("Devil4_"+stem+".map")).read_bytes()
    assert (sha(exe),sha(pdb),sha(mp))==(exesha,pdbsha,mapsha)
    base,sections,read=pe_reader(exe)
    assert base==0x400000 and read(hfun,len(fnv_code))==fnv_code
    assert struct.unpack("<256I",read(crc,1024))==tuple(table)
    # Load fourth parameter, emit it once unconditionally before pass roots.
    assert read(calc+0x6e,7)==bytes.fromhex("8b8c2424040000")
    assert read(calc+0x83,5)==bytes.fromhex("89088b0e83")
    # Hash seed + call target.
    assert read(calc+0x176,5)==bytes.fromhex("68c59d1c81")
    call=calc+0x18a
    assert read(call,1)==b"\xe8" and call+5+struct.unpack("<i",read(call+1,4))[0]==hfun
    # Verify exact linker map addresses and module-local PDB parameter records.
    sid,records=shader_module(msf_reader(pdb))
    for symbol,va,argoff in [("calcShaderID",calc,16),("createShaderKey",create,28),("requestShader",request,20)]:
        pat=rb"\?"+symbol.encode()+rb"@sShader2@@\S+\s+([0-9A-Fa-f]{8})\s+f\s+XFramework:sShader2.obj"
        m=re.search(pat,mp)
        assert m and int(m.group(1),16)==va
        proc,code,field=verify_params(records,symbol,argoff)
        assert base+0x1000+code==va
        print(f"PASS {name} {symbol} VA {va:08x}, PDB stream {sid} proc {proc:x}, encode_targets record {field:x}")
    print(f"PASS {name} full FNV routine, 256 CRC words, fourth parameter emission")
    del exe,pdb,mp,records,read
if len(sys.argv)>3:
    b=Path(sys.argv[3]).read_bytes()
    assert sha(b)=="01dc41a962ea93a66b28bde36a9c61eec18d38e9d8d91cdb3139a0cb24c784f6"
    _,sections,_=pe_reader(b)
    for name,va,ro,rs in sections:
        if name==b".text" and rs:
            entropy=-sum((c/rs)*math.log2(c/rs) for c in Counter(b[ro:ro+rs]).values())
            print(f"DDON .text RVA {va:x}: entropy {entropy:.3f} bits/byte (packing/transformation candidate only)")
