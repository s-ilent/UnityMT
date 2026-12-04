"""Independent nominal timing audit on the private original target; no files extracted."""
import struct as s, sys, zipfile, math
from check_particle_entry_preview import inspect

def nominal(life, flags, sd, idist, fps, start, phases):
    if not math.isfinite(fps) or not 1 <= fps <= 240 or life != 1 or flags or sd != 0 or idist != 0 or sum(phases)<=0:
        return None
    return start/fps, sum(phases)/fps

with zipfile.ZipFile(sys.argv[1]) as z:
    b=z.read('effect/l_om520170_00.mtefl')
assert len(inspect(b))==9
eligible=[]
for i,(a,c,d,e) in enumerate(s.iter_unpack('<4I',b[48:48+16*9])):
    g,l=48+(a>>8),48+(d>>8)
    start,srange,interval,irange=s.unpack_from('<4H',b,g+80)
    sd,idist=s.unpack_from('<2f',b,g+88)
    ap,ar,k,kr,v,vr,flags=s.unpack_from('<6HI',b,l)
    result=nominal((d>>4)&15,flags,sd,idist,30,start,(ap,k,v))
    if result is not None:eligible.append((i,start,interval,irange,ap+k+v));assert result==(1/30,(ap+k+v)/30)
assert eligible==[(5,1,10,10,30),(6,1,10,10,30),(7,1,10,0,16),(8,1,10,0,16)]
base=[1,0,0,0,30,1,(10,5,15)]
for field,bad in [(0,2),(1,1),(1,2),(2,1),(3,1),(4,0),(4,241),(4,float('nan')),(6,(0,0,0))]:
    args=base.copy();args[field]=bad;assert nominal(*args) is None
print('PASS 9 original entries: 4 nominal one-shot timings, 5 held excluded, 9 guard cases')
