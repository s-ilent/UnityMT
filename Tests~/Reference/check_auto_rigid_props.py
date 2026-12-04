"""Independent object-archive motion selection audit (external original inputs only)."""
import pathlib, struct, sys, zipfile, zlib
from ddon_inn_probe import unpack
from check_rigid_motion import check

def compatible(mod, candidates):
    valid = set()
    for path, data in candidates:
        try:
            if check(mod, data): valid.add(path)
        except (AssertionError, ValueError, struct.error, IndexError, KeyError):
            continue
    return next(iter(valid)) if len(valid) == 1 else None, len(valid)

def main(root):
    cases = {'om510280.arc': ('om510280', 'om510280', 7),
             'om522121.arc': ('om522121', 'om522120', 4)}
    pairs = []
    with zipfile.ZipFile(pathlib.Path(root)/'ddon-inn-props.zip') as z:
        for archive, (model_name, motion_name, expected) in cases.items():
            entries = unpack(z.read(archive))
            ompp, = [b for (_, k), b in entries.items() if k == b'OMPP']
            object_id, model_hash = struct.unpack_from('<II', ompp, 8)
            assert object_id == int(model_name[2:])
            model_path, mod = [(p,b) for (p,k),b in entries.items() if k == b'MOD\0' and (zlib.crc32(p.encode()) ^ 0xffffffff) == model_hash][0]
            assert model_path.endswith('\\'+model_name) and (model_path,b'MRL\0') in entries
            candidates = [(p,b) for (p,k),b in entries.items() if k == b'LMT\0']
            motion, count = compatible(mod,candidates)
            assert count == 1 and motion.endswith('\\'+motion_name)
            data = dict(candidates)[motion]
            assert len(check(mod,data)) == expected
            assert compatible(mod,[]) == (None,0)
            assert compatible(mod,[('invalid',bytes(8))]) == (None,0)
            assert compatible(mod,candidates+[('ambiguous',data)]) == (None,2)
            assert compatible(mod,candidates+[('invalid',bytes(8))]) == (motion,1)
            pairs.append((mod,data))
            print(archive, 'OMPP primary model and unique compatible LMT:', model_path, motion, expected,'clips')
    for i,(mod,_) in enumerate(pairs):
        assert compatible(mod,[('other',pairs[1-i][1])]) == (None,0)
    print('PASS 2 archive pairs, 11 clips, 10 selection/negative cases')
if __name__ == '__main__': main(sys.argv[1])
