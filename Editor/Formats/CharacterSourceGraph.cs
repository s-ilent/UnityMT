using System;
using System.Collections.Generic;
using System.IO;
namespace UnityMT {
 [Serializable] public sealed class CharacterFieldCandidate {
  public string name,kind,classCandidate;
  public int offset,length;
 }
 [Serializable] public sealed class CharacterLayoutCandidate {
  public string name;
  public int stride;
  public CharacterFieldCandidate[] fields=Array.Empty<CharacterFieldCandidate>();
 }
 [Serializable] public sealed class CharacterSourceSection {
  public string role;
  public int offset,length,count,stride,layoutIndex=-1,owner=-1,countOffset=-1,node;
 }
 // Earlier reconstructed loader profiles: original byte windows only.
 // No simulation, resource lookup or native pointer interpretation.
 [Serializable] public sealed class CharacterSourceGraph {
  public string profile,status,classCandidate;
  public int versionWord,declaredCountWord,sourceEnd;
  public bool exactCandidateFraming;
  public CharacterLayoutCandidate[] layouts=Array.Empty<CharacterLayoutCandidate>();
  public CharacterSourceSection[] sections=Array.Empty<CharacterSourceSection>();
  sealed class Profile {
   internal string ext,cls;internal uint type,version;internal CharacterLayoutCandidate layout;
  }
  static CharacterFieldCandidate F(string n,string k,int o,int w,string target=null)=>new CharacterFieldCandidate{name=n,kind=k,offset=o,length=w,classCandidate=target};
  static CharacterLayoutCandidate L(string n,int s,params CharacterFieldCandidate[] f)=>new CharacterLayoutCandidate{name=n,stride=s,fields=f};
  static Profile P(string e,string c,uint t,uint v,CharacterLayoutCandidate l)=>new Profile{ext=e,cls=c,type=t,version=v,layout=l};
  static readonly Profile[] Profiles={
   P("jex2","rJointEx2",0x36c4af0bu,3,L("rJointEx2",32,F("mJntNo","u8",0,1),F("mRefJntNo","u8",1,1),F("mAxis","u8",2,1),F("mLimitAxis","u8",3,1),F("mRate","f32",4,4),F("mTwistRate","f32",8,4),F("mRotAdd","v3",12,12),F("mLimitMin","f32",24,4),F("mLimitMax","f32",28,4))),
   P("jnt_info","rJointInfo",0x46c399c4u,259,L("rJointInfo",22,F("mJntNo","u16",0,2),F("mAttr","u16",2,2),F("mRadius","f32",4,4),F("mOfsPos","v3",8,12),F("mJointInfoID","u16",20,2))),
   P("mot_filter","rMotionFilter",0x5349c868u,2,L("rMotionFilter",12,F("mMin","f32",0,4),F("mMiddle","f32",4,4),F("mMax","f32",8,4))),
   P("motparam","rMotionParam",0x7f99f211u,21,L("rMotionParam",13,F("mInterFrame","f32",0,4),F("mIsContinue","bool-u8",4,1),F("mIKFlag","u32",5,4),F("mIKFlagFSM","u32",9,4))),
   P("edt_muscle","rCharacterEditMuscle",0x4b0c7373u,256,L("rCharacterEditMuscle",36,F("mFatP","v3",0,12),F("mFatM","v3",12,12),F("mMuscle","v3",24,12))),
   P("caip","rCaughtInfoParam",0x6aff2211u,15,L("rCaughtInfoParam",32,F("mCatchType","u32",0,4),F("mCaughtActionTblNo","u32",4,4),F("mConstOffsetPos","v3",8,12),F("mConstOffsetAngle","v3",20,12))),
   P("edt_color_def","rCharacterEditColorDef",0x19581ab6u,34,L("rCharacterEditColorDef",45,F("mIconNo","u32",0,4),F("mReleaseVersion","u32",4,4),F("mFlag","u32",8,4),F("mUse","bool-u8",12,1),F("mColor","v4",13,16),F("UI red word","u32",29,4),F("UI green word","u32",33,4),F("UI blue word","u32",37,4),F("UI alpha word","u32",41,4))),
   P("edt_voice_pal","rCharacterEditVoicePalette",0x3642de00u,34,L("rCharacterEditVoicePalette",22,F("mIconNo","u32",0,4),F("mReleaseVersion","u32",4,4),F("mFlag","u32",8,4),F("mUID","u32",12,4),F("mVoiceFlag","u32",16,4),F("mNameIndex","u16",20,2))),
   P("edt_mod_pal","rCharacterEditModelPalette",0x52637ee3u,34,L("rCharacterEditModelPalette",28,F("mIconNo","u32",0,4),F("mReleaseVersion","u32",4,4),F("mFlag","u32",8,4),F("mUID","u32",12,4),F("mPath","respath-u64",16,8, "rModel"),F("mRandom","u32",24,4))),
   P("edt_tex_pal","rCharacterEditTexturePalette",0x2c13f1du,34,L("rCharacterEditTexturePalette",28,F("mIconNo","u32",0,4),F("mReleaseVersion","u32",4,4),F("mFlag","u32",8,4),F("mUID","u32",12,4),F("mPath","respath-u64",16,8, "rTexture"),F("mRandom","u32",24,4))),
   P("edt_pset_pal","rCharacterEditPresetPalette",0x5b5257e6u,34,L("rCharacterEditPresetPalette",24,F("mIconNo","u32",0,4),F("mReleaseVersion","u32",4,4),F("mFlag","u32",8,4),F("mUID","u32",12,4),F("mPath","respath-u64",16,8, "rFacialEditJointPreset")))
  };
  static bool Header(byte[] bytes,string ext,uint version){
   var b=new Bin(bytes);
   if(ext=="dwm")return bytes.Length>=8&&b.U32(0)==0x004d5744u&&(b.U32(4)&255)==version;
   if(ext=="swm")return bytes.Length>=8&&b.U32(0)==0x004d5753u&&b.U16(4)==version;
   if(ext=="edt")return bytes.Length>=8&&b.U32(0)==0x00544445u&&b.U32(4)==version;
   return bytes.Length>=4&&b.U32(0)==version;
  }
  static bool ProfileHeader(byte[] bytes,Profile p){
   if(Header(bytes,p.ext,p.version))return true;
   // Retail inventory prefix '#' and exact count/size agreement support
   // testing revision 35 only for these three palettes.
   return (p.ext=="edt_mod_pal"||p.ext=="edt_tex_pal"||p.ext=="edt_pset_pal")
    &&bytes.Length>=8&&new Bin(bytes).U32(0)==35
    &&SourceRecordWindowRules.TryLength(bytes.Length,8,new Bin(bytes).U32(4),p.layout.stride,out int length)
    &&length==bytes.Length-8;
  }
  internal static string Extension(byte[] bytes,uint type){
   // Exact resource identity required for headerless tables.
   foreach(var p in Profiles)if(type==p.type&&ProfileHeader(bytes,p))return ".mt"+p.ext;
   if(type==0x4e20f443u&&Header(bytes,"jnt_order",3))return ".mtjnt_order";
   if(type==0x1d44d227u&&Header(bytes,"ikctrl",2))return ".mtikctrl";
   if(type==0x69a5c538u&&Header(bytes,"dwm",53))return ".mtdwm";
   if(type==0x257d2f7cu&&Header(bytes,"swm",3805))return ".mtswm";
   if(type==0x3e894fe7u&&Header(bytes,"edt",23))return ".mtedt";
   return null;
  }
  internal static CharacterSourceGraph Build(byte[] bytes,string profile){
   var g=new CharacterSourceGraph{profile=profile,status="Unresolved candidate profile"};var b=new Bin(bytes);
   var p=Array.Find(Profiles,x=>x.ext==profile);
   int pos=0;var layouts=new List<CharacterLayoutCandidate>();var sections=new List<CharacterSourceSection>();
   int Layout(CharacterLayoutCandidate l){layouts.Add(l);return layouts.Count-1;}
   uint Read(){Bin.Require(pos<=bytes.Length-4,"Missing count or word");uint w=b.U32(pos);pos+=4;return w;}
   void Rows(string role,long count,int stride,int layout=-1,int owner=-1,int countOffset=-1){
    int len=SourceRecordWindowRules.Length(bytes.Length,pos,count,stride);
    sections.Add(new CharacterSourceSection{role=role,offset=pos,length=len,count=(int)count,stride=stride,layoutIndex=layout,owner=owner,countOffset=countOffset});pos+=len;
   }
   void Counted(string role,int stride,int layout=-1,int owner=-1){
    int at=pos;uint count=Read();Rows(role,count,stride,layout,owner,at);
   }
   try{
    if(p!=null){
     g.classCandidate=p.cls;if(!ProfileHeader(bytes,p))return g;
     g.versionWord=unchecked((int)Read());int at=pos;uint count=Read();g.declaredCountWord=unchecked((int)count);
     var copy=L(p.layout.name,p.layout.stride,Array.ConvertAll(p.layout.fields,f=>F(f.name,f.kind,f.offset,f.length,f.classCandidate)));Rows("Rows",count,copy.stride,Layout(copy),countOffset:at);
    }else if(profile=="jnt_order"){
     g.classCandidate="rJointOrder";if(!Header(bytes,profile,3))return g;
     g.versionWord=unchecked((int)Read());uint count=Read();g.declaredCountWord=unchecked((int)count);
     Bin.Require(count<=100000&&count<=(bytes.Length-pos)/4,"Joint order count budget");
     for(int i=0;i<count;i++)Counted("Joint order bytes",1,owner:i);
    }else if(profile=="ikctrl"){
     g.classCandidate="rIKCtrl";if(!Header(bytes,profile,2))return g;g.versionWord=unchecked((int)Read());
     int ik=Layout(L("IK resource and limb selector words",56,
      F("mCnsIKResPath_RArm","respath-u64",0,8,"rCnsIK"),F("mCnsIKResPath_LArm","respath-u64",8,8,"rCnsIK"),
      F("mCnsIKResPath_RLeg","respath-u64",16,8,"rCnsIK"),F("mCnsIKResPath_LLeg","respath-u64",24,8,"rCnsIK"),
      F("mFullbodyIKResPath","respath-u64",32,8,"rFullbodyIKHuman2"),F("mRArmType","u32",40,4),F("mLArmType","u32",44,4),F("mRLegType","u32",48,4),F("mLLegType","u32",52,4)));
     Rows("IK header",1,56,ik);
     int at=pos;uint n=Read();g.declaredCountWord=unchecked((int)n);Rows("IK rows",n,4,Layout(L("cIKCtrl",4,F("mDummy","u32",0,4))),countOffset:at);
    }else if(profile=="swm"){
     g.classCandidate="rSwingModel";if(!Header(bytes,profile,3805))return g;pos=4;g.versionWord=unchecked((int)Read());
     // Native 16-aligned layout candidate (PS4): last word at +48, stride 64.
     int stride=64;
     int layout=Layout(L("PRIMITIVE_QUANT_INFO (PS4 ABI candidate)",stride,F("quant_scale","raw4",0,16),F("vertex_base","u32",16,4),
      F("padding","opaque",20,12),F("quant_offset","raw4",32,16),F("vertex count / stride / flags","packed",48,4),F("padding","opaque",52,12)));
     int at=pos;uint n=Read();g.declaredCountWord=unchecked((int)n);
     Rows("Primitive records",n,stride,layout,countOffset:at);
     Counted("Vertex buffer",1);
     Rows("Swing settings",1,12,Layout(L("Swing settings",12,F("mSwingMode","u32",0,4),F("mFrequencyFactor","f32",4,4),
      F("mHighPrecisionMode","bool-u8",8,1),F("mAdjustPosition","bool-u8",9,1),F("mAdjustNormalTangent","bool-u8",10,1),F("mUseWorldPosition","bool-u8",11,1))));
    }else if(profile=="dwm"){
     g.classCandidate="rDeformWeightMap";if(!Header(bytes,profile,53))return g;pos=4;g.versionWord=unchecked((int)Read());
     // The loader reads these as sequential words, not native member offsets.
     string[] names={"mGrassWind","mDetailedWind","mPseudoWind","mWindScalePoint","mWindScaleDirection","mNCollision","mNCGlobalWeight","mImageSpaceCollision","mApproxScrCollision","mScrCollision","mSbcType","mSbcFilter","mColliderCollision","mColliderType","mColliderFilter","mVtxColSize","mResetRestart","mSimCulling","mAlpha","mMaxIterate","mGravity.x","mGravity.y","mGravity.z","mWeightOffset","mAvoidZFight","mWorldCoeffTrans","mWorldCoeffRot","mBaseJointNo","mWindGroupMask","mSoundThreashold","mLocalOnly"};
     var fields=new CharacterFieldCandidate[names.Length];
     for(int i=0;i<fields.Length;i++){
      string k=i==0||i==1||i==2||i==5||i==7||i==8||i==9||i==12||i==16||i==17||i==30?"bool-u32":
       i==3||i==4||i==6||i==15||i==18||i>=20&&i<=26||i==29?"f32":i==27?"s32":"u32";
      fields[i]=F(names[i],k,4*i,4);
     }
     Rows("Simulation parameters",1,124,Layout(L("DWM simulation parameters",124,fields)));
     uint n=Read();g.declaredCountWord=unchecked((int)n);uint lods=n==0?1:n;
     Bin.Require(lods<=256,"DWM LOD count budget");
     int lodLayout=Layout(L("LOD header",12,F("mNumParticles","u32",0,4),F("mVtxTexH","u32",4,4),F("mWindBarycentricIdx","u32",8,4)));
     int half=Layout(L("RGBA16F raw lanes",8,F("half bits","raw16",0,8)));
     int full=Layout(L("RGBA32F raw lanes",16,F("float bits","raw4",0,16)));
     for(int i=0;i<lods;i++){
      int start=pos;Rows("LOD header",1,12,lodLayout,i);
      uint particles=b.U32(start),height=b.U32(start+4);long pixels=32L*height;
      Rows("TexInit",pixels,8,half,i);
      for(int j=0;j<8;j++)Rows("TexBatchVtx "+j,pixels,8,half,i);
      Rows("TexFixPrimVtx",pixels,8,half,i);Rows("TexFixJoint",pixels,16,full,i);Rows("TexFixWeight",pixels,16,full,i);
      Rows("TexFixNormal",pixels,8,half,i);Rows("TexWindNormal",pixels,8,half,i);
      Counted("SoftBodyVB",1,owner:i);Rows("VbByteIdx",particles,4,owner:i);Rows("VbPrimIdx",particles,4,owner:i);
     }
     Rows("Soft body vertex stride",1,4);Counted("Vertex base",4);
     int countAt=pos;uint prim=Read();Rows("IsSimPerPrim",prim,4,countOffset:countAt);Rows("ReductionVertexBase",prim,4);
    }else if(profile=="edt"){
     g.classCandidate="rCharacterEdit";if(!Header(bytes,profile,23))return g;
     g.versionWord=unchecked((int)b.U32(4));g.sourceEnd=8;g.status="EDT header candidate; delegated edit parameter layout unresolved";return g;
    }else return g;
    Bin.Require(pos==bytes.Length,"Candidate EOF mismatch");
    g.layouts=layouts.ToArray();g.sections=sections.ToArray();g.sourceEnd=pos;g.exactCandidateFraming=true;
    g.status="Exact earlier-source candidate framing; retail PC semantics unverified";
   }catch(InvalidDataException e){g.status=e.Message+"; original bytes retained";}
   return g;
  }
  public byte[] RowBytes(byte[] snapshot,int section,int row){
   if(section<0||section>=sections.Length)throw new ArgumentOutOfRangeException(nameof(section));
   var s=sections[section];if(row<0||row>=s.count)throw new ArgumentOutOfRangeException(nameof(row));
   return SourceRecordWindowRules.Row(snapshot,s.offset,s.count,s.stride,row);
  }
  internal SourceTree Tree(byte[] bytes){
   var t=new SourceTree(bytes,"Character source candidate");
   if(!exactCandidateFraming){if(sourceEnd>0)t.Add(0,"Candidate header","header",0,sourceEnd,"Partial",status);
    t.Add(0,"Original unresolved bytes","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",status);return t;}
   int p=0;
   for(int j=0;j<sections.Length;j++){var s=sections[j];
    if(s.offset>p)t.Add(0,"Original preceding words","opaque",p,s.offset-p,"Opaque");
    int node=t.Add(0,s.role+(s.owner>=0?" — "+s.owner:""),"character candidate section",s.offset,s.length,"Partial",s.count+" rows; stride "+s.stride);
    s.node=node+1;t.Nodes[node].objectId=j;p=s.offset+s.length;
   }
   if(p<bytes.Length)t.Add(0,"Original remaining header words","opaque",p,bytes.Length-p,"Opaque");
   return t;
  }
 }
}
