using System;
namespace UnityMT {
 // Named layout candidates from PS4 S2 DWARF, cross-checked on PC S3 EFL spans.
 // Source fields remain independent of scene projection. No playback semantics inferred.
 internal static class EffectParameterTrees {
  struct Field { internal string Name; internal int Offset,Count,Shift,Bits; internal char Kind; internal Field(string name,int offset,int count,char kind,int shift=0,int bits=0){Name=name;Offset=offset;Count=count;Kind=kind;Shift=shift;Bits=bits;} }
  static Field U(string n,int o,int c=1)=>new Field(n,o,c,'u');
  static Field I(string n,int o,int c=1)=>new Field(n,o,c,'i');
  static Field F(string n,int o,int c)=>new Field(n,o,c,'f');
  static Field R(string n,int o)=>new Field(n,o,1,'r');
  static Field B(string n,int o,int shift,int bits)=>new Field(n,o,1,'b',shift,bits);
  static readonly Field[] EFL_INDEX={
   B("JointIndex",0,0,8),
   B("GeneratorParamOffset",0,8,24),
   B("ParticleType",4,0,8),
   B("ParticleParamOffset",4,8,24),
   B("GeneratorType",8,0,4),
   B("LifeType",8,4,4),
   B("LifeParamOffset",8,8,24),
   B("MoveType",12,0,4),
   B("ParticleAlternativeFlag",12,4,4),
   B("MoveParamOffset",12,8,24)
  };
  static readonly Field[] EFL_GENERATOR={
   U("GroupFlag",0),
   U("MaterialFlag",4),
   U("GeneratorOptionFlag",8),
   B("ParticleNum",12,0,16),
   B("UnitEndType",12,16,8),
   B("RandomNoNum",12,24,8),
   I("RandomNo",16,8),
   B("AxisType",48,0,4),
   B("LODType",48,4,4),
   B("VibReqType",48,8,8),
   B("VibPad",48,16,8),
   B("VibCamera",48,24,8),
   U("VibPriority",52),
   B("VibListNo",56,0,16),
   B("VibOptionFlag",56,16,16),
   B("SeReqNo",60,0,16),
   B("SeOptionFlag",60,16,16),
   F("ParticleScale",64,2),
   R("SetNum",72),
   R("LoopNum",76),
   R("SetFrame",80),
   R("IntervalFrame",84),
   F("SetFrameDist",88,1),
   F("IntervalFrameDist",92,1),
   F("Range",96,6),
   B("RangeType",120,0,8),
   B("RangeDirType",120,8,8),
   B("RangeOptionFlag",120,16,8),
   B("RangeDisperseType",120,24,8),
   B("RangeStripType",124,0,8),
   B("RangeStripFlag",124,8,8),
   B("RangeStripPartsNo",124,16,16),
   F("RangeDirBlendRate",128,2),
   F("RangeScaleX",136,2),
   F("RangeScaleY",144,2),
   F("RangeScaleZ",152,2),
   B("RangeDivideNum",160,0,16),
   B("BoundaryFlag",160,16,4),
   B("Generator04a2",160,20,4),
   B("Generator08a3",160,24,8),
   F("RangeCollisionDist",164,1),
   F("RangeCollCorrectDist",168,1),
   R("RevivalFrame",172),
   F("SetNumCorrectCoef",176,1),
   B("KeyframeSetNumParamOffset",180,0,16),
   B("KeyframeRangeParamOffset",180,16,16),
   B("RangeStripPathOffset",184,0,16),
   B("ExtVibrationPathOffset",184,16,16),
   B("SoundRequestPathOffset",188,0,16),
   B("BoundaryParamOffset",188,16,16)
  };
  static readonly Field[] EFL_PARTICLE_COMMON={
   B("DrawMode",0,0,8),
   B("EntryType",0,8,8),
   B("CullingFlag",0,16,8),
   B("BlendState",0,24,8),
   U("ParticleOptionFlag",4),
   U("LightGroupFlag",8),
   I("Zofs",12),
   F("OtDepthBias",16,1),
   B("FixOtDepth",20,0,16),
   B("VolumeBlendRate",20,16,8),
   B("VolumeBlendRateRange",20,24,8),
   B("ColorCorrectType",24,0,4),
   B("GpuParticleType",24,4,4),
   B("ShadeLightType",24,8,4),
   B("ShaderType",24,12,4),
   B("SynchroUnitFlag",24,16,1),
   B("OtDepthBiasFlag",24,17,1),
   B("SynchroUnitLimitFlag",24,18,1),
   B("PScaleAdaptedFlag",24,19,1),
   B("PCommon041a",24,20,4),
   B("RotOptionFlag",24,24,8),
   F("ScaleAddCoef",28,1),
   F("Intensity",32,2),
   F("Scale",40,2),
   F("ScaleAdd",48,2),
   B("KeyframeIntensityParamOffset",56,0,16),
   B("KeyframeScaleParamOffset",56,16,16),
   B("LevelCorrectionParamOffset",60,0,16),
   B("CullingParamOffset",60,16,16)
  };
  static readonly Field[] EFL_LIFE_FRAME={
   R("AppearFrame",0),
   R("KeepFrame",4),
   R("VanishFrame",8),
   B("KeepHoldFlag",12,0,1),
   B("KeyframeKeepFrameParamOffset",12,1,15),
   B("KeepHoldFrame",12,16,16)
  };
  static readonly Field[] EFL_MOVE_COMMON={
   U("MoveOptionFlag",0),
   B("ForceType",4,0,8),
   B("RotAxisType",4,8,4),
   B("RotOrder",4,12,4),
   B("CollParamOffset",4,16,16),
   F("ForceRate",8,2)
  };
  // PS4 nEffect structures: DIEs 25c362b5, 257a0095, 257a05e8,
  // 257a0623, 2579ff3a, 257a065e. Named PC candidates, not playback.
  static readonly Field[] LifeCurveFields={F("LifeRateCurve.mX",0,3),U("LifeRateCurve.mLoopFlag",12),F("LifeRateCurve.mY",16,4),R("LifeRateFrame",32),R("VanishFrame",36),U("LCurveFrame3228",40),U("LCurveFrame322c",44)};
  static readonly Field[] MoveBaseFields={F("Rot[0]",0,2),F("Rot[1]",8,2),F("Rot[2]",16,2),F("Speed",24,2),F("Gravity",32,2),B("KeyframeRotParamOffset",40,0,16),B("KeyframeSpeedParamOffset",40,16,16),B("KeyframeFallSpeedParamOffset",44,0,16),B("MBase163e",44,16,16)};
  static readonly Field[] MoveAddFields={F("Acceleration",0,2),R("AlwaysCorrectReleaseFrame",8),U("MAdd324c",12)};
  static readonly Field[] MoveMulFields={F("SpeedCoef",0,2),R("AlwaysCorrectReleaseFrame",8),U("MMul324c",12)};
  static readonly Field[] MovePathFields={B("ReleaseType",0,0,8),B("OptionFlag",0,8,8),B("KeyframeReleaseFrameParamOffset",0,16,16),R("ReleaseFrame",4),F("Acceleration",8,2),F("Path3DScaleX",16,2),F("Path3DScaleY",24,2),F("Path3DScaleZ",32,2),F("PathLengthScale",40,2)};
  static readonly Field[] MoveStripFields={F("Distance",0,2),B("PathStripType",8,0,8),B("PathStripFlag",8,8,8),B("PathStripPartsNo",8,16,16),U("PathCurveDivideNum",12)};
  static readonly Field[] MoveReachFields={F("ReachCurve.p1/p2",0,2),R("ReachFrame",8),U("MPathStrip32cc",12)};
  static readonly Field[] MoveSpinFields={F("CircleRot[0]",0,2),F("CircleRot[1]",8,2),F("CircleRot[2]",16,2),F("CircleRotAdd[0]",24,2),F("CircleRotAdd[1]",32,2),F("CircleRotAdd[2]",40,2),F("CircleRotAddCoef",48,3),F("CircleRadius",64,2),F("CircleRadiusAdd",72,2),F("CircleRadiusAddCoef",80,1),B("CircleRotAddRandomReverse",84,0,1),B("CircleRadiusAddRandomReverse",84,1,1),B("CircleAngleAddRandomReverse",84,2,1),B("ApplyGeneratorRotation",84,3,1),B("MSpin04a4",84,4,4),B("MSpin08a5",84,8,8),B("MSpin08a6",84,16,8),B("MSpin08a7",84,24,8),F("CircleAngle",88,2),F("CircleAngleAdd",96,2),F("CircleAngleAddCoef",104,1),U("MSpin32bc",108)};
  static readonly string[] LifeNames={"NONE","FRAME_ALPHA","FRAME_COLOR","KEYFRAME_ALPHA","KEYFRAME_COLOR","HIDEFRAME_ALPHA","HIDEFRAME_COLOR","CURVEFRAME_ALPHA","CURVEFRAME_COLOR"};
  static readonly string[] MoveNames={"NONE","ADD","MUL","PATH_STRIP","PATH_CHAIN","PATH_KEYFRAME","PATH_LINE","CUSTOM","SPIN","ADD_FAST","MUL_FAST","SPIN_FAST"};
  static string EnumName(string[] names,int type)=>type>=0&&type<names.Length?names[type]:"unknown";
  static readonly Field[] EFL_JOINT={
   B("JointIndex",0,0,8),
   B("Order",0,8,4),
   B("RelationType",0,12,4),
   B("RelationScaleType",0,16,4),
   B("SubOrder",0,20,4),
   B("SubRelationType",0,24,4),
   B("SubRelationScaleType",0,28,4),
   B("ParentSymmetry",4,0,1),
   B("ParentSymmetryScale",4,1,1),
   B("ConstUpdateFlag",4,2,1),
   B("MoveConstUpdateFlag",4,3,1),
   B("SubWmatFlag",4,4,1),
   B("OfsScaleFlag",4,5,1),
   B("Joint0204",4,6,2),
   B("Joint0805",4,8,8),
   B("JointOptionFlag",4,16,16),
   F("Scale",8,6),
   F("Ofs",32,3),
   I("ParentNo",44),
   F("Quat",48,4),
   F("SubOfs",64,3),
   I("SubParentNo",76),
   F("SubQuat",80,4),
   I("RandomNo",96),
   R("WaitFrame",100),
   B("KeyframeScaleParamOffset",104,0,16),
   B("KeyframeOfsParamOffset",104,16,16),
   B("KeyframeAngleParamOffset",108,0,16),
   B("AngleRangeParamOffset",108,16,16)
  };
  static int Add(SourceTree t,int parent,int p,int size,string name,Field[] fields){
   var b=new Bin(t.Bytes);int root=t.Add(parent,name,"effect schema",p,size,"Partial","Named fields from PS4 debug layout; PC correspondence supported by span checks. Runtime semantics unresolved.");
   foreach(var f in fields){int at=p+f.Offset,len=f.Count*4;Bin.Require(f.Offset>=0&&f.Offset<=size-len,"Effect schema field outside span");uint word=b.U32(at);
    if(f.Kind=='f'){var values=new float[f.Count];bool finite=true;for(int i=0;i<f.Count;i++){values[i]=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(at+4*i)));finite&=!float.IsNaN(values[i])&&!float.IsInfinity(values[i]);}int node=t.Add(root,f.Name,"effect float field",at,len,finite?"Partial":"Opaque",finite?SourceTree.Floats(values):"Non-finite; raw bytes retained");if(finite)t.Nodes[node].floats=values;}
    else if(f.Kind=='r'){int node=t.Add(root,f.Name,"effect U16 range",at,4,"Partial",$"s={word&65535}; r={word>>16}");t.Nodes[node].floats=new float[]{word&65535,word>>16};}
    else if(f.Kind=='b'){uint value=(word>>f.Shift)&((1u<<f.Bits)-1u);int node=t.Add(root,f.Name,"effect bitfield",at,4,"Partial",$"{value} (bits {f.Shift}..{f.Shift+f.Bits-1})");t.Nodes[node].integer=value;}
    else if(f.Count==1){long value=f.Kind=='i'?(long)unchecked((int)word):word;int node=t.Add(root,f.Name,"effect integer field",at,4,"Partial",value+" / "+SourceTree.Hex(word));t.Nodes[node].integer=value;}
    else {int node=t.Add(root,f.Name,"effect integer array",at,len,"Partial");for(int i=0;i<f.Count;i++){uint v=b.U32(at+4*i);long value=f.Kind=='i'?(long)unchecked((int)v):v;int child=t.Add(node,"["+i+"]","effect integer field",at+4*i,4,"Partial",value+" / "+SourceTree.Hex(v));t.Nodes[child].integer=value;}}
   }return root;
  }
  internal static void Index(SourceTree t,int parent,int p,int jointCount,int[] joints){
   var b=new Bin(t.Bytes);int node=Add(t,parent,p,16,"EFL_INDEX",EFL_INDEX);int joint=(int)(b.U32(p)&255);
   // Preserve numeric discriminator nodes; names are PS4 enum candidates.
   t.Add(node,"Lifetime enum (PS4)","effect enum",p+8,4,"Partial",EnumName(LifeNames,(int)((b.U32(p+8)>>4)&15)));
   t.Add(node,"Movement enum (PS4)","effect enum",p+12,4,"Partial",EnumName(MoveNames,(int)(b.U32(p+12)&15)));
   if(joint<jointCount){int target=48+joints[joint];if((b.U32(target)&255)==joint){int link=t.Add(node,"Referenced joint "+joint,"effect joint reference",target,4,"Partial","Secondary offset table index; matching joint ID");t.Nodes[link].integer=joint;}}
  }
  internal static void Generator(SourceTree t,int parent,int p)=>Add(t,parent,p,192,"EFL_GENERATOR",EFL_GENERATOR);
  static readonly Field[] DrawFields={B("ColorFlag",0,0,8),B("KeyframePatSpeedParamFlag",0,8,1),B("PDrawCommon0741",0,9,7),B("KeyframeColorParamOffset",0,16,16),B("KeyframePatNoParamOffset",4,0,16),B("PDrawCommon1646",4,16,16),U("Color (packed words)",8,2)};
  static readonly Field[] PatternFields={B("AnimFlag",0,0,16),B("SeqNoMin",0,16,8),B("SeqNoRange",0,24,8),B("PatNoMin",4,0,16),B("PatNoRange",4,16,16),F("PatSpeed",8,1),F("PatNoMax",12,1)};
  static readonly Field[] PrimitiveFields={F("PatCenter",0,2),B("FresnelFactorFix",8,0,16),B("FresnelBiasFix",8,16,16),F("FresnelExponent",12,1)};
  static string Path64(Bin b,int p,string prefix="effect\\tex\\"){int n=0;while(n<64&&b.B(p+n)!=0){if(b.B(p+n)<32||b.B(p+n)>126)return null;n++;}if(n==64)return null;string v=b.Text(p,n);return v.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)?v:null;}
  internal static void Particle(SourceTree t,int parent,int p,int size,int type){
   if(size>=64)Add(t,parent,p,64,"EFL_PARTICLE_COMMON (candidate prefix)",EFL_PARTICLE_COMMON);
   // PC corpus: model-backed particles and additional texture-bearing variants.
   if(type==5)ParticlePath(t,parent,p,size,80,"effect\\mod\\","rModel");
   if(type==8){ParticlePath(t,parent,p,size,96,"effect\\tex\\","rTexture");ParticlePath(t,parent,p,size,160,"effect\\tex\\","rTexture");}
   if(type==7){ParticlePath(t,parent,p,size,160,"effect\\tex\\","rTexture");ParticlePath(t,parent,p,size,224,"effect\\tex\\","rTexture");}
   if(size<368||(type!=0&&type!=1&&type!=2&&type!=23&&type!=6&&type!=20))return;
   var b=new Bin(t.Bytes);string texture=Path64(b,p+112),anim=Path64(b,p+304);if(texture==null||anim==null)return;
   int root=t.Add(parent,"EFL_PARTICLE_PRIM_COMMON (candidate inherited layout)","effect inherited schema",p,368,"Partial","PS4 DWARF offsets; PC texture path correspondence; subclass and curve semantics unresolved");
   Add(t,root,p+64,16,"EFL_PARTICLE_DRAW_COMMON extension",DrawFields);Add(t,root,p+80,16,"EFL_PARTICLE_PAT_COMMON extension",PatternFields);Add(t,root,p+96,16,"Primitive numeric fields",PrimitiveFields);
   int paths=t.Add(root,"TexturePath array","effect path array",p+112,192,"Partial");
   for(int i=0;i<3;i++){int at=p+112+64*i;string path=Path64(b,at);int node=t.Add(paths,"TexturePath["+i+"]","effect path field",at,64,path==null?"Opaque":"Partial",path);if(path!=null){t.Nodes[node].resourcePath=path.Replace('\\','/');t.Nodes[node].resourceClass="rTexture";}}
   int a=t.Add(root,"AnimPath","effect path field",p+304,64,"Partial",anim);t.Nodes[a].resourcePath=anim.Replace('\\','/');t.Nodes[a].resourceClass="rEffectAnim"; // PC ARC type 0x4e397417 / EAN; PS4 DWARF class.
   ParticleKeys(t,parent,p,size);
   ParticleAuxiliary(t,parent,p,size);
  }
  // Only the observed scalar intensity/scale streams; other targets bound the
  // stream but are not interpreted. Preserve original flag bits and padding.
  internal static void ParticleKeys(SourceTree t,int parent,int p,int size){
   if(size<368)return;var b=new Bin(t.Bytes);int[] slots={56,58,60,62,66,68};
   foreach(int slot in new[]{56,58}){
    int off=b.U16(p+slot);if(off<368||off>size-4)continue;
    int limit=size;bool shared=false;
    foreach(int other in slots){if(other==slot)continue;int next=b.U16(p+other);if(next==off)shared=true;if(next>off&&next<limit)limit=next;}
    if(shared||limit-off<4)continue;
    uint header=b.U32(p+off),flags=header&0xffffff00u;
    if(flags!=0x40000000u&&flags!=0x40000200u&&flags!=0x48000000u&&flags!=0x48000200u)continue;
    int count=(int)(header&255),bytes=4+12*count;if(count==0||bytes>limit-off)continue;
    uint previous=0;bool valid=true;
    for(int i=0;i<count;i++){int at=p+off+4+12*i;uint frame=b.U32(at);if((i>0&&frame<=previous)||!Finite(b,at+4,2)){valid=false;break;}previous=frame;}
    if(!valid)continue;
    int link=t.Add(parent,slot==56?"Intensity keyframe offset":"Scale keyframe offset","effect internal offset",p+slot,2,"Partial","Block-relative scalar stream candidate");t.Nodes[link].integer=off;
    int root=t.Add(link,"KEYFRAME_F32 (candidate)","effect particle keyframes",p+off,bytes,"Partial","PC bounded records; PS4 scalar evaluator layout; interpolation and units unresolved");
    Add(t,root,p+off,4,"KEYFRAME_INDEX",KeyIndexFields);
    for(int i=0;i<count;i++)Add(t,root,p+off+4+12*i,12,"Key "+i,ScalarKeyFields);
    if(bytes<limit-off)t.Add(link,"Unresolved bytes after keyframes","opaque",p+off+bytes,limit-off-bytes,"Opaque");
   }
  }
  // PS4 DWARF DIEs 0x50a74 (48 bytes), 0x50b4c (32 bytes).
  static readonly Field[] CullingFields={B("CullingFlag",0,0,8),B("CullingRotAxisType",0,8,4),B("CullingRotOrder",0,12,4),B("CullingOptionFlag",0,16,16),F("CullingRot",4,3),F("CullingDistNearStart",16,1),F("CullingDistNearEnd",20,1),F("CullingDistFarStart",24,1),F("CullingDistFarEnd",28,1),F("CullingAngleStart",32,1),F("CullingAngleEnd",36,1),F("CullingRate",40,1),F("OcclusionRadius",44,1)};
  static readonly Field[] CorrectionFields={U("Type",0),U("Attenuation (raw word)",4),F("LevelMin",8,1),F("LevelMax",12,1),F("Color",16,3),U("KeyframeRangeParamOffset",28)};
  static readonly Field[] PackedColorKeyFields={U("Frame",0),U("Packed colour words",4,2)};
  // Only called for the guarded primitive layout; no inferred Unity colour
  // channel order, distance units, correction or culling behavior.
  internal static void ParticleAuxiliary(SourceTree t,int parent,int p,int size){
   if(p<0||size<368||size>t.Bytes.Length-p)return;
   var b=new Bin(t.Bytes);int[] slots={56,58,60,62,66,68};
   foreach(int slot in new[]{60,62,66}){
    int off=b.U16(p+slot);if(off<368||off>size-4)continue;
    int limit=size;bool shared=false;
    foreach(int other in slots){if(other==slot)continue;int next=b.U16(p+other);if(next==off)shared=true;if(next>off&&next<limit)limit=next;}
    if(shared||limit-off<4)continue;
    int at=p+off,bytes,count=0;string name;Field[] fields=null;
    if(slot==60){bytes=32;name="EFL_PARAM_LEVEL_CORRECTION";fields=CorrectionFields;if(bytes>limit-off||!Finite(b,at+8,5)||b.U32(at+28)!=0)continue;}
    else if(slot==62){bytes=48;name="EFL_PARAM_CULLING";fields=CullingFields;if(bytes>limit-off||!Finite(b,at+4,11))continue;}
    else{
     uint header=b.U32(at);count=(int)(header&255);bytes=4+12*count;name="KEYFRAME_COLOR (candidate)";
     if((header&0xffffff00u)!=0x40000200u||count==0||bytes>limit-off)continue;
     uint previous=0;bool valid=true;
     for(int i=0;i<count;i++){uint frame=b.U32(at+4+12*i);if(i>0&&frame<=previous){valid=false;break;}previous=frame;}
     if(!valid)continue;
    }
    int link=t.Add(parent,slot==60?"Level correction offset":slot==62?"Culling offset":"Colour keyframe offset","effect internal offset",p+slot,2,"Partial","Block-relative auxiliary payload candidate");t.Nodes[link].integer=off;
    if(fields!=null)Add(t,link,at,bytes,name,fields);
    else{
     int root=t.Add(link,name,"effect particle colour keyframes",at,bytes,"Partial","PS4 colour evaluator 12-byte stride; packed words preserved without channel interpretation");
     Add(t,root,at,4,"KEYFRAME_INDEX",KeyIndexFields);
     for(int i=0;i<count;i++)Add(t,root,at+4+12*i,12,"Key "+i,PackedColorKeyFields);
    }
    if(bytes<limit-off)t.Add(link,"Unresolved auxiliary tail","opaque",at+bytes,limit-off-bytes,"Opaque");
   }
  }
  static void ParticlePath(SourceTree t,int parent,int p,int size,int offset,string prefix,string cls){
   if(size<offset+64)return;string path=Path64(new Bin(t.Bytes),p+offset,prefix);if(path==null)return;
   int node=t.Add(parent,"Resource path +0x"+offset.ToString("x"),"effect path field",p+offset,64,"Partial","PC discriminator-specific path slot; subclass semantics unresolved: "+path);
   t.Nodes[node].resourcePath=path.Replace('\\','/');t.Nodes[node].resourceClass=cls;
  }
  internal static void Life(SourceTree t,int parent,int p,int size,int type){
   if(type==1&&size==16)Add(t,parent,p,16,"EFL_LIFE_FRAME (candidate)",EFL_LIFE_FRAME);
   if(type!=7||size!=48)return;var b=new Bin(t.Bytes);float x0=b.F(p),x1=b.F(p+4),x2=b.F(p+8);
   if(!(x0>=0&&x0<=x1&&x1<=x2&&x2<=1)||b.U32(p+12)>1||!Finite(b,p+16,4))return;
   Add(t,parent,p,48,"EFL_LIFE_CURVEFRAME (candidate)",LifeCurveFields);
  }
  static bool Finite(Bin b,int p,int count){for(int i=0;i<count;i++){float v=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(p+4*i)));if(float.IsNaN(v)||float.IsInfinity(v))return false;}return true;}
  internal static void Move(SourceTree t,int parent,int p,int size,int type){
   if(size<16)return;Add(t,parent,p,16,"EFL_MOVE_COMMON (candidate prefix)",EFL_MOVE_COMMON);
   int fixedSize=type==1||type==2?80:type==3?208:type==8?192:0;if(fixedSize==0||size<fixedSize)return;
   var b=new Bin(t.Bytes);if(!Finite(b,p+16,10))return;
   // Offsets are candidates relative to this block. Never follow an offset outside its span.
   int[] slots={6,56,58,60};foreach(int slot in slots){int off=b.U16(p+slot);if(off!=0&&(off<fixedSize||off>=size))return;}
   if(type==3&&Path64(b,p+128,"effect\\efs\\")==null)return;
   int root=t.Add(parent,"EFL_MOVE_"+EnumName(MoveNames,type)+" (candidate)","effect movement layout",p,fixedSize,"Partial","PS4 subclass layout; PC discriminator, span and finite base values; runtime units unresolved");
   Add(t,root,p+16,48,"EFL_MOVE_BASE extension",MoveBaseFields);
   if(type==1)Add(t,root,p+64,16,"EFL_MOVE_ADD extension",MoveAddFields);
   if(type==2||type==8)Add(t,root,p+64,16,"EFL_MOVE_MUL extension",MoveMulFields);
   if(type==8)Add(t,root,p+80,112,"EFL_MOVE_SPIN extension",MoveSpinFields);
   if(type==3){Add(t,root,p+64,48,"EFL_MOVE_PATH_COMMON extension",MovePathFields);Add(t,root,p+112,16,"EFL_MOVE_PATH_STRIP fields",MoveStripFields);string path=Path64(b,p+128,"effect\\efs\\");int node=t.Add(root,"PathStripPath","effect path field",p+128,64,"Partial",path);t.Nodes[node].resourcePath=path.Replace('\\','/');Add(t,root,p+192,16,"EFL_MOVE_PATH_STRIP reach fields",MoveReachFields);}
   foreach(int slot in slots){int off=b.U16(p+slot);if(off!=0){int n=t.Add(root,"Block-relative offset candidate +0x"+slot.ToString("x"),"effect internal offset",p+slot,2,"Partial","Target within same span: +0x"+off.ToString("x"));t.Nodes[n].integer=off;t.Add(n,"Referenced byte (candidate)","effect internal reference",p+off,1,"Opaque");
    // Only sampled rotation and fall-speed streams; never interpret collision data as keys.
    if((type==2&&slot==56)||(type==1&&slot==60)){
     int limit=size;bool shared=false;foreach(int other in slots){if(other==slot)continue;int next=b.U16(p+other);if(next==off)shared=true;if(next>off&&next<limit)limit=next;}
     if(!shared)MovementKeys(t,n,p+off,limit-off,slot==56?3:1);
    }
   }}
  }
  // KEYFRAME_INDEX PS4 DWARF 0x53b1e; PS4 F32/vector3 evaluators use
  // a 4-byte header followed by frame + base/range pairs (12/28 byte stride).
  static readonly Field[] KeyIndexFields={B("KeyframeNum",0,0,8),B("FixAngleFlag",0,8,1),B("SingleParamFlag",0,9,1),B("Reserved0601",0,10,6),B("Reserved0802",0,16,8),B("RefType",0,24,3),B("InpType",0,27,3),B("LoopFlag",0,30,1),B("InitOnlyFlag",0,31,1)};
  static readonly Field[] ScalarKeyFields={U("Frame",0),F("Value base/range",4,2)};
  static readonly Field[] VectorKeyFields={U("Frame",0),F("X base/range",4,2),F("Y base/range",12,2),F("Z base/range",20,2)};
  internal static void MovementKeys(SourceTree t,int parent,int p,int size,int components){
   if(size<4||(components!=1&&components!=3))return;var b=new Bin(t.Bytes);uint header=b.U32(p);int count=(int)(header&255),stride=4+8*components;
   // Deliberately restrict to the two observed header flag combinations; unknown
   // encodings and malformed streams remain opaque. No frame-to-seconds mapping.
   uint flags=components==1?0x200u:0x40000000u;if((header&0xffffff00u)!=flags||count==0||count>(size-4)/stride)return;
   int bytes=4+count*stride;uint previous=0;
   for(int i=0;i<count;i++){int at=p+4+i*stride;uint frame=b.U32(at);if((i>0&&frame<=previous)||!Finite(b,at+4,2*components))return;previous=frame;}
   int root=t.Add(parent,components==1?"KEYFRAME_F32 (candidate)":"KEYFRAME_VECTOR3 (candidate)","effect movement keyframes",p,bytes,"Partial","PC bounded key records; PS4 evaluator corroborates stride and base/range arithmetic; timing and interpolation projection unresolved");
   Add(t,root,p,4,"KEYFRAME_INDEX",KeyIndexFields);
   for(int i=0;i<count;i++)Add(t,root,p+4+i*stride,stride,"Key "+i,components==1?ScalarKeyFields:VectorKeyFields);
   if(bytes<size)t.Add(parent,"Unresolved bytes after keyframes","opaque",p+bytes,size-bytes,"Opaque");
  }
  internal static void Joint(SourceTree t,int parent,int p,int size,int index){if(size<112)return;var b=new Bin(t.Bytes);if((b.U32(p)&255)!=index)return;Add(t,parent,p,112,"EFL_JOINT",EFL_JOINT);}
 }
}
