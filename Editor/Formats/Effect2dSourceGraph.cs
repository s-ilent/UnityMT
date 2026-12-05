using System;
using System.Collections.Generic;
using System.Text;
namespace UnityMT {
 [Serializable] public sealed class Effect2dPathCandidate {
  public int offset,length=64,declaredOffsetWord;
  public string name,classCandidate,text;
  public bool terminated,utf8;
 }
 [Serializable] public sealed class Effect2dBlock {
  public int offset,length,node,roleMask,referenceCount,typeCandidate=-1,layoutIndex=-1;
 }
 [Serializable] public sealed class Effect2dField {
  public string name,kind;
  public int relativeOffset,length;
 }
 [Serializable] public sealed class Effect2dLayout {
  public string name;
  public int prefixLength;
  public Effect2dField[] fields=Array.Empty<Effect2dField>();
 }
 [Serializable] public sealed class Effect2dSourceGraph {
  public int versionWord,declaredEntriesWord,baseFpsWord,sourceEnd;
  public bool envelopeMatches,descriptorTableFramed,spanCandidatesFramed;
  public string status;
  public int[] headerWords=Array.Empty<int>(),unitWords=Array.Empty<int>();
  public Effect2dPathCandidate[] unitPaths=Array.Empty<Effect2dPathCandidate>();
  public EffectIndexRecord[] entries=Array.Empty<EffectIndexRecord>();
  public Effect2dBlock[] blocks=Array.Empty<Effect2dBlock>();
  public Effect2dLayout[] layouts=Array.Empty<Effect2dLayout>();
  // All offsets are from the reconstructed source declarations, not inferred
  // from PC sample size. Keep unknown values and packed bits unchanged.
  static Effect2dField F(string name,int at,int length=4,string kind="word")=>new Effect2dField{name=name,relativeOffset=at,length=length,kind=kind};
  static Effect2dLayout L(string name,int size,params Effect2dField[] fields)=>new Effect2dLayout{name=name,prefixLength=size,fields=fields};
  static Effect2dLayout[] Layouts()=>new[]{
   L("E2D_GENERATOR",112,F("GroupFlag",0),F("MaterialFlag",4),F("ParticleNum",8),F("RandomNo",12,4,"s32"),
    F("Ofs",16,12,"float words"),F("WaitFrame",28,4,"u16 range"),F("SetNum",32,4,"u16 range"),F("LoopNum",36,4,"u16 range"),
    F("SetFrame",40,4,"u16 range"),F("IntervalFrame",44,4,"u16 range"),F("SetFrameDist",48,4,"float words"),F("IntervalFrameDist",52,4,"float words"),
    F("GeneratorOptionFlag",56),F("ParentNo",60,4,"s32"),F("Range",64,16,"float ranges"),F("RangeType/Direction/Option",80),
    F("RangeDivideNum",84),F("RangeDirBlendRate",88,8,"float range"),F("KeyframeSetNumParamOffset",96),F("KeyframeRangeParamOffset",100),F("Angle",104,8,"float range")),
   L("E2D_PARTICLE_COMMON",80,F("DrawTargetParam",0,24),F("Color/Shader/Option flags",24),F("ScaleAddCoef",28,4,"float words"),
    F("Color",32,8,"packed color words"),F("Intensity",40,8,"float range"),F("Scale",48,8,"float range"),F("ScaleAdd",56,8,"float range"),
    F("KeyframeIntensityParamOffset",64,2),F("KeyframeColorParamOffset",66,2),F("KeyframeScaleParamOffset",68,2),F("KeyframePatNoParamOffset",70,2),
    F("LevelCorrectionParamOffset",72,2),F("PCommon164a",74,2),F("PCommon324c",76)),
   L("E2D_LIFE_FRAME",16,F("AppearFrame",0,4,"u16 range"),F("KeepFrame",4,4,"u16 range"),F("VanishFrame",8,4,"u16 range"),F("KeepHold/offset/frame",12)),
   L("E2D_LIFE_KEYFRAME",16,F("VanishFrame",0,4,"u16 range"),F("KeyframeLifeRateParamOffset",4),F("LKeyframe3208",8),F("LKeyframe320c",12)),
   L("E2D_LIFE_HIDEFRAME",32,F("AppearFrame",0,4,"u16 range"),F("KeepFrame",4,4,"u16 range"),F("VanishFrame",8,4,"u16 range"),F("KeepHold/offset/frame",12),F("HideFrame",16,4,"u16 range"),F("LHideFrame3214",20),F("LHideFrame3218",24),F("LHideFrame321c",28)),
   L("E2D_LIFE_CURVEFRAME",48,F("LifeRateCurve.mX",0,12,"float words"),F("LifeRateCurve.mLoopFlag",12),F("LifeRateCurve.mY",16,16,"float words"),
    F("LifeRateFrame",32,4,"u16 range"),F("VanishFrame",36,4,"u16 range"),F("LCurveFrame3228",40),F("LCurveFrame322c",44)),
   Move("E2D_MOVE_ADD","Acceleration","MoveAdd3238","MoveAdd323c"),
   Move("E2D_MOVE_MUL","SpeedCoef","MoveMul3238","MoveMul323c")
  };
  static Effect2dLayout Move(string name,string range,string a,string b)=>L(name,64,F("Rot",0,8,"float range"),F("Speed",8,8,"float range"),F("GravityX",16,8,"float range"),F("GravityY",24,8,"float range"),
    F("KeyframeRotParamOffset",32),F("KeyframeSpeedParamOffset",36),F("KeyframeFallSpeedParamOffset",40),F("MCommon322c",44),F(range,48,8,"float range"),F(a,56),F(b,60));
  static int LayoutIndex(int role,int type){
   if(role==1&&type>=0&&type<=1)return 0;
   if(role==2&&type>=0&&type<=4)return 1;
   if(role==4&&type>=1&&type<=8)return 2+(type-1)/2;
   if(role==8&&type>=1&&type<=2)return 5+type;
   return -1;
  }
  public byte[] FieldBytes(byte[] snapshot,int block,int field){
   if(block<0||block>=blocks.Length)throw new ArgumentOutOfRangeException(nameof(block));
   var b=blocks[block];if(b.layoutIndex<0||b.layoutIndex>=layouts.Length)throw new ArgumentOutOfRangeException(nameof(block));
   var l=layouts[b.layoutIndex];if(field<0||field>=l.fields.Length)throw new ArgumentOutOfRangeException(nameof(field));
   var f=l.fields[field];Bin.Require(f.relativeOffset>=0&&f.length>0&&f.relativeOffset<=b.length-f.length,"E2D candidate field outside block");
   return new Bin(snapshot).Slice(checked(b.offset+f.relativeOffset),f.length);
  }
  // Candidate source layout from reconstructed Season 2 rEffect2D::load and
  // setupResourceInfo; E2D_INDEX follows 448 bytes of E2D_UNIT. Not PC parity.
  internal static Effect2dSourceGraph Build(byte[] bytes){
   var g=new Effect2dSourceGraph{status="Unresolved E2D header"};var b=new Bin(bytes);
   int W(int p)=>unchecked((int)b.U32(p));
   int[] Words(int p,int n){var a=new int[n];for(int j=0;j<n;j++)a[j]=W(p+4*j);return a;}
   g.headerWords=Words(0,Math.Min(32,bytes.Length)/4);
   if(bytes.Length<32||b.U32(0)!=0x00443245u)return g;
   g.versionWord=W(4);g.declaredEntriesWord=W(12);g.baseFpsWord=W(16);
   if(g.versionWord!=0x20120306||b.U32(8)!=bytes.Length-32)return g;
   g.envelopeMatches=true;g.sourceEnd=32;
   const int unit=448,header=32;
   int count=g.declaredEntriesWord;
   if(count<0||count>30000||unit+16L*count>bytes.Length-header){g.status="Unresolved E2D unit/index candidate";return g;}
   g.unitWords=Words(header,16);
   string[] names={"RTBaseMapPath","RTNormalMapPath","RTMaskMapPath","BackBaseMapPath","BackNormalMapPath","BackMaskMapPath"};
   var utf8=new UTF8Encoding(false,true);g.unitPaths=new Effect2dPathCandidate[6];
   for(int i=0;i<6;i++){
    int p=header+64+64*i,q=p;while(q<p+64&&bytes[q]!=0)q++;
    var path=new Effect2dPathCandidate{offset=p,name=names[i],classCandidate=i<3?"rRenderTargetTexture":"rTexture",declaredOffsetWord=b.U16(header+36+2*i),terminated=q<p+64};
    if(path.terminated){try{path.text=utf8.GetString(bytes,p,q-p);path.utf8=true;}catch(DecoderFallbackException){}}
    g.unitPaths[i]=path;
   }
   int tableEnd=unit+16*count;g.descriptorTableFramed=true;g.sourceEnd=header+tableEnd;
   var offsets=new SortedDictionary<int,Effect2dBlock>();bool valid=true;
   g.entries=new EffectIndexRecord[count];
   for(int i=0;i<count;i++){
    int p=header+unit+16*i;var row=new EffectIndexRecord{index=i,offset=p,rawWords=Words(p,4),offsetWords=new int[4],typeWords=new int[4],blockNodes=new int[4]};g.entries[i]=row;
    for(int j=0;j<4;j++){
     uint raw=unchecked((uint)row.rawWords[j]);int off=(int)(raw>>8);row.offsetWords[j]=off;row.typeWords[j]=(int)(raw&255);
     if(off==0)continue;
     if(off<tableEnd||off>=bytes.Length-header){valid=false;continue;}
     if(!offsets.TryGetValue(off,out var block))offsets.Add(off,block=new Effect2dBlock{offset=header+off,typeCandidate=row.typeWords[j]});
     if(block.typeCandidate!=row.typeWords[j])block.typeCandidate=-1;
     block.roleMask|=1<<j;block.referenceCount++;
    }
   }
   if(!valid){g.status="E2D descriptor candidates retained; invalid offset suppresses all span interpretation";return g;}
   var rows=new List<Effect2dBlock>(offsets.Values);
   for(int i=0;i<rows.Count;i++)rows[i].length=(i+1<rows.Count?rows[i+1].offset:bytes.Length)-rows[i].offset;
   g.layouts=Layouts();
   foreach(var block in rows){int layout=LayoutIndex(block.roleMask,block.typeCandidate);
    if(layout>=0&&block.length>=g.layouts[layout].prefixLength)block.layoutIndex=layout;
   }
   g.blocks=rows.ToArray();g.spanCandidatesFramed=true;
   g.status="Bounded earlier-source unit/index and shared spans; subclass and PC semantics unverified";return g;
  }
  internal SourceTree Tree(byte[] bytes){
   var t=new SourceTree(bytes,"2D effect source candidate");t.Effect2dGraph=this;
   if(!envelopeMatches){t.Add(0,"Unresolved original bytes","opaque",0,bytes.Length,"Opaque",status);return t;}
   t.Add(0,"E2D header candidate","header",0,32,"Partial",status);
   if(!descriptorTableFramed){if(sourceEnd<bytes.Length)t.Add(0,"Unresolved payload","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",status);return t;}
   int unit=t.Add(0,"E2D_UNIT candidate","effect2d unit",32,448,"Partial");
   t.Add(unit,"Original unit words","opaque",32,64,"Opaque");
   foreach(var path in unitPaths)t.Add(unit,path.name,"effect2d path candidate",path.offset,path.length,"Partial",path.utf8?path.text:"Unresolved text");
   int table=t.Add(0,"E2D_INDEX candidate","table",480,16*entries.Length,"Partial");
   foreach(var row in entries){
    int n=t.Add(table,"Entry "+row.index,"effect2d entry",row.offset,16,"Partial");row.node=n+1;t.Nodes[n].objectId=row.index;
    for(int j=0;j<4;j++){int k=t.Add(n,"Role "+j,"effect2d offset",row.offset+4*j,4,"Partial",SourceTree.Hex(unchecked((uint)row.rawWords[j])));t.Nodes[k].integer=row.offsetWords[j];t.Nodes[k].typeCode=row.typeWords[j];}
   }
   if(!spanCandidatesFramed){if(sourceEnd<bytes.Length)t.Add(0,"Unresolved parameter bytes","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",status);return t;}
   var map=new Dictionary<int,int>();int first=blocks.Length==0?bytes.Length:blocks[0].offset;
   if(first>sourceEnd)t.Add(0,"Unreferenced original bytes","opaque",sourceEnd,first-sourceEnd,"Opaque");
   for(int i=0;i<blocks.Length;i++){var block=blocks[i];int n=t.Add(0,"Block +0x"+(block.offset-32).ToString("x"),"effect2d block",block.offset,block.length,"Opaque","Offset-bounded candidate span");block.node=n+1;t.Nodes[n].objectId=i;map.Add(block.offset-32,n+1);}
   foreach(var row in entries)for(int j=0;j<4;j++)if(map.TryGetValue(row.offsetWords[j],out int target)){row.blockNodes[j]=target;t.Nodes[row.node+j].targetNode=target;}
   return t;
  }
 }
}
