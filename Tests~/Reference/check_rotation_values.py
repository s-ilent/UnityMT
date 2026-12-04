"""PC LMT v67 rotation values, checked against PS4 nMotion unpack arithmetic.
No game data is emitted. Run with the private ddon-*.zip directory.
"""
import collections, math, struct as s, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
from check_packed_rotation import STRIDES, frames

def decode(raw, enc, a):
    v = int.from_bytes(raw, 'little')
    if enc == 6:
        q = [(v >> shift) & 16383 for shift in (42, 28, 14, 0)]
        return [(x - 16384 if x >= 8192 else x) / 4096 for x in q]
    assert a is not None and all(math.isfinite(x) for x in a) and min(a[:4]) >= 0
    if enc in (11, 12):
        q = list(a[4:]); axis = enc - 11
        for i, shift in [(axis, 0), (3, 14)]:
            q[i] += a[i] * (((v >> shift) & 16383) - 8) / 16368
        return q
    bits = {7: 7, 14: 11, 15: 9}[enc]
    if enc == 14:
        q = [v & 2047, ((v >> 11) & 31)*64 + ((v >> 16) & 63), ((v >> 22) & 1023)*2 + ((v >> 32) & 1), (v >> 33) & 2047]
    elif enc == 15:
        q = [raw[0]*2 + (raw[1] & 1), (raw[1] >> 1)*4 + (raw[2] & 3), (raw[2] >> 2)*8 + (raw[3] & 7), (raw[3] >> 3)*16 + (raw[4] & 15)]
    else:
        q = [(v >> sh) & 127 for sh in (21, 14, 7, 0)]
    return [a[i+4] + a[i]*(q[i]-8)/((1 << bits)-16) for i in range(4)]

def norm(q):
    return math.sqrt(sum(x*x for x in q))

def angle(a,b):
    return math.degrees(2*math.acos(min(1, abs(sum(x*y for x,y in zip(a,b)))/(norm(a)*norm(b)))))

def main(root):
    resources = {}
    for f in sorted(Path(root).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for n in z.namelist():
                if n.endswith('.arc'): resources.update(unpack(z.read(n)))
    stats = collections.defaultdict(list)
    for (path,magic),b in resources.items():
        if magic != b'LMT\0': continue
        for off in s.unpack_from('<%dI' % s.unpack_from('<H',b,6)[0],b,8):
            if not off: continue
            t,c,n = s.unpack_from('<3I',b,off)
            for q in range(t,t+c*36,36):
                enc,ch = b[q:q+2]; size,p = s.unpack_from('<II',b,q+8); aux = s.unpack_from('<I',b,q+32)[0]
                if enc not in STRIDES or ch != 0 or not size: continue
                stride=STRIDES[enc]; raw=b[p:p+size]; assert len(raw)==size
                assert (aux==0)==(enc==6)
                a=s.unpack_from('<8f',b,aux) if aux else None
                ref=s.unpack_from('<4f',b,q+16)
                vals=[decode(raw[k:k+stride],enc,a) for k in range(0,size,stride)]
                assert len(vals)==frames(raw,enc,n)
                error=max(abs(norm(v)-1) for v in vals); first=angle(vals[0],ref)
                assert error<0.001 and first<0.1,(path,enc,error,first)
                stats[enc].append((len(vals),error,first))
    assert {k:(len(v),sum(x[0] for x in v)) for k,v in stats.items()}=={6:(11,2257),7:(1,43),11:(2,60),12:(4,215),14:(11,2007),15:(11,882)}
    for e,v in sorted(stats.items()): print(e,len(v),sum(x[0] for x in v),f'max norm error {max(x[1] for x in v):.9f}',f'max first angle {max(x[2] for x in v):.6f} deg')
    print('PASS 40 tracks / 5464 keys')
if __name__=='__main__': main(sys.argv[1])
