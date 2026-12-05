#!/usr/bin/env python3
"""Experimental DDON PC MOD v210 / MRL v34 static environment exporter.
Usage: python ddon_inn_probe.py rm000_m00.arc --out ./ddon-inn
       python ddon_inn_probe.py ddon-inn-probe.zip --out ./ddon-inn
Requires numpy, Pillow, and OpenSSL libcrypto (Linux) or pycryptodome.
Exports a diagnostic OBJ, PNG albedo textures and a JSON material manifest.
Preserves source coordinates/winding by default; --scale 0.01 is provisional.
No game content is embedded in this script.
"""
import argparse, ctypes as ct, ctypes.util, io, json, struct as st, sys, zipfile, zlib
from pathlib import Path, PureWindowsPath
from array import array
KEY=b'ABB(DF2I8[{Y-oS_CCMy(@<}qR}WYX11M)w[5V.~CbjwM5q<F1Iab+-'
def decryptor():
    try:
        from Crypto.Cipher import Blowfish
        cipher=Blowfish.new(KEY,Blowfish.MODE_ECB)
        def swap(b):
            a=array('I');
            if a.itemsize != 4 or len(b)%4: raise ValueError('unaligned 32-bit words')
            a.frombytes(b); a.byteswap(); return a.tobytes()
        return lambda b:swap(cipher.decrypt(swap(b)))
    except ImportError:
        # Prefer PyCryptodome on every platform. Do not try a Linux library
        # name on Windows when the optional Python backend is missing.
        if sys.platform == 'win32':
            raise RuntimeError('ARC reference tests require PyCryptodome on Windows: python -m pip install pycryptodome') from None
        try:
            lib=ct.CDLL(ctypes.util.find_library('crypto') or 'libcrypto.so')
        except OSError as exc:
            raise RuntimeError('Install PyCryptodome: python -m pip install pycryptodome') from exc
        key=ct.create_string_buffer(4168);lib.BF_set_key(key,len(KEY),KEY)
        def dec(b):
            if len(b)%8:raise ValueError('unaligned ciphertext')
            out=ct.create_string_buffer(b,len(b))
            for i in range(0,len(b),8):lib.BF_decrypt(ct.byref(out,i),key)
            return out.raw
        return dec

def unpack(b):
    assert b[:4]==b'ARCC' and st.unpack_from('<H',b,4)[0]==7
    dec=decryptor(); records={}
    for i in range(st.unpack_from('<H',b,6)[0]):
        h=dec(b[8+i*80:88+i*80]);name=h[:64].split(b'\0')[0].decode();typ,size,flags,off=st.unpack_from('<4I',h,64)
        assert off+size<=len(b)
        d=zlib.decompress(dec(b[off:off+size]));assert len(d)==flags&0x1fffffff
        records[(name,d[:4])]=d
    return records

def tex_png(b,path):
    from PIL import Image
    assert b[:4]==b'TEX\0'
    x=st.unpack_from('<I',b,8)[0];w=(x>>6)&8191;h=x>>19;mips=x&63;fmt=b[13];off=st.unpack_from('<I',b,16)[0]
    # 2D only; normal-map swizzle and mask semantics deliberately unresolved.
    if off!=16+4*mips or fmt not in (0x14,0x18,0x19,0x1f):return False
    bc1=fmt in (0x14,0x19);fourcc=b'DXT1' if bc1 else b'DXT5';size=((w+3)//4)*((h+3)//4)*(8 if bc1 else 16)
    assert off+size<=len(b)
    head=b'DDS '+st.pack('<7I',124,0x81007,h,w,size,0,1)+bytes(44)+st.pack('<II4s5I',32,4,fourcc,0,0,0,0,0)+st.pack('<5I',0x1000,0,0,0,0)
    im=Image.open(io.BytesIO(head+b[off:off+size]));im.load();im.save(path);return True

def materials(m,names):
    assert m[:4]==b'MRL\0' and st.unpack_from('<I',m,4)[0]==34
    nm,nt,_,to,mo=st.unpack_from('<5I',m,8); textures=[m[to+i*76+12:to+(i+1)*76].split(b'\0')[0].decode() for i in range(nt)]
    records={st.unpack_from('<I',m,mo+60*i+4)[0]:st.unpack_from('<15I',m,mo+60*i) for i in range(nm)}
    result=[]
    for name in names:
        r=records[zlib.crc32(name.encode())^0xffffffff];bindings=[]
        for i in range(r[6]&0xffff):
            tag,value,shader=st.unpack_from('<3I',m,r[13]+12*i)
            if tag&15==3:
                assert 1<=value<=len(textures)
                bindings.append({'slot':hex(tag>>20),'shader':hex(shader),'texture':textures[value-1]})
        result.append({'name':name,'bindings':bindings})
    return result

def model(b):
    import numpy as np
    assert b[:4]==b'MOD\0' and st.unpack_from('<H',b,4)[0]==210
    n,nmat,nv,ni,nt,vs=st.unpack_from('<HH4I',b,8);no,mo,vo,ioff,end=st.unpack_from('<5I',b,44)
    stride=vs//nv;assert stride in (20,24) and nv*stride==vs and ioff-vo==vs and end-ioff==ni*2
    names=[b[no+i*128:no+(i+1)*128].split(b'\0')[0].decode() for i in range(nmat)]
    v=np.ndarray((nv,3),'<f4',b,vo,(stride,4)).copy();assert np.isfinite(v).all()
    assert np.array_equal(v.min(0),np.array(st.unpack_from('<3f',b,80))) and np.array_equal(v.max(0),np.array(st.unpack_from('<3f',b,96)))
    uv=np.ndarray((nv,2),'<f2',b,vo+stride-4,(stride,2)).astype(np.float32);assert np.isfinite(uv).all()
    indices=np.frombuffer(b,'<u2',ni,ioff);groups=[];count=0
    for i in range(n):
        o=mo+i*48;vc=st.unpack_from('<H',b,o+2)[0];mat=(st.unpack_from('<I',b,o+4)[0]>>12)&0xfff;first=st.unpack_from('<I',b,o+12)[0];start,ic=st.unpack_from('<2I',b,o+24)
        assert b[o+10]==stride and mat<nmat and start==count and ic%3==0 and start+ic<=ni
        idx=indices[start:start+ic];assert first+vc<=nv and idx.min()>=first and idx.max()<first+vc
        groups.append((mat,idx.reshape(-1,3)));count+=ic
    assert count==ni and ni//3==nt
    return v,uv,names,groups

def main():
    import numpy as np
    ap=argparse.ArgumentParser(description=__doc__);ap.add_argument('source',type=Path);ap.add_argument('--out',type=Path,default=Path('ddon-inn'));ap.add_argument('--scale',type=float,default=1);a=ap.parse_args();a.out.mkdir(parents=True,exist_ok=True)
    if a.source.suffix.lower()=='.zip':
        with zipfile.ZipFile(a.source) as z:b=z.read(next(n for n in z.namelist() if n.endswith('rm000_m00.arc')))
    else:b=a.source.read_bytes()
    rs=unpack(b);manifest={};textures={}
    for (name,magic),data in rs.items():
        if magic==b'TEX\0':
            filename=PureWindowsPath(name).name+'.png'
            if tex_png(data,a.out/filename):textures[name]=filename
    for (name,magic),data in rs.items():
        if magic!=b'MOD\0':continue
        v,uv,names,groups=model(data);mats=materials(rs[(name,b'MRL\0')],names);stem=PureWindowsPath(name).name
        with (a.out/(stem+'.mtl')).open('w') as f:
            for mat in mats:
                f.write('newmtl '+mat['name']+'\nKd 1 1 1\n')
                albedo=next((x['texture'] for x in mat['bindings'] if x['slot']=='0x36d'),None)
                if albedo in textures:f.write('map_Kd '+textures[albedo]+'\n')
                f.write('\n')
        with (a.out/(stem+'.obj')).open('w') as f:
            f.write('mtllib '+stem+'.mtl\n');np.savetxt(f,v*a.scale,fmt='v %.7g %.7g %.7g');uv[:,1]=1-uv[:,1];np.savetxt(f,uv,fmt='vt %.7g %.7g')
            for i,(mat,idx) in enumerate(groups):
                f.write(f'g mesh_{i:03d}\nusemtl {names[mat]}\n')
                for x,y,z in idx.astype(np.int64)+1:f.write(f'f {x}/{x} {y}/{y} {z}/{z}\n')
        manifest[name]={'vertices':len(v),'meshes':len(groups),'triangles':sum(len(x[1]) for x in groups),'materials':mats,'scale':a.scale};print(stem,len(v),len(groups),manifest[name]['triangles'])
    (a.out/'manifest.json').write_text(json.dumps(manifest,indent=2));print('Textures converted:',len(textures),'of',sum(m==b'TEX\0' for _,m in rs))
if __name__=='__main__':main()
