"""Audit PS4-backend translations of PC sampler/stencil codes, not PC GPU enums.
Usage: python -B check_shader_state_translation.py DDOShaderPackage.mfx [DDOORBIS.elf]
"""
import collections as c, hashlib, mmap, struct as s, sys
from pathlib import Path
stencil=(0,1,4,5,6,7,8,9)
address=(0,1,2,6,3)
# Original sampler switch cases observed in PC. (XY min, XY mag, Z/mip, compare)
filters={0:(0,0,1,False),6:(1,1,1,False),7:(1,1,2,False),8:(3,3,2,False),15:(1,1,1,True)}
def mask(v):
    mi,ma,mip,compare=v
    return mi<<22|ma<<20|mip<<24|mip<<26
b=Path(sys.argv[1]).read_bytes();n,st=s.unpack_from('<2I',b,12);offs=s.unpack_from(f'<{n-1}I',b,24)
freq=c.Counter();wrap=c.Counter();ops=c.Counter();lod={};names={}
for p,end in zip(offs,offs[1:]+(st,)):
    k=b[p+8]
    if k not in (3,5,10):continue
    name=b[st+s.unpack_from('<I',b,p)[0]:].split(b'\0',1)[0].decode();w,v=s.unpack_from('<2I',b,p+24)
    if k==5:
        values=(w>>23&15,w>>27&15,v&15,v>>8&15,v>>12&15,v>>16&15)
        ops.update(values);names[name]=tuple(stencil[x] for x in values)
    else:
        code=w&255;freq[code]+=1;axes=tuple(w>>i&7 for i in (8,11,14));wrap.update(axes)
        names[name]=(mask(filters[code]),filters[code][3],tuple(address[i] for i in axes));lod[name]=s.unpack('<f',s.pack('<I',v))[0]
assert freq=={0:12,6:11,7:28,8:5,15:1} and wrap=={0:63,2:101,3:7} and ops=={0:218,2:14,6:8}
assert names['SSPoint']==(0x05000000,False,(2,2,2))
assert names['SSBorderPoint'][2]==(6,6,6) and names['SSLinearMipPoint'][0]==0x05500000
assert names['SSShadowDepthComp']==(0x05500000,True,(2,2,2))
assert names['DSZWriteStencilWrite'][2]==4 and names['DSGUIStencilUpdate'][2]==8
assert c.Counter(lod.values())=={0.:51,1.:1,2.:1,3.:1,4.:1,5.:1,-16.:1}
assert all(lod['SSEnvMapLODBias'+str(i)]==i for i in range(1,6)) and lod['SSShadowVarianceMIP0']==-16
# Unknown values have no translation; original fields are not discarded.
assert sum(i>=len(stencil) for i in range(16))==8
assert sum(i>=len(address) for i in range(8))==3
assert sum(i not in filters for i in range(256))==251
print('PASS PC state translations:',sum(ops.values()),'stencil',sum(wrap.values()),'address',sum(freq.values()),'filter;',len(lod),'LOD biases')
if len(sys.argv)>2:
    with open(sys.argv[2],'rb') as f,mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ) as m:
        assert hashlib.sha256(m).hexdigest()=='4236f598acc8f15893181455ed195e39dfa4dbfda4eeda8b56fcbd82312c63c0'
        def read(va,length):return m[va+0x4000:va+0x4000+length]
        assert s.unpack('<8I',read(0x1c1cd50,32))==stencil
        assert s.unpack('<5I',read(0x1c1df10,20))==address
        # Confirm original RIP-relative references to both tables.
        for va,table in ((0x115b8d3,0x1c1cd50),(0x134985a,0x1c1df10)):
            ins=read(va,7);assert ins[:2]==b'\x48\x8d' and va+7+s.unpack_from('<i',ins,3)[0]==table
        # Original switch dispatch and the five distinct case targets.
        base=0x13499ec
        targets=[base+x for x in s.unpack('<18i',read(base,72))]
        assert [targets[i] for i in filters]==[0x134961c,0x13496be,0x13496dd,0x13496eb,0x134972f]
        # Derive the filter bit masks by reading the branch's immediate stores.
        # Shared tails: case 0 -> 0x134963a, 7/8 -> 0x13496f7,
        # 15 -> 0x1349765. The final common code shifts the mip value twice.
        assert read(0x1349984,12)==bytes.fromhex('89d0c1e01a0b45ccc1e21809')
        for code,mi,ma,mip,cmp in [(0,0,0,1,False),(6,1,1,1,False),(7,1,1,2,False),(8,3,3,2,False),(15,1,1,1,True)]:
            # Immediate stores to EDX (min bits), stack -0x34 (mag), -0x30 (mip).
            target=targets[code];head=read(target,32)
            if code!=0:assert head[:5]==b'\xba'+s.pack('<I',mi<<22)
            if code==0:
                assert read(target,14)==bytes.fromhex('c745d400000000c745d001000000')
                assert read(0x134963a,7)==bytes.fromhex('c745cc00000000')
            else:
                assert b'\xc7\x45\xcc'+s.pack('<I',ma<<20) in head
                mip_at={6:0x13496ca,7:0x13496f7,8:0x13496f7,15:0x134973b}[code]
                assert read(mip_at,7)==b'\xc7\x45\xd0'+s.pack('<I',mip)
            assert filters[code]==(mi,ma,mip,cmp)
        assert read(0x1349765,5)==bytes.fromhex('b0018945d4')
        for va in (0x134961c,0x13496d1,0x13496fe):
            assert read(va,7)==bytes.fromhex('c745d400000000')
        # Technique setter really writes requested pass byte and authored handle.
        assert read(0x116921a,4)==bytes.fromhex('418b4514')
        assert read(0x1169251,7)==bytes.fromhex('418986d8020000')
        assert read(0x1169262,4)==bytes.fromhex('48c1e728')
    print('PASS PS4 translation tables, filter switch cases and technique/pass writes')
