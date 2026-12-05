using System;
using System.Collections.Generic;
using System.IO;
namespace UnityMT {
 [Serializable] public sealed class WorldTableField {
  public string name,kind,resourceClassCandidate;
  public int offset,width;
 }
 [Serializable] public sealed class WorldTableLayout {
  public string name;
  public int stride;
  public WorldTableField[] fields=Array.Empty<WorldTableField>();
 }
 [Serializable] public sealed class WorldTableSection {
  public int layoutIndex,ownerIndex=-1,headerOffset=-1,headerLength,offset,count;
 }
 // Earlier Season 2 reconstructed loader profiles, deliberately candidate-only.
 // No source class, semantic, native layout or PC parity is inferred from size alone.
 [Serializable] public sealed class WorldTableSourceGraph {
  public string profile,classCandidate,status;
  public int typeWordCandidate,versionCandidate,sourceEnd;
  public bool exactCandidateFraming;
  public int[] headerWords=Array.Empty<int>();
  public WorldTableLayout[] layouts=Array.Empty<WorldTableLayout>();
  public WorldTableSection[] sections=Array.Empty<WorldTableSection>();
  sealed class Profile {
   internal string ext,cls,header;internal uint id,magic,version;
   internal WorldTableLayout layout;
  }
  static WorldTableField F(string name,string kind,int offset,int width,string target=null)=>
   new WorldTableField{name=name,kind=kind,offset=offset,width=width,resourceClassCandidate=target};
  static WorldTableLayout L(string name,int stride,params WorldTableField[] fields)=>
   new WorldTableLayout{name=name,stride=stride,fields=fields};
  static Profile P(string ext,string cls,uint id,uint version,uint magic,string header,WorldTableLayout layout)=>
   new Profile{ext=ext,cls=cls,id=id,version=version,magic=magic,header=header,layout=layout};
  // Field names and offsets derived from reviewed source loader operations
  // (table audit 08, world object audit 14, visibility audit 16).
  static readonly Profile[] Profiles={
   P("fmd","rFieldMapData",0x34ff7212u,18u,0x646d66u,"magic32",L("rFieldMapData",41,
     F("mType","u32",0,4),
     F("mMessId","s32",4,4),
     F("mID","u32",8,4),
     F("mStageNo","s32",12,4),
     F("mPoint.x","f32",16,4),
     F("mPoint.y","f32",20,4),
     F("mWorldPos","v3",24,12),
     F("mDispWideMap","bool-u8",36,1),
     F("mQuestId","u32",37,4))),
   P("msd","rMapSpotData",0x71b58247u,0u,0x64736du,"magic32",L("rMapSpotData",25,
     F("mPos","v3",0,12),
     F("mMessId","u32",12,4),
     F("mFloorNo","s32",16,4),
     F("mGroupNo","s32",20,4),
     F("mFloorCheck","bool-u8",24,1))),
   P("msl","rMapSpotStageList",0x531bbe21u,0u,0x6c736du,"magic32",L("rMapSpotStageList",4,
     F("mStageNo","s32",0,4))),
   P("sts","rStageToSpot",0x2e244717u,0u,0x0u,"plain",L("rStageToSpot",9,
     F("mStageNo","u32",0,4),
     F("mSpotId","u32",4,4),
     F("mRecommendLevel","u8",8,1))),
   P("wal","rWarpLocation",0x334f284du,352u,0x0u,"plain",L("rWarpLocation",29,
     F("mId","u32",0,4),
     F("mSortNo","u32",4,4),
     F("mAreaId","u32",8,4),
     F("mSpotId","u32",12,4),
     F("mStageNo","s32",16,4),
     F("mPosNo","u32",20,4),
     F("mMapPosX","u16",24,2),
     F("mMapPosY","u16",26,2),
     F("mIconType","u8",28,1))),
   P("lcd","rLocationData",0x68bfa317u,16u,0x64636cu,"magic32",L("rLocationData",33,
     F("mPos","v3",0,12),
     F("mRadius","f32",12,4),
     F("mAngle","f32",16,4),
     F("mRange","f32",20,4),
     F("mMessageNo","u16",24,2),
     F("mType","u16",26,2),
     F("mWarpPointId","u32",28,4),
     F("mSafeZone","bool-u8",32,1))),
   P("nmp","rNpcMeetingPlace",0x52b0ad9au,0u,0x0u,"plain",L("rNpcMeetingPlace",12,
     F("mNpcId","u32",0,4),
     F("mStageNo","s32",4,4),
     F("mStartPosNo","u32",8,4))),
   P("nci","rNpcConstItem",0x1d572fedu,2u,0x0u,"plain",L("rNpcConstItem",8,
     F("mMTag","u32",0,4),
     F("mOffset","u32",4,4))),
   P("ncs","rNpcCustomSkill",0x4758ba86u,5u,0x0u,"plain",L("rNpcCustomSkill",22,
     F("mThinkId","u32",0,4),
     F("mCustomSkill1","u16",4,2),
     F("mCustomSkill2","u16",6,2),
     F("mCustomSkill3","u16",8,2),
     F("mCustomSkill4","u16",10,2),
     F("mCustomSkillLv1","u16",12,2),
     F("mCustomSkillLv2","u16",14,2),
     F("mCustomSkillLv3","u16",16,2),
     F("mCustomSkillLv4","u16",18,2),
     F("mNormalSkillBit","u16",20,2))),
   P("nsp","rNpcIsNoSetPS3",0x1855d631u,1u,0x0u,"plain",L("rNpcIsNoSetPS3",9,
     F("mStageNo","u16",0,2),
     F("mGroupNo","u16",2,2),
     F("mUnitNo","u8",4,1),
     F("mQuestId","u32",5,4))),
   P("sta","rStartPosArea",0x55b04125u,0u,0x0u,"plain",L("rStartPosArea",4,
     F("mStartPosNo","u16",0,2),
     F("mAreaId","u16",2,2))),
   P("omp","rOmParam",0x51980bffu,56u,0x4c4254u,"magic16",L("rOmParam",351,
     F("mOmID","s32",0,4),
     F("mrModel","respath-u64",4,8,"rModel"),
     F("mrObjCollision","respath-u64",12,8,"rObjCollision"),
     F("mrMotionList","respath-u64",20,8,"rMotionList"),
     F("mrSoundMotionSe","respath-u64",28,8,"rSoundMotionSe"),
     F("mUnitDTIID","u32",36,4),
     F("mUseComponent","u32",40,4),
     F("mOmSetType","u32",44,4),
     F("mrEffectProvider","respath-u64",48,8,"rEffectProvider"),
     F("mrSoundRequest","respath-u64",56,8,"rSoundRequest"),
     F("mReqSeFlag","u32",64,4),
     F("mFxIndex[0]","s32",68,4),
     F("mSeIndex[0]","s32",72,4),
     F("mFxIndex[1]","s32",76,4),
     F("mSeIndex[1]","s32",80,4),
     F("mFxIndex[2]","s32",84,4),
     F("mSeIndex[2]","s32",88,4),
     F("mFxIndex[3]","s32",92,4),
     F("mSeIndex[3]","s32",96,4),
     F("mrSwingModel","respath-u64",100,8,"rSwingModel"),
     F("mrSoftBody","respath-u64",108,8,"rDeformWeightMap"),
     F("mrRigidBody","respath-u64",116,8,"rRigidBody"),
     F("mrBrRigidBody","respath-u64",124,8,"rRigidBody"),
     F("mrBrModel","respath-u64",132,8,"rModel"),
     F("mrBrSoftBody","respath-u64",140,8,"rDeformWeightMap"),
     F("mrCaught","respath-u64",148,8,"rCaughtInfoParam"),
     F("mrZone","respath-u64",156,8,"rZone"),
     F("mrOmZone","respath-u64",164,8,"rZone"),
     F("mrJointInfo","respath-u64",172,8,"rJointInfo"),
     F("mDetailBehavior","u32",180,4),
     F("mMapIcon","u32",184,4),
     F("mKillLength","f32",188,4),
     F("mbUseNightColor","bool-u8",192,1),
     F("mNightColor","v3",193,12),
     F("mRigidTime","f32",205,4),
     F("mRigidForce","f32",209,4),
     F("mRigidOfsY","f32",213,4),
     F("mRigidVelocity","f32",217,4),
     F("mRigidWorldOfsY","f32",221,4),
     F("mRigid1Frame","f32",225,4),
     F("mOffSeLength","f32",229,4),
     F("mKeyOfs","v3",233,12),
     F("mbNav","bool-u8",245,1),
     F("mNavOBBPos","v3",246,12),
     F("mNavOBBExtent","v3",258,12),
     F("mbAtk","bool-u8",270,1),
     F("mShotGroup","u32",271,4),
     F("mWepType","s32",275,4),
     F("mThrowVelocity","f32",279,4),
     F("mThrowVectorY","f32",283,4),
     F("mArcTagID","u32",287,4),
     F("mTargetJntNo","s32",291,4),
     F("mTargetOfs","v3",295,12),
     F("mColliOffFrame","u32",307,4),
     F("mBlinkType","u32",311,4),
     F("mrCollision[0][0]","respath-u64",315,8,"rCollision"),
     F("mrCollision[0][1]","respath-u64",323,8,"rCollision"),
     F("mrCollision[1][0]","respath-u64",331,8,"rCollision"),
     F("mrCollision[1][1]","respath-u64",339,8,"rCollision"),
     F("mVersion","u32",347,4))),
   P("occ","rOccluder",0x6a5cdd23u,3411u,0x43434fu,"magic16",L("rOccluder",65,
     F("mActive","raw-u8",0,1),
     F("mQuad","raw64; four raw16 vector lanes",1,64))),
   P("ali","rActorLight",0x5957ff9cu,1u,0x4c4254u,"magic16",L("rActorLight",44,
     F("mColor","v3",0,12),
     F("mBalance","f32",12,4),
     F("mShadowAtten.x","f32",16,4),
     F("mShadowAtten.y","f32",20,4),
     F("mPos","v3",24,12),
     F("mStart","f32",36,4),
     F("mEnd","f32",40,4))),
   P("eli","rVfxLightInfluence",0x1da085feu,3u,0x0u,"plain",L("rVfxLightInfluence",32,
     F("mLightIntensity","f32",0,4),
     F("mCustom1","f32",4,4),
     F("mCustom2","f32",8,4),
     F("mCustom3","f32",12,4),
     F("mCustom4","f32",16,4),
     F("mCustom6","f32",20,4),
     F("mEnv1","f32",24,4),
     F("mEnv2","f32",28,4)))
  };
  // Retail Season 3 WAL: two original files, 18 and 92 rows, both
  // 8 + count*33. No proof of where the added four bytes occur.
  static readonly Profile Wal353=P("wal","rWarpLocation",0x334f284du,353u,0u,"plain",
   L("WAL v353 original row",33,F("Original row","opaque",0,33)));
  static int HeaderLength(Profile p)=>p.header=="plain"?8:12;
  static bool HeaderMatches(byte[] bytes,Profile p){
   if(bytes.Length<HeaderLength(p))return false;var b=new Bin(bytes);
   return p.header=="plain"?b.U32(0)==p.version:
    b.U32(0)==p.magic&&(p.header=="magic16"?b.U16(4)==p.version:b.U32(4)==p.version);
  }
  // Shared-magic TBL and version/count-only tables require exact ARC identity.
  // Header mismatch stays opaque. A recognized candidate is never a validated codec.
  internal static string Extension(byte[] bytes,uint type){
   if(type==Wal353.id&&HeaderMatches(bytes,Wal353))return ".mtwal";
   foreach(var p in Profiles)if(p.id==type&&HeaderMatches(bytes,p))return ".mt"+p.ext;
   return null;
  }
  internal static WorldTableSourceGraph Build(byte[] bytes,string profile){
   var g=new WorldTableSourceGraph{profile=profile,status="Unresolved candidate envelope"};
   var b=new Bin(bytes);var p=profile=="wal"&&HeaderMatches(bytes,Wal353)?Wal353:Array.Find(Profiles,x=>x.ext==profile);
   int words=Math.Min(profile=="col"?8:p==null?8:HeaderLength(p),bytes.Length)/4;
   g.headerWords=new int[words];for(int i=0;i<words;i++)g.headerWords[i]=unchecked((int)b.U32(4*i));
   if(profile=="col")return CollisionCandidate(bytes,g);
   if(p==null)return g;
   g.classCandidate=p.cls;g.typeWordCandidate=unchecked((int)p.id);g.versionCandidate=unchecked((int)p.version);
   if(!HeaderMatches(bytes,p))return g;
   int header=HeaderLength(p);g.sourceEnd=header;
   uint count=b.U32(header-4);
   if(count>1000000||!SourceRecordWindowRules.TryLength(bytes.Length,header,count,p.layout.stride,out int len)||len!=bytes.Length-header){g.status="Candidate row-count / EOF check failed";return g;}
   // Each asset owns its own serializable descriptors, not mutable shared records.
   var copy=L(p.layout.name,p.layout.stride,Array.ConvertAll(p.layout.fields,f=>F(f.name,f.kind,f.offset,f.width,f.resourceClassCandidate)));
   g.layouts=new[]{copy};g.sections=new[]{new WorldTableSection{layoutIndex=0,headerOffset=0,headerLength=header,offset=header,count=(int)count}};
   g.sourceEnd=bytes.Length;g.exactCandidateFraming=true;g.status=p==Wal353?"Exact retail-derived v353 row framing; fields opaque":"Exact earlier-source candidate framing; PC semantics unverified";return g;
  }
  static WorldTableSourceGraph CollisionCandidate(byte[] bytes,WorldTableSourceGraph g){
   g.classCandidate="rObjCollision";g.typeWordCandidate=unchecked((int)0x199c56c0u);g.versionCandidate=110;
   var b=new Bin(bytes);if(bytes.Length<8||b.U32(0)!=0x004c4f43u)return g;
   if(b.U16(4)!=110){g.versionCandidate=b.U16(4);g.status="Unresolved COL revision; native v110 profile not applicable";return g;}
   g.sourceEnd=8;
   var layouts=new[]{L("rCollIndex",7,F("mNode","s16",0,2),
     F("mAttack","s16",2,2),
     F("mLinkID","s16",4,2),
     F("mLinkTop","bool-u8",6,1)),
    L("rCollGeom",73,F("mShape","u8",0,1),
     F("mOption","u8",1,1),
     F("mScaleOption","u8",2,1),
     F("mPriority","u8",3,1),
     F("mLayer","u8",4,1),
     F("mDmy0","u8",5,1),
     F("mIndex","u16",6,2),
     F("mJnt0","s16",8,2),
     F("mJnt1","s16",10,2),
     F("mRegionNo","u16",12,2),
     F("mRangeCheckBaseJnt","s16",14,2),
     F("mRadius","f32",16,4),
     F("mAngle0.x","f32",20,4),
     F("mAngle0.y","f32",24,4),
     F("mAngle1.x","f32",28,4),
     F("mAngle1.y","f32",32,4),
     F("mOffset0","v3",36,12),
     F("mOffset1","v3",48,12),
     F("mExtent","v3",60,12),
     F("mIsUseData","bool-u8",72,1)),
    L("rCollNode suffix",16,F("mAttr","u32",0,4),
     F("mNodeID","u16",4,2),
     F("mIndex","u16",6,2),
     F("mColNodeFlag","u32",8,4),
     F("mHitCollisionFlag","u32",12,4)),
    L("rAttackParam opaque row candidate",275,F("Original row","opaque",0,275))};
   var sections=new List<WorldTableSection>();int pos=8;long budget=100000;
   int Root(out int header){
    header=pos;Bin.Require(pos<=bytes.Length-8&&b.U32(pos)==110,"COL nested revision/boundary");
    uint n=b.U32(pos+4);Bin.Require(n<=budget,"COL nested count budget");budget-=n;pos+=8;return (int)n;
   }
   void Rows(int layout,int count,int header,int owner){
    int stride=layouts[layout].stride;int length=SourceRecordWindowRules.Length(bytes.Length,pos,count,stride);
    sections.Add(new WorldTableSection{layoutIndex=layout,ownerIndex=owner,headerOffset=header,headerLength=header>=0?8:0,offset=pos,count=count});pos+=length;
   }
   try{
    int count=Root(out int h);Rows(0,count,h,-1);
    int nodes=Root(out int nodeHeader);
    // Preserve node table header separately: rows vary with geometry count.
    sections.Add(new WorldTableSection{layoutIndex=-1,headerOffset=nodeHeader,headerLength=8,offset=pos,count=nodes});
    for(int i=0;i<nodes;i++){int geom=Root(out int gh);Rows(1,geom,gh,i);Rows(2,1,-1,i);}
    int attack=Root(out int ah);Rows(3,attack,ah,-1);
    Bin.Require(pos==bytes.Length,"COL unresolved tail");
   }catch(InvalidDataException e){g.status=e.Message+"; no candidate rows promoted";return g;}
   g.layouts=layouts;g.sections=sections.ToArray();g.sourceEnd=pos;g.exactCandidateFraming=true;g.status="Exact nested earlier-source candidate framing; attack rows opaque; PC unverified";return g;
  }
  public byte[] FieldBytes(byte[] snapshot,int section,int row,int field){
   if(section<0||section>=sections.Length)throw new ArgumentOutOfRangeException(nameof(section));
   var s=sections[section];if(s.layoutIndex<0||s.layoutIndex>=layouts.Length||row<0||row>=s.count)throw new ArgumentOutOfRangeException(nameof(row));
   var l=layouts[s.layoutIndex];if(field<0||field>=l.fields.Length)throw new ArgumentOutOfRangeException(nameof(field));
   var f=l.fields[field];return SourceRecordWindowRules.Field(snapshot,s.offset,s.count,l.stride,row,f.offset,f.width);
  }
  internal SourceTree Tree(byte[] bytes){
   var t=new SourceTree(bytes,"World table candidate");t.WorldTableGraph=this;
   if(!exactCandidateFraming){t.Add(0,"Unresolved original bytes","opaque",0,bytes.Length,"Opaque",status);return t;}
   t.Add(0,"Candidate header","header",0,profile=="col"?8:sections[0].headerLength,"Partial",status);
   for(int i=0;i<sections.Length;i++){
    var s=sections[i];if(s.headerOffset>=0&&s.headerOffset!=0)t.Add(0,"Nested header "+i,"header",s.headerOffset,s.headerLength,"Partial");
    if(s.layoutIndex<0)continue;var l=layouts[s.layoutIndex];
    int n=t.Add(0,l.name+(s.ownerIndex>=0?" — node "+s.ownerIndex:""),"world candidate table",s.offset,s.count*l.stride,"Partial",
     s.count+" candidate rows, stride "+l.stride+"; "+status);t.Nodes[n].objectId=i;
   }
   return t;
  }
 }
}
