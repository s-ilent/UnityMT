"""Audit every PC MFX constant-buffer schema; no game-derived data emitted.
Usage: python -B check_shader_constant_buffers.py DDOShaderPackage.mfx
"""
import collections, struct as s, sys
from pathlib import Path

def parse(b):
    assert b[:4]==b'MFX\0'
    n,st=s.unpack_from('<2I',b,12);n-=1
    assert 0<n<=4095 and 24+4*n<=st<len(b)
    offsets=s.unpack_from(f'<{n}I',b,24)
    def name(rel):
        assert 0<rel<len(b)-st
        end=b.index(0,st+rel);assert 0<end-st-rel<=4096
        return b[st+rel:end].decode('utf8')
    result={}
    for p,end in zip(offsets,offsets[1:]+(st,)):
        assert p+24<=end<=st
        if b[p+8]!=0:continue
        assert p+40<=end
        label=name(s.unpack_from('<I',b,p)[0]);words,nm,_,table,defaults=s.unpack_from('<HH3I',b,p+24)
        assert words and nm and table==p+40 and table+28*nm<=defaults and defaults+4*words==end
        fields=[]
        for i in range(nm):
            q=table+28*i;no,_,ty,_,layout,_,_=s.unpack_from('<7I',b,q)
            start=(layout>>8)&65535
            next_start=(s.unpack_from('<I',b,q+44)[0]>>8)&65535 if i+1<nm else words
            assert 0<=start<next_start<=words and (not fields or start>fields[-1][1])
            cols,rows,arrays=(ty>>4)&15,(ty>>8)&15,ty>>20
            count=cols*rows*arrays
            shaped=(ty&15) in (1,3,4) and 1<=cols<=4 and 1<=rows<=4 and arrays>=1 and count<=next_start-start
            fields.append((name(no),start,count if shaped else 0,next_start-start,ty))
        result[label]=(p,words,fields)
    return result

b=Path(sys.argv[1]).read_bytes();records=parse(b);stats=collections.Counter()
for p,w,fields in records.values():
    stats['buffers']+=1;stats['default words']+=w
    for _,start,count,bound,ty in fields:
        stats['members']+=1;stats['shaped' if count else 'opaque']+=1
        stats['shaped words' if count else 'opaque words']+=count or bound
assert stats==dict(buffers=202,**{'default words':6948,'members':838,'shaped':816,'opaque':22,'shaped words':5175,'opaque words':1244})
assert records['CBJointMatrix'][2][0][:4]==('fJointMatrix',0,384,384)
assert records['CBJointMatrixEx'][2][0][:4]==('fJointMatrixEx',0,1020,1020)
assert len(records['CBFog'][2])==19
assert records['CBDynamicLighting'][2][0][:4]==('sLightParam0',0,0,48)
print('PASS complete constant-buffer framing:',dict(stats))
# A single corrupted schema must not be accepted by the reference parser.
for p,w,fields in records.values():
    for off,val in [(p+32,0),(p+36,0),(p+40+16,0x00ffff00)]:
        bad=bytearray(b);s.pack_into('<I',bad,off,val)
        try:parse(bad)
        except (AssertionError,ValueError,UnicodeError,s.error):pass
        else:raise AssertionError(f'Accepted mutation at {off}')
print('PASS 606 invalid table/default/member boundaries')
