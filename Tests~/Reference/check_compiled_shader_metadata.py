"""Independent PC SPK v36 directory, key-chain and recursive CTAB audit.
Usage: python -B check_compiled_shader_metadata.py extracted.spkg DDOShaderPackage.mfx
Input files are not modified. Original sample counts are assertions, not parser limits.
"""
from pathlib import Path
from collections import Counter, defaultdict
import struct as s, sys, zlib
b=Path(sys.argv[1]).read_bytes();m=Path(sys.argv[2]).read_bytes()
u=lambda p:s.unpack_from('<I',b,p)[0]
assert b[:4]==b'SPK\0' and m[:4]==b'MFX\0' and u(4)==s.unpack_from('<I',m,8)[0]
version,nv,nvs,nps,zero,ni=s.unpack_from('<6H',b,8)
nk,nr,code_length,code_start=s.unpack_from('<4I',b,20)
assert (version,nv,nvs,nps,zero,ni,nk,nr)==(36,4876,1502,1397,0,76,5569,11419)
# The stored pointers are relative to byte 36, not to the end of the 40-byte read.
parameter,resource,input_start,vs_start,ps_start,key_start,key_end=[36+x for x in s.unpack_from('<7I',b,36)]
variant_start=64+4096*4
assert parameter==variant_start+36*nv and resource>=parameter and (resource-parameter)%4==0
assert input_start==resource+4*nr and vs_start==input_start+24*ni
assert ps_start==vs_start+12*nvs and key_start==ps_start+12*nps==key_end
assert code_start==key_start+16*nk and code_start+code_length==len(b)
slots=s.unpack_from(f'<{nr}I',b,resource);params=s.unpack_from(f'<{(resource-parameter)//4}I',b,parameter)
assert len(params)==24234
count,strings=s.unpack_from('<2I',m,12);records=s.unpack_from(f'<{count-1}I',m,24)
labels=[''];kinds=[-1];layout_hash=defaultdict(list)
for slot,p in enumerate(records,1):
    assert s.unpack_from('<I',m,p+12)[0]>>16==slot
    q=strings+s.unpack_from('<I',m,p)[0];name=m[q:m.index(0,q)].decode();labels.append(name);kinds.append(m[p+8]);
    if kinds[-1]==137:layout_hash[(~zlib.crc32(name.encode())&0xfffff)<<12].append(slot)
assert all(0<i<len(labels) and kinds[i] in (0,1,3,10) for i in slots)
assert Counter(kinds[i] for i in slots)=={0:6332,1:2906,3:2181}
inputs=[s.unpack_from('<6I',b,input_start+24*i) for i in range(ni)]
assert all((v&4095)==0 and (not v or len(layout_hash[v])==1) for row in inputs for v in row[:4])
assert sum(v!=0 for row in inputs for v in row[:4])==112
variants=[s.unpack_from('<9I',b,variant_start+36*i) for i in range(nv)]
def validate_variant(row):
    assert row[1]<len(params) and row[4]<nvs and row[5]<nps and row[6]<ni and row[8]>0 and row[7]+row[8]<=nr
for row in variants:validate_variant(row)
assert len(set(row[4] for row in variants))==nvs and len(set(row[5] for row in variants))==nps
assert len(set(row[1] for row in variants))==1068
# Every nonzero key is reached exactly once, including bucket zero's special chain.
buckets=list(s.unpack_from('<4096I',b,64));keys=[s.unpack_from('<4I',b,key_start+16*i) for i in range(nk)]
def validate_keys(buckets,keys):
    assert buckets[0]==0 and keys[0][:2]==(0,0)
    seen={0};pairs=set();max_chain=0
    for k,head in enumerate(buckets):
        idx=keys[0][2] if k==0 else head;length=0
        while idx:
            assert 0<idx<len(keys) and idx not in seen
            low,high,nxt,var=keys[idx];assert low&4095==k and (low,high) not in pairs and var<nv
            seen.add(idx);pairs.add((low,high));idx=nxt;length+=1
        max_chain=max(max_chain,length)
    assert len(seen)==len(keys) and all(row[2]<len(keys) and row[3]<nv for row in keys)
    return max_chain
assert validate_keys(buckets,keys)==9
negative=0
def rejects(f,*args):
    global negative
    try:f(*args)
    except (AssertionError,ValueError,s.error):negative+=1
    else:raise RuntimeError('accepted malformed metadata')
for row in variants:
    for col,value in [(1,len(params)),(4,nvs),(5,nps),(6,ni),(7,nr),(8,0)]:
        bad=list(row);bad[col]=value;rejects(validate_variant,bad)
for i in (1,1745,nk-1):
    bad=keys.copy();r=list(bad[i]);r[2]=i;bad[i]=tuple(r);rejects(validate_keys,buckets,bad)
bad=buckets.copy();bad[1]=nk;rejects(validate_keys,bad,keys)
print('PASS metadata:',nv,'variants;',nk-1,'nonzero keys;',len(params),'parameter words;',nr,'MFX slots;',ni,'input combinations; 112 layout hashes;',negative,'negative cases')
print('Variant pairs',len(set((x[4],x[5]) for x in variants)),'referenced variant IDs',len(set(x[3] for x in keys[1:])))
# Independently walk every CTAB type graph, canonicalizing by absolute pointer.
constants=types=members=empty=reflection_negative=0
ctab_registers=[]
p=code_start
for i in range(nvs+nps):
    v=0xfffe0300 if i<nvs else 0xffff0300;assert u(p)==v
    d=vs_start+12*i if i<nvs else ps_start+12*(i-nvs)
    assert u(d+4)==0 and u(d+8)==p-code_start
    p+=4;token=u(p);assert token&65535==65534 and b[p+4:p+8]==b'CTAB'
    end=p+4+4*(token>>16&32767);base=p+8;size,creator,ver,n,table,flags,target=s.unpack_from('<7I',b,base)
    assert size==28 and ver==v;empty+=n==0
    def bound(o,length):assert 28<=o<=end-base and 0<=length<=end-base-o
    def name(o):
        bound(o,1);q=b.index(0,base+o,end);assert q>base+o;return b[base+o:q].decode('ascii')
    name(creator);name(target)
    if n:bound(table,20*n)
    else:assert table==0
    known=set();active=set()
    def walk(o):
        global members
        bound(o,16);assert o not in active
        if o in known:return
        known.add(o);active.add(o)
        cl,dt,row,col,el,nm,mt=s.unpack_from('<6HI',b,base+o);assert row>0 and col>0 and el>0
        if nm:
            bound(mt,8*nm)
            for j in range(nm):
                a,t=s.unpack_from('<2I',b,base+mt+8*j);name(a);walk(t);members+=1
        else:assert mt==0
        active.remove(o)
    stage={}
    for j in range(n):
        a,reg,idx,nreg,res,t,default=s.unpack_from('<I4H2I',b,base+table+20*j);label=name(a);assert default==0;walk(t);constants+=1
        key=(reg,idx,nreg);assert key not in stage;stage[key]=label
    ctab_registers.append(stage)
    for bad in (0,end-base,end-base+1):
        before=negative;rejects(bound,bad,16);assert negative==before+1;reflection_negative+=1
    types+=len(known);p=end
    while u(p)!=65535:p+=4*(1+(u(p)>>24&15))
    p+=4
assert p==len(b) and (constants,types,members,empty)==(33588,20281,4652,5)
print('PASS all 2899 program directory offsets and CTAB graphs:',constants,'constants;',types,'canonical local types;',members,'nested members;',empty,'empty tables;',reflection_negative,'invalid relative pointer tests')

# Original PC stage descriptors: compare each declared slice with the independently
# walked CTAB register tuples and MFX name/constant descriptor tables.
from bisect import bisect_right
starts=sorted(set(row[1] for row in variants))+[len(params)]
coverage=set();kinds_seen=Counter();short=odd=direct=0
def count_fields(w):
    return (w&255,(w>>8)&15,(w>>12)&255,(w>>20)&255,w>>28)
for row in variants:
    start=row[1];end=starts[bisect_right(starts,start)]
    resources=slots[row[7]:row[7]+row[8]]
    consumed=0
    for packed,program in ((row[2],row[4]),(row[3],nvs+row[5])):
        n,pairs,regular,unknown,special=count_fields(packed)
        assert not unknown and n==pairs+regular+special and start+consumed+n<=end
        oracle=dict(ctab_registers[program]);assert len(oracle)==n
        for j,w in enumerate(params[start+consumed:start+consumed+n]):
            coverage.add(start+consumed+j)
            if j<pairs:
                sampler=resources[(w>>12)&1023];tex=resources[w>>22]
                assert kinds[sampler]==3 and kinds[tex]==1
                assert oracle.pop((3,w&4095,1))==labels[sampler]+'__'+labels[tex]
                kinds_seen['pair']+=1
            else:
                slot=resources[(w>>1)&127];source=(w>>8)&255
                label=oracle.pop((2,(w>>16)&255,w>>24))
                if j>=pairs+regular:
                    assert source==3 and kinds[slot]==1 and label=='__'+labels[slot]+'__invsize'
                    kinds_seen['special']+=1
                else:
                    assert kinds[slot]==0;odd+=w&1
                    off=records[slot-1];words,nmembers=s.unpack_from('<2H',m,off+24)
                    assert 4*source<words
                    table=s.unpack_from('<I',m,off+32)[0]
                    found=False
                    for k in range(nmembers):
                        at=table+28*k
                        no=s.unpack_from('<I',m,at)[0]+strings
                        member=m[no:m.index(0,no)].decode()
                        wordoff=(s.unpack_from('<I',m,at+16)[0]>>8)&65535
                        if label==member and wordoff==4*source:found=True;break
                    if found:direct+=1
                    else:assert label==('Globals' if labels[slot]=='$Globals' else labels[slot])+'__packed'+str(source)
                    kinds_seen['constant']+=1
        assert not oracle;consumed+=n
    short+=start+consumed<end
assert kinds_seen=={'pair':19869,'constant':88988,'special':1143}
assert len(coverage)==24234 and short==21 and odd==8 and direct==44902
print('PASS PC stage slices:',2*len(variants),'stages;',sum(kinds_seen.values()),'bindings;',short,'short shared windows;',direct,'named members')

# Reproduce the metadata-only original fixture manifest, without writing any payload.
import hashlib, json
report=dict(spkg_sha256=hashlib.sha256(b).hexdigest(),mfx_sha256=hashlib.sha256(m).hexdigest(),
    stage_instances=2*len(variants),bindings=sum(kinds_seen.values()),
    sampler_texture_pairs=kinds_seen['pair'],ordinary_constants=kinds_seen['constant'],
    generated_constants=kinds_seen['special'],covered_parameter_words=len(coverage),
    short_windows=short,odd_ordinary_words=odd,named_member_occurrences=direct)
fixture=Path(__file__).with_name('pc_shader_bindings_expected.json')
assert report==json.loads(fixture.read_text(encoding='utf-8'))
if len(sys.argv)==4:
    with Path(sys.argv[3]).open('x',encoding='utf-8') as out:
        json.dump(report,out,indent=2);out.write('\n')
