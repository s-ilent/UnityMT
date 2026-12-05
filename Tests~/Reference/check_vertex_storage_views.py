"""Check generic executable-derived storage windows against every original MOD group.
Usage: python -B check_vertex_storage_views.py probe-dir env-research.zip DDOShaderPackage.mfx
"""
from check_vertex_attribute_views import layouts, mod, shape, s, collections
sizes=(0,4,2,2,2,2,2,1,1,1,1,4,4,1,4)
counts=(0,1,1,1,1,1,1,1,1,1,1,3,3,1,4)
stats=collections.Counter()
for data in mod.models.values():
    _,_,ng,_=s.unpack_from('<4H',data,4);mo,vo,io=s.unpack_from('<3I',data,48)
    for i in range(ng):
        p=mo+48*i;nv=s.unpack_from('<H',data,p+2)[0];stride=data[p+10]
        first,off,h,_,_,base=s.unpack_from('<6I',data,p+12)
        start=vo+off+(first+base)*stride;assert start+nv*stride<=io
        _,_,els,_=layouts[h];stats['groups']+=1
        for name,offset,fmt,alt in els:
            assert not alt
            code=fmt>>6&31;stored=fmt>>11&127;width=sizes[code]*stored
            assert 0<width<=stride-offset
            old=shape(name,fmt);assert old[0:2]==(sizes[code],stored)
            stats.update({'views':1,'attribute instances':nv,'stored elements':nv*stored,'output components':nv*stored*counts[code]})
            if nv:
                # Both ends of the strided window are independently bounded.
                assert len(data[start+offset:start+offset+width])==width
                end=start+(nv-1)*stride+offset;assert end+width<=start+nv*stride
                assert len(data[end:end+width])==width
assert stats['groups']==559 and stats['views']==4545 and stats['attribute instances']==2467065
print('PASS generic MOD storage windows',dict(stats))
