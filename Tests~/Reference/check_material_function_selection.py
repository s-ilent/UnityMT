"""Original MRL kind-0 function selection audit; optional exact PS4 declaration check.
Usage: python -B check_material_function_selection.py probe-dir env-research.zip [DDOORBIS.elf]
Reuses the original handle survey's resource collection and DWARF regression.
"""
import collections, re, struct, zlib
import check_material_shader_handles as base
source=base.source.read_text()
match=re.search(r'else if\(handle==0x([0-9a-f]+)u&&selection==0x([0-9a-f]+)u\)\{c.functionSelectionName="(\w+)";c.functionSelectionDwarfOffset=0x([0-9a-f]+);',source)
assert match
parent,selection,name,die=match.groups();parent,selection,die=int(parent,16),int(selection,16),int(die,16)
assert (parent,selection,name,die)==(0xfdb6f599,0xfe58e59a,'FDiffuseConstant',0xd496f61)
# Upper twenty bits match complemented CRC32 low twenty for most object names;
# CBLocal is an explicit exception. Never use this as a unique name resolver.
assert [(n,h) for h,(k,n,d) in base.rows.items() if (~zlib.crc32(n.encode())&0xfffff)!=h>>12]==[('CBLocal',0x7b2c216e)]
assert (~zlib.crc32(name.encode())&0xfffff)==selection>>12
counts=collections.Counter();pairs=set();variants=set();shared=collections.defaultdict(set)
def decode(t,v,h):
    if t&15 or h&4095!=t>>20:return None
    named=base.rows.get(h)
    label=named[1] if v==h and named and named[0]==0 else name if (h,v)==(parent,selection) else None
    return v&4095,v>>12,v==h,label
for b in base.resources.values():
    nm,nt,_,to,mo=struct.unpack_from('<5I',b,8)
    for i in range(nm):
        r=struct.unpack_from('<15I',b,mo+60*i)
        for j in range(r[6]&4095):
            t,v,h=struct.unpack_from('<3I',b,r[13]+12*j)
            x=decode(t,v,h)
            if t&15:assert x is None;continue
            assert x is not None and (x[1]<<12|x[0])==v
            pairs.add((h,v));variants.add(v);shared[v].add(h)
            counts['equal' if x[2] else 'different']+=1
            if x[3]:counts['named']+=1
            if x[3]==name:counts['named alternate']+=1
            assert decode(t^1,v,h) is None and decode(t^0x100000,v,h) is None
            counts['negative guards']+=2
assert (len(pairs),len(variants),counts['equal'],counts['different'],counts['named'],counts['named alternate'])==(66,59,3097,1446,3027,1)
assert {v:len(h) for v,h in shared.items() if len(h)>1}=={0x912725a5:5,0xc4ef15a6:4}
assert decode(0x59900000,selection,0xfdb6f599)[3]==name
assert decode(0x58200000,selection,0xffbd0582)[3] is None
print('PASS function selections:',dict(counts),'pairs',len(pairs),'selection handles',len(variants))
if len(base.sys.argv)>3:
    import mmap,bisect,hashlib
    with open(base.sys.argv[3],'rb') as f,mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ) as m:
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
        p=I+die;cu=units[bisect.bisect_right(units,p)-1];code,p=leb(p);a=A+u(cu+6,4)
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
            else:n={5:2,6:4,7:8,11:1,14:4,19:4}[form];v=u(p,n);p+=n
            vals[attr]=v
        assert m[S+vals[3]:m.find(b'\0',S+vals[3])].decode()==name and vals[28]==selection
        print('PASS exact PS4 alternate declaration',name)
