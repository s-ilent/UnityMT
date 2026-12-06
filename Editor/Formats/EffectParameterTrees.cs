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
  // DD107: original PS4 PARTICLE_TYPE enum (DIE 0x134d239c). Names are
  // candidate PC correspondence; no native rendering behavior implied.
  static readonly string[] ParticleNames={"BILLBOARD","POLYLINE","POLYGON","TEXLINE","LINE","MODEL","PRIM_MODEL","LENS_FLARE","MASS_BILLBOARD","FILTER","LIGHT","HIT","CLOTH_POLYLINE","CLOTH_TEXLINE","CLOTH_LINE","POLYGON_STRIP","CUSTOM","CLOTH_POLYGON","ADHESION","BILLBOARD_STRIP","SIZE_BILLBOARD","LIGHT_SHAFT","POINT","AXIS_POLYGON","FORCE","NODE_BILLBOARD","TRAIL"};
  static readonly Field[] SubBILLBOARD={
   F("Angle",0,2),
   F("AngleAdd",8,2),
   F("AspectRatio",16,2),
   F("AspectRatioAdd",24,2),
   F("AngleAddCoef",32,1),
   U("AngleAddRandomReverse",36),
   U("KeyframeAngleParamOffset",40),
   U("ShadeLightParamOffset",44)
  };
  static readonly Field[] SubPOLYLINE={
   B("LineType",0,0,8),
   B("LineOfsNum",0,8,8),
   B("ColorPlaceNo",0,16,8),
   B("SizePlaceNo",0,24,8),
   B("ColorPlaceType",4,0,4),
   B("SizePlaceType",4,4,4),
   B("ClothType",4,8,4),
   B("LineDivideNum",4,12,4),
   B("PPolyline16176",4,16,16),
   U("PlaceColor",8,2),
   F("HeadSize",16,2),
   F("HeadSizeAdd",24,2),
   F("PlaceSize",32,2),
   F("PlaceSizeAdd",40,2),
   F("PatRepeatCoef",48,2),
   B("KeyframePlaceColorParamOffset",56,0,16),
   B("KeyframeHeadSizeParamOffset",56,16,16),
   B("KeyframePlaceSizeParamOffset",60,0,16),
   B("TexScrollParamOffset",60,16,16)
  };
  static readonly Field[] SubPOLYGON={
   F("Rot",0,6),
   F("RotAdd",24,6),
   B("RotAxisType",48,0,4),
   B("RotOrder",48,4,4),
   B("DirAxisType",48,8,4),
   B("RotResetFlag",48,12,4),
   B("PolygonFixType",48,16,4),
   B("PolygonBillboardType",48,20,4),
   B("PolygonDivideNum",48,24,4),
   B("PolygonBillboardOrder",48,28,1),
   B("PolygonBillboardLookAt",48,29,1),
   B("PPolygon021a3",48,30,2),
   F("RotAddCoef",52,1),
   U("TexScrollParamOffset",56),
   U("KeyframeRotParamOffset",60),
   U("KeyframeWidthParamOffset",64),
   U("KeyframeHeightParamOffset",68),
   U("PolygonDivideDist",72),
   U("KeyframeModelScaleParamOffset",76),
   F("Width",80,2),
   F("Height",88,2),
   F("WidthAdd",96,2),
   F("HeightAdd",104,2),
   F("DistortRate",112,4)
  };
  static readonly Field[] SubLINE={
   B("LineType",0,0,8),
   B("LineOfsNum",0,8,8),
   B("ColorPlaceNo",0,16,8),
   B("ColorPlaceType",0,24,4),
   B("ClothType",0,28,4),
   B("LineDivideNum",4,0,4),
   B("PLine0454",4,4,4),
   B("PLine0855",4,8,8),
   B("KeyframePlaceColorParamOffset",4,16,16),
   U("PlaceColor",8,2)
  };
  static readonly Field[] SubMODEL={
   F("ModelScale",64,6),
   F("ModelScaleAdd",88,6),
   F("ModelScaleAddCoef",112,3),
   F("Rot",128,6),
   F("RotAdd",152,6),
   B("RotOrder",176,0,4),
   B("DirAxisType",176,4,4),
   B("ModelBillboardType",176,8,4),
   B("PartsNoMin",176,12,10),
   B("PartsNoRange",176,22,10),
   F("PartsNoMax",180,1),
   F("AnimSpeed",184,1),
   B("AnimFlag",188,0,16),
   B("RotResetFlag",188,16,4),
   B("ShadowCastGroup",188,20,4),
   B("ShadowReceiveGroup",188,24,4),
   B("ModelZofsFlag",188,28,1),
   B("ModelBillboardOrder",188,29,1),
   B("ModelBillboardLookAt",188,30,1),
   B("ModelScaleAddCoefFlag",188,31,1),
   F("ModelZofs",192,1),
   F("EnvMapPower",196,1),
   F("RotAddCoef",200,1),
   F("SubPosDistCoef",204,1),
   I("TransparentPriorityBias",208),
   F("ModelLightBoundaryRadius",212,1),
   F("EdgeSmoothingCoefStart",216,1),
   F("EdgeSmoothingCoefEnd",220,1),
   B("KeyframeRotParamOffset",224,0,16),
   B("KeyframeModelScaleParamOffset",224,16,16),
   B("TexScrollParamOffset",228,0,16),
   B("SubTexScrollParamOffset",228,16,16),
   B("PatAnimParamOffset",232,0,16),
   B("ModelPatAnimFlag",232,16,8),
   B("SubTexScrollNum",232,24,4),
   B("TexScrollKeyframe",232,28,4),
   B("EdgeSmoothingType",236,0,4),
   B("PModel0413c",236,4,4),
   B("PModel0813d",236,8,8),
   B("PModel0813e",236,16,8),
   B("PModel0813f",236,24,8)
  };
  static readonly Field[] SubPRIM_MODEL={
   B("PrimModelType",0,0,4),
   B("PrimModelAxis",0,4,4),
   B("RotOrder",0,8,4),
   B("DirAxisType",0,12,4),
   B("ColorPlaceType",0,16,4),
   B("PPrimModel04172",0,20,4),
   B("ModelBillboardType",0,24,4),
   B("NormAttenuateFlag",0,28,4),
   B("HoriColorPlaceNo",4,0,16),
   B("RotResetFlag",4,16,4),
   B("ModelBillboardOrder",4,20,1),
   B("ModelBillboardLookAt",4,21,1),
   B("PPrimModel02176",4,22,2),
   B("ProjectionType",4,24,8),
   U("PlaceColor",8,2),
   B("RotDivNum",16,0,16),
   B("RotTexDivNum",16,16,16),
   B("RotDrawStart",20,0,16),
   B("RotDrawEnd",20,16,16),
   B("HoriDivNum",24,0,16),
   B("HoriTexDivNum",24,16,16),
   B("HoriDrawStart",28,0,16),
   B("HoriDrawEnd",28,16,16),
   F("ModelScale",32,6),
   F("ModelScaleAdd",56,6),
   F("Rot",80,6),
   F("RotAdd",104,6),
   F("Radius",128,4),
   F("RadiusAdd",144,4),
   F("Height",160,4),
   F("HeightAdd",176,4),
   F("NormAttenuateAngleStart",192,1),
   F("NormAttenuateAngleEnd",196,1),
   F("NormAttenuateCurve",200,2),
   U("TexScrollParamOffset",208),
   U("KeyframePlaceColorParamOffset",212),
   U("KeyframeRotParamOffset",216),
   U("KeyframeModelScaleParamOffset",220),
   B("KeyframeUpperRadiusParamOffset",224,0,16),
   B("KeyframeLowerRadiusParamOffset",224,16,16),
   B("KeyframeUpperHeightParamOffset",228,0,16),
   B("KeyframeLowerHeightParamOffset",228,16,16),
   F("RotAddCoef",232,1),
   F("SubPosDistCoef",236,1)
  };
  static readonly Field[] SubLENS_FLARE={
   B("LensFlareNum",0,0,8),
   B("RotAxisType",0,8,4),
   B("RotOrder",0,12,4),
   B("ScreenAttenuateDist",0,16,16),
   B("KeyframeRotParamOffset",4,0,16),
   B("PLensFlare0846",4,16,8),
   B("PLensFlare0847",4,24,8),
   F("Rot",8,6),
   F("OcclusionScale",32,1),
   F("IntensityScaleDist",36,1),
   F("IntensityScaleMin",40,1),
   F("IntensityScaleMax",44,1)
  };
  static readonly Field[] SubLIGHT={
   U("LightAttribute",0),
   B("ColorFlag",4,0,8),
   B("LightType",4,8,4),
   B("PLight0445",4,12,4),
   B("KeyframeColorParamOffset",4,16,16),
   U("Color",8,2),
   F("AttenuateStart",16,2),
   F("AttenuateStartAdd",24,2),
   F("AttenuateEnd",32,2),
   F("AttenuateEndAdd",40,2),
   F("LightMask",48,2),
   F("DiffuseFactor",56,1),
   B("RotAxisType",60,0,4),
   B("RotOrder",60,4,4),
   B("DirAxisType",60,8,4),
   B("PLight047d",60,12,4),
   B("KeyframeRotParamOffset",60,16,16)
  };
  static readonly Field[] SubSIZE_BILLBOARD={
   F("Angle",0,2),
   F("AngleAdd",8,2),
   F("Width",16,2),
   F("WidthAdd",24,2),
   F("Height",32,2),
   F("HeightAdd",40,2),
   F("PatCenterCoef",48,2),
   F("AngleAddCoef",56,1),
   B("AngleAddRandomReverse",60,0,1),
   B("PSizeBillboard071ac",60,1,7),
   B("PSizeBillboard081ad",60,8,8),
   B("PSizeBillboard161ae",60,16,16),
   U("ShadeLightParamOffset",64),
   U("KeyframeAngleParamOffset",68),
   U("KeyframeWidthParamOffset",72),
   U("KeyframeHeightParamOffset",76)
  };
  static readonly Field[] SubAXIS_POLYGON={
   F("ModelScale",0,6),
   F("ModelScaleAdd",24,6)
  };
  // Guard the fixed subclass prefix against the enclosing span and known
  // common auxiliary offsets. Unknown tail payloads remain in the source snapshot.
  internal static bool ParticleSubclassFits(byte[] bytes,int p,int size,int type){
   int fixedSize;
   switch(type){case 0:fixedSize=416;break;case 1:fixedSize=432;break;case 2:fixedSize=496;break;case 4:fixedSize=96;break;case 5:fixedSize=320;break;case 6:fixedSize=608;break;case 7:fixedSize=288;break;case 8:fixedSize=224;break;case 10:fixedSize=128;break;case 20:fixedSize=448;break;case 23:fixedSize=544;break;default:return false;}
   if(p<0||size<fixedSize||size>bytes.Length-p)return false;
   var b=new Bin(bytes);bool draw=type!=7&&type!=10;
   foreach(int slot in draw?new[]{56,58,60,62,66,68}:new[]{56,58,60,62}){int off=b.U16(p+slot);if(off!=0&&(off<fixedSize||off>=size))return false;}
   return true;
  }
  static void ParticleSubclass(SourceTree t,int parent,int p,int size,int type){
   if(!ParticleSubclassFits(t.Bytes,p,size,type))return;
   int fixedSize;
   switch(type){case 0:fixedSize=416;break;case 1:fixedSize=432;break;case 2:fixedSize=496;break;case 4:fixedSize=96;break;case 5:fixedSize=320;break;case 6:fixedSize=608;break;case 7:fixedSize=288;break;case 8:fixedSize=224;break;case 10:fixedSize=128;break;case 20:fixedSize=448;break;case 23:fixedSize=544;break;default:return;}
   int root=t.Add(parent,"EFL_PARTICLE_"+ParticleNames[type],"effect subclass layout",p,fixedSize,"Partial","Original PS4 class; PC span and common offset correspondence; runtime behavior unresolved");
   t.Nodes[root].typeCode=type;
   switch(type){
    case 0:Add(t,root,p+368,48,"Subclass fields",SubBILLBOARD);break;
    case 1:Add(t,root,p+368,64,"Subclass fields",SubPOLYLINE);break;
    case 2:Add(t,root,p+368,128,"Subclass fields",SubPOLYGON);break;
    case 4:Add(t,root,p+64,16,"EFL_PARTICLE_DRAW_COMMON extension",DrawFields);Add(t,root,p+80,16,"Subclass fields",SubLINE);break;
    case 5:Add(t,root,p+64,16,"EFL_PARTICLE_DRAW_COMMON extension",DrawFields);Add(t,root,p+80,240,"Subclass fields",SubMODEL);break;
    case 6:Add(t,root,p+368,240,"Subclass fields",SubPRIM_MODEL);break;
    case 7:Add(t,root,p+112,48,"Inline EFL_PARAM_CULLING",CullingFields);Add(t,root,p+64,224,"Subclass fields",SubLENS_FLARE);break;
    case 8:Add(t,root,p+64,16,"EFL_PARTICLE_DRAW_COMMON extension",DrawFields);Add(t,root,p+80,16,"EFL_PARTICLE_PAT_COMMON extension",PatternFields);break;
    case 10:Add(t,root,p+64,64,"Subclass fields",SubLIGHT);break;
    case 20:Add(t,root,p+368,80,"Subclass fields",SubSIZE_BILLBOARD);break;
    case 23:Add(t,root,p+368,128,"EFL_PARTICLE_POLYGON extension",SubPOLYGON);Add(t,root,p+496,48,"Subclass fields",SubAXIS_POLYGON);break;
   }
   ParticleSubclassTargets(t,parent,p,size,type,fixedSize);
  }
  // DD108: subclass-relative offsets. Each target is bounded by all known
  // common/subclass offsets, never by a guessed payload signature.
  struct SubRef { internal int Offset,Width; internal string Name; internal SubRef(int o,int w,string n){Offset=o;Width=w;Name=n;} }
  static SubRef S16(int o,string n)=>new SubRef(o,2,n);
  static SubRef S32(int o,string n)=>new SubRef(o,4,n);
  // Derive the halfword addresses from the same LSB-relative field schema
  // used for inspection. Original DWARF bit offsets are MSB-relative.
  static SubRef[] PolylineRefs(){
   var result=new System.Collections.Generic.List<SubRef>();
   foreach(var f in SubPOLYLINE){
    if(f.Kind!='b'||f.Bits!=16||!f.Name.EndsWith("ParamOffset",StringComparison.Ordinal))continue;
    result.Add(S16(368+f.Offset+f.Shift/8,f.Name.Substring(0,f.Name.Length-"ParamOffset".Length)));
   }
   return result.ToArray();
  }
  static SubRef[] SubRefs(int type){
   switch(type){
    case 0:return new[]{S32(408,"KeyframeAngle"),S32(412,"ShadeLight")};
    case 1:return PolylineRefs();
    case 2:case 23:return new[]{S32(424,"TexScroll"),S32(428,"KeyframeRot"),S32(432,"KeyframeWidth"),S32(436,"KeyframeHeight"),S32(444,"KeyframeModelScale")};
    case 4:return new[]{S16(86,"KeyframePlaceColor")};
    case 5:return new[]{S16(304,"KeyframeRot"),S16(306,"KeyframeModelScale"),S16(308,"TexScroll"),S16(310,"SubTexScroll"),S16(312,"PatAnim")};
    case 6:return new[]{S32(576,"TexScroll"),S32(580,"KeyframePlaceColor"),S32(584,"KeyframeRot"),S32(588,"KeyframeModelScale"),S16(592,"KeyframeUpperRadius"),S16(594,"KeyframeLowerRadius"),S16(596,"KeyframeUpperHeight"),S16(598,"KeyframeLowerHeight")};
    case 7:return new[]{S16(68,"KeyframeRot")};
    case 10:return new[]{S16(70,"KeyframeColor"),S16(126,"KeyframeRot")};
    case 20:return new[]{S32(432,"ShadeLight"),S32(436,"KeyframeAngle"),S32(440,"KeyframeWidth"),S32(444,"KeyframeHeight")};
    default:return Array.Empty<SubRef>();
   }
  }
  static readonly Field[] TexScrollFields={F("TexScrollOffsetU",0,2),F("TexScrollOffsetV",8,2),F("TexScrollSpeedU",16,2),F("TexScrollSpeedV",24,2),F("TexScrollSpeedCoef",32,1),F("ParamTexScroll3224",36,1),F("ParamTexScroll3228",40,1),F("ParamTexScroll322c",44,1),U("KeyframeTexScrollUParamOffset",48),U("KeyframeTexScrollVParamOffset",52),U("KeyframeTexScrollSpeedUParamFlag",56),U("KeyframeTexScrollSpeedVParamFlag",60)};
  static readonly Field[] LensFlareFields={B("SeqNo",0,0,8),B("PatNo",0,8,8),B("AnimFlag",0,16,16),U("Color",4),B("PatCenterX",8,0,16),B("PatCenterY",8,16,16),B("OcclusionFactor",12,0,8),B("ParamLensFlare080d",12,8,8),B("ParamLensFlare080e",12,16,8),B("ParamLensFlare080f",12,24,8),F("Scale",16,1),F("PlaceRate",20,1),F("Angle",24,1),F("AngleCoef",28,1)};
  // Native line parameter layouts corroborated by PC type-1 polyline spans.
  static readonly Field[] LineFixEndFields={F("ReleaseDist",0,2),U("ParamLineFixEnd3208",8),U("ParamLineFixEnd320c",12)};
  static readonly Field[] LineLengthFields={F("Rot",0,6),F("RotAdd",24,6),B("RotAxisType",48,0,4),B("RotOrder",48,4,4),B("DirAxisType",48,8,4),B("ParamLineFix0431",48,12,4),B("KeyframeLengthParamOffset",48,16,16),F("RotAddCoef",52,1),F("Length",56,2),F("LengthAdd",64,2),F("LengthAddCoef",72,1),U("KeyframeRotParamOffset",76)};
  static void PolylineParameters(SourceTree t,int parent,int p,int limit){
   const int start=432,prefixEnd=512;var b=new Bin(t.Bytes);
   int mode=b.B(p+368);
   if(mode==2&&limit==start+16){Add(t,parent,p+start,16,"EFL_PARAM_LINE_FIX_END",LineFixEndFields);return;}
   if(mode!=4||limit<prefixEnd)return;
   uint length=b.U16(p+482),rotation=b.U32(p+508);
   // Require observed contiguous prefix and bounded, unique particle-relative
   // targets. Unknown line modes and ambiguous boundaries stay opaque.
   if(length==0&&rotation==0){if(limit!=prefixEnd)return;}
   else{
    if(length!=0&&(length<prefixEnd||length>=(uint)limit))return;
    if(rotation!=0&&(rotation<prefixEnd||rotation>=(uint)limit))return;
    if(length==rotation||Math.Min(length==0?(uint)limit:length,rotation==0?(uint)limit:rotation)!=prefixEnd)return;
   }
   int root=Add(t,parent,p+start,80,"EFL_PARAM_LINE_LENGTH",LineLengthFields);
   void Stream(uint raw,uint other,int slot,int width,int components,string name,uint flags){
    if(raw==0)return;int off=(int)raw,end=other>raw?(int)other:limit,len=end-off,at=p+off;
    int link=t.Add(root,name+" offset","effect internal offset",p+slot,width,"Partial","Particle-block-relative line parameter target");t.Nodes[link].integer=raw;
    int target=t.Add(root,name+" target","effect subclass target",at,len,"Opaque","Bounded target; original words retained");t.Nodes[link].targetNode=target+1;
    if(len<4)return;uint header=b.U32(at);int count=(int)(header&255),stride=4+8*components;
    if((header&0xffffff00u)!=flags||count==0||count>(len-4)/stride)return;
    int bytes=4+count*stride;
    int keys=t.Add(target,name+" keyframes","effect subclass keyframes",at,bytes,"Partial","Observed PC line stream and PS4 evaluator stride; timing and interpolation unresolved");
    Add(t,keys,at,4,"KEYFRAME_INDEX",KeyIndexFields);
    for(int i=0;i<count;i++)Add(t,keys,at+4+i*stride,stride,"Key "+i,components==1?ScalarKeyFields:VectorKeyFields);
    if(bytes<len)t.Add(target,"Unresolved trailing bytes","opaque",at+bytes,len-bytes,"Opaque");
    t.Nodes[target].status="Partial";
   }
   Stream(rotation,length,508,4,3,"Line rotation",0x40000000u);
   Stream(length,rotation,482,2,1,"Line length",0x40000200u);
  }
  internal static void ParticleSubclassTargets(SourceTree t,int parent,int p,int size,int type,int fixedSize){
   if(!ParticleSubclassFits(t.Bytes,p,size,type))return;
   var b=new Bin(t.Bytes);var refs=SubRefs(type);var bounds=new System.Collections.Generic.SortedSet<int>{size};
   var counts=new System.Collections.Generic.Dictionary<int,int>();bool invalid=false;
   void Bound(uint v){if(v==0)return;if(v<(uint)fixedSize||v>=(uint)size){invalid=true;return;}int n=(int)v;bounds.Add(n);counts.TryGetValue(n,out int c);counts[n]=c+1;}
   uint Read(SubRef r)=>r.Width==2?b.U16(p+r.Offset):b.U32(p+r.Offset);
   foreach(int slot in type==7||type==10?new[]{56,58,60,62}:new[]{56,58,60,62,66,68})Bound(b.U16(p+slot));
   foreach(var r in refs)Bound(Read(r));
   if(!invalid&&type==1&&fixedSize==432)PolylineParameters(t,parent,p,bounds.Min);
   // The observed lens flare has an exact counted inline array. Other variants
   // retain their tail, with no speculative array boundary.
   if(type==7){int count=b.B(p+64);int end= size;foreach(int v in bounds){end=v;break;}
    if(!invalid&&count>0&&end-fixedSize==32*count){int a=t.Add(parent,"Lens flare parameters","effect lens flare array",p+fixedSize,32*count,"Partial","PS4 EFL_PARAM_LENS_FLARE; PC exact counted array");t.Nodes[a].integer=count;for(int i=0;i<count;i++)Add(t,a,p+fixedSize+32*i,32,"Lens flare ["+i+"]",LensFlareFields);}
   }
   var targets=new System.Collections.Generic.Dictionary<int,int>();
   foreach(var r in refs){uint raw=Read(r);if(raw==0)continue;
    bool bounded=!invalid&&raw>=(uint)fixedSize&&raw<(uint)size;int link=t.Add(parent,r.Name+" offset","effect subclass reference",p+r.Offset,r.Width,bounded?"Partial":"Opaque",bounded?"Block-relative target candidate":"Unresolved offset; invalid boundary in block");t.Nodes[link].integer=raw;
    if(!bounded)continue;int off=(int)raw;if(targets.TryGetValue(off,out int existing)){t.Nodes[link].targetNode=existing+1;continue;}
    int end=size;foreach(int v in bounds)if(v>off){end=v;break;}
    int at=p+off,len=end-off;int target=t.Add(parent,"Subclass target +0x"+off.ToString("x"),"effect subclass target",at,len,"Opaque","Bounded referenced span; original bytes retained");targets.Add(off,target);t.Nodes[link].targetNode=target+1;
    if(counts[off]!=1)continue; // Aliased targets have no unique schema evidence.
    if(type==5&&r.Name=="TexScroll"&&len==64){Add(t,target,at,64,"EFL_PARAM_TEX_SCROLL",TexScrollFields);t.Nodes[target].status="Partial";}
    else if(type==1&&r.Name=="KeyframePlaceColor"&&len>=4){uint header=b.U32(at);int count=(int)(header&255),bytes=4+12*count;
     if((header&0xffffff00u)!=0x40000200u||count==0||bytes>len)continue;
     // Source framing does not require finite or ordered values; original bits
     // remain available even when a later conversion would reject them.
     int keys=t.Add(target,"Place colour keyframes","effect subclass keyframes",at,bytes,"Partial","Original PS4 member bit offsets and PC packed colour correspondence; channel order unresolved");Add(t,keys,at,4,"KEYFRAME_INDEX",KeyIndexFields);
     for(int i=0;i<count;i++)Add(t,keys,at+4+12*i,12,"Key "+i,PackedColorKeyFields);
     if(bytes<len)t.Add(target,"Unresolved trailing bytes","opaque",at+bytes,len-bytes,"Opaque");t.Nodes[target].status="Partial";
    }
   }
  }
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
   t.Add(node,"Particle enum (PS4)","effect enum",p+4,4,"Partial",EnumName(ParticleNames,(int)(b.U32(p+4)&255)));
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
   ParticleSubclass(t,parent,p,size,type);
   // PC corpus: model-backed particles and additional texture-bearing variants.
   if(type==5)ParticlePath(t,parent,p,size,80,"effect\\mod\\","rModel");
   if(type==8){ParticlePath(t,parent,p,size,96,"effect\\tex\\","rEffectAnim");ParticlePath(t,parent,p,size,160,"effect\\tex\\","rTexture");}
   if(type==7){ParticlePath(t,parent,p,size,160,"effect\\tex\\","rEffectAnim");ParticlePath(t,parent,p,size,224,"effect\\tex\\","rTexture");}
   if(size<368||(type!=0&&type!=1&&type!=2&&type!=23&&type!=6&&type!=20))return;
   var b=new Bin(t.Bytes);string texture=Path64(b,p+112),anim=Path64(b,p+304);bool legacyPaths=texture!=null&&anim!=null;
   if(!legacyPaths&&(type!=6||!ParticleSubclassFits(t.Bytes,p,size,type)))return;
   int root=t.Add(parent,"EFL_PARTICLE_PRIM_COMMON (candidate inherited layout)","effect inherited schema",p,368,"Partial","PS4 DWARF offsets; PC texture path correspondence; subclass and curve semantics unresolved");
   Add(t,root,p+64,16,"EFL_PARTICLE_DRAW_COMMON extension",DrawFields);Add(t,root,p+80,16,"EFL_PARTICLE_PAT_COMMON extension",PatternFields);Add(t,root,p+96,16,"Primitive numeric fields",PrimitiveFields);
   int paths=t.Add(root,"TexturePath array","effect path array",p+112,192,"Partial");
   for(int i=0;i<3;i++){int at=p+112+64*i;string path=Path64(b,at);int node=t.Add(paths,"TexturePath["+i+"]","effect path field",at,64,path==null?"Opaque":"Partial",path);if(path!=null){t.Nodes[node].resourcePath=path.Replace('\\','/');t.Nodes[node].resourceClass="rTexture";}}
   int a=t.Add(root,"AnimPath","effect path field",p+304,64,anim==null?"Opaque":"Partial",anim);if(anim!=null){t.Nodes[a].resourcePath=anim.Replace('\\','/');t.Nodes[a].resourceClass="rEffectAnim";} // PC ARC type 0x4e397417 / EAN; PS4 DWARF class.
   if(legacyPaths){ParticleKeys(t,parent,p,size);ParticleAuxiliary(t,parent,p,size);}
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
    t.Nodes[root].integer=header;
    t.Nodes[link].targetNode=root+1;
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
   // Preserve the four original words even for the type-2 legacy preview case;
   // this is raw framing, not a claim about type-2 lifetime semantics.
   if((type==1||type==2)&&size==16){var raw=new Bin(t.Bytes);for(int i=0;i<4;i++){int n=t.Add(parent,"Lifetime word "+i,"effect lifetime raw word",p+4*i,4,"Opaque");t.Nodes[n].integer=raw.U32(p+4*i);}}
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
