"""Regenerate the synthetic ARCC chain in StageSourceClosure.cs.

Optional fixture-generation dependency: cryptography (Blowfish ECB).
No Unity/package dependency and no original game data.
"""
import base64
import struct
import zlib

from cryptography.hazmat.primitives.ciphers import Cipher, algorithms, modes

KEY = b'ABB(DF2I8[{Y-oS_CCMy(@<}qR}WYX11M)w[5V.~CbjwM5q<F1Iab+-'


def swap_words(data):
    assert len(data) % 8 == 0
    return b''.join(data[i:i+4][::-1] for i in range(0, len(data), 4))


def crypt(data, decrypt=False):
    cipher = Cipher(algorithms.Blowfish(KEY), modes.ECB())
    op = cipher.decryptor() if decrypt else cipher.encryptor()
    return swap_words(op.update(swap_words(data)) + op.finalize())


def arc(entries):
    out = bytearray(b'ARCC' + struct.pack('<HH', 7, len(entries)))
    offset = 8 + 80 * len(entries)
    payloads = []
    for path, typ, data in entries:
        compressed = zlib.compress(data)
        compressed += bytes((-len(compressed)) % 8)
        path = path.replace('/', '\\').encode('ascii')
        assert len(path) < 64
        out.extend(crypt(struct.pack('<64sIIII', path, typ, len(compressed), len(data), offset)))
        payloads.append(crypt(compressed))
        offset += len(compressed)
    return bytes(out) + b''.join(payloads)


def word(data, offset, value):
    struct.pack_into('<I', data, offset, value)


def fixtures():
    gpl = bytearray(2205)
    gpl[:4] = b'gpl\0'
    for offset, value in [(4, 70), (8, 512), (24, 0x80000000),
                          (2060, 1), (2064, 1), (2100, 3),
                          (2104, 1), (2108, 322), (2112, 11)]:
        word(gpl, offset, value)
    gpl[2130:2132] = b'\xcd\xcd'
    lot = bytearray(200)
    lot[:4] = b'lot\0'
    for offset, value in [(4, 138), (20, 1), (96, 1), (104, 40),
                          (156, 123456), (196, 0xffffffff)]:
        word(lot, offset, value)
    lot[135] = 3
    lot[147:156] = b'om123456\0'
    obj = bytearray(406)
    obj[:4] = b'OMPP'
    for offset, value in [(4, 69), (8, 123456),
                          (12, zlib.crc32(b'tex\\synthetic') ^ 0xffffffff),
                          (16, 0x241f5deb)]:
        word(obj, offset, value)
    return {
        'RootArc': arc([('scr/st0322/etc/st0322_p', 0x2a37242d, gpl)]),
        'LotArc': arc([('scr/st0322/etc/st0322_00m00n_p11', 0x15302ef4, lot)]),
        'RegionLotArc': arc([('scr/st0322/etc/st0322_00m01n_p12', 0x15302ef4, lot)]),
        'RegionOtherArc': arc([('scr/st0322/etc/st0322_01m00n_p13', 0x15302ef4, lot),
                               ('scr/st0322/etc/st0322_01m01n_p14', 0x15302ef4, lot)]),
        'ObjArc': arc([('obj/om/ompp/omp123456', 0x52650ba4, obj)]),
        'TexArc': arc([('tex/synthetic', 0x241f5deb, b'TEX\0')]),
        'ConflictArc': arc([('tex/synthetic', 0x241f5deb, b'TEX\0different')]),
        'MultiArc': arc([('tex/synthetic', 0x241f5deb, b'TEX\0'),
                         ('tex/synthetic', 0x2749c8a8, b'MRL\0'),
                         ('tex/synthetic', 0x241f5deb, b'TEX\0'),
                         ('tex/Synthetic', 0x241f5deb, b'TEX\0other')]),
    }


def read_all(data):
    assert data[:6] == b'ARCC\x07\0'
    count, = struct.unpack_from('<H', data, 6)
    result = []
    for i in range(count):
        path, typ, compressed, length, offset = struct.unpack('<64sIIII', crypt(data[8+80*i:88+80*i], True))
        assert offset >= 8 + 80*count and offset + compressed <= len(data)
        payload = zlib.decompress(crypt(data[offset:offset+compressed], True))
        assert len(payload) == length
        result.append((path.split(b'\0')[0].decode('ascii').replace('\\', '/'), typ, payload))
    return result

def read(data):
    row, = read_all(data)
    return row


def main():
    generated = fixtures()
    resources = {name: read(data) for name, data in generated.items() if name not in ('MultiArc', 'RegionOtherArc')}
    multi = read_all(generated['MultiArc'])
    assert multi == [('tex/synthetic', 0x241f5deb, b'TEX\0'), ('tex/synthetic', 0x2749c8a8, b'MRL\0'),
                     ('tex/synthetic', 0x241f5deb, b'TEX\0'), ('tex/Synthetic', 0x241f5deb, b'TEX\0other')]
    gpl = resources['RootArc']
    assert gpl[:2] == ('scr/st0322/etc/st0322_p', 0x2a37242d)
    assert struct.unpack_from('<6I', gpl[2], 2100) == (3, 1, 322, 11, 0, 0)
    assert gpl[2][2130:2132] == b'\xcd\xcd' and len(gpl[2]) == 2205
    lot = resources['LotArc']
    assert lot[:2] == ('scr/st0322/etc/st0322_00m00n_p11', 0x15302ef4)
    assert struct.unpack_from('<3I', lot[2], 96) == (1, 0, 40)
    assert lot[2][147:156] == b'om123456\0' and struct.unpack_from('<I', lot[2], 156)[0] == 123456
    assert resources['RegionLotArc'] == ('scr/st0322/etc/st0322_00m01n_p12', 0x15302ef4, lot[2])
    assert read_all(generated['RegionOtherArc']) == [
        ('scr/st0322/etc/st0322_01m00n_p13', 0x15302ef4, lot[2]),
        ('scr/st0322/etc/st0322_01m01n_p14', 0x15302ef4, lot[2])]
    obj = resources['ObjArc']
    tex = resources['TexArc']
    assert obj[:2] == ('obj/om/ompp/omp123456', 0x52650ba4)
    assert struct.unpack_from('<3I', obj[2], 8) == (123456, zlib.crc32(tex[0].replace('/', '\\').encode()) ^ 0xffffffff, tex[1])
    assert tex[:2] == resources['ConflictArc'][:2] and tex[2] != resources['ConflictArc'][2]
    for name, data in generated.items():
        print(name, base64.b64encode(data).decode('ascii'))
    print('PASS independent synthetic ARCC framing and all three chain edges')


if __name__ == '__main__':
    main()
