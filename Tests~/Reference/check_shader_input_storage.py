"""Audit descriptor bit fields and CPU reader storage sizes against original PC MFX.
Usage: python -B check_shader_input_storage.py DDOShaderPackage.mfx [DDOORBIS.elf]
Optional ELF checks read original tables and dispatch addresses; no executable code is run.
"""
from pathlib import Path
import hashlib
exec(Path(__file__).with_name('check_shader_vertex_annotations.py').read_text())
sizes=(0,4,2,2,2,2,2,1,1,1,1,4,4,1,4)
components=(0,1,1,1,1,1,1,1,1,1,1,3,3,1,4)
names=(None,'F32','F16','S16','U16','S16N','U16N','S8','U8','S8N','U8N','SCMP3N',None,'U8NL','COLOR4N')
def shape(w,stride):
    f=w>>6&31;n=w>>11&127;start=w>>18&15;off=w>>22&511
    if not 0<f<len(sizes) or not n or off+n*sizes[f]>stride:return None
    return f,n,start,off,n*sizes[f],n*components[f]
counts=c.Counter();negative=0
for name,stride,els in layouts:
    for i,(label,off,alt,w) in enumerate(els):
        full=w|(off<<22)|(alt<<31);fmt,n,start,o,width,result=shape(full,stride)
        assert o==off
        if name in matched:
            ann=matched[name][i];assert names[fmt]==ann[2].upper();assert ann[4]<0 or ann[4]==start;counts['annotation matches']+=1
        counts.update({'descriptors':1,'stored words':n,'decoded components':result,'nonzero start':bool(start)})
        for bad in [full&~(31<<6), full&~(127<<11), (full&~(511<<22))|(511<<22)]:
            assert shape(bad,stride) is None;negative+=1
assert counts=={'descriptors':791,'annotation matches':762,'stored words':1798,'decoded components':1883,'nonzero start':16},counts
if len(sys.argv)>2:
    import mmap
    with open(sys.argv[2],'rb') as f,mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ) as m:
        assert hashlib.sha256(m).hexdigest()=='4236f598acc8f15893181455ed195e39dfa4dbfda4eeda8b56fcbd82312c63c0'
        assert s.unpack_from('<15I',m,0x1c1cdb0+0x4000)==sizes
        assert s.unpack_from('<15I',m,0x1c1cd70+0x4000)==components
        base=0x115d7bc
        assert tuple(base+x for x in s.unpack_from('<14i',m,base+0x4000))==(0x115d1ca,0x115d217,0x115d2d1,0x115d31e,0x115d36e,0x115d3ce,0x115d41e,0x115d470,0x115d4c0,0x115d520,0x115d580,0x115d63a,0x115d6e8,0x115d755)
        assert s.unpack_from('<7I',m,0x1f6848c+0x4000)==tuple(s.unpack('<I',s.pack('<f',v))[0] for v in (1/1023,1/511,1/255,1.001,1/127,1/65535,1/32767))
        print('PASS original PS4 size/count tables, dispatch and seven normalization constants')
print('PASS PC input storage:',dict(counts),'invalid shapes',negative)
