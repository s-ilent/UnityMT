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
   if(joint<jointCount){int target=48+joints[joint];if((b.U32(target)&255)==joint){int link=t.Add(node,"Referenced joint "+joint,"effect joint reference",target,4,"Partial","Secondary offset table index; matching joint ID");t.Nodes[link].integer=joint;}}
  }
  internal static void Generator(SourceTree t,int parent,int p)=>Add(t,parent,p,192,"EFL_GENERATOR",EFL_GENERATOR);
  internal static void Particle(SourceTree t,int parent,int p,int size){if(size>=64)Add(t,parent,p,64,"EFL_PARTICLE_COMMON (candidate prefix)",EFL_PARTICLE_COMMON);}
  internal static void Life(SourceTree t,int parent,int p,int size){if(size==16)Add(t,parent,p,16,"EFL_LIFE_FRAME (candidate)",EFL_LIFE_FRAME);}
  internal static void Move(SourceTree t,int parent,int p,int size){if(size>=16)Add(t,parent,p,16,"EFL_MOVE_COMMON (candidate prefix)",EFL_MOVE_COMMON);}
  internal static void Joint(SourceTree t,int parent,int p,int size,int index){if(size<112)return;var b=new Bin(t.Bytes);if((b.U32(p)&255)!=index)return;Add(t,parent,p,112,"EFL_JOINT",EFL_JOINT);}
 }
}
