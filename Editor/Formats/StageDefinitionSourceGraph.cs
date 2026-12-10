using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
namespace UnityMT {
 [Serializable] public sealed class StageSourceField {
  public int offset,length;public string name,value,resourceClass;public bool validAscii,scanCandidate,pathSlot,slotTypeCandidate;
  // Only adjacent, separately terminated, known class tokens receive these spans.
  public int classOffset=-1,classLength,resourceTypeWordCandidate;
 }
 [Serializable] public sealed class StageSourceRegion {
  public int index,offset,length,neighbourOffset=-1,unknownWordOffset=-1,tailOffset=-1;public bool additional,complete;
  public StageSourceField[] fields=Array.Empty<StageSourceField>();public int[] neighbours=Array.Empty<int>();public uint unknownWord;
  // Candidate relationships refer to physically present complete source records,
  // not a spatial graph or a projection approval.
  public int gridCellCount,emptyNeighbourCount,unresolvedNeighbourCount,selfNeighbourCount,duplicateNeighbourCount;
  public int[] neighbourRegionCandidates=Array.Empty<int>();
 }
 // Source framing only. No path resolution, spatial assignment or projection decisions.
 [Serializable] public sealed class StageDefinitionSourceGraph {
  public string signature,diagnostic;public uint revision,declaredRegions;public int width,height,gridOffset=32,gridCount,sourceEnd;
  public bool complete;public int[] coordinateWords=Array.Empty<int>();
  public int[] gridByteCounts=Array.Empty<int>();
  public int emptyGridCells,unresolvedGridCells;
  public StageSourceField[] fields=Array.Empty<StageSourceField>(),pathCandidates=Array.Empty<StageSourceField>();
  public StageSourceRegion[] regions=Array.Empty<StageSourceRegion>();
  // Corroborated original region-05 path/slot families. These are class
  // candidates, never embedded class tokens or a general path-extension rule.
  internal static string RegionSlotClass(string slot,string value){
   if(string.IsNullOrEmpty(value))return null;
   string path=value.Replace('\\','/');
   if(slot=="Metadata"&&Regex.IsMatch(path,@"\Ascr/(st[0-9]{4})/etc/\1_(?:ma|ja)[0-9]{3}\z",RegexOptions.CultureInvariant))return "rPlantTree";
   if(slot=="Sound"&&Regex.IsMatch(path,@"\Asound/etc/(st[0-9]{4})/\1_[0-9]{2}\z",RegexOptions.CultureInvariant))return "rSoundAreaInfo";
   if(slot=="Effect"&&Regex.IsMatch(path,@"\Aeffect/epv/st/st/st[0-9]{4}/p_(?:ma|ja)[0-9]{3}_[0-9]{2}\z",RegexOptions.CultureInvariant))return "rEffectProvider";
   return null;
  }
  internal static StageDefinitionSourceGraph Build(byte[] bytes){
   var g=new StageDefinitionSourceGraph();var b=new Bin(bytes);int p=0,len=bytes.Length;var fields=new List<StageSourceField>();var regions=new List<StageSourceRegion>();
   bool Window(int at,long n)=>at>=0&&at<=len&&n>=0&&n<=len-at;
   StageDefinitionSourceGraph Stop(string reason){
    g.fields=fields.ToArray();g.regions=regions.ToArray();g.diagnostic=reason;g.sourceEnd=p;
    if(g.signature=="sja"&&g.gridCount>0){
     g.gridByteCounts=new int[256];
     for(int i=0;i<g.gridCount;i++)g.gridByteCounts[bytes[g.gridOffset+i]]++;
     g.emptyGridCells=g.gridByteCounts[255];
     for(int i=0;i<255;i++){int target=unchecked((sbyte)i);
      if(target>=0&&target<g.regions.Length&&g.regions[target].complete)g.regions[target].gridCellCount=g.gridByteCounts[i];
      else g.unresolvedGridCells+=g.gridByteCounts[i];
     }
     foreach(var r in g.regions){
      r.neighbourRegionCandidates=new int[r.neighbours.Length];var seen=new HashSet<int>();
      for(int j=0;j<r.neighbours.Length;j++){
       int target=r.neighbours[j];r.neighbourRegionCandidates[j]=-1;
       if(target==255){r.emptyNeighbourCount++;continue;}
       if(target>=g.regions.Length||!g.regions[target].complete){r.unresolvedNeighbourCount++;continue;}
       r.neighbourRegionCandidates[j]=target;
       if(target==r.index)r.selfNeighbourCount++;
       if(!seen.Add(target))r.duplicateNeighbourCount++;
      }
     }
    }
    return g;
   }
   StageSourceField Read(string name,string cls=null){int start=p,end=p;while(end<len&&bytes[end]!=0&&end-start<4096)end++;if(end==len||end-start==4096)return null;bool ascii=true;for(int i=start;i<end;i++)ascii&=bytes[i]>=32&&bytes[i]<127;p=end+1;return new StageSourceField{offset=start,length=p-start,name=name,resourceClass=cls,pathSlot=cls!=null||name.StartsWith("Collision ",StringComparison.Ordinal)||name=="Metadata"||name=="Sound"||name=="Effect",validAscii=ascii,value=ascii?Encoding.ASCII.GetString(bytes,start,end-start):null};}
   bool Add(List<StageSourceField> target,string name,string cls=null){var f=Read(name,cls);if(f==null)return false;target.Add(f);return true;}
   if(!Window(0,8))return Stop("Truncated stage header");g.signature=b.Text(0,4);g.revision=b.U32(4);p=8;
   if(g.signature=="sti"&&g.revision==0x109){
    // This is a token inventory, not a second structural parser for the unknown tail.
    var candidates=new List<StageSourceField>();
    for(int i=8;i<len&&candidates.Count<10000;){
     int start=i;while(i<len&&bytes[i]>=32&&bytes[i]<127)i++;int n=i-start;
     if(n>0&&n<=4096&&i<len&&bytes[i]==0){
      string v=Encoding.ASCII.GetString(bytes,start,n);
      if(v.StartsWith("scr\\",StringComparison.Ordinal)||v.StartsWith("effect\\",StringComparison.Ordinal)||v.StartsWith("sound\\",StringComparison.Ordinal)){
       var field=new StageSourceField{offset=start,length=n+1,name="Path token",value=v,validAscii=true,scanCandidate=true};
       // Retain exact preceding class evidence, not an inferred tail record.
       int classEnd=start-1;
       if(classEnd>=9&&bytes[classEnd]==0){
        int classStart=classEnd;while(classStart>8&&classEnd-classStart<64&&bytes[classStart-1]>=32&&bytes[classStart-1]<127)classStart--;
        if(classEnd-classStart>0&&classEnd-classStart<64){
         string cls=Encoding.ASCII.GetString(bytes,classStart,classEnd-classStart);
         var type=ResourceReferences.ClassType(cls);
         if(type.HasValue){field.resourceClass=cls;field.classOffset=classStart;field.classLength=classEnd-classStart+1;field.resourceTypeWordCandidate=unchecked((int)type.Value);}
        }
       }
       candidates.Add(field);
      }
     }
     if(i<len)i++;
    }
    g.pathCandidates=candidates.ToArray();
    bool Typed(string name,string cls){if(!Add(fields,name+" class"))return false;var f=fields[fields.Count-1];if(f.value=="")return true;return f.value==cls&&Add(fields,name,cls);}
    if(!Add(fields,"Render scheduler","rScheduler")||!Typed("Filter","rScheduler"))return Stop("Unresolved STI filter framing");
    for(int i=0;i<6;i++)if(!Add(fields,"Collision "+i))return Stop("Truncated STI collision slot");
    if(!Typed("Navigation","rNavigationMesh")||!Typed("Occluder","rOccluderEx"))return Stop("Unresolved STI typed reference");
    if(!Add(fields,"Start position class")||fields[fields.Count-1].value!="rStartPos")return Stop("Unresolved STI start-position framing");
    return Stop("STI framed prefix; remaining bytes and path tokens retained without inferred structure");
   }
   if(g.signature!="sja"||g.revision!=19||!Window(8,24))return Stop("Unsupported or truncated stage definition");
   g.coordinateWords=new int[4];for(int i=0;i<4;i++)g.coordinateWords[i]=unchecked((int)b.U32(8+4*i));g.width=unchecked((int)b.U32(24));g.height=unchecked((int)b.U32(28));p=32;
   long cells=(long)g.width*g.height;if(g.width<=0||g.height<=0||cells>int.MaxValue)return Stop("Invalid grid dimensions");
   g.gridCount=(int)Math.Min(cells,len-p);p+=g.gridCount;if(g.gridCount!=cells||!Window(p,4))return Stop("Truncated spatial grid or region count");
   g.declaredRegions=b.U32(p);p+=4;if(g.declaredRegions==0||g.declaredRegions>128)return Stop("Unresolved region count");
   for(int i=0;i<=g.declaredRegions;i++){
    var r=new StageSourceRegion{index=i,offset=p,additional=i==g.declaredRegions};var rf=new List<StageSourceField>();
    bool ok=Add(rf,"Render scheduler","rScheduler");for(int j=0;j<6&&ok;j++)ok=Add(rf,"Collision "+j);
    ok=ok&&Add(rf,"Light scheduler","rScheduler")&&Add(rf,"Navigation","rNavigationMesh")&&Add(rf,"Metadata")&&Add(rf,"Sound");
    if(ok&&Window(p,20)){r.neighbourOffset=p;r.neighbours=new int[16];for(int j=0;j<16;j++)r.neighbours[j]=bytes[p+j];p+=16;r.unknownWordOffset=p;r.unknownWord=b.U32(p);p+=4;ok=Add(rf,"Effect");}else ok=false;
    if(ok&&Window(p,85)){r.tailOffset=p;p+=85;r.complete=true;}
    foreach(var f in rf){
     if(f.resourceClass!=null||!f.validAscii)continue;
     string cls=RegionSlotClass(f.name,f.value);if(cls==null)continue;
     f.resourceClass=cls;f.slotTypeCandidate=true;f.resourceTypeWordCandidate=unchecked((int)ResourceReferences.ClassType(cls).Value);
    }
    r.fields=rf.ToArray();r.length=p-r.offset;if(r.length>0||r.complete)regions.Add(r);if(!r.complete)return Stop("Truncated region "+i+"; retained framed prefix");
   }
   g.complete=p==len;return Stop(g.complete?null:"Unresolved SJA trailing bytes");
  }
  public int GridCell(byte[] snapshot,int index){if(index<0||index>=gridCount)throw new ArgumentOutOfRangeException(nameof(index));return unchecked((sbyte)new Bin(snapshot).B(checked(gridOffset+index)));}
  internal SourceTree Tree(byte[] bytes){var t=new SourceTree(bytes,"Stage definition source");t.StageDefinitionGraph=this;
   t.Add(0,"Header","header",0,Math.Min(bytes.Length,signature=="sja"?32:8),"Partial",diagnostic);
   void Field(int parent,StageSourceField f){int n=t.Add(parent,f.name,f.scanCandidate||(f.pathSlot&&f.resourceClass==null)?"path candidate":f.resourceClass!=null?"resource":"string",f.offset,f.length,f.validAscii?(f.scanCandidate||f.slotTypeCandidate?"Partial":"Decoded"):"Opaque",f.value);t.Nodes[n].resourcePath=f.scanCandidate||f.pathSlot?f.value:null;t.Nodes[n].resourceClass=f.resourceClass;if(f.slotTypeCandidate){t.Nodes[n].integer=unchecked((uint)f.resourceTypeWordCandidate);}if(f.classOffset>=0){int c=t.Add(n,"Adjacent original class","resource class candidate",f.classOffset,f.classLength,"Partial",f.resourceClass);t.Nodes[c].integer=unchecked((uint)f.resourceTypeWordCandidate);t.Nodes[c].resourceClass=f.resourceClass;}}
   foreach(var f in fields)Field(0,f);
   if(gridCount>0)t.Add(0,"Spatial grid","stage grid",gridOffset,gridCount,"Partial",$"{width} x {height}; {gridCount} stored signed bytes");
   if(signature=="sja"&&width>0&&height>0&&(long)width*height==gridCount&&gridCount<=bytes.Length-gridOffset-4){int n=t.Add(0,"Declared region count","integer",gridOffset+gridCount,4,"Decoded",declaredRegions.ToString());t.Nodes[n].integer=declaredRegions;}
   foreach(var r in regions){int n=t.Add(0,"Region "+r.index+(r.additional?" (additional record)":""),"region",r.offset,r.length,r.complete?"Framed":"Partial");foreach(var f in r.fields)Field(n,f);
    if(r.neighbourOffset>=0){int a=t.Add(n,"Neighbour slots","table",r.neighbourOffset,16,"Decoded");for(int i=0;i<16;i++){int j=t.Add(a,"Slot "+i,"region reference",r.neighbourOffset+i,1,"Decoded",r.neighbours[i]==255?"Empty":"Region "+r.neighbours[i]);t.Nodes[j].integer=r.neighbours[i];}int w=t.Add(n,"Unknown word","integer / packed bits",r.unknownWordOffset,4,"Opaque",SourceTree.Hex(r.unknownWord));t.Nodes[w].integer=r.unknownWord;}
    if(r.tailOffset>=0)t.Add(n,"Remaining region parameters","opaque",r.tailOffset,85,"Opaque");}
   if(sourceEnd<bytes.Length)t.Add(0,"Unresolved bytes","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",diagnostic);foreach(var f in pathCandidates)Field(0,f);return t;
  }
 }
}
