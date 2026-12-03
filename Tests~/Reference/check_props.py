"""Reference audit for the supplied inn prop ZIP; no extracted game data is written.
Usage: python check_props.py ddon-inn-props.zip [ddon-stage-probe.zip]
"""
import hashlib, json, struct as s, sys, zipfile, zlib
from collections import Counter
import numpy as np
from ddon_inn_probe import unpack
from ddon_scene_probe import collision

def check_model(b):
    n,nm,nv,ni,nt,vs=s.unpack_from('<HH4I',b,8); no,mo,vo,io,end=s.unpack_from('<5I',b,44)
    assert s.unpack_from('<HH',b,4)==(210,0) and io-vo==vs and (end-io==ni*2 or (ni%2==1 and end-io==ni*2+2 and b[end-2:end]==b"\0\0")) and ni==nt*3
    names=[b[no+i*128:no+(i+1)*128].split(b'\0')[0].decode() for i in range(nm)]
    ranges=[]; positions=[]; uvs=[]; indices=[]; group_info=[]; covered=0; vertex_count=0
    for i in range(n):
        o=mo+i*48; vc=s.unpack_from('<H',b,o+2)[0]; mat=s.unpack_from('<I',b,o+4)[0]>>12&4095; stride,decl=b[o+10:o+12]; first,base=s.unpack_from('<II',b,o+12); start,ic=s.unpack_from('<II',b,o+24)
        assert (stride in (20,24) and decl in (3,67) or stride in (28,32) and decl in (3,67)) and start==covered and mat<nm and ic%3==0 and vc>0
        window=s.unpack_from("<I",b,o+32)[0]; off=base+(first+window)*stride; ranges.append((off,off+vc*stride)); assert ranges[-1][1]<=vs
        pos=np.ndarray((vc,3),'<f4',b,vo+off,(stride,4)).copy(); uv=np.ndarray((vc,2),'<f2',b,vo+off+{0xa7d7d036:16,0x207d6037:16,0xd8297028:20,0xa14e003c:20,0x49b4f029:20,0x926fd02e:20,0x9399c033:20}[s.unpack_from('<I',b,o+20)[0]],(stride,2)).astype('<f4'); idx=np.frombuffer(b,'<u2',ic,io+start*2).astype('<i4')-first
        assert np.isfinite(pos).all() and np.isfinite(uv).all() and idx.min()>=0 and idx.max()<vc
        positions.append(pos);uvs.append(uv);indices.append(idx+vertex_count);group_info.append([stride,decl,first,base,vc,mat,start,ic]); covered+=ic;vertex_count+=vc
    assert covered==ni and vertex_count==nv and sorted(ranges)[0][0]==0 and sorted(ranges)[-1][1]==vs and all(a[1]==c[0] for a,c in zip(sorted(ranges),sorted(ranges)[1:]))
    v=np.concatenate(positions);assert np.allclose(v.min(0),s.unpack_from('<3f',b,80),atol=.02) and np.allclose(v.max(0),s.unpack_from('<3f',b,96),atol=.02)
    return {'vertices':nv,'triangles':nt,'groups':group_info,'positions_sha256':hashlib.sha256(v.astype('<f4').tobytes()).hexdigest(),'indices_sha256':hashlib.sha256(np.concatenate(indices).astype('<i4').tobytes()).hexdigest()},names

def check_material(b,names,resources):
    assert s.unpack_from('<I',b,4)[0]==34
    nm,nt,_,to,mo=s.unpack_from('<5I',b,8); paths=[b[to+i*76+12:to+(i+1)*76].split(b'\0')[0].decode() for i in range(nt)]
    hashes=[]
    for i in range(nm):
        r=s.unpack_from('<15I',b,mo+i*60); hashes.append(r[1]); count=r[6]&4095; off=r[13]; assert off+12*count<=len(b)
        for j in range(count):
            tag,value,_=s.unpack_from('<3I',b,off+j*12)
            if tag&15==3:assert 1<=value<=nt and (paths[value-1],b'TEX\0') in resources
    assert all(zlib.crc32(x.encode())^0xffffffff in hashes for x in names)

def audit(path):
    rows=[]; counts=Counter();seen={}
    with zipfile.ZipFile(path) as z:
        for n in z.namelist():
            if not n.endswith('.arc'):continue
            r=unpack(z.read(n));counts.update(k[1].hex() for k in r)
            for k,v in r.items():
                assert k not in seen or seen[k]==v;seen[k]=v
            op,= [b for k,b in r.items() if k[1]==b'OMPP']; assert len(op)==406 and s.unpack_from('<I',op,4)[0]==69
            oid,h=s.unpack_from('<II',op,8); oid=f'om{oid:06d}'; assert n.rsplit('/',1)[-1]==oid+'.arc'
            match=[(k[0],b) for k,b in r.items() if k[1]==b'MOD\0' and zlib.crc32(k[0].encode())^0xffffffff==h];assert len(match)==(h!=0)
            row={'id':oid,'hash':f'{h:08x}','entries':len(r),'status':'no-model' if not h else 'skeletal' if s.unpack_from('<H',match[0][1],6)[0] else 'static'}
            if match:row['path']=match[0][0].replace('\\','/')
            row['collisions']=[]
            for slot,offset in [('h',337),('e',353)]:
                ch=s.unpack_from('<I',op,offset)[0]
                candidates=[(k[0],b) for k,b in r.items() if k[1]==b'SBC\xff' and zlib.crc32(k[0].encode())^0xffffffff==ch]
                assert len(candidates)==bool(ch), (oid,slot,ch)
                if candidates:
                    path,blob=candidates[0];v,t,meta=collision(blob)
                    row['collisions'].append(dict(slot=slot,path=path.replace('\\','/'),hash=f'{ch:08x}',vertices=len(v),triangles=len(t),positions=hashlib.sha256(v.astype('<f4').tobytes()).hexdigest(),indices=hashlib.sha256(t.astype('<i4').tobytes()).hexdigest()))
            if row['status']=='static':
                p,b=match[0];row['model'],names=check_model(b);check_material(r[p,b'MRL\0'],names,r)
            rows.append(row)
    return {'archives':rows,'counts':dict(counts)}

if __name__=='__main__':
    data=audit(sys.argv[1]); print(json.dumps(data,indent=2))
