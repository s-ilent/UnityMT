"""Independent XFS v15 frame traversal; byte coverage, not playback semantics."""
import json, struct, sys, zipfile
from pathlib import Path
from check_spatial_sound import schema, u, unpack

def parse(b, x):
    a = schema(b, x); base = x + 24; fields = []
    for i, (_, fs) in enumerate(a['types']):
        p = base + u(b, base + 4*i)
        fields.append([(name, *b[p+8+j*24+4:p+8+j*24+8]) for j,(name,_) in enumerate(fs)])
    frames, markers = [], []
    def word(p,end):
        assert p+4<=end
        return u(b,p)
    def string(p,end):
        q=b.index(0,p,end);return q+1
    def obj(p,limit):
        start=p; tag=word(p,limit);p+=4
        if tag in (0,0xfffe):markers.append([start,tag]);return p
        typ=(tag&65535)>>1; ident=tag>>16
        assert tag&1 and typ<len(fields)
        end=p+word(p,limit);p+=4;assert p<=end<=limit
        frames.append([ident,typ,start,end-start])
        for name,t,flags,width,hi in fields[typ]:
            n=word(p,end);p+=4;assert n<=end-p
            for _ in range(n):
                if t in (1,2):p=obj(p,end)
                elif t==128:
                    assert p<end;flag=b[p];p+=1
                    if flag==2:p=string(string(p,end),end)
                    else:assert flag==0
                elif t==14:p=string(p,end)
                else:
                    assert (width,hi)==({3:1,4:1,5:2,9:2,6:4,10:4,12:4,15:4,20:16,47:32,57:64}[t],0)
                    p+=width
                assert p<=end
        assert p==end,(name,p,end)
        return end
    end=obj(a['value_offset'],len(b));assert len(frames)==a['declared_count']==len(set(f[0] for f in frames))
    if x==0:assert end==len(b)
    return {'frames':frames,'markers':markers,'end':end}

def main(root):
    rs={}
    for z in sorted(root.glob('ddon-*.zip')):
        if not any(x in z.name for x in ('probe','props','trees','research')):continue
        with zipfile.ZipFile(z) as f:
            for n in f.namelist():
                if n.endswith('.arc'):
                    for (p,k),b in unpack(f.read(n)).items():
                        if k in (b'XFS\0',b'zon\0'):rs[p.replace('\\','/'),k]=b
    result={'XFS':{},'zon':{}}
    for (p,k),b in sorted(rs.items()):
        x=0 if k==b'XFS\0' else b.index(b'XFS\0',16+u(b,12)+12)
        result[k.decode().rstrip('\0')][p]=parse(b,x)
    assert [len(x) for x in result.values()]==[33,10]
    rows=[r for t in result.values() for r in t.values()];print(f'PASS {len(rows)} streams; {sum(len(r["frames"]) for r in rows)} frames; {sum(len(r["markers"]) for r in rows)} markers',file=sys.stderr)
    print(json.dumps(result,separators=(',',':')))
if __name__=='__main__':main(Path(sys.argv[1]))
