"""Inventory shader-class IDs in private PC ARCC v7 archives without extracting assets.
Usage: python -B check_shader_archive_ids.py ROOT
ROOT may contain ddon-*.zip probe archives and/or a full nativePC tree of .arc files.
Only headers and encrypted index tables are read. No claim of full-client coverage
unless the supplied root is independently established to be the full client.
"""
from pathlib import Path
from ddon_inn_probe import decryptor
import collections as c, struct as s, sys, zipfile, zlib
root=Path(sys.argv[1]);assert root.is_dir()
ids={~zlib.crc32(n.encode())&0x7fffffff:n for n in ('rShader2','rShaderPackage')}
assert ids=={0x09e6b5f0:'rShader2',0x02358e1a:'rShaderPackage'}
dec=decryptor();counts=c.Counter();matches=[];unsupported=[]
def audit(stream,label,size):
    header=stream.read(8)
    if len(header)!=8 or header[:4]!=b'ARCC' or s.unpack_from('<H',header,4)[0]!=7:
        unsupported.append(label);return
    n=s.unpack_from('<H',header,6)[0];table=stream.read(80*n);assert len(table)==80*n
    counts['archives']+=1;counts['entries']+=n
    for h in s.iter_unpack('<64s4I',dec(table)):
        path,typ,compressed,flags,off=h
        assert off>=8+80*n and compressed%8==0 and off+compressed<=size,(label,off,compressed,size)
        if typ in ids:matches.append((label,path.split(b'\0',1)[0].decode(errors='backslashreplace'),ids[typ],f'{typ:08x}'))
for f in sorted(root.rglob('*.arc')):
    with f.open('rb') as stream:audit(stream,str(f.relative_to(root)),f.stat().st_size)
for f in sorted(root.glob('ddon-*.zip')):
    with zipfile.ZipFile(f) as z:
        for item in z.infolist():
            if item.filename.lower().endswith('.arc'):
                with z.open(item) as stream:audit(stream,f'{f.name}/{item.filename}',item.file_size)
assert counts['archives']>0,'No supported archives found'
print('PASS shader archive index scan:',dict(counts),'unsupported archives',len(unsupported),'shader-class matches',len(matches))
for match in matches:print(*match,sep='\t')
for label in unsupported:print('unsupported:',label)
