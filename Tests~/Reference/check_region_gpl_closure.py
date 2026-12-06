"""Independent original PC SJA/GPL regional join; metadata only."""
import argparse,collections,hashlib,json,struct,zipfile,zlib,re
from pathlib import Path
from check_gpl_spatial_groups import BUNDLES,parse
from ddon_inn_probe import decryptor

def report(root,stage='st0100',region=5):
    dec=decryptor();lots={};gpls={};sja=None;arc_cells=set()
    for bundle in BUNDLES:
        with zipfile.ZipFile(root/bundle) as z:
            for archive in z.namelist():
                if not archive.endswith('.arc'):continue
                m=re.search(r'/lot/'+stage+r'_(\d+)m(\d+)n\.arc$',archive)
                if m:arc_cells.add(tuple(map(int,m.groups())))
                a=z.read(archive)
                if a[:4]!=b'ARCC':continue
                for i in range(struct.unpack_from('<H',a,6)[0]):
                    h=dec(a[8+80*i:88+80*i]);typ,size,flags,off=struct.unpack_from('<4I',h,64);p=h[:64].split(b'\0')[0].decode()
                    if not p.startswith(f'scr\\{stage}\\etc\\'):continue
                    if typ not in (0x15302ef4,0x2a37242d,0x5d25e20a):continue
                    b=zlib.decompress(dec(a[off:off+size]));assert len(b)==flags&0x1fffffff
                    if typ==0x5d25e20a:
                        if sja is not None:assert sja==b
                        sja=b;continue
                    dest=lots if typ==0x15302ef4 else gpls
                    if p in dest:assert dest[p]==b
                    dest[p]=b
    assert sja is not None and sja[:8]==b'sja\0'+struct.pack('<I',19)
    x,z,dx,dz,w,h=struct.unpack_from('<4f2I',sja,8);grid=struct.unpack_from(f'<{w*h}b',sja,32)
    selected={(r,c) for r in range(h) for c in range(w) if grid[r*w+c]==region}
    counts=collections.Counter();bycat={}; required=set();missing=[];selected_refs=set();outside=set();invalid=[];unassigned=[];global_refs=set()
    for path,b in sorted(gpls.items()):
        g,_=parse(b);cat=path[-1];c=collections.Counter()
        for row in g:
            for area,gid,col,r in row['children']:
                stem=f'scr\\st{area:04}\\etc\\st{area:04}_{r:02}m{col:02}n_{cat}{gid:02}'
                if area!=int(stage[2:]) or col>=w or r>=h:kind='invalid';invalid.append(stem)
                elif (r,col)==(0,0):kind='global';global_refs.add(stem)
                elif (r,col) in selected:kind='selected';selected_refs.add((r,col))
                elif grid[r*w+col]<0:kind='unassigned';outside.add(stem);unassigned.append(dict(path=stem,slot=row['slot'],x=col,z=r))
                else:kind='other';outside.add(stem)
                c[kind]+=1
                if stem in lots:c[kind+'Present']+=1
                if kind in ('global','selected'):
                    required.add(stem)
                    if stem not in lots:missing.append(stem)
        counts.update(c);bycat[cat]=dict(c)
    missing=sorted(set(missing))
    return dict(stage=stage,region=region,sjaSha256=hashlib.sha256(sja).hexdigest(),gridWidth=w,gridHeight=h,regionCells=len(selected),presentCellArchives=len(selected&arc_cells),cellsWithGroupReferences=len(selected_refs),cellsWithReferencesAndArchive=len(selected_refs&arc_cells),counts=dict(counts),byCategory=bycat,distinctRequired=len(required),missingRequired=len(set(missing)),missingGlobal=len(global_refs-set(lots)),missingSelected=len(set(missing)-global_refs),invalid=invalid,unassigned=unassigned,missingDigest=hashlib.sha256("\n".join(missing).encode()).hexdigest(),unreferencedSampleLots=sorted(set(lots)-required-outside),missing=missing,absentReferencedCells=sorted(selected_refs-arc_cells))
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('root',type=Path);p.add_argument('--expected',type=Path);a=p.parse_args()
    r=report(a.root)
    if a.expected:assert {k:v for k,v in r.items() if k!='missing'}==json.loads(a.expected.read_text())
    print(json.dumps(r,indent=2))
