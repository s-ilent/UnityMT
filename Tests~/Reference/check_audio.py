"""DDON mono MS ADPCM reference audit. No original audio is written to the package."""
import collections, hashlib, json, struct as s, subprocess, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack
ADAPT=[230,230,230,230,307,409,512,614,768,614,512,409,307,230,230,230]
def decode(b):
    assert b[:4]==b'RIFF' and b[8:12]==b'WAVE';end=s.unpack_from('<I',b,4)[0]+8;assert 12<=end<=len(b);o=12;chunks={}
    while o<end:
        k,n=s.unpack_from('<4sI',b,o);assert o+8+n+(n&1)<=end;chunks[k]=b[o+8:o+8+n];o+=8+n+(n&1)
    f=chunks[b'fmt '];form,ch,rate,avg,align,bits,extra,spb,ncoef=s.unpack_from('<HHIIHHHHH',f);assert (form,ch,bits)==(2,1,4) and spb==2+2*(align-7);coef=[s.unpack_from('<hh',f,22+i*4) for i in range(ncoef)];data=chunks[b'data'];assert len(data)%align==0
    out=[]
    for p in range(0,len(data),align):
        pred,delta,a,b=s.unpack_from('<BHhh',data,p);c1,c2=coef[pred];out.extend((b,a))
        for packed in data[p+7:p+align]:
            for nib in (packed>>4,packed&15):
                q=a*c1+b*c2;value=max(-32768,min(32767,(abs(q)//256 if q>=0 else -(abs(q)//256))+(nib if nib<8 else nib-16)*delta));out.append(value);b,a=a,value;delta=max(16,delta*ADAPT[nib]//256)
    loops=[list(s.unpack_from('<6I',chunks[b'smpl'],36+24*i)) for i in range(s.unpack_from('<I',chunks[b'smpl'],28)[0])];return rate,s.pack('<%dh'%len(out),*out),loops
if __name__=='__main__':
    root=Path(sys.argv[1]);r={}
    for zpath in sorted(root.glob('ddon-*.zip')):
        if not any(x in zpath.name for x in ('probe','props','trees','research')):continue
        with zipfile.ZipFile(zpath) as z:
            for n in z.namelist():
                if n.endswith('.arc'):
                    for (p,m),b in unpack(z.read(n)).items():
                        if m==b'RIFF':r[p]=b
    report={};comparisons=0; mismatches=[]
    for idx,(p,b) in enumerate(sorted(r.items())):
        rate,pcm,loops=decode(b);report[p]={'rate':rate,'samples':len(pcm)//2,'sha256':hashlib.sha256(pcm).hexdigest(),'loops':loops}
        if idx%67==0:
            ff=subprocess.run(['ffmpeg','-v','error','-i','pipe:0','-f','s16le','-acodec','pcm_s16le','pipe:1'],input=b,stdout=subprocess.PIPE,check=True).stdout
            if ff==pcm:comparisons+=1
            else:mismatches.append((p,len(ff),len(pcm)))
    print(json.dumps({'clips':len(report),'ffmpeg_exact':comparisons,'ffmpeg_mismatches':mismatches,'resources':report},indent=2))
