"""Independent PC MFX/MOD strided attribute survey (no assets emitted).
Usage: python -B check_vertex_attribute_views.py probe-dir env-research.zip DDOShaderPackage.mfx
"""
import collections, math, struct as s
from check_shader_input_layouts import layouts, mod

# Only these observed semantic/format combinations are interpreted. Joint and
# weight words stay integral; the original packed encodings are not inferred.
def shape(name, fmt):
    fmt &= ~63
    if fmt==0x1840 and name=='Position':return 4,3,'f'
    if fmt==0x1940 and name=='Position':return 2,3,'H'
    if fmt==0x1080 and (name=='TexCoord' or name.startswith('UV_')):return 2,2,'e'
    if fmt==0x1080 and name=='Joint':return 2,2,'H'
    if fmt==0x8c0 and name=='Joint':return 2,1,'H'
    if fmt==0x940 and name=='Weight':return 2,1,'H'
    if fmt==0xac0 and name=='Normal':return 4,1,'I'
    if fmt in (0x1a40,0x1b40):return 1,3,'B'
    if fmt in (0xa40,0xa80):return 1,1,'B'
    if fmt==0x2240:return 1,4,'B'
    if fmt in (0x2200,0x4200) and name=='Joint':return 1,4 if fmt==0x2200 else 8,'B'
    if fmt in (0x41080,0x141080) and name=='Weight':return 2,2,'H'
    if fmt==0x42280 and name=='Weight':return 1,4,'B'
    return None

stats=collections.Counter();uv=collections.Counter();unsupported=collections.Counter()
for b in mod.models.values():
    groups=s.unpack_from('<H',b,8)[0];mo,vo,io=s.unpack_from('<3I',b,48)
    for i in range(groups):
        p=mo+i*48;count=s.unpack_from('<H',b,p+2)[0];stride=b[p+10]
        first,off,h,_,_,base=s.unpack_from('<6I',b,p+12)
        start=vo+off+(first+base)*stride;assert start+count*stride<=io
        label,_,elements,_=layouts[h];stats['groups']+=1;stats['vertices']+=count
        seen=set()
        for name,offset,fmt,alternate in elements:
            sh=shape(name,fmt)
            if alternate or sh is None:unsupported[(name,fmt)]+=1;continue
            size,n,code=sh;assert offset+size*n<=stride
            stats['views']+=1;stats['attribute instances']+=count
            key=(offset,size,n,code)
            if key in seen:stats['alias views']+=1
            seen.add(key)
            if code in ('f','e'):
                for v in range(count):
                    values=s.unpack_from('<'+str(n)+code,b,start+v*stride+offset)
                    if not all(math.isfinite(x) for x in values):
                        stats['nonfinite float attribute instances']+=1
                        if label=='IANonSkinBCA' and name.startswith('UV_'):uv[name]+=1
        stats['unique byte/shape views']+=len(seen)
assert stats['groups']==559
print('PASS strided attribute survey:',dict(stats));print('Unresolved descriptors:',dict(unsupported));print('IANonSkinBCA nonfinite UV instances:',dict(uv))
# Candidate multi-weight windows are checked against the original MFX layouts,
# not presented as actual decoded skin weights (no such MOD in this corpus).
for label in ('IASkinTBN2wt','IASkinTBC4wt','IASkinTB8wt'):
    _,stride,els,_=next(r for r in layouts.values() if r[0]==label)
    for name,o,f,a in els:
        if name in ('Weight','Joint'):
            sh=shape(name,f);assert not a and sh and o+sh[0]*sh[1]<=stride
            print(label,name,o,sh[:2])
