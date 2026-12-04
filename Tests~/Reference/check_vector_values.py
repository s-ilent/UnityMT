"""PC LMT v67 translation audit; arithmetic from PS4 fromLinear16/fromLinear8.
External original inputs only. No game samples or decoded dumps shipped.
"""
import math, pathlib, struct, sys, zipfile
from ddon_inn_probe import unpack


def decode(raw, enc, params, frames, reference):
    assert enc in (4, 5)
    stride, divisor = (8, 65520) if enc == 4 else (4, 240)
    assert len(params) == 8 and all(math.isfinite(v) for v in params)
    assert min(params[:3]) >= 0 and len(raw) > 0 and len(raw) % stride == 0
    keys = list(struct.iter_unpack('<4H' if enc == 4 else '<4B', raw))
    assert keys[-1][3] == 0 and all(k[3] > 0 for k in keys[:-1])
    assert sum(k[3] for k in keys) == frames - 1
    values = [tuple(params[i+4] + params[i] * (k[i]-8) / divisor for i in range(3)) for k in keys]
    assert all(math.isfinite(v) and abs(v) <= 3.4028234663852886e38 for key in values for v in key)
    errors = [abs(v-r) for v,r in zip(values[0],reference)]
    assert all(math.isfinite(r) and e <= params[i]/divisor + 1e-6*max(1,abs(r)) for i,(e,r) in enumerate(zip(errors,reference)))
    return values, errors


def main(root):
    resources = {}
    for f in sorted(pathlib.Path(root).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for p in z.namelist():
                if p.endswith('.arc'): resources.update(unpack(z.read(p)))
    counts = {4:[0,0,0.,0.],5:[0,0,0.,0.]}
    channels = {}
    for (path,magic),b in resources.items():
        if magic != b'LMT\0': continue
        for o in struct.unpack_from('<%dI'%struct.unpack_from('<H',b,6)[0],b,8):
            if not o: continue
            t,n,frames = struct.unpack_from('<3I',b,o)
            for j in range(n):
                p=t+36*j; enc,ch=b[p:p+2]; size,data=struct.unpack_from('<II',b,p+8)
                if enc not in counts or not size: continue
                aux=struct.unpack_from('<I',b,p+32)[0]; assert aux>=t+36*n and aux+32<=len(b) and data>=t+36*n and data+size<=len(b)
                params=struct.unpack_from('<8f',b,aux); ref=struct.unpack_from('<3f',b,p+16)
                values,errs=decode(b[data:data+size],enc,params,frames,ref)
                row=counts[enc];row[0]+=1;row[1]+=len(values);row[2]=max(row[2],max(errs));divisor=65520 if enc==4 else 240
                row[3]=max(row[3],max(e/(params[i]/divisor) if params[i]>0 else 0 for i,e in enumerate(errs)))
                channels[ch]=channels.get(ch,0)+1
    assert sum(x[0] for x in counts.values())==20 and sum(x[1] for x in counts.values())==1747
    print('encoding: tracks, keys, max absolute first-key error, max quantization steps',counts,'channels',channels)
    for enc in (4,5):
        fmt='<4H' if enc==4 else '<4B'; high=65528 if enc==4 else 248
        raw=struct.pack(fmt,8,8,8,2)+struct.pack(fmt,high,8,8,0);params=(10.,20.,30.,0.,1.,2.,3.,0.); ref=(1.,2.,3.)
        assert decode(raw,enc,params,3,ref)[0]==[(1.,2.,3.),(11.,2.,3.)]
        for args in [(raw[:-1],enc,params,3,ref),(raw,enc,params,4,ref),(raw,enc,params,3,(10.,2.,3.)),(raw,enc,(-1.,)+params[1:],3,ref),(raw,enc,(float('nan'),)+params[1:],3,ref)]:
            try: decode(*args)
            except AssertionError: pass
            else: raise AssertionError('Malformed vector accepted')
    print('PASS 20 tracks, 1747 keys, two synthetic endpoint and ten negative cases')

if __name__=='__main__': main(sys.argv[1])
