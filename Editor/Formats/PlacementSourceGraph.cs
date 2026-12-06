using System;
using System.Collections.Generic;
using System.IO;

namespace UnityMT {
 [Serializable] public sealed class ObjectSourceReference {
  public string name;
  public int offset,hashWord,typeWord;
  public bool hasPathHash;
  public string expectedClassCandidate;
  public int expectedTypeWordCandidate;
  public bool typeMatchesCandidate;
 }
 [Serializable] public sealed class ObjectSourceGraph {
  public int version,idWord;
  public string status;
  public ObjectSourceReference[] references=Array.Empty<ObjectSourceReference>(),candidateReferences=Array.Empty<ObjectSourceReference>();
  internal static ObjectSourceGraph Build(byte[] bytes){
   var g=new ObjectSourceGraph{status="Unresolved OMPP envelope"};var b=new Bin(bytes);
   if(bytes.Length<8||b.Text(0,4)!="OMPP")return g;
   g.version=unchecked((int)b.U32(4));if(g.version!=69||bytes.Length!=406)return g;
   g.idWord=unchecked((int)b.U32(8));var refs=new List<ObjectSourceReference>();
   // Shared serialized offsets with the strict object dependency parser. ID validity is not an ingestion gate.
   foreach(var slot in ObjectParameters.ReferenceSlots){uint hash=b.U32(slot.offset);refs.Add(new ObjectSourceReference{name=slot.name,offset=slot.offset,hashWord=unchecked((int)hash),typeWord=unchecked((int)b.U32(slot.offset+4)),hasPathHash=hash!=0});}
   g.references=refs.ToArray();
   // Earlier OMP row alignment suggests five further slots. Expose raw words
   // separately, never pass them to the established OMPP dependency resolver.
   var candidates=new List<ObjectSourceReference>();
   foreach(var slot in new (int offset,string name,string cls,uint type)[]{
    (120,"Deform weight map","rDeformWeightMap",0x69a5c538u),
    (152,"Broken deform weight map","rDeformWeightMap",0x69a5c538u),
    (168,"Zone","rZone",0x1b520b68u),(176,"Object zone","rZone",0x1b520b68u),
    (184,"Joint info","rJointInfo",0x46c399c4u)}){
    uint hash=b.U32(slot.offset),type=b.U32(slot.offset+4);
    candidates.Add(new ObjectSourceReference{name=slot.name,offset=slot.offset,hashWord=unchecked((int)hash),
     typeWord=unchecked((int)type),hasPathHash=hash!=0,expectedClassCandidate=slot.cls,
     expectedTypeWordCandidate=unchecked((int)slot.type),typeMatchesCandidate=type==slot.type});
   }
   g.candidateReferences=candidates.ToArray();g.status=g.idWord>=100000&&g.idWord<=999999?"Framed reference slots; remaining fields opaque":"Framed reference slots; invalid object ID retained";return g;
  }
 }
 [Serializable] public sealed class PlacementSourceRecord {
  // index retains the authored ID for existing consumers; ordinal is physical order.
  public int index,ordinal,type,offset,length,identifierOffset,identifierLength,transformOffset;
  public int identityKindOffset=-1,identityKindByte,numericIdOffset=-1,numericIdWord,endMarkerOffset,endMarkerWord;
  public string identifier;
  public int npcIdOffset=-1,npcIdWord,npcScriptOffset=-1,npcScriptLength;
  public string npcScriptPath;
  public int[] transformWords;
  public float[] transformCandidate;
  public bool environmentalObjectCandidate;
 }
 // Shared candidate field layouts: original offsets remain authoritative.
 // Season 2 serializer order is a hypothesis for already framed PC v138 records,
 // never a record-size rule or a reason to accept a new variant.
 [Serializable] public sealed class PlacementFieldCandidate {
  public string name,interpretation;
  public int relativeOffset,width;
  internal uint ReadWord(byte[] bytes,PlacementSourceRecord record){
   Bin.Require(relativeOffset>=0&&width>0&&relativeOffset<=record.length-width,"Candidate field outside record");
   var b=new Bin(bytes);b.Range(record.offset,record.length);int p=record.offset+relativeOffset;
   switch(width){case 1:return b.B(p);case 2:return b.U16(p);case 4:return b.U32(p);default:throw new InvalidDataException("Not a scalar candidate");}
  }
 }
 [Serializable] public sealed class PlacementCandidateLayout {
  public int type,recordLength;
  public string evidence;
  public PlacementFieldCandidate[] fields;
  internal static PlacementCandidateLayout Build(int type){
   if(!Layout.TrySourceRecordLayout((uint)type,out int length,out int name,out int transform))return null;
   var fields=new List<PlacementFieldCandidate>();
   int p=8;
   void Add(string label,string interpretation,int width){
    Bin.Require(p>=8&&p<=length-width,"Placement candidate layout outside record");
    fields.Add(new PlacementFieldCandidate{name=label,interpretation=interpretation,relativeOffset=p,width=width});p+=width;
   }
   void Flag(string label)=>Add(label,"bool-byte",1);
   void U16(string label)=>Add(label,"u16",2);
   void U32(string label)=>Add(label,"u32",4);
   void S32(string label)=>Add(label,"s32",4);
   void F32(string label)=>Add(label,"f32",4);
   // The observed widths of these prefixes agree with the earlier serializer.
   // Do not label the changed enemy or warp prefixes, even by aligning from the tail.
   if(type==4||type==7){U32("mItemListID");U32("mGatheringType");Flag("mIsGatherEnemy");}
   if(type==5)U32("mHeight");
   if(type==8)U32("mBoardID");
   if(type==19){F32("mNavOBBExtent.x");F32("mNavOBBExtent.y");F32("mNavOBBExtent.z");}
   if(type==20)U32("mHealType");
   if(type==4||type==5||type==7||type==8||type==19||type==20||type==40){
    Flag("mDisableEffect");Flag("mDisableOnlyEffect");Flag("mOpenFlag");Flag("mEnableSyncLight");Flag("mEnableZone");
    U32("mInitMtnNo");U32("mAreaMasterNo");U16("mAreaReleaseNo");Flag("mAreaReleaseON");Flag("mAreaReleaseOFF");
    U32("mWarpPointId");U32("mKeyNo");Flag("mIsBreakLink");Flag("mIsBreakQuest");
    U16("mBreakKind");U16("mBreakGroup");U16("mBreakID");U32("mQuestFlag");Flag("mIsNoSbc");Flag("mIsMyQuest");
    Bin.Require(p==name,"Candidate prefix does not fit observed name offset");
   }
   // Name is already a canonical identifier span in the source record.
   p=transform-4;S32("mUnitID");
   foreach(string component in new[]{"mPosition","mAngle","mScale"}){
    F32(component+".x");F32(component+".y");F32(component+".z");
   }
   S32("mAreaHitNo");
   if(type==3){F32("mRadius");S32("mObjectID");S32("mGroup");}
   Bin.Require(p==length,"Candidate coordinate tail does not fit observed record");
   return new PlacementCandidateLayout{type=type,recordLength=length,
    evidence="Earlier DDON Season 2 (LOT v117) serializer order; PC v138 field semantics unverified"+
     (type==40?"; base object prefix comparison only, original class unresolved":""),
    fields=fields.ToArray()};
  }
 }
 [Serializable] public sealed class PlacementSourceGraph {
  public int version,declaredCountWord,sourceEnd;
  public int unresolvedRecordOffset=-1,unresolvedIndexWord,unresolvedTypeWord,unresolvedTailLength;
  public bool unresolvedRecordHeaderAvailable,terminalRecordCandidate;
  public int[] headerWords=Array.Empty<int>();
  public PlacementSourceRecord[] records=Array.Empty<PlacementSourceRecord>();
  public PlacementCandidateLayout[] candidateLayouts=Array.Empty<PlacementCandidateLayout>();
  public string status;
  public bool complete;
  internal static PlacementSourceGraph Build(byte[] bytes){
   var g=new PlacementSourceGraph{status="Unresolved LOT envelope"};var b=new Bin(bytes);
   if(bytes.Length<8||b.Text(0,4)!="lot")return g;
   g.version=unchecked((int)b.U32(4));if(g.version!=138||bytes.Length<100)return g;
   g.headerWords=new int[25];for(int j=0;j<25;j++)g.headerWords[j]=unchecked((int)b.U32(4*j));
   g.declaredCountWord=g.headerWords[24];g.sourceEnd=100;var records=new List<PlacementSourceRecord>();
   // Count and record framing are independent of renderability. Do not scan for the next plausible record.
   uint declared=b.U32(96);int o=100,previousId=-1;
   for(int i=0;i<declared&&i<30000;i++){
    if(o>bytes.Length-8||!Layout.ValidRecordId(b.U32(o),previousId))break;
    uint type=b.U32(o+4);if(!Layout.TrySourceRecordLayout(b,o,type,out int size,out int name,out int t)||o>bytes.Length-size)break;
    int nameSize=Layout.SourceNameSize(type);string id=b.Text(o+name,nameSize);
    if(!Layout.ValidSourceRecordIdentity(b,o,type,size,name,id))break;
    var words=new int[9];var values=new float[9];bool finite=true;
    for(int j=0;j<9;j++){words[j]=unchecked((int)b.U32(o+t+j*4));values[j]=BitConverter.Int32BitsToSingle(words[j]);finite&=!float.IsNaN(values[j])&&!float.IsInfinity(values[j]);}
    var record=new PlacementSourceRecord{index=b.I(o),ordinal=i,type=(int)type,offset=o,length=size,identifierOffset=o+name,identifierLength=nameSize,identifier=id,transformOffset=o+t,transformWords=words,transformCandidate=finite?values:null,environmentalObjectCandidate=type!=1&&type!=2&&type!=3,endMarkerOffset=o+(type==3?70:size-4),endMarkerWord=-1};
    if(type==2){record.npcIdOffset=o+8;record.npcIdWord=b.I(o+8);record.npcScriptOffset=o+12;record.npcScriptLength=name-39;record.npcScriptPath=b.Text(record.npcScriptOffset,record.npcScriptLength);}
    if(record.environmentalObjectCandidate){record.identityKindOffset=o+name-12;record.identityKindByte=b.B(record.identityKindOffset);record.numericIdOffset=o+name+9;record.numericIdWord=unchecked((int)b.U32(record.numericIdOffset));}
    records.Add(record);previousId=record.index;o+=size;g.sourceEnd=o;
   }
   g.records=records.ToArray();
   var layouts=new List<PlacementCandidateLayout>();var seen=new HashSet<int>();
   foreach(var r in records)if(seen.Add(r.type)){var layout=PlacementCandidateLayout.Build(r.type);if(layout!=null)layouts.Add(layout);}
   g.candidateLayouts=layouts.ToArray();g.complete=(uint)records.Count==declared&&o==bytes.Length;
   if(!g.complete){
    g.unresolvedTailLength=bytes.Length-o;
    if((uint)records.Count<declared&&o<=bytes.Length-8){
     g.unresolvedRecordOffset=o;g.unresolvedIndexWord=unchecked((int)b.U32(o));g.unresolvedTypeWord=unchecked((int)b.U32(o+4));g.unresolvedRecordHeaderAvailable=true;
     g.terminalRecordCandidate=(uint)records.Count+1==declared&&Layout.ValidRecordId(b.U32(o),previousId);
    }
   }
   g.status=g.complete?"Complete record framing; not a projection decision":"Bounded prefix; remainder opaque (unknown framing, invalid identity, truncation or budget)";return g;
  }
 }
 internal static class PlacementGraphTree {
  static void Word(SourceTree tree,int parent,string name,int offset,int word){int n=tree.Add(parent,name,"word",offset,4,"Partial",SourceTree.Hex(unchecked((uint)word)));tree.Nodes[n].integer=unchecked((uint)word);}
  internal static SourceTree Build(byte[] bytes,PlacementSourceGraph g,bool supported){
   var tree=new SourceTree(bytes,"Layout source");
   if(g.headerWords.Length!=25){tree.Add(0,"Unresolved envelope","opaque",0,bytes.Length,"Opaque",g.status);return tree;}
   int h=tree.Add(0,"Header","header",0,100,"Partial",g.status);for(int j=0;j<25;j++)Word(tree,h,j==24?"Declared count":"Header word "+j,j*4,g.headerWords[j]);
   foreach(var r in g.records){int n=tree.Add(0,r.index+": "+r.identifier,"layout record",r.offset,r.length,"Partial",r.transformCandidate==null?"Nonfinite candidate transform; original words retained":"Candidate transform: "+SourceTree.Floats(r.transformCandidate));tree.Nodes[n].typeCode=r.type;tree.Nodes[n].objectId=r.index;if(!supported)tree.Nodes[n].projection="Not projected: incomplete or unsupported layout";
    Word(tree,n,"Placement ID",r.offset,r.index);Word(tree,n,"Record type",r.offset+4,r.type);
    int prefix=r.offset+8;if(r.npcIdOffset>=0){Word(tree,n,"NPC ID",r.npcIdOffset,r.npcIdWord);tree.Add(n,"Event script path","string",r.npcScriptOffset,r.npcScriptLength,"Decoded",r.npcScriptPath);prefix=r.npcScriptOffset+r.npcScriptLength;}if(r.identityKindOffset>=0){if(r.identityKindOffset>prefix)tree.Add(n,"Unresolved prefix","opaque",prefix,r.identityKindOffset-prefix,"Opaque");int k=tree.Add(n,"Identity kind byte","byte",r.identityKindOffset,1,"Partial",r.identityKindByte.ToString());tree.Nodes[k].integer=r.identityKindByte;prefix=r.identityKindOffset+1;}if(r.identifierOffset>prefix)tree.Add(n,"Unresolved prefix","opaque",prefix,r.identifierOffset-prefix,"Opaque");
    tree.Add(n,"Identifier","string",r.identifierOffset,r.identifierLength,"Decoded",r.identifier);
    int e=r.identifierOffset+r.identifierLength;if(r.numericIdOffset>=0){Word(tree,n,"Numeric object ID",r.numericIdOffset,r.numericIdWord);e=r.numericIdOffset+4;}if(r.transformOffset>e)tree.Add(n,"Intermediate fields","opaque",e,r.transformOffset-e,"Opaque");
    int t=tree.Add(n,"Transform candidate","float components",r.transformOffset,36,r.transformCandidate==null?"Opaque":"Partial",r.transformCandidate==null?"Nonfinite values; inspect raw words":SourceTree.Floats(r.transformCandidate));tree.Nodes[t].floats=r.transformCandidate;
    for(int j=0;j<9;j++)Word(tree,t,"Component bits "+j,r.transformOffset+4*j,r.transformWords[j]);
    e=r.transformOffset+36;if(r.endMarkerOffset>e)tree.Add(n,"Remaining record bytes","opaque",e,r.endMarkerOffset-e,"Opaque");Word(tree,n,"Observed marker",r.endMarkerOffset,r.endMarkerWord);e=r.endMarkerOffset+4;if(e<r.offset+r.length)tree.Add(n,"Remaining record bytes","opaque",e,r.offset+r.length-e,"Opaque");
   }
   if(g.sourceEnd<bytes.Length){
    int start=g.sourceEnd;
    if(g.unresolvedRecordHeaderAvailable){
     int n=tree.Add(0,"Unresolved record header candidate","layout unresolved header",start,8,"Partial",g.terminalRecordCandidate?"Last declared record; EOF bounds a candidate, not a proven record length":"First unresolved record; no resynchronization");
     Word(tree,n,"Original placement ID word",start,g.unresolvedIndexWord);Word(tree,n,"Original type word",start+4,g.unresolvedTypeWord);start+=8;
    }
    if(start<bytes.Length)tree.Add(0,"Unresolved placement records","opaque",start,bytes.Length-start,"Opaque",g.status);
   }return tree;
  }
 }
}
