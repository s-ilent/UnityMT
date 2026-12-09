using System;
using System.Collections.Generic;
using System.Text;

namespace UnityMT {
 [Serializable] public sealed class SchedulerSourceKey {
  public int keyOffset,keyWord,valueOffset,valueLength;
  public int frameCandidate,modeCandidate,trackIndexCandidate=-1,stringOffsetCandidate=-1,stringLengthCandidate;
  public string referenceStatusCandidate,stringValueCandidate;
  public int[] valueWords;
  public float[] finiteValues;
  public string resourcePath;
  public int resourceTypeWord,resourceRecordOffset=-1;
 }
 [Serializable] public sealed class SchedulerSourceTrack {
  public int index,offset,kind,count,parentWord,nameOffsetWord,flagsWord,hashWord,xWord,yWord,keyOffsetWord,valueOffsetWord;
  public int keyLength,valueLength,parentTrack=-1,nameOffset=-1,nameLength;
  public int propertyTypeCandidate,bindingTrackCandidate=-1;
  public string bindingKindCandidate;
  public bool extendedWidthCandidate,alignedKeyTailCandidate;
  public int keyRemainderOffset=-1,keyRemainderLength,valueRemainderOffset=-1,valueRemainderLength;
  public string name,status;
  public SchedulerSourceKey[] keys=Array.Empty<SchedulerSourceKey>();
 }
 // Source-only index into the canonical SDL tracks. Class names are exact
 // original hash matches, not guesses from the authored unit's label.
 [Serializable] public sealed class LightingSourceUnit {
  public int trackIndex,classWord;
  public string classNameCandidate,roleCandidate;
  public int[] propertyTracks=Array.Empty<int>();
 }
 internal static class LightingSourceIndex {
  // Observed PC SDL class IDs, including the primary inn/region lighting rigs,
  // plus the earlier-native point-light declarations.
  // Other unit classes remain in the general scheduler graph.
  internal static (string name,string role) Class(uint id){
   switch(id){
    case 0x5982031d:return ("uInfiniteLight","directional");
    case 0x60c10879:return ("uHemiSphereLight","hemisphere");
    case 0x7dcce7a6:return ("uAmbientLight","ambient");
    case 0x03275a2e:return ("uSkySpotLight","spot");
    case 0x0662a73e:return ("uSkyInfiniteLight","directional");
    case 0x0fd3c709:return ("uSkyHemiSphereLight","hemisphere");
    case 0x06c43369:return ("uDayNightHemiSphereLight","hemisphere");
    case 0x036709a9:return ("uSkyStableShadow","shadow");
    case 0x16b23211:return ("uSkyColorFog","fog");
    case 0x49a43f8e:return ("uPointLight","point");
    case 0x2411727e:return ("uPointLightExt","point");
    case 0x39452261:return ("uHemiSphereLightExt","hemisphere");
    case 0x3da32165:return ("uColorFogExt","fog");
    case 0x6047e73c:return ("uDayNightPointLight","point");
    case 0x1b77ffbd:return ("uBlinkPointLight","point");
    case 0x06a42f65:return ("uPointShadowExt","shadow");
    default:return (null,null);
   }
  }
  internal static LightingSourceUnit[] Build(SchedulerSourceTrack[] tracks){
   var units=new List<LightingSourceUnit>();var propertyLists=new List<List<int>>();
   // Resolve parent ownership in linear time, including malformed cycles.
   // -2 means unexamined nested class, -1 no recognised owner.
   var owners=new int[tracks.Length];
   for(int i=0;i<tracks.Length;i++){
    var t=tracks[i];owners[i]=t.kind==5?-2:-1;if(t.kind!=2)continue;
    var c=Class(unchecked((uint)t.hashWord));if(c.name==null)continue;
    owners[i]=units.Count;units.Add(new LightingSourceUnit{trackIndex=i,classWord=t.hashWord,classNameCandidate=c.name,roleCandidate=c.role});propertyLists.Add(new List<int>());
   }
   int Owner(int parent){
    if(parent<0||parent>=tracks.Length)return -1;
    var chain=new List<int>();int p=parent;
    while(p>=0&&p<tracks.Length&&owners[p]==-2){
     chain.Add(p);owners[p]=-1;p=tracks[p].parentWord;
    }
    int owner=p>=0&&p<tracks.Length?owners[p]:-1;
    foreach(int j in chain)owners[j]=owner;
    return owner;
   }
   for(int i=0;i<tracks.Length;i++){
    var t=tracks[i];if(t.kind<5||t.kind>16)continue;
    int owner=Owner(t.parentWord);if(owner>=0)propertyLists[owner].Add(i);
   }
   for(int i=0;i<units.Count;i++)units[i].propertyTracks=propertyLists[i].ToArray();
   return units.ToArray();
  }
 }
 [Serializable] public sealed class SchedulerSourceGraph {
  public int version,declaredTracks,stringOffsetWord;
  public int crcWord,frameMaxCandidate,frameReservedBits,baseTrackWord;
  public bool floorFrameCandidate;
  public int[] headerWords=Array.Empty<int>();
  public SchedulerSourceTrack[] tracks=Array.Empty<SchedulerSourceTrack>();
  public LightingSourceUnit[] lightingUnits=Array.Empty<LightingSourceUnit>();
  public string status;
  public bool framed;
  // Source ingestion deliberately does not use Scheduler's strict single-key projection parser.
  internal static SchedulerSourceGraph Build(byte[] bytes){
   var g=new SchedulerSourceGraph{status="Unresolved SDL envelope"};var b=new Bin(bytes);
   if(bytes.Length<24||b.U32(0)!=0x004c4453)return g;
   g.version=b.U16(4);g.declaredTracks=b.U16(6);g.stringOffsetWord=unchecked((int)b.U32(20));
   g.headerWords=new int[6];for(int i=0;i<6;i++)g.headerWords[i]=unchecked((int)b.U32(4*i));
   if(g.version!=22)return g;
   // Original PS4 SDL v22 declarations; only annotate matching PC words.
   g.crcWord=g.headerWords[2];uint frame=unchecked((uint)g.headerWords[3]);
   g.frameMaxCandidate=(int)(frame&0xffffff);g.floorFrameCandidate=(frame&(1u<<24))!=0;
   g.frameReservedBits=(int)(frame>>25);g.baseTrackWord=g.headerWords[4];
   int end=24+32*g.declaredTracks,strings=g.stringOffsetWord;
   if(end>strings||strings>bytes.Length)return g;
   g.framed=true;g.status="Framed descriptors; stream boundaries and key semantics are candidates";
   var offsets=new SortedSet<int>{strings};g.tracks=new SchedulerSourceTrack[g.declaredTracks];
   var names=new Dictionary<int,(string text,int length)>();var utf8=new UTF8Encoding(false,true);
   (string text,int length) ReadString(int p){
    if(p<strings||p>=bytes.Length)return (null,0);
    if(names.TryGetValue(p,out var cached))return cached;
    // Bound repeated string scans; long or invalid strings remain in the snapshot.
    int q=p;while(q<bytes.Length&&q-p<4096&&bytes[q]!=0)q++;
    string text=null;int length=0;
    if(q<bytes.Length&&bytes[q]==0){length=q-p+1;try{text=utf8.GetString(bytes,p,length-1);}catch(DecoderFallbackException){}}
    return names[p]=(text,length);
   }
   for(int i=0;i<g.tracks.Length;i++){
    int p=24+32*i;int W(int j)=>unchecked((int)b.U32(p+4*j));uint f=b.U32(p);
    var t=new SchedulerSourceTrack{index=i,offset=p,kind=(int)(f&255),count=(int)(f>>16),flagsWord=W(0),parentWord=W(1),nameOffsetWord=W(2),hashWord=W(3),xWord=W(4),yWord=W(5),keyOffsetWord=W(6),valueOffsetWord=W(7),status="Descriptor retained"};g.tracks[i]=t;
    t.propertyTypeCandidate=(int)((f>>8)&255);
    t.bindingKindCandidate=t.kind==2?"unit creation":t.kind==3?"singleton binding":t.kind==5?"nested class binding":
     t.kind>=6&&t.kind<=16?"property binding":t.kind==1||t.kind==4?"unresolved structural track":"unknown track kind";
    if((t.kind==5||t.kind>=6&&t.kind<=16)&&t.parentWord>=0&&t.parentWord<g.tracks.Length)t.bindingTrackCandidate=t.parentWord;
    if(t.nameOffsetWord>=0&&t.nameOffsetWord<bytes.Length-strings){t.nameOffset=strings+t.nameOffsetWord;var s=ReadString(t.nameOffset);t.name=s.text;t.nameLength=s.length;}
    if(t.keyOffsetWord>=end&&t.keyOffsetWord<strings)offsets.Add(t.keyOffsetWord);
    if(t.valueOffsetWord>=end&&t.valueOffsetWord<strings)offsets.Add(t.valueOffsetWord);
   }
   var spans=new Dictionary<int,int>();int previous=-1;foreach(int o in offsets){if(previous>=0)spans.Add(previous,o-previous);previous=o;}
   int budget=100000;
   foreach(var t in g.tracks){
    if(t.kind!=2&&t.parentWord>=0&&t.parentWord<g.tracks.Length&&g.tracks[t.parentWord].kind==2)t.parentTrack=t.parentWord;
    spans.TryGetValue(t.keyOffsetWord,out t.keyLength);spans.TryGetValue(t.valueOffsetWord,out t.valueLength);
    int width=t.kind==8?12:t.kind==11?1:t.kind==6||t.kind==9||t.kind==13?4:0;
    // The existing single-key source subset may have padding. Additional
    // cross-version candidates always require exact 32-bit PC key/value spans.
    // No PS4 pointer or vector stride is used for PC.
    if(width==0){width=t.kind==7||t.kind==10?8:t.kind==12||t.kind==14||t.kind==15?4:t.kind==16?64:0;t.extendedWidthCandidate=width>0;}
    // Retail title SDLs corroborate kind 6 (u32) and kind 16 (64-byte
    // colour-curve payload) with 4/8/12 zero bytes before 16-aligned values.
    // No arbitrary padding, other kind inference or key/value resync.
    int tail=t.keyLength-4*t.count;
    bool aligned=t.count>1&&t.count<=4096&&(t.kind==6||t.kind==16)&&tail>0&&tail<16&&
     t.valueLength==width*t.count&&t.valueOffsetWord%16==0&&
     (long)t.keyOffsetWord+t.keyLength==t.valueOffsetWord;
    if(aligned)for(int j=t.valueOffsetWord-tail;j<t.valueOffsetWord;j++)if(bytes[j]!=0){aligned=false;break;}
    bool exact=t.count>0&&(t.keyLength==4*t.count||aligned)&&t.valueLength==width*t.count;
    bool fit=exact||!t.extendedWidthCandidate&&t.count==1&&t.keyLength>=4&&t.valueLength>=width;
    // Retain the existing one-key 12/15/16 cases with a padded key window.
    if(t.count==1&&(t.kind==12||t.kind==15||t.kind==16)&&t.keyLength>=4&&t.valueLength==width)fit=true;
    if(width==0||!fit||t.count>4096||t.count>budget||t.keyOffsetWord==t.valueOffsetWord){t.status="Descriptor and bounded spans retained; values unresolved";continue;}
    t.alignedKeyTailCandidate=aligned;
    t.keyRemainderLength=t.keyLength-4*t.count;if(t.keyRemainderLength>0)t.keyRemainderOffset=t.keyOffsetWord+4*t.count;
    t.valueRemainderLength=t.valueLength-width*t.count;if(t.valueRemainderLength>0)t.valueRemainderOffset=t.valueOffsetWord+width*t.count;
    budget-=t.count;t.keys=new SchedulerSourceKey[t.count];t.status=aligned?"Retail-aligned key/value span candidate; interpolation unresolved":t.extendedWidthCandidate?"Cross-version fixed-span candidates; PC semantics unverified":"Fixed-width value candidates";
    for(int i=0;i<t.count;i++){
     int k=t.keyOffsetWord+4*i,v=t.valueOffsetWord+width*i;
     var key=new SchedulerSourceKey{keyOffset=k,keyWord=unchecked((int)b.U32(k)),valueOffset=v,valueLength=width,valueWords=new int[width==1?1:width/4]};t.keys[i]=key;
     key.frameCandidate=key.keyWord&0xffffff;key.modeCandidate=(int)(unchecked((uint)key.keyWord)>>24);
     for(int j=0;j<key.valueWords.Length;j++)key.valueWords[j]=width==1?b.B(v):unchecked((int)b.U32(v+4*j));
     if(t.kind==8||t.kind==9||t.kind==16){var floats=Array.ConvertAll(key.valueWords,BitConverter.Int32BitsToSingle);if(Array.TrueForAll(floats,x=>!float.IsNaN(x)&&!float.IsInfinity(x)))key.finiteValues=floats;}
     if(t.kind==12){int index=key.valueWords[0];key.trackIndexCandidate=index;
      key.referenceStatusCandidate=index==0?"null-track candidate":index>0&&index<g.tracks.Length?"in-range track candidate":"unresolved track index";
     }
     if(t.kind==13){int off=key.valueWords[0];key.referenceStatusCandidate=off==0?"zero metadata offset; native null candidate":"resource offset candidate";
      if(off>=0&&off<bytes.Length-strings-4){int p=strings+off;key.resourceRecordOffset=p;key.resourceTypeWord=unchecked((int)b.U32(p));key.resourcePath=ReadString(p+4).text;}
     }
     if(t.kind==14){int off=key.valueWords[0];key.referenceStatusCandidate=off==0?"zero metadata offset; semantics unresolved":"string offset candidate";
      if(off>=0&&off<bytes.Length-strings){key.stringOffsetCandidate=strings+off;var str=ReadString(key.stringOffsetCandidate);key.stringLengthCandidate=str.length;key.stringValueCandidate=str.text;}
     }
    }
   }
   g.lightingUnits=LightingSourceIndex.Build(g.tracks);
   return g;
  }
 }
 // Used when strict projection parsing fails. Flat descriptor nodes retain source IDs
 // and links without assuming a valid hierarchy or requiring finite values.
 internal static class SchedulerGraphTree {
  internal static SourceTree Build(byte[] bytes,SchedulerSourceGraph g){
   var tree=new SourceTree(bytes,"Scheduler source");
   if(!g.framed){tree.Add(0,"Unresolved SDL envelope","opaque",0,bytes.Length,"Opaque",g.status);return tree;}
   tree.Add(0,"Header","header",0,24,"Partial");int table=tree.Add(0,"Tracks","table",24,32*g.tracks.Length,"Framed");
   var map=new int[g.tracks.Length];
   foreach(var t in g.tracks){int n=tree.Add(table,t.index+": "+(t.name??"[unresolved name]"),t.kind==2?"object track":"track",t.offset,32,"Partial",$"Kind {t.kind}; parent/count {unchecked((uint)t.parentWord)}; {t.count} keys; {t.status}");map[t.index]=n;tree.Nodes[n].typeCode=t.kind;tree.Nodes[n].objectId=t.index;}
   foreach(var t in g.tracks){int n=map[t.index];if(t.parentTrack>=0)tree.Nodes[n].targetNode=map[t.parentTrack]+1;
    if(t.nameLength>0)tree.Add(n,"Name bytes","string",t.nameOffset,t.nameLength,t.name==null?"Opaque":"Decoded",t.name);
    // Keep fallback node expansion bounded, independent of snapshot/graph retention.
    if(t.keyLength>0)tree.Add(n,"Key stream","scheduler key span",t.keyOffsetWord,t.keyLength,"Opaque");
    if(t.valueLength>0)tree.Add(n,"Value stream","scheduler value span",t.valueOffsetWord,t.valueLength,"Partial");
    if(t.keyRemainderLength>0)tree.Add(n,"Key storage remainder","opaque",t.keyRemainderOffset,t.keyRemainderLength,"Opaque",t.alignedKeyTailCandidate?"Zero alignment suffix candidate":"Original uninterpreted bytes");
    if(t.valueRemainderLength>0)tree.Add(n,"Value storage remainder","opaque",t.valueRemainderOffset,t.valueRemainderLength,"Opaque");
    foreach(var k in t.keys){int a=tree.Add(n,"Key word","scheduler key word",k.keyOffset,4,"Partial",SourceTree.Hex(unchecked((uint)k.keyWord)));tree.Nodes[a].integer=unchecked((uint)k.keyWord);
     int v=tree.Add(n,"Value candidate","scheduler value candidate",k.valueOffset,k.valueLength,"Partial",k.finiteValues!=null?SourceTree.Floats(k.finiteValues):string.Join(", ",Array.ConvertAll(k.valueWords,w=>SourceTree.Hex(unchecked((uint)w)))));tree.Nodes[v].floats=k.finiteValues;tree.Nodes[v].integer=unchecked((uint)k.valueWords[0]);tree.Nodes[v].resourcePath=k.resourcePath;if(k.resourceRecordOffset>=0)tree.Nodes[v].resourceClass=SourceTree.Hex(unchecked((uint)k.resourceTypeWord));}
   }
   int end=24+32*g.tracks.Length;if(end<g.stringOffsetWord)tree.Add(0,"Key/value storage","opaque",end,g.stringOffsetWord-end,"Opaque");if(g.stringOffsetWord<bytes.Length)tree.Add(0,"String storage","opaque",g.stringOffsetWord,bytes.Length-g.stringOffsetWord,"Opaque");return tree;
  }
 }
}
