"""Audit PC render state fields and optional original PS4 descriptor DIEs.
Usage: python -B check_shader_state_fields.py DDOShaderPackage.mfx [DDOORBIS.elf]
Cross-build field views only; no runtime state precedence or API mapping asserted.
"""
import collections as c, struct as s, sys, hashlib, mmap, bisect
from pathlib import Path
# (member name, byte offset, bit offset from LSB, width). PS4 descriptors.
blend=[('atc_enable',0,0,1),('blend_enable',0,1,8),('blend_src',0,9,8),('blend_dest',0,17,8),('blend_op',0,25,7),('blend_asrc',4,0,8),('blend_adest',4,8,8),('blend_aop',4,16,7)]
depth=[('depth_enable',0,0,1),('depth_wmask',0,1,1),('depth_func',0,2,4),('stencil_enable',0,6,1),('stencil_rmask',0,7,8),('stencil_wmask',0,15,8),('fface_op_fail',0,23,4),('fface_op_dfail',0,27,4),('fface_op_pass',4,0,4),('fface_func',4,4,4),('bface_op_fail',4,8,4),('bface_op_dfail',4,12,4),('bface_op_pass',4,16,4),('bface_func',4,20,4)]
raster=[('fill_mode',0,0,3),('cull_mode',0,3,3),('front_counter',0,6,1),('dclip_enable',0,7,1),('scissor_enable',0,8,1),('msaa_enable',0,9,1),('aline_enable',0,10,1),('dbias',4,0,32),('dbias_clamp',8,0,32),('dbias_slope',12,0,32)]
sampler=[('filter',0,0,8),('address_u',0,8,3),('address_v',0,11,3),('address_w',0,14,3),('max_aniso',0,17,5),('cmp_func',0,22,4)]
# PC mask bytes begin at +8, unlike the PS4 descriptor's +7. Only sampler
# prefix is matched; original PC bytes after it are not assigned PS4 offsets.
schemas={4:blend+[(f'wmask[{i}]',8+i,0,8) for i in range(8)],5:depth,6:raster,3:sampler,10:sampler}
b=Path(sys.argv[1]).read_bytes();n,st=s.unpack_from('<2I',b,12);offs=s.unpack_from(f'<{n-1}I',b,24)
records={};counts=c.Counter();field_count=0;unknown_bits=0
for p,end in zip(offs,offs[1:]+(st,)):
 k=b[p+8]
 if k not in schemas:continue
 name=b[st+s.unpack_from('<I',b,p)[0]:].split(b'\0',1)[0].decode();payload=b[p+24:end];raw=int.from_bytes(payload,'little');covered=0;rebuilt=0;values={}
 for field,offset,shift,width in schemas[k]:
  start=8*offset+shift;mask=((1<<width)-1)<<start
  assert start+width<=8*len(payload) and not covered&mask
  covered|=mask;v=(raw&mask)>>start;rebuilt|=v<<start;values[field]=v;field_count+=1
 assert rebuilt|(raw&~covered)==raw
 unknown_bits+=8*len(payload)-covered.bit_count();records[name]=values;counts[k]+=1
 if k==4:
  assert all(values[f]<=16 for f in ('blend_src','blend_dest','blend_asrc','blend_adest'))
  assert all(values[f]<=4 for f in ('blend_op','blend_aop'))
 if k==5:assert all(values[f]<=7 for f in ('depth_func','fface_func','bface_func'))
 if k==6:assert values['cull_mode']<=2 and values['fill_mode']<=1
 if k in (3,10):assert values['cmp_func']<=7
assert counts=={4:138,5:40,6:21,3:56,10:1} and field_count==3320
assert records['BSBlendAlpha']['blend_src']==4 and records['BSBlendAlpha']['blend_dest']==5 and records['BSBlendAlpha']['blend_asrc']==1
assert sum(v.get('blend_enable')==3 for v in records.values())==3
assert records['DSZTestWrite']['depth_func']==3 and records['DSZTestWriteGT']['depth_func']==4
assert records['DSPrimStencilTestEQ']['fface_func']==2 and records['DSPrimStencilTestNEQ']['bface_func']==5
assert records['RSMesh']['cull_mode']==2 and records['RSMeshCF']['cull_mode']==1 and records['RSMeshCN']['cull_mode']==0
assert records['RSWireFrame']['fill_mode']==0 and records['RSMeshBias1']['dbias']==0xffffffe0
assert records['SSWrapPoint']['address_u']==0 and records['SSClampPoint']['address_u']==2 and records['SSBorderPoint']['address_u']==3
assert records['SSShadowDepthComp']['cmp_func']==4
print('PASS PC state fields:',dict(counts),field_count,'named field instances;',unknown_bits,'unassigned bits retained')
if len(sys.argv)>2:
 with open(sys.argv[2],'rb') as f, mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ) as m:
  assert hashlib.sha256(m).hexdigest()=='4236f598acc8f15893181455ed195e39dfa4dbfda4eeda8b56fcbd82312c63c0'
  I,A,S,E=0x294177e,0x2b995b42,0x2eb4dd2e,0x294177e+0x28081f4b
  def u(p,n):return int.from_bytes(m[p:p+n],'little')
  def leb(p,signed=False):
   v=shift=0
   while True:
    q=m[p];p+=1;v|=(q&127)<<shift;shift+=7
    if q<128:return (v-(1<<(shift+7)) if signed and q&64 else v),p
  units=[];p=I
  while p<E:units.append(p);p+=4+u(p,4)
  def decoder(offset):
   p=I+offset;cu=units[bisect.bisect_right(units,p)-1];a=A+u(cu+6,4);table={}
   while True:
    code,a=leb(a)
    if not code:break
    tag,a=leb(a);child=m[a];a+=1;attrs=[]
    while True:
     attr,a=leb(a);form,a=leb(a)
     if not attr:break
     attrs.append((attr,form))
    table[code]=(tag,child,attrs)
   def die(p):
    code,p=leb(p)
    if not code:return 0,0,{},p
    tag,child,attrs=table[code];vals={}
    for at,form in attrs:
     if form in (13,15):v,p=leb(p,form==13)
     else:
      width={5:2,6:4,7:8,11:1,12:1,14:4,19:4,25:0}[form];v=u(p,width);p+=width
      if form==14:v=m[S+v:m.find(b'\0',S+v)].decode()
     vals[at]=v
    return tag,child,vals,p
   return die,p
  for offset,name,size,fields in [(0x26d916ae,'BLEND_DESC',16,blend),(0x26d91a90,'DEPTHSTENCIL_DESC',8,depth),(0x26d918bd,'RASTERIZER_DESC',16,raster),(0xe26154,'SAMPLER_DESC',56,sampler)]:
   die,p=decoder(offset);tag,child,d,p=die(p);assert tag==0x13 and child and d[3]==name and d[11]==size
   for field,byte,shift,width in fields:
    tag,child,d,p=die(p);assert tag==0xd and d[3]==field and d[56]==byte
    if 13 in d:assert d[13]==width and 8*d[11]-d[12]-width==shift
    else:assert width==32 and shift==0 and name=='RASTERIZER_DESC'
   if name=='BLEND_DESC':
    tag,child,d,p=die(p);assert d[3]=='wmask' and d[56]==7
  enums=[(0x2483206c,'BLEND_TYPE','BLEND_','ZERO ONE SRC_COLOR INV_SRC_COLOR SRC_ALPHA INV_SRC_ALPHA DEST_ALPHA INV_DEST_ALPHA DEST_COLOR INV_DEST_COLOR SRC_ALPHA_SAT BLEND_FACTOR INV_BLEND_FACTOR SRC1_COLOR INV_SRC1_COLOR SRC1_ALPHA INV_SRC1_ALPHA'),(0x248320db,'BLEND_OP_TYPE','BLEND_OP_','ADD SUBTRACT REV_SUBTRACT MIN MAX'),(0x20194,'COMPARISON_FUNC','CMP_','NEVER LESS EQUAL LESS_EQUAL GREATER NOT_EQUAL GREATER_EQUAL ALWAYS'),(0x12bc830c,'CULL_MODE','CULL_','NONE FRONT BACK'),(0x24d41c15,'FILL_MODE','FILL_','WIREFRAME SOLID')]
  for offset,name,prefix,names in enums:
   die,p=decoder(offset);tag,child,d,p=die(p);assert tag==4 and child and d[3]==name
   for value,suffix in enumerate(names.split()):
    tag,child,d,p=die(p);assert tag==0x28 and d[3]==prefix+suffix and d[28]==value
   assert die(p)[0]==0
  print('PASS original PS4 descriptor and enum DIEs: 4 descriptors, 5 enums')
  # Backend enum names are distinct from the original MT descriptor codes.
  for offset,name,prefix,suffixes in [
      (0x1c251,'StencilOp','kStencilOp','Keep Zero Ones ReplaceTest ReplaceOp AddClamp SubClamp Invert AddWrap SubWrap And Or Xor Nand Nor Xnor'),
      (0x72f911,'WrapMode','kWrapMode','Wrap Mirror ClampLastTexel MirrorOnceLastTexel ClampHalfBorder MirrorOnceHalfBorder ClampBorder MirrorOnceBorder'),
      (0x72f94b,'FilterMode','kFilterMode','Point Bilinear AnisoPoint AnisoBilinear')]:
   die,p=decoder(offset);tag,child,d,p=die(p);assert tag==4 and child and d[3]==name
   for value,suffix in enumerate(suffixes.split()):
    tag,child,d,p=die(p);assert tag==0x28 and d[3]==prefix+suffix and d[28]==value
   assert die(p)[0]==0
  die,p=decoder(0xe26154);tag,child,d,p=die(p)
  for _ in sampler:tag,child,d,p=die(p)
  tag,child,d,p=die(p);assert tag==0xd and d[3]=='lod_bias' and d[56]==4
  print('PASS original PS4 backend enum DIEs: StencilOp, WrapMode, FilterMode; sampler lod_bias')
