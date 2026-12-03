"""Validate supplied standalone MOD/MRL and emit a payload-free regression fixture."""
import sys,struct as s,json,hashlib,zlib
from pathlib import Path
from check_props import check_model
b=Path(sys.argv[1]).read_bytes();m=Path(sys.argv[2]).read_bytes()
d,names=check_model(b)
mo=s.unpack_from('<I',b,48)[0];windows=[s.unpack_from('<I',b,mo+48*i+32)[0] for i in range(len(d['groups']))]
assert set(windows)=={0,65152} and windows.count(65152)==12
assert m[:4]==b'MRL\0' and s.unpack_from('<I',m,4)[0]==34
nm,nt,_,to,mt=s.unpack_from('<5I',m,8); hashes=[]
for i in range(nm):
    r=s.unpack_from('<15I',m,mt+60*i);hashes.append(r[1]);count=r[6]&4095;off=r[13];assert off+12*count<=len(m)
    for j in range(count):
        tag,value,_=s.unpack_from('<3I',m,off+12*j)
        if tag&15==3:assert 1<=value<=nt
assert len(set(hashes))==nm and all(zlib.crc32(x.encode())^0xffffffff in hashes for x in names)
print(json.dumps(dict(model=d,windows=windows,materials=nm,textures=nt,model_sha256=hashlib.sha256(b).hexdigest(),mrl_sha256=hashlib.sha256(m).hexdigest()),indent=2))
