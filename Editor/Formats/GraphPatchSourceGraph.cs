using System;
using System.Collections.Generic;
using System.IO;
namespace UnityMT {
 public enum GraphPatchProfile { Unspecified, Ps3Mtf02, DdonPs4Mtf09 }
 [Serializable] public sealed class GraphPatchPort {
  public string originalName;
  public int idWord,directionCandidate,nativeOffset;
 }
 [Serializable] public sealed class GraphPatchOscillator {
  public int offset,modeWord,defaultWord,currentWord,amplitudeWord,currentAmplitudeWord,frameTimeWord,frequencyWord,currentTimeWord;
  public int enableByte,envelopeByte,triggerByte,triggerEndByte,envelopeTimeWord,currentEnvelopeTimeWord;
 }
 [Serializable] public sealed class GraphPatchComponent {
  public int index,typeOffset,offset,length,typeIdWord,listIdWord,categoryWord,expectedCategory,enableByte=-1;
  public string originalClass;
  public bool categoryAgrees,canonicalListId;
  public GraphPatchPort[] ports=Array.Empty<GraphPatchPort>();
  public int variableTagWord,variableValueWord;
  public bool variableCandidate;
  public GraphPatchOscillator oscillator;
 }
 [Serializable] public sealed class GraphPatchConnection {
  public int index,offset,edgeComponent=-1,consumerIdWord,consumerPortWord,producerIdWord,producerPortWord;
  public int consumerComponent=-1,producerComponent=-1,consumerPort=-1,producerPort=-1;
  public bool empty,directionsAgree,portConflict,topologyEligible;
  public string status;
 }
 // Explicit writer-profile reader. A version is NOT a platform selector.
 // Native dump pointer/vtable words remain bytes and are never invoked.
 [Serializable] public sealed class GraphPatchSourceGraph {
  public GraphPatchProfile profile;
  public string status;
  public int versionWord,declaredComponentWord,declaredEdgeWord,sourceEnd;
  public bool headerRecognized,exactCandidateFraming,edgeCountAgrees;
  public int outputCount,duplicateIdCount;
  public GraphPatchComponent[] components=Array.Empty<GraphPatchComponent>();
  public GraphPatchConnection[] connections=Array.Empty<GraphPatchConnection>();
  public int[] cycleOrDownstreamCandidates=Array.Empty<int>();
  sealed class PortDef {internal uint id;internal string name;internal int direction,ps3,ps4;}
  sealed class ClassDef {internal uint id;internal string name;internal int ps3,ps4,category;internal PortDef[] ports;}
  static PortDef P(uint id,string name,int direction,int ps3,int ps4)=>new PortDef{id=id,name=name,direction=direction,ps3=ps3,ps4=ps4};
  static ClassDef C(uint id,string name,int ps3,int ps4,int category,params PortDef[] ports)=>new ClassDef{id=id,name=name,ps3=ps3,ps4=ps4,category=category,ports=ports};
  // Checkpoint 08 exact IDs and ABI sizes; checkpoint 21 directions and PS4 offsets.
  static readonly ClassDef[] Classes={
   C(0x54fc9262u,"nGraphComponent::Base",36,64,0),
   C(0x614ebf65u,"nGraphComponent::Edge",60,104,5),
   C(0x5134a71au,"nGraphComponent::Filter",144,144,2,P(0x1a30524bu,"mInputColor",1,40,64),P(0xe22026a0u,"mFunction",1,92,104)),
   C(0x2dc9beb2u,"nGraphComponent::Color",300,264,1,P(0x71941921u,"mInputR",1,40,64),P(0x1c49fdcau,"mInputG",1,92,104),P(0x6c230945u,"mInputB",1,144,144),P(0xf52a58ffu,"mInputA",1,196,184),P(0xf242bdafu,"mOutput",2,248,224)),
   C(0x71b3576bu,"nGraphComponent::Variable",96,112,4,P(0xf242bdafu,"mOutput",2,44,72)),
   C(0x5e278448u,"nGraphComponent::Add",200,192,3,P(0xf52a58ffu,"mInputA",1,44,72),P(0x6c230945u,"mInputB",1,96,112),P(0xf242bdafu,"mOutput",2,148,152)),
   C(0x7b3f7573u,"nGraphComponent::Sub",200,192,3,P(0xf52a58ffu,"mInputA",1,44,72),P(0x6c230945u,"mInputB",1,96,112),P(0xf242bdafu,"mOutput",2,148,152)),
   C(0xa3fd60eu,"nGraphComponent::Mul",200,192,3,P(0xf52a58ffu,"mInputA",1,44,72),P(0x6c230945u,"mInputB",1,96,112),P(0xf242bdafu,"mOutput",2,148,152)),
   C(0x1efb49a6u,"nGraphComponent::Div",200,192,3,P(0xf52a58ffu,"mInputA",1,44,72),P(0x6c230945u,"mInputB",1,96,112),P(0xf242bdafu,"mOutput",2,148,152)),
   C(0x2ad42db5u,"nGraphComponent::Oscillator",140,168,4,P(0xf242bdafu,"mOutput",2,88,128)),
   C(0x688e7cfcu,"nGraphComponent::BaseMap",144,152,6,P(0x452744bdu,"mInFunc",1,40,72),P(0xf74d9180u,"mOutFunc",2,92,112))
  };
  internal static bool HasMagic(byte[] bytes)=>bytes.Length>=4&&((bytes[0]==71&&bytes[1]==80&&bytes[2]==84&&bytes[3]==0)||(bytes[0]==0&&bytes[1]==84&&bytes[2]==80&&bytes[3]==71));
  internal static GraphPatchSourceGraph Build(byte[] bytes,GraphPatchProfile profile){
   var g=new GraphPatchSourceGraph{profile=profile,status="Unrecognized GPT header"};
   if(!HasMagic(bytes)||bytes.Length<16)return g;
   bool big=bytes[0]==0;
   var b=new Bin(bytes);
   uint U(int p){b.Range(p,4);if(!big)return b.U32(p);return (uint)bytes[p]<<24|(uint)bytes[p+1]<<16|(uint)bytes[p+2]<<8|bytes[p+3];}
   int W(int p)=>unchecked((int)U(p));
   g.versionWord=W(4);g.declaredComponentWord=W(8);g.declaredEdgeWord=W(12);g.sourceEnd=16;g.headerRecognized=true;
   g.status="Explicit PS3 or DDON PS4 writer profile required; PC layout unresolved";
   if(profile==GraphPatchProfile.Unspecified)return g;
   bool ps4=profile==GraphPatchProfile.DdonPs4Mtf09;
   if((!ps4&&profile!=GraphPatchProfile.Ps3Mtf02)||big==ps4||g.versionWord!=0x00090428){g.status="Profile byte order or version mismatch";return g;}
   int nc=g.declaredComponentWord,ne=g.declaredEdgeWord,p=16;
   if(nc<0||ne<0||nc>100000||ne>100000||16L*ne+40L*nc>bytes.Length-16){g.status="Invalid GPT counts or minimum size";return g;}
   var components=new List<GraphPatchComponent>();var edgeIndices=new List<int>();
   int stop=bytes.Length-16*ne;
   for(int i=0;i<nc;i++){
    if(p>stop-4){g.status="Truncated component identity";break;}
    uint id=U(p);var def=Array.Find(Classes,x=>x.id==id);
    // Base is abstract; no known concrete writer instance.
    if(def==null||def.category==0){g.status="Unknown or abstract component at 0x"+p.ToString("x");break;}
    int width=ps4?def.ps4:def.ps3;
    if(width>stop-p-4){g.status="Truncated component dump";break;}
    int at=p+4;
    var c=new GraphPatchComponent{index=i,typeOffset=p,offset=at,length=width,typeIdWord=unchecked((int)id),originalClass=def.name,
     listIdWord=W(at+(ps4?56:32)),categoryWord=W(at+(ps4?12:8)),expectedCategory=def.category,
     ports=Array.ConvertAll(def.ports,x=>new GraphPatchPort{originalName=x.name,idWord=unchecked((int)x.id),directionCandidate=x.direction,nativeOffset=ps4?x.ps4:x.ps3})};
    c.categoryAgrees=c.categoryWord==c.expectedCategory;c.canonicalListId=c.listIdWord==i+1;
    if(ps4){
     c.enableByte=bytes[at+8];
     if(def.name=="nGraphComponent::Variable"){c.variableCandidate=true;c.variableTagWord=W(at+60);c.variableValueWord=W(at+64);}
     if(def.name=="nGraphComponent::Oscillator"){
      int q=at+64;c.oscillator=new GraphPatchOscillator{offset=q,modeWord=W(q),defaultWord=W(q+4),currentWord=W(q+8),amplitudeWord=W(q+12),currentAmplitudeWord=W(q+16),
       frameTimeWord=W(q+20),frequencyWord=W(q+24),currentTimeWord=W(q+28),enableByte=bytes[q+32],envelopeByte=bytes[q+33],triggerByte=bytes[q+34],triggerEndByte=bytes[q+35],envelopeTimeWord=W(q+36),currentEnvelopeTimeWord=W(q+40)};
     }
    }
    if(def.category==5)edgeIndices.Add(i);if(def.category==2)g.outputCount++;
    components.Add(c);p=at+width;
   }
   g.components=components.ToArray();g.sourceEnd=p;
   if(components.Count!=nc)return g;
   if(p!=stop){g.status="Component walk does not meet declared connection table";return g;}
   g.exactCandidateFraming=true;g.edgeCountAgrees=edgeIndices.Count==ne;
   var ids=new Dictionary<int,int>();var duplicate=new HashSet<int>();
   foreach(var c in components){if(c.listIdWord==0)continue;if(ids.ContainsKey(c.listIdWord))duplicate.Add(c.listIdWord);else ids.Add(c.listIdWord,c.index);}
   g.duplicateIdCount=duplicate.Count;
   int Resolve(int id)=>id!=0&&!duplicate.Contains(id)&&ids.TryGetValue(id,out int index)?index:-1;
   int Port(int component,int id)=>component<0?-1:Array.FindIndex(components[component].ports,x=>x.idWord==id);
   var connections=new GraphPatchConnection[ne];var portUse=new Dictionary<(int,int),List<GraphPatchConnection>>();
   void Use(int component,int port,GraphPatchConnection c){
    if(component<0||port<0)return;var key=(component,port);if(!portUse.TryGetValue(key,out var l))portUse.Add(key,l=new List<GraphPatchConnection>());l.Add(c);
   }
   for(int i=0;i<ne;i++){
    var c=new GraphPatchConnection{index=i,offset=p,edgeComponent=g.edgeCountAgrees?edgeIndices[i]:-1,consumerIdWord=W(p),consumerPortWord=W(p+4),producerIdWord=W(p+8),producerPortWord=W(p+12)};p+=16;connections[i]=c;
    c.empty=c.consumerIdWord==0&&c.consumerPortWord==0&&c.producerIdWord==0&&c.producerPortWord==0;
    if(c.empty){c.status="Unbound edge";continue;}
    c.consumerComponent=Resolve(c.consumerIdWord);c.producerComponent=Resolve(c.producerIdWord);
    c.consumerPort=Port(c.consumerComponent,c.consumerPortWord);c.producerPort=Port(c.producerComponent,c.producerPortWord);
    c.directionsAgree=c.consumerPort>=0&&c.producerPort>=0&&components[c.consumerComponent].ports[c.consumerPort].directionCandidate==1&&components[c.producerComponent].ports[c.producerPort].directionCandidate==2;
    c.status=c.consumerComponent<0||c.producerComponent<0?"Missing or ambiguous object ID":c.consumerPort<0||c.producerPort<0?"Unknown port ID":!c.directionsAgree?"Reversed or incompatible port directions":"Resolved endpoints (candidate)";
    Use(c.consumerComponent,c.consumerPort,c);Use(c.producerComponent,c.producerPort,c);
   }
   foreach(var l in portUse.Values)if(l.Count>1)foreach(var c in l)c.portConflict=true;
   // Iterative Kahn residue: cycles AND their downstream nodes, not an SCC claim.
   var next=new List<int>[nc];var degree=new int[nc];var involved=new bool[nc];
   foreach(var c in connections){
    if(c.portConflict)c.status+="; port used more than once";
    c.topologyEligible=c.directionsAgree&&!c.portConflict&&g.edgeCountAgrees&&components[c.consumerComponent].categoryAgrees&&components[c.producerComponent].categoryAgrees;
    if(!c.topologyEligible)continue;
    int from=c.producerComponent,to=c.consumerComponent;if(next[from]==null)next[from]=new List<int>();next[from].Add(to);degree[to]++;involved[from]=involved[to]=true;
   }
   var queue=new Queue<int>();for(int i=0;i<nc;i++)if(involved[i]&&degree[i]==0)queue.Enqueue(i);
   while(queue.Count>0){int i=queue.Dequeue();if(next[i]!=null)foreach(int j in next[i])if(--degree[j]==0)queue.Enqueue(j);}
   var residue=new List<int>();for(int i=0;i<nc;i++)if(degree[i]>0)residue.Add(i);
   g.connections=connections;g.cycleOrDownstreamCandidates=residue.ToArray();g.sourceEnd=p;
   g.status=g.edgeCountAgrees?"Exact selected writer-profile framing; topology candidates only":"Exact byte framing but edge/component count mismatch";return g;
  }
  internal SourceTree Tree(byte[] bytes){
   var t=new SourceTree(bytes,"Graph patch source");t.GraphPatchGraph=this;
   if(headerRecognized)t.Add(0,"Original GPT header","header",0,16,"Partial",status);
   var nodes=new int[components.Length];
   foreach(var c in components){
    int n=t.Add(0,c.index+": "+c.originalClass,"graph patch component",c.typeOffset,c.length+4,"Partial",$"List ID {unchecked((uint)c.listIdWord)}; category {c.categoryWord}; {c.length} native bytes");
    nodes[c.index]=n;t.Nodes[n].objectId=c.index;t.Add(n,"Original native dump","opaque",c.offset,c.length,"Opaque","No native pointer interpretation or invocation");
   }
   foreach(var c in connections){
    int n=t.Add(0,"Connection "+c.index,"graph patch connection",c.offset,16,"Partial",c.status);t.Nodes[n].objectId=c.index;
    int a=t.Add(n,"Consumer ID and port","graph patch endpoint",c.offset,8,"Partial",SourceTree.Hex(unchecked((uint)c.consumerIdWord))+" / "+SourceTree.Hex(unchecked((uint)c.consumerPortWord)));
    int b=t.Add(n,"Producer ID and port","graph patch endpoint",c.offset+8,8,"Partial",SourceTree.Hex(unchecked((uint)c.producerIdWord))+" / "+SourceTree.Hex(unchecked((uint)c.producerPortWord)));
    if(c.consumerComponent>=0)t.Nodes[a].targetNode=nodes[c.consumerComponent]+1;
    if(c.producerComponent>=0)t.Nodes[b].targetNode=nodes[c.producerComponent]+1;
   }
   if(sourceEnd<bytes.Length)t.Add(0,"Unresolved bytes","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",status);
   return t;
  }
 }
}
