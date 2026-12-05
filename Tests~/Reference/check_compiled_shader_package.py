"""Audit SPK v36 DX9 SM3 stream framing and CTAB reflection headers.
Usage: python -B check_compiled_shader_package.py root.arc DDOShaderPackage.mfx
Also accepts extracted .spkg or the supplied ddon-research.zip. No asset output.
"""
from pathlib import Path
import collections as c,struct as s,sys,zlib,zipfile
from ddon_inn_probe import decryptor
path=Path(sys.argv[1]);b=path.read_bytes()
if b[:2]==b'PK':
    with zipfile.ZipFile(path) as z:b=z.read('root.arc')
if b[:4]==b'ARCC':
    assert s.unpack_from('<H',b,4)[0]==7;dec=decryptor();matches=[]
    for i in range(s.unpack_from('<H',b,6)[0]):
        path,typ,size,flags,off=s.unpack('<64s4I',dec(b[8+i*80:88+i*80]))
        if typ!=0x02358e1a:continue
        assert path.split(b'\0',1)[0]==b'sc\\DX9\\root'
        data=zlib.decompress(dec(b[off:off+size]));assert len(data)==flags&0x1fffffff;matches.append(data)
    assert len(matches)==1;b=matches[0]
b=bytearray(b);u=lambda p:s.unpack_from('<I',b,p)[0]
assert b[:4]==b'SPK\0' and s.unpack_from('<H',b,8)[0]==0x24
mfx=Path(sys.argv[2]).read_bytes();assert mfx[:4]==b'MFX\0' and u(4)==s.unpack_from('<I',mfx,8)[0]==0x4363cdf4
vs,ps=s.unpack_from('<2H',b,12);length,start=s.unpack_from('<2I',b,28)
assert (vs,ps,length,start)==(1502,1397,6797036,460312) and start+length==len(b)
counts=c.Counter();names=c.Counter();regsets=c.Counter();creators=c.Counter();targets=c.Counter();shapes=c.Counter();programs=[]

def frame(p,limit,expected):
    assert p+8<=limit and u(p)==expected;p+=4;ins=0;ctabs=[]
    while p+4<=limit:
        w=u(p);op=w&65535
        if w==0xffff:return p+4,ins,ctabs
        assert op!=0xffff
        words=w>>16&32767 if op==0xfffe else w>>24&15
        end=p+4+4*words;assert end<=limit
        if op==0xfffe:
            assert words>0 and b[p+4:p+8]==b'CTAB';ctabs.append((p+8,end))
        else:ins+=1
        p=end
    raise AssertionError('Missing END')

def ctab(base,end,ver):
    assert base+28<=end
    size,creator,version,n,table,flags,target=s.unpack_from('<7I',b,base)
    assert size==28 and version==ver and table+20*n<=end-base
    def name(off):
        assert 0<off<end-base
        return bytes(b[base+off:b.index(0,base+off,end)]).decode('ascii')
    creators[name(creator)]+=1;targets[name(target)]+=1
    for i in range(n):
        off=base+table+20*i;label,regs,index,count,reserved,typ,default=s.unpack_from('<I4H2I',b,off)
        names[name(label)]+=1;regsets[regs]+=1;assert 0<typ<=end-base-16
        shapes[s.unpack_from('<6H',b,base+typ)]+=1
    counts['constants']+=n

p=start;negative=0
for i in range(vs+ps):
    ver=0xfffe0300 if i<vs else 0xffff0300;end,ins,tabs=frame(p,len(b),ver);assert len(tabs)==1
    ctab(*tabs[0],ver);counts['instructions']+=ins;counts['programs']+=1
    # Mutate only the original version and bound the original END out of range.
    old=u(p);s.pack_into('<I',b,p,0)
    try:
        try:frame(p,end,ver)
        except AssertionError:negative+=1
        else:raise RuntimeError('accepted bad stage')
    finally:s.pack_into('<I',b,p,old)
    try:frame(p,end-4,ver)
    except AssertionError:negative+=1
    else:raise RuntimeError('accepted missing END')
    p=end
assert p==len(b) and counts=={'programs':2899,'instructions':305652,'constants':33588}
assert regsets=={2:28199,3:5389} and len(names)==337 and len(shapes)==20
assert targets=={'vs_3_0':1502,'ps_3_0':1397} and creators=={'Microsoft (R) HLSL Shader Compiler 9.29.952.3111':2899}
print('PASS SPK/MFX package identity, complete code framing:',dict(counts),'code bytes',length,'negative',negative)
print('PASS CTAB reflection headers:',len(names),'distinct names;',dict(regsets),dict(targets),dict(creators))
