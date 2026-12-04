"""Independent WEP/WSI source-framing survey. Does not execute the C# graph."""
import hashlib, json, math, struct, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack

def survey(b):
    u = lambda p: struct.unpack_from('<I', b, p)[0]
    assert len(b) >= 12
    if b[:4] == b'wep\0':
        assert u(4) == 3
        p = 12; curves = []
        for _ in range(6):
            n = u(p); p += 4
            assert n <= (len(b)-p)//40
            keys = []
            for _ in range(n):
                words = struct.unpack_from('<10I', b, p)
                assert struct.pack('<10I', *words) == b[p:p+40]
                keys.append(words); p += 40
            curves.append(keys)
        assert p == len(b)
        return curves
    assert b[:4] == b'WSI_' and u(4) == 7
    end = b.index(0, 12); stop = b.index(0, end+1)
    assert b[12:end] == b'rTexture' and b[end+1:stop].startswith(b'scr\\sky\\')
    p = stop+1; assert len(b)-p == 45
    words = struct.unpack_from('<11I', b, p+1)
    assert struct.pack('<11I', *words) == b[p+1:]
    return (b[p], words)

def main(root):
    rs = {}
    for f in sorted(root.glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for n in z.namelist():
                if n.endswith('.arc'):
                    for (path, magic), b in unpack(z.read(n)).items():
                        if magic in (b'wep\0', b'WSI_'): rs[(path.replace('\\','/'),magic)] = b
    expected = json.loads(Path(__file__).with_name('effect_weather_expected.json').read_text())
    expected = {(r['path'],r['magic']):r for r in expected if r['magic'] in ('wep','WSI_')}
    assert len(rs) == len(expected) == 5
    curves = keys = sky = scalars = 0
    for (path, magic), b in sorted(rs.items()):
        ref = expected[path,magic.rstrip(b'\0').decode()]; assert hashlib.sha256(b).hexdigest() == ref['sha256']
        result = survey(b)
        if magic == b'wep\0':
            assert [[k[0] for k in c] for c in result] == ref['weather_times']
            curves += len(result); keys += sum(map(len,result)); scalars += 7*sum(map(len,result))
        else: sky += 1; scalars += len(result[1]); assert len(result[1]) == ref['sky_values']
        print('PASS',path)
    assert (curves,keys,sky,scalars) == (24,120,1,851)
    print(f'PASS {len(rs)} resources, {curves} curves, {keys} keys, {sky} sky profile, {scalars} scalar words')
if __name__=='__main__': main(Path(sys.argv[1]))
