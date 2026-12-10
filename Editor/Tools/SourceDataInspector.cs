using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
namespace UnityMT {
 [CustomEditor(typeof(SourceDataAsset))] internal sealed class SourceDataInspector:Editor {
  sealed class NodeTree:TreeView {
   readonly SourceNode[] nodes;readonly Action<int> select;readonly Func<int,string> candidate;
   internal NodeTree(TreeViewState state,SourceNode[] nodes,Action<int> select,Func<int,string> candidate):base(state){this.nodes=nodes;this.select=select;this.candidate=candidate;showAlternatingRowBackgrounds=true;Reload();}
   protected override TreeViewItem BuildRoot(){var root=new TreeViewItem(-1,-1,"root");var items=new TreeViewItem[nodes.Length];for(int i=0;i<nodes.Length;i++){var n=nodes[i];string hint=candidate(i);var item=new TreeViewItem(i,0,n.name+(string.IsNullOrEmpty(hint)?"":" — "+hint+" (candidate)")+"  ["+n.status+"]");items[i]=item;var parent=n.parent>=0&&n.parent<i?items[n.parent]:root;parent.AddChild(item);}SetupDepthsFromParentsAndChildren(root);return root;}
   protected override void SelectionChanged(IList<int> ids){if(ids.Count>0)select(ids[0]);}
   protected override bool DoesItemMatchSearch(TreeViewItem item,string search){if(item.id<0||item.id>=nodes.Length)return false;var n=nodes[item.id];return (n.name+" "+n.kind+" "+n.status+" "+n.value+" "+n.resourcePath+" "+n.projection+" "+candidate(item.id)).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;}
  }
  TextAsset xfsCatalogueAsset;XfsClassCatalogue xfsCatalogue;Dictionary<uint,XfsClassCatalogue.Entry> xfsCandidates;string xfsCatalogueError;
  TreeViewState state;NodeTree tree;SearchField search;int selected,page,modelArrayPage;byte[] bytes;string rawError;Texture2D atlasPreview;bool flipAtlasV;const int PageSize=256;
  void OnEnable(){var a=(SourceDataAsset)target;if(state==null)state=new TreeViewState();search=new SearchField();tree=new NodeTree(state,a.nodes??Array.Empty<SourceNode>(),i=>{selected=i;page=0;modelArrayPage=0;Repaint();},XfsCandidateLabel);TreeViewCompat.ExpandFirst(tree,0);try{bytes=a.importedSourceBytes??File.ReadAllBytes(AssetDatabase.GetAssetPath(a));if(bytes.Length!=a.sourceLength||SourceDataAsset.Hash(bytes)!=a.sourceSha256){bytes=null;rawError="Source changed since import; reimport to refresh byte ranges.";}}catch(Exception e){rawError=e.Message;}}
  public override void OnInspectorGUI(){var a=(SourceDataAsset)target;var nodes=a.nodes??Array.Empty<SourceNode>();EditorGUILayout.LabelField(a.sourceFormat+" — "+nodes.Length+" nodes",EditorStyles.boldLabel);if(a.effectGraph!=null)EditorGUILayout.LabelField("Effect graph",$"{a.effectGraph.entries.Length} entries, {a.effectGraph.jointNodes.Length} joints, {a.effectGraph.blockNodes.Length} canonical spans");if(a.motionGraph?.slots!=null)EditorGUILayout.LabelField("Motion graph",$"{a.motionGraph.slots.Length} slots, {a.motionGraph.slots.Sum(m=>m.tracks.Length)} tracks");if(a.modelGraph!=null)EditorGUILayout.LabelField("Model graph",$"{a.modelGraph.groups.Length} groups, {a.modelGraph.bones.Length} bones");if(a.shaderPackageGraph!=null)EditorGUILayout.LabelField("Shader package",$"{a.shaderPackageGraph.records.Length} named records; {a.shaderPackageGraph.records.Sum(r=>r.members.Length)} expanded members");if(a.materialGraph!=null)EditorGUILayout.LabelField("Material graph",$"{a.materialGraph.records.Length} materials, {a.materialGraph.textures.Length} textures");if(a.objectGraph!=null)EditorGUILayout.LabelField("Object graph",$"{a.objectGraph.references.Length} reference slots; {a.objectGraph.references.Count(r=>r.hasPathHash)} nonzero path hashes");if(a.placementGraph!=null)EditorGUILayout.LabelField("Layout graph",$"{a.placementGraph.records.Length} / {unchecked((uint)a.placementGraph.declaredCountWord)} records; {(a.placementGraph.complete?"complete framing":"partial framing")}");if(a.schedulerGraph!=null)EditorGUILayout.LabelField("Scheduler graph",$"{a.schedulerGraph.tracks.Length} / {a.schedulerGraph.declaredTracks} tracks; {a.schedulerGraph.tracks.Sum(t=>t.keys.Length)} value candidates");if(a.xfsGraph!=null)EditorGUILayout.LabelField("XFS graph",$"{a.xfsGraph.types.Length} types; {a.xfsGraph.objects.Length} / {unchecked((uint)a.xfsGraph.declaredCountWord)} objects; {a.xfsGraph.resourceNodes.Length} resource nodes");if(a.weatherGraph!=null)EditorGUILayout.LabelField("Weather graph",$"{a.weatherGraph.curves.Length} curves, {a.weatherGraph.curves.Sum(c=>c.keys.Length)} keys; {(a.weatherGraph.complete?"complete framing":"partial framing")}");if(a.audioGraph!=null)EditorGUILayout.LabelField("Audio graph",$"{a.audioGraph.records.Length} records; {(a.audioGraph.complete?"complete framing":"partial framing")}");if(a.vegetationGraph!=null)EditorGUILayout.LabelField("Vegetation graph",$"{a.vegetationGraph.groups.Length} tree groups; {a.vegetationGraph.vertexCount} packed vertices; {a.vegetationGraph.cells.Length} cells");if(a.worldTableGraph!=null)EditorGUILayout.LabelField("World table candidate",a.worldTableGraph.classCandidate+": "+a.worldTableGraph.status);
   if(a.environmentGraph!=null)EditorGUILayout.LabelField("Environment source",a.environmentGraph.profile+": "+a.environmentGraph.status);
   if(a.gplGraph!=null)EditorGUILayout.LabelField("Layout groups",$"{a.gplGraph.groups.Length} framed groups");
   if(a.navigationGraph!=null)EditorGUILayout.LabelField("Navigation source",$"{a.navigationGraph.vertexCount} vertices, {a.navigationGraph.triangles.Length} triangles");
   if(a.zoneHeaderGraph!=null)EditorGUILayout.LabelField("Zone memory description",a.zoneHeaderGraph.status);
   if(a.graphPatchGraph!=null)EditorGUILayout.LabelField("Graph patch",$"{a.graphPatchGraph.profile}; {a.graphPatchGraph.components.Length} components, {a.graphPatchGraph.connections.Length} connections");
   if(a.effect2dGraph!=null)EditorGUILayout.LabelField("2D effect candidate",$"{a.effect2dGraph.entries.Length} descriptors, {a.effect2dGraph.blocks.Length} spans");
   if(a.effectRecordGraph!=null)EditorGUILayout.LabelField("Effect records",a.effectRecordGraph.status);
   if(a.characterGraph!=null)EditorGUILayout.LabelField("Character source candidate",a.characterGraph.classCandidate+": "+a.characterGraph.status);EditorGUILayout.HelpBox("Source representation, independent of scene generation. Opaque means known bytes, unresolved semantics. Read-only; source files remain authoritative.",MessageType.Info);if(a.xfsGraph!=null)DrawXfsCatalogueControls();if(tree==null||nodes.Length==0)return;tree.searchString=search.OnGUI(tree.searchString);tree.OnGUI(GUILayoutUtility.GetRect(0,Mathf.Clamp(nodes.Length*19f,160,340),GUILayout.ExpandWidth(true)));if(selected<0||selected>=nodes.Length)return;var n=nodes[selected];EditorGUILayout.Space();EditorGUILayout.LabelField(n.name,EditorStyles.boldLabel);Field("Kind",n.kind);Field("Status",n.status);Field("Byte range",$"0x{n.offset:x} — 0x{n.offset+n.length:x} (exclusive), {n.length} bytes");if(n.objectId>=0)Field("Object ID",n.objectId.ToString());if(n.typeCode>=0)Field("Type code / index",n.typeCode.ToString());if(a.xfsGraph!=null)DrawXfsClassCandidate(a,nodes);if(!string.IsNullOrEmpty(n.value))Field("Value",n.value);if(!string.IsNullOrEmpty(n.projection))Field("Unity projection",n.projection);if(!string.IsNullOrEmpty(n.resourcePath)){Field("Resource class",n.resourceClass);Field("Resource path",n.resourcePath);ShowReferenceAssets(a,n);}if(n.targetNode>0&&n.targetNode<=nodes.Length&&GUILayout.Button("Inspect referenced node: "+nodes[n.targetNode-1].name)){selected=n.targetNode-1;page=0;tree.SetSelection(new[]{selected},TreeViewSelectionOptions.RevealAndFrame);Repaint();return;}if(a.materialGraph!=null)DrawMaterialShaderSource(a.materialGraph,n);if(a.modelGraph!=null)DrawModelSource(a.modelGraph,n);if(a.vegetationGraph!=null&&bytes!=null)DrawVegetationSource(a.vegetationGraph,n);if(a.stageDefinitionGraph!=null&&bytes!=null)DrawStageSource(a.stageDefinitionGraph,n);if(a.collisionGraph!=null&&bytes!=null)DrawCollisionSource(a.collisionGraph,n);if(a.audioGraph!=null&&n.kind=="audio record"){var record=Array.Find(a.audioGraph.records,r=>r.offset==n.offset&&r.length==n.length&&n.name==r.role+" "+r.index);if(record!=null){Field("Original words",string.Join(" ",Array.ConvertAll(record.words,w=>unchecked((uint)w).ToString("X8"))));if(record.role=="bank program")Field("Element range",$"First {record.first}; count {record.count}");}}if(n.kind=="atlas UV rectangle"&&n.floats!=null&&n.floats.Length==4)DrawAtlasPreview(n);if(bytes==null){EditorGUILayout.HelpBox(rawError??"Source unavailable",MessageType.Warning);return;}if(a.worldTableGraph!=null)DrawWorldTable(a.worldTableGraph,n);
   if(a.environmentGraph!=null)DrawEnvironment(a.environmentGraph,n);
   if(a.gplGraph!=null)DrawGpl(a.gplGraph,n);
   if(a.navigationGraph!=null)DrawNavigation(a.navigationGraph,n,nodes);
   if(a.zoneHeaderGraph!=null)DrawZoneDescription(a.zoneHeaderGraph,n);
   if(a.schedulerGraph!=null)DrawSchedulerMetadata(a.schedulerGraph,n);
   if(a.graphPatchGraph!=null)DrawGraphPatch(a.graphPatchGraph,n);
   if(a.effect2dGraph!=null)DrawEffect2d(a.effect2dGraph,n);
   if(a.effectRecordGraph!=null)DrawEffectRecords(a.effectRecordGraph,n);
   if(a.characterGraph!=null)DrawCharacterSource(a.characterGraph,n);if(a.motionGraph!=null)DrawMotionMetadata(a.motionGraph,n);if(a.textureGraph!=null&&n.kind=="header"){Field("Native format name candidate",a.textureGraph.nativeFormatNameCandidate??"Unmapped");Field("Storage family candidate",a.textureGraph.storageFamilyCandidate??"Unmapped");Field("Logical decode",a.textureGraph.logicalDecodeStatus??"Unresolved");if(a.textureGraph.pcStorageEvidence!=null){Field("PC storage evidence",a.textureGraph.pcStorageEvidence);Field("PC channel evidence",a.textureGraph.pcChannelEvidence);}}if(a.compiledShaderPackage?.metadata!=null)DrawPackedShaderParameters(a.compiledShaderPackage.metadata,n);if(a.xfsGraph!=null)DrawXfsValue(a.xfsGraph,n);if(a.placementGraph!=null)DrawPlacementCandidates(a.placementGraph,n);if(n.length==0)return;int pages=(n.length-1)/PageSize+1;page=Mathf.Clamp(page,0,pages-1);using(new EditorGUILayout.HorizontalScope()){GUI.enabled=page>0;if(GUILayout.Button("Previous"))page--;GUI.enabled=true;GUILayout.Label($"Raw bytes {page+1}/{pages}");GUI.enabled=page+1<pages;if(GUILayout.Button("Next"))page++;GUI.enabled=true;}int start=n.offset+page*PageSize,end=Math.Min(n.offset+n.length,start+PageSize);var sb=new StringBuilder();for(int p=start;p<end;p+=16){sb.Append(p.ToString("x8")).Append("  ");for(int q=p;q<Math.Min(p+16,end);q++)sb.Append(bytes[q].ToString("x2")).Append(' ');sb.AppendLine();}EditorGUILayout.SelectableLabel(sb.ToString(),EditorStyles.textArea,GUILayout.Height(Math.Min(16,(end-start+15)/16)*16+8));if(GUILayout.Button("Copy raw page"))EditorGUIUtility.systemCopyBuffer=sb.ToString();}
  void DrawPlacementCandidates(PlacementSourceGraph graph,SourceNode n){
   if(n.kind!="layout record"||n.objectId<0||n.objectId>=graph.records.Length||graph.candidateLayouts==null)return;
   var record=graph.records[n.objectId];
   if(record.offset!=n.offset||record.length!=n.length||record.type!=n.typeCode)return;
   var layout=Array.Find(graph.candidateLayouts,x=>x.type==record.type&&x.recordLength==record.length);
   if(layout==null)return;
   EditorGUILayout.LabelField("Serializer field candidates",EditorStyles.boldLabel);
   EditorGUILayout.HelpBox(layout.evidence,MessageType.Info);
   foreach(var f in layout.fields){
    uint word=f.ReadWord(bytes,record);string value;
    switch(f.interpretation){
     case "bool-byte":value=word==0?"false":word==1?"true":"noncanonical boolean byte";break;
     case "s32":value=unchecked((int)word).ToString(System.Globalization.CultureInfo.InvariantCulture);break;
     case "f32":value=BitConverter.Int32BitsToSingle(unchecked((int)word)).ToString("R",System.Globalization.CultureInfo.InvariantCulture);break;
     default:value=word.ToString(System.Globalization.CultureInfo.InvariantCulture);break;
    }
    Field(f.name,$"+0x{f.relativeOffset:x} · {f.interpretation}: {value} (0x{word.ToString("x"+(2*f.width))})");
   }
  }
  string XfsCandidateLabel(int index){
   var a=target as SourceDataAsset;
   if(xfsCandidates==null||a==null||a.nodes==null||index<0||index>=a.nodes.Length)return null;
   if(XfsClassCatalogue.TryClassHash(a.xfsGraph,a.nodes[index],index,out uint hash)&&xfsCandidates.TryGetValue(hash,out var entry))
    return entry.registeredName;
   return null;
  }
  void DrawXfsCatalogueControls(){
   var asset=(TextAsset)EditorGUILayout.ObjectField("Class candidate catalogue",xfsCatalogueAsset,typeof(TextAsset),false);
   if(asset!=xfsCatalogueAsset){
    xfsCatalogueAsset=asset;xfsCatalogue=null;xfsCandidates=null;xfsCatalogueError=null;
    if(asset!=null){
     try{
      string json=asset.text;
      Bin.Require(json.Length<=4*1024*1024,"Class catalogue exceeds text budget");
      var parsed=JsonUtility.FromJson<XfsClassCatalogue>(json);
      Bin.Require(parsed!=null,"Invalid class catalogue JSON");
      xfsCandidates=parsed.BuildIndex();xfsCatalogue=parsed;
     }catch(Exception e) when(e is ArgumentException||e is InvalidDataException){xfsCatalogueError=e.Message;}
    }
    tree?.Reload();
   }
   if(xfsCatalogueError!=null)EditorGUILayout.HelpBox(xfsCatalogueError,MessageType.Warning);
   if(xfsCatalogue!=null){
    Field("Candidate profile",xfsCatalogue.profile);
    EditorGUILayout.HelpBox("External class name candidates only. Source hashes and importer behaviour are unchanged.",MessageType.Info);
   }
  }
  void DrawXfsClassCandidate(SourceDataAsset a,SourceNode[] nodes){
   if(xfsCandidates==null)return;
   for(int index=selected;index>=0&&index<nodes.Length;){
    var n=nodes[index];
    if(XfsClassCatalogue.TryClassHash(a.xfsGraph,n,index,out uint hash)){
     Field("Original class hash","0x"+hash.ToString("x8"));
     if(xfsCandidates.TryGetValue(hash,out var entry)){
      Field("Registered class candidate",entry.registeredName);
      Field("Candidate evidence",entry.evidence);
     }else Field("Registered class candidate","No exact ID match");
     return;
    }
    if(n.parent>=index)return;
    index=n.parent;
   }
  }
  string Words(int[] words)=>string.Join(" ",Array.ConvertAll(words,w=>unchecked((uint)w).ToString("x8")));
  void DrawGraphPatch(GraphPatchSourceGraph graph,SourceNode n){
   if(n.kind=="file"){
    Field("Selected writer profile",graph.profile.ToString());
    Field("Source framing",graph.status);
    Field("Topology diagnostics",$"Outputs {graph.outputCount}; duplicate list IDs {graph.duplicateIdCount}; cycle or downstream residue {graph.cycleOrDownstreamCandidates.Length}");
   }
   if(n.kind=="graph patch component"&&n.objectId>=0&&n.objectId<graph.components.Length){
    var c=graph.components[n.objectId];
    Field("Original class identity",SourceTree.Hex(unchecked((uint)c.typeIdWord)));
    Field("List ID and category",$"{unchecked((uint)c.listIdWord)}; original category {c.categoryWord}; expected {c.expectedCategory}; enable byte {c.enableByte}");
    foreach(var p in c.ports)Field(p.originalName,$"{SourceTree.Hex(unchecked((uint)p.idWord))}; {(p.directionCandidate==1?"INPUT":"OUTPUT")} candidate; native +0x{p.nativeOffset:x}");
    if(c.variableCandidate)Field("MtVariable candidate",$"Tag {c.variableTagWord}; raw value {SourceTree.Hex(unchecked((uint)c.variableValueWord))}");
    if(c.oscillator!=null){var o=c.oscillator;
     Field("MtOscillator mode and raw flags",$"{o.modeWord}; enable {o.enableByte}, envelope {o.envelopeByte}, trigger {o.triggerByte}, trigger end {o.triggerEndByte}");
     Field("Oscillator original scalar words (default/current/amplitude/current amp/frame time/frequency/current time/envelope time/current envelope time)",Words(new[]{o.defaultWord,o.currentWord,o.amplitudeWord,o.currentAmplitudeWord,o.frameTimeWord,o.frequencyWord,o.currentTimeWord,o.envelopeTimeWord,o.currentEnvelopeTimeWord}));
    }
   }
   if(n.kind=="graph patch connection"&&n.objectId>=0&&n.objectId<graph.connections.Length){
    var c=graph.connections[n.objectId];Field("Connection status",c.status);
    Field("Original endpoint words",Words(new[]{c.consumerIdWord,c.consumerPortWord,c.producerIdWord,c.producerPortWord}));
    Field("Candidate component indices",$"Edge {c.edgeComponent}; consumer {c.consumerComponent}; producer {c.producerComponent}; usable for topology diagnostics {c.topologyEligible}");
   }
  }
  void DrawEffect2d(Effect2dSourceGraph graph,SourceNode n){
   if(n.kind=="file")Field("E2D candidate",graph.status);
   if(n.kind=="effect2d unit")Field("Unit words",Words(graph.unitWords));
   if(n.kind=="effect2d path candidate"){
    var path=Array.Find(graph.unitPaths,x=>x.offset==n.offset);
    if(path!=null)Field("Earlier-source path candidate",$"{path.classCandidate}; raw offset half {path.declaredOffsetWord}; terminated {path.terminated}; UTF-8 {path.utf8}");
   }
   if(n.kind!="effect2d block"||n.objectId<0||n.objectId>=graph.blocks.Length)return;
   var b=graph.blocks[n.objectId];
   Field("Reference candidates",$"Roles 0x{b.roleMask:x}; type {b.typeCandidate}; {b.referenceCount} incoming slots");
   if(b.layoutIndex<0)return;var l=graph.layouts[b.layoutIndex];
   EditorGUILayout.HelpBox(l.name+" — earlier-source field layout, PC unverified.",MessageType.Info);
   for(int i=0;i<l.fields.Length;i++){
    var f=l.fields[i];var raw=graph.FieldBytes(bytes,n.objectId,i);string v=BitConverter.ToString(raw);
    if(f.kind.StartsWith("float",StringComparison.Ordinal)){
     var bb=new Bin(raw);var values=new float[raw.Length/4];for(int j=0;j<values.Length;j++)values[j]=BitConverter.Int32BitsToSingle(unchecked((int)bb.U32(4*j)));
     v=SourceTree.Floats(values)+"; "+v;
    }else if(f.kind=="u16 range"){var bb=new Bin(raw);v=bb.U16(0)+" / "+bb.U16(2)+"; "+v;}
    Field(f.name,$"+0x{f.relativeOffset:x}; {f.kind}: {v}");
   }
  }
  void DrawEffectRecords(EffectRecordGraph graph,SourceNode n){
   if(n.kind=="file"){
    Field("Original header words",Words(graph.headerWords));Field("Effect source framing",graph.status);
    if(graph.signature=="EFL"){
     Field("Base FPS / unit flags candidates",$"{SourceTree.Hex(unchecked((uint)graph.baseFpsWord))} / {SourceTree.Hex(unchecked((uint)graph.unitFlagsWord))}");
     foreach(var r in graph.headerReferences)Field(r.name,$"{SourceTree.Hex(unchecked((uint)r.rawWord))}; {r.status}");
    }
    if(graph.signature=="EFS")Field("Strip header candidates",$"Parts {unchecked((uint)graph.stripPartsWord)}, joints {unchecked((uint)graph.stripJointsWord)}, vertices {unchecked((uint)graph.stripVerticesWord)}, indices {unchecked((uint)graph.stripIndicesWord)}; body unresolved");
   }
   if(n.kind=="parameter block"||n.kind=="trailing span"){
    var b=Array.Find(graph.blocks,x=>x.node==selected+1);if(b!=null)Field("Canonical block inventory",$"{b.incomingNodes.Length} uses; {b.schemaNodes.Length} schemas; {b.fieldNodes.Length} fields; {b.curveNodes.Length} curves; {b.referenceNodes.Length} internal offsets");
   }
   if(n.kind=="effect provider entry"){
    foreach(var group in graph.providerGroups){var e=Array.Find(group.entries,x=>x.node==selected+1);if(e==null)continue;
     Field("Original provider parameter range",$"0x{e.parameterOffset:x}, {e.parameterLength} bytes");Field("Original position words",Words(e.positionWords));break;
    }
   }
   var curve=Array.Find(graph.curves,x=>x.node==selected+1);
   if(curve==null||curve.keys.Length==0)return;
   Field("Key header",SourceTree.Hex(unchecked((uint)curve.headerWord))+$"; count {curve.count}; reference type {curve.referenceTypeCandidate}; interpolation {curve.interpolationTypeCandidate}");
   modelArrayPage=Mathf.Clamp(modelArrayPage,0,curve.keys.Length-1);
   using(new EditorGUILayout.HorizontalScope()){
    if(GUILayout.Button("Previous key"))modelArrayPage=Math.Max(0,modelArrayPage-1);
    if(GUILayout.Button("Next key"))modelArrayPage=Math.Min(curve.keys.Length-1,modelArrayPage+1);
   }
   var key=curve.keys[modelArrayPage];Field("Original key",$"{modelArrayPage+1}/{curve.keys.Length}; frame word {unchecked((uint)key.frameWord)}; payload {Words(key.payloadWords)}");
  }
  string MotionWords(int[] words)=>string.Join(" ",Array.ConvertAll(words??Array.Empty<int>(),w=>unchecked((uint)w).ToString("x8")));
  void DrawMotionMetadata(MotionSourceGraph graph,SourceNode n){
   if(n.kind=="motion slot"||n.name=="Motion descriptor"){
    var slot=Array.Find(graph.slots,x=>x.node==selected+1||x.descriptorNode==selected+1);
    if(slot!=null&&slot.descriptorNode!=0){
     Field("Original descriptor words",MotionWords(slot.descriptorWords));
     Field("Native declaration candidates",$"Loop {slot.loopFrameCandidate}; attributes 0x{slot.attributeCandidate:x}; keyframes {slot.keyframeCountCandidate}; sequences {slot.sequenceCountCandidate}; duplicate flags {slot.duplicateFlagsCandidate}; reserved {slot.reservedFlagsCandidate}");
     Field("Candidate base translation / rotation words",MotionWords(slot.baseTranslationWords)+" / "+MotionWords(slot.baseRotationWords));
     Field("Unresolved sequence / keyframe offsets",SourceTree.Hex(unchecked((uint)slot.sequenceOffsetWord))+" / "+SourceTree.Hex(unchecked((uint)slot.keyframeOffsetWord)));
    }
   }
   if(n.kind=="motion track"){
    foreach(var slot in graph.slots){var track=Array.Find(slot.tracks,x=>x.node==selected+1);if(track==null)continue;
     Field("Original descriptor words",MotionWords(track.descriptorWords));Field("Native encoding name candidate",track.encodingNameCandidate??"Unknown");
     Field("Native joint type candidate",track.jointTypeCandidate.ToString());break;
    }
   }
   foreach(var span in graph.sharedSpans??Array.Empty<MotionSharedSpan>())if(Array.IndexOf(span.ownerNodes,selected+1)>=0)Field("Shared exact span",$"{span.role}: 0x{span.offset:x}, {span.length} bytes, {span.ownerNodes.Length} source owners");
  }
  void DrawCharacterSource(CharacterSourceGraph graph,SourceNode n){
   if(n.kind!="character candidate section"||n.objectId<0||n.objectId>=graph.sections.Length)return;
   var s=graph.sections[n.objectId];if(s.count==0)return;
   modelArrayPage=Mathf.Clamp(modelArrayPage,0,s.count-1);
   using(new EditorGUILayout.HorizontalScope()){
    if(GUILayout.Button("Previous row"))modelArrayPage=Math.Max(0,modelArrayPage-1);
    if(GUILayout.Button("Next row"))modelArrayPage=Math.Min(s.count-1,modelArrayPage+1);
   }
   var raw=graph.RowBytes(bytes,n.objectId,modelArrayPage);
   Field("Original row",$"{modelArrayPage+1}/{s.count}: 0x{s.offset+modelArrayPage*s.stride:x}; "+BitConverter.ToString(raw));
   if(s.layoutIndex<0)return;
   foreach(var f in graph.layouts[s.layoutIndex].fields){
    var v=new Bin(raw);string value=BitConverter.ToString(v.Slice(f.offset,f.length));
    if(f.kind=="f32"||f.kind=="v3"||f.kind=="v4"){var floats=new float[f.length/4];for(int j=0;j<floats.Length;j++)floats[j]=BitConverter.Int32BitsToSingle(unchecked((int)v.U32(f.offset+j*4)));value=SourceTree.Floats(floats)+"; "+value;}
    else if(f.kind=="u8"||f.kind=="bool-u8")value=v.B(f.offset).ToString()+"; "+value;
    else if(f.kind=="u16")value=v.U16(f.offset).ToString()+"; "+value;
    else if(f.kind=="u32"||f.kind=="bool-u32")value=v.U32(f.offset).ToString()+"; "+value;
    else if(f.kind=="s32")value=unchecked((int)v.U32(f.offset)).ToString()+"; "+value;
    Field(f.name,$"+0x{f.offset:x}; {f.kind}"+(f.classCandidate==null?"":"; "+f.classCandidate)+"; "+value);
   }
  }
  void DrawPackedShaderParameters(CompiledShaderMetadata m,SourceNode n){
   if(!m.complete)return;
   if(n.kind=="SPK variant"||n.kind=="SPK stage bindings"){
    int index=n.objectId;if(index<0||index>=m.variants.Length)return;var v=m.variants[index];
    Field("PC binding profile",m.pcBindingProfileStatus??"Unresolved");
    foreach(var stage in new[]{v.vertexBindings,v.pixelBindings}){
     if(stage==null||(n.kind=="SPK stage bindings"&&n.typeCode!=(stage==v.vertexBindings?0:1)))continue;
     Field(stage==v.vertexBindings?"Vertex counts":"Pixel counts",$"Total {stage.total}, pairs {stage.pairCount}, constants {stage.constantCount}, generated {stage.specialCount}, unknown byte {stage.unknownByte}; "+stage.status);
     if(n.kind!="SPK stage bindings"||!stage.framed||stage.bindings.Length==0)continue;
     modelArrayPage=Mathf.Clamp(modelArrayPage,0,(stage.bindings.Length-1)/16);
     using(new EditorGUILayout.HorizontalScope()){
      if(GUILayout.Button("Previous binding page"))modelArrayPage=Math.Max(0,modelArrayPage-1);
      if(GUILayout.Button("Next binding page"))modelArrayPage=Math.Min((stage.bindings.Length-1)/16,modelArrayPage+1);
     }
     for(int j=modelArrayPage*16;j<Math.Min(stage.bindings.Length,modelArrayPage*16+16);j++){
      var b=stage.bindings[j];Field(b.reflectionName,$"{b.kind}; 0x{unchecked((uint)b.rawWord):x8}; GPU register {b.registerIndex} x {b.registerCount}; list {b.resourceListIndex}, MFX slot {b.resourceSlot} {b.resourceName}; texture list {b.textureListIndex} {b.textureName}; source register {b.sourceRegister}, special {b.specialCode}, low bit {b.unknownLowBit}; {b.nameStatus}");
     }
    }
   }
  }
  void DrawXfsValue(XfsSourceGraph graph,SourceNode n){
   if(n.offset>=0&&n.length>=0&&n.offset<=bytes.Length-n.length){
    var b=new Bin(bytes);
    if(n.kind=="field descriptor"&&n.length==24){
     uint word=b.U32(n.offset+4);
     Field("Descriptor packed word",SourceTree.Hex(word));
     Field("Native type name candidate",XfsNativeVocabulary.Name((int)(word&255))??"Unknown");
     Field("Native attribute name candidates",XfsNativeVocabulary.AttributeNames((int)((word>>8)&255)));
     int shared=XfsNativeVocabulary.SharedDynamicWidth((int)(word&255));
     if(shared>0)Field("Cross-version dynamic width candidate",shared.ToString());
     Field("Serializer width / disable candidate",$"{XfsSerializerEvidence.PropertyWidth(word)} / {(XfsSerializerEvidence.PropertyDisable(word)?"set":"clear")} (native evidence; PC traversal unchanged)");
    }
    if(n.kind=="class descriptor"&&n.length>=8){
     uint word=b.U32(n.offset+4);
     Field("Class packed word",SourceTree.Hex(word));
     Field("Serializer count / init / reserved candidate",$"{XfsSerializerEvidence.ClassPropertyCount(word)} / {(XfsSerializerEvidence.ClassInit(word)?"set":"clear")} / 0x{XfsSerializerEvidence.ClassReserved(word):x4}");
    }
    if((n.kind=="object marker"&&n.length==4)||(n.kind=="object"&&n.length>=8)){
     uint tag=b.U32(n.offset);
     Field("Serializer tag candidate",$"inst {(XfsSerializerEvidence.TagInstance(tag)?1:0)}; type {XfsSerializerEvidence.TagType(tag)}; ID {XfsSerializerEvidence.TagId(tag)}");
     if(n.kind=="object marker"){
      var candidate=Array.Find(graph.markers??Array.Empty<XfsSourceMarker>(),m=>m.node==selected+1);
      if(candidate!=null){
       Field("PS4 reference interpretation (PC unverified)",candidate.statusCandidate);
       if(candidate.definitionNodeCandidate>0&&candidate.definitionNodeCandidate<=((SourceDataAsset)target).nodes.Length&&GUILayout.Button("Inspect matching definition candidate")){
        selected=candidate.definitionNodeCandidate-1;page=0;tree.SetSelection(new[]{selected},TreeViewSelectionOptions.RevealAndFrame);Repaint();
       }
      }
     }
    }
   }
   if(n.kind=="fixed-width payload"&&n.typeCode==57){
    var curve=Array.Find(graph.hermiteValues??Array.Empty<XfsHermiteValue>(),v=>v.node==selected+1);
    if(curve!=null){
     Field("Hermite X candidate (8 slots)",SourceTree.Floats(Array.ConvertAll(curve.xWords,w=>BitConverter.Int32BitsToSingle(w))));
     Field("Hermite Y candidate (8 slots)",SourceTree.Floats(Array.ConvertAll(curve.yWords,w=>BitConverter.Int32BitsToSingle(w))));
    }
   }
   if(n.kind=="resource"){
    var custom=Array.Find(graph.customValues??Array.Empty<XfsCustomValue>(),m=>m.node==selected+1);
    if(custom!=null){
     Field("Custom parameter count",custom.count.ToString());Field("Resource interpretation candidate",custom.resourceCandidate);
     for(int i=0;i<custom.parameters.Length;i++){
      var p=custom.parameters[i];Field("Parameter "+i,$"{(p.utf8?p.value:"Unknown encoding")} — 0x{p.offset:x}, {p.length} bytes");
     }
    }
   }
   if(XfsFixedValueView.TrySigned(bytes,n,out long signed))
    Field("Signed integer candidate",signed.ToString(System.Globalization.CultureInfo.InvariantCulture));
   if(XfsFixedValueView.TryUnsigned64(bytes,n,out ulong unsigned))Field("Unsigned 64-bit value",unsigned.ToString(System.Globalization.CultureInfo.InvariantCulture));
   var words=XfsFixedValueView.ReadWords(bytes,n);
   if(words==null)return;
   Field("Original 32-bit words",string.Join(" ",Array.ConvertAll(words,w=>w.ToString("X8"))));
   if(n.typeCode==12||n.typeCode==20||n.typeCode==21||n.typeCode==19||n.typeCode==45||n.typeCode==47||n.typeCode==48||n.typeCode==49||n.typeCode==57){
    var values=Array.ConvertAll(words,w=>BitConverter.Int32BitsToSingle(unchecked((int)w)));
    Field(n.kind=="fixed-width payload"?"Float bitcasts (candidate; semantics unresolved)":"Float bitcasts (all lanes)",SourceTree.Floats(values));
   }
  }
  void DrawMaterialShaderSource(MaterialSourceGraph graph,SourceNode n){
   if(n.kind!="material shader graph"&&n.kind!="material technique graph"&&n.kind!="material technique pass")return;var r=Array.Find(graph.records,x=>x.offset==n.offset);var g=r?.shaderSelectionGraph;if(g==null)return;
   if(n.kind!="material shader graph"){
    var tech=g.technique;if(tech==null)return;Field("Material class",$"{tech.className??"Unresolved"}; 0x{unchecked((uint)tech.classId):x8}");Field("Technique",$"{tech.techniqueName??"Unresolved"}; MFX slot {tech.packageSlot}; 0x{unchecked((uint)tech.techniqueHandle):x8}");Field("Scope",tech.status);Field("Bound MFX SHA256",graph.shaderPackageSha256);
    if(n.kind=="material technique graph"){Field("Declared passes",tech.passes.Length.ToString());Field("Shared graph",$"{tech.nodes.Length} records; {tech.edges.Length} references");return;}
    var pass=Array.Find(tech.passes,x=>x.name==n.name);if(pass==null)return;
    var members=new HashSet<int>(pass.reachableSlots);var labels=tech.nodes.ToDictionary(x=>x.packageSlot,x=>x.name);string PassName(int slot)=>slot==0?"Unresolved":labels.TryGetValue(slot,out var label)?label:"Slot "+slot;
    for(int i=0;i<pass.originalHandles.Length;i++)if(pass.originalHandles[i]!=0)Field(ShaderTechniquePass.StageName(i),$"0x{unchecked((uint)pass.originalHandles[i]):x8} → {PassName(pass.effectiveSlots[i])}");
    if(pass.declaredStateSlots!=null)for(int i=0;i<pass.declaredStateSlots.Length;i++)Field("Pass "+ShaderTechniquePass.StateName(i),pass.declaredStateSlots[i]==0?"Unspecified (zero); runtime precedence unknown":$"{pass.declaredStateNames[i]??"Unresolved"}; slot {pass.declaredStateSlots[i]}");
    var edges=tech.edges.Where(x=>members.Contains(x.ownerSlot)).ToArray();var nodes=tech.nodes.Where(x=>members.Contains(x.packageSlot)).ToArray();int count=nodes.Length+edges.Length;
    modelArrayPage=Mathf.Clamp(modelArrayPage,0,Math.Max(0,(count-1)/16));using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("Previous pass page"))modelArrayPage=Math.Max(0,modelArrayPage-1);if(GUILayout.Button("Next pass page"))modelArrayPage=Math.Min(Math.Max(0,(count-1)/16),modelArrayPage+1);}
    Field("Pass page",(modelArrayPage+1)+" / "+Math.Max(1,(count+15)/16));for(int i=modelArrayPage*16;i<Math.Min(count,modelArrayPage*16+16);i++){if(i<nodes.Length){var node=nodes[i];Field(node.name,$"MFX slot {node.packageSlot}; offset 0x{node.packageOffset:x}; MRL command {node.materialCommandIndex}");}else{var edge=edges[i-nodes.Length];Field(PassName(edge.ownerSlot),$"{edge.originalName??"Unresolved"} → {PassName(edge.effectiveSlot)}; MFX reference 0x{edge.objectTableOffset:x}; command {edge.selectionCommandIndex}");}}return;
   }
   Field("Bound MFX SHA256",graph.shaderPackageSha256);Field("Scope","Candidate reachability from material selections; not a pass execution graph");
   var names=g.nodes.ToDictionary(x=>x.packageSlot,x=>x.name);string Name(int slot)=>slot==0?"Unresolved":names.TryGetValue(slot,out var label)?label:"Slot "+slot;
   int total=g.selections.Length+g.nodes.Length+g.edges.Length;modelArrayPage=Mathf.Clamp(modelArrayPage,0,Math.Max(0,(total-1)/16));using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("Previous graph page"))modelArrayPage=Math.Max(0,modelArrayPage-1);if(GUILayout.Button("Next graph page"))modelArrayPage=Math.Min(Math.Max(0,(total-1)/16),modelArrayPage+1);}
   Field("Graph page",(modelArrayPage+1)+" / "+Math.Max(1,(total+15)/16));for(int i=modelArrayPage*16;i<Math.Min(total,modelArrayPage*16+16);i++){
    if(i<g.selections.Length){var selection=g.selections[i];Field("MRL command "+selection.commandIndex,$"{selection.objectName??"Unresolved"} → {selection.selectionName??"Unresolved"}; {selection.status}");}
    else if(i<g.selections.Length+g.nodes.Length){var node=g.nodes[i-g.selections.Length];Field(node.name,$"MFX slot {node.packageSlot}; offset 0x{node.packageOffset:x}; type {node.typeCode}; MRL command {node.materialCommandIndex}");}
    else{var e=g.edges[i-g.selections.Length-g.nodes.Length];Field(Name(e.ownerSlot),$"{e.originalName??"Unresolved"} → {Name(e.effectiveSlot)}; MFX object table 0x{e.objectTableOffset:x}; selection command {e.selectionCommandIndex}");}
   }
  }
  void DrawCollisionSource(CollisionSourceGraph graph,SourceNode n){
   if(n.kind!="collision records")return;var w=Array.Find(graph.windows,x=>x.offset==n.offset&&x.role==n.name);if(w==null||w.count==0)return;
   modelArrayPage=Mathf.Clamp(modelArrayPage,0,(w.count-1)/8);using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("Previous records"))modelArrayPage=Math.Max(0,modelArrayPage-1);if(GUILayout.Button("Next records"))modelArrayPage=Math.Min((w.count-1)/8,modelArrayPage+1);}
   for(int i=modelArrayPage*8;i<Math.Min(modelArrayPage*8+8,w.count);i++){var b=new Bin(w.Record(bytes,i));string value=BitConverter.ToString(b.Data);if(w.role=="Vertex")value=$"XYZ {BitConverter.Int32BitsToSingle(unchecked((int)b.U32(0))):R}, {BitConverter.Int32BitsToSingle(unchecked((int)b.U32(4))):R}, {BitConverter.Int32BitsToSingle(unchecked((int)b.U32(8))):R}; "+value;if(w.role=="Triangle")value=$"Normal {BitConverter.Int32BitsToSingle(unchecked((int)b.U32(0))):R}, {BitConverter.Int32BitsToSingle(unchecked((int)b.U32(4))):R}, {BitConverter.Int32BitsToSingle(unchecked((int)b.U32(8))):R}; local indices {b.U16(12)}, {b.U16(14)}, {b.U16(16)}; material {b.U16(18)}; flags {b.U32(20):X8}; "+value;Field(w.role+" "+i,value);}
  }
  void DrawEnvironment(EnvironmentSourceGraph graph,SourceNode n){
   if(n.kind!="environment rows"||graph.rowCount<=0||!graph.exactCandidateFraming)return;
   modelArrayPage=Mathf.Clamp(modelArrayPage,0,graph.rowCount-1);
   using(new EditorGUILayout.HorizontalScope()){
    if(GUILayout.Button("Previous row"))modelArrayPage=Math.Max(0,modelArrayPage-1);
    if(GUILayout.Button("Next row"))modelArrayPage=Math.Min(graph.rowCount-1,modelArrayPage+1);
   }
   Field("Candidate row",$"{modelArrayPage+1}/{graph.rowCount}; 0x{graph.rowOffset+modelArrayPage*graph.rowStride:x}");
   foreach(var f in graph.rowFields.Select((field,index)=>(field,index))){
    var words=graph.RowWords(bytes,modelArrayPage,f.index);
    string raw=string.Join(" ",Array.ConvertAll(words,w=>SourceTree.Hex(unchecked((uint)w))));
    string val=f.field.kind=="u32"?unchecked((uint)words[0]).ToString():SourceTree.Floats(Array.ConvertAll(words,BitConverter.Int32BitsToSingle));
    Field(f.field.name,val+"; "+raw);
   }
  }
  void DrawWorldTable(WorldTableSourceGraph graph,SourceNode n){
   if(n.kind!="world candidate table"||n.objectId<0||n.objectId>=graph.sections.Length)return;
   var section=graph.sections[n.objectId];if(section.layoutIndex<0||section.count==0)return;
   var layout=graph.layouts[section.layoutIndex];modelArrayPage=Mathf.Clamp(modelArrayPage,0,section.count-1);
   using(new EditorGUILayout.HorizontalScope()){
    if(GUILayout.Button("Previous row"))modelArrayPage=Math.Max(0,modelArrayPage-1);
    if(GUILayout.Button("Next row"))modelArrayPage=Math.Min(section.count-1,modelArrayPage+1);
   }
   Field("Candidate row",$"{modelArrayPage+1}/{section.count}; 0x{section.offset+modelArrayPage*layout.stride:x}");
   EditorGUILayout.HelpBox("Earlier-source field names and widths; not validated PC semantics.",MessageType.Info);
   for(int j=0;j<layout.fields.Length;j++){
    var f=layout.fields[j];byte[] raw=graph.FieldBytes(bytes,n.objectId,modelArrayPage,j);var b=new Bin(raw);
    string v=BitConverter.ToString(raw),typed=null;
    switch(f.kind){
     case "bool-u8":typed=raw[0]==0?"false":raw[0]==1?"true":"noncanonical byte";break;
     case "s8":typed=unchecked((sbyte)raw[0]).ToString();break;
     case "u8":case "raw-u8":typed=raw[0].ToString();break;
     case "s16":typed=unchecked((short)b.U16(0)).ToString();break;
     case "u16":typed=b.U16(0).ToString();break;
     case "s32":typed=unchecked((int)b.U32(0)).ToString();break;
     case "u32":typed=b.U32(0).ToString();break;
     case "f32":typed=b.F(0).ToString("R",System.Globalization.CultureInfo.InvariantCulture);break;
     case "v3":typed=SourceTree.Floats(new[]{b.F(0),b.F(4),b.F(8)});break;
     case "respath-u64":typed=SourceTree.Hex(b.U32(0))+" / "+SourceTree.Hex(b.U32(4))+"; encoding unresolved";break;
    }
    Field(f.name,$"+0x{f.offset:x} · {f.kind}"+(f.resourceClassCandidate==null?"":" · "+f.resourceClassCandidate)+(typed==null?"":": "+typed)+"; "+v);
   }
  }
  void DrawGpl(GplSourceGraph graph,SourceNode n){
   if(n.kind=="gpl group"){
    var g=Array.Find(graph.groups,x=>x.node==selected+1);if(g==null)return;
    Field("Group flags (earlier-source candidate)",$"Priority {g.priorityCandidate}; disable split {g.disableSplitCandidate}; parts {g.partsCandidate}; marker position {g.markerPositionCandidate}; unknown high bits {g.unknownHighBits}");
   }else if(n.kind=="gpl child"){
    var g=Array.Find(graph.groups,x=>x.node==n.parent+1);var c=g==null?null:Array.Find(g.children,x=>x.node==selected+1);
    if(c!=null)Field("LOT identity candidate",$"Stage {unchecked((uint)c.stageWord)}, group {unchecked((uint)c.groupWord)}, split words 0x{unchecked((uint)c.splitXWord):x8}/0x{unchecked((uint)c.splitZWord):x8}");
   }
  }
  void DrawNavigation(NavigationSourceGraph graph,SourceNode n,SourceNode[] nodes){
   if(n.kind=="triangle"){
    var t=Array.Find(graph.triangles,x=>x.node==selected+1);if(t!=null)Field("Original corners",string.Join(", ",t.corners));
   }else if(n.kind=="adjacency"){
    var t=Array.Find(graph.triangles,x=>x.node==n.parent+1);var link=t==null?null:Array.Find(t.links,x=>x.node==selected+1);
    if(link==null)return;
    Field("Link words",SourceTree.Hex(unchecked((uint)link.unknownWord))+" / "+SourceTree.Hex(unchecked((uint)link.costWord))+" / "+SourceTree.Hex(unchecked((uint)link.word4))+" / "+SourceTree.Hex(unchecked((uint)link.word5)));
    Field("Consecutive-edge comparison",link.sharedEdgeCandidate?"Shared vertex pair":"No shared pair under this convention");
    if(link.targetNode>0&&link.targetNode<=nodes.Length&&GUILayout.Button("Inspect target triangle")){
     selected=link.targetNode-1;page=0;modelArrayPage=0;tree.SetSelection(new[]{selected},TreeViewSelectionOptions.RevealAndFrame);Repaint();
    }
   }
  }
  void DrawZoneDescription(ZoneHeaderSourceGraph graph,SourceNode n){
   if(n.kind!="file"&&n.name!="Outer envelope")return;
   Field("Original zone revision and mode",unchecked((uint)graph.revisionWord).ToString()+" / "+unchecked((uint)graph.modeWord));
   if(!graph.exactDescriptionCandidate)return;
   Field("Candidate memory description",$"0x{graph.descriptionOffset:x}–0x{graph.descriptionEnd:x}; {graph.shapeTags.Length} layout tags, {graph.groups.Length} groups");
   Field("Declared contents / global index / unique ID words",$"{unchecked((uint)graph.contentsCountWord)} / {unchecked((uint)graph.globalIndexCountWord)} / {unchecked((uint)graph.uniqueIdCountWord)}");
   int count=graph.shapeTags.Length+graph.groups.Length;if(count==0)return;
   modelArrayPage=Mathf.Clamp(modelArrayPage,0,(count-1)/16);
   using(new EditorGUILayout.HorizontalScope()){
    if(GUILayout.Button("Previous description page"))modelArrayPage=Math.Max(0,modelArrayPage-1);
    if(GUILayout.Button("Next description page"))modelArrayPage=Math.Min((count-1)/16,modelArrayPage+1);
   }
   for(int j=modelArrayPage*16;j<Math.Min(count,modelArrayPage*16+16);j++){
    if(j<graph.shapeTags.Length)Field("Shape tag "+j,SourceTree.Hex(unchecked((uint)graph.shapeTags[j])));
    else{var g=graph.groups[j-graph.shapeTags.Length];Field("Group "+g.index,$"Layout count {unchecked((uint)g.layoutCountWord)}; global count {unchecked((uint)g.globalCountWord)}"+(g.gridCountsAvailable?$"; grid {unchecked((uint)g.gridCellCountWord)}/{unchecked((uint)g.gridRegistrationCountWord)}":""));}
   }
  }
  void DrawSchedulerMetadata(SchedulerSourceGraph graph,SourceNode n){
   if(n.kind=="header"&&n.offset==0&&graph.framed)Field("Native header candidates",$"CRC 0x{unchecked((uint)graph.crcWord):x8}; max frame {graph.frameMaxCandidate}; floor {graph.floorFrameCandidate}; base track word {unchecked((uint)graph.baseTrackWord)}");
   if(n.kind!="track"&&n.kind!="object track")return;
   var t=Array.Find(graph.tracks,x=>x.offset==n.offset);if(t==null)return;
   Field("Binding candidate",$"{t.bindingKindCandidate}; property type {t.propertyTypeCandidate}; parent candidate {t.bindingTrackCandidate}; original union word 0x{unchecked((uint)t.hashWord):x8}");
   var light=Array.Find(graph.lightingUnits??Array.Empty<LightingSourceUnit>(),x=>x.trackIndex==t.index||Array.IndexOf(x.propertyTracks,t.index)>=0);
   if(light!=null){
    Field("Lighting source owner",light.classNameCandidate+" ("+light.roleCandidate+"); track "+light.trackIndex+"; exact class hash 0x"+unchecked((uint)light.classWord).ToString("x8"));
    if(light.trackIndex==t.index)Field("Owned original tracks",light.propertyTracks.Length.ToString());
   }
   if(t.keyRemainderLength>0)Field("Key storage remainder",$"0x{t.keyRemainderOffset:x} + {t.keyRemainderLength} bytes"+(t.alignedKeyTailCandidate?"; zero alignment candidate":"; uninterpreted"));
   if(t.valueRemainderLength>0)Field("Value storage remainder",$"0x{t.valueRemainderOffset:x} + {t.valueRemainderLength} bytes; uninterpreted");
   if(t.keys.Length==0)return;
   modelArrayPage=Mathf.Clamp(modelArrayPage,0,t.keys.Length-1);
   using(new EditorGUILayout.HorizontalScope()){
    if(GUILayout.Button("Previous key"))modelArrayPage=Math.Max(0,modelArrayPage-1);
    if(GUILayout.Button("Next key"))modelArrayPage=Math.Min(t.keys.Length-1,modelArrayPage+1);
   }
   var k=t.keys[modelArrayPage];Field("Key candidate",$"{modelArrayPage+1}/{t.keys.Length}: frame {k.frameCandidate}; mode {k.modeCandidate}; raw 0x{unchecked((uint)k.keyWord):x8}");
   Field("Value words",string.Join(" ",Array.ConvertAll(k.valueWords,w=>unchecked((uint)w).ToString("x8"))));
   if(k.referenceStatusCandidate!=null)Field("Reference candidate",k.referenceStatusCandidate);
   if(k.stringOffsetCandidate>=0)Field("String candidate",k.stringValueCandidate??"Unresolved text");
  }
  void DrawStageSource(StageDefinitionSourceGraph graph,SourceNode n){
   if(n.kind=="header"&&graph.coordinateWords.Length==4){Field("Original coordinate words",string.Join(" ",Array.ConvertAll(graph.coordinateWords,w=>unchecked((uint)w).ToString("X8"))));Field("Origin and cell-size candidates",SourceTree.Floats(Array.ConvertAll(graph.coordinateWords,BitConverter.Int32BitsToSingle)));Field("Regions",$"{graph.declaredRegions} declared; {graph.regions.Length} retained");}
   if(n.kind!="stage grid")return;int count=graph.gridCount;modelArrayPage=Mathf.Clamp(modelArrayPage,0,Math.Max(0,(count-1)/32));using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("Previous cells"))modelArrayPage=Math.Max(0,modelArrayPage-1);if(GUILayout.Button("Next cells"))modelArrayPage=Math.Min(Math.Max(0,(count-1)/32),modelArrayPage+1);}
   int start=modelArrayPage*32;for(int i=start;i<Math.Min(start+32,count);i++){int cell=graph.GridCell(bytes,i);Field($"Cell {i%graph.width}, {i/graph.width}",cell==-1?"Unassigned":$"Region {cell}"+(cell<0||cell>=graph.regions.Length?" (unresolved)":""));}
  }
  void DrawVegetationSource(VegetationSourceGraph graph,SourceNode n){
   var cell=Array.Find(graph.cells,c=>c.offset==n.offset&&n.kind=="grass cell");if(cell!=null){Field("Original words",string.Join(" ",Array.ConvertAll(cell.words,w=>unchecked((uint)w).ToString("X8"))));Field("Extent candidate",SourceTree.Floats(Array.ConvertAll(cell.words.Skip(3).Take(3).ToArray(),BitConverter.Int32BitsToSingle)));Field("Origin candidate",SourceTree.Floats(Array.ConvertAll(cell.words.Skip(7).Take(3).ToArray(),BitConverter.Int32BitsToSingle)));}
   int group=Array.FindIndex(graph.groups,g=>n.kind=="tree points"&&g.pointOffset==n.offset);bool grass=n.kind=="grass vertices";if(group<0&&!grass)return;
   int count=grass?n.length/8:graph.groups[group].pointCount;modelArrayPage=Mathf.Clamp(modelArrayPage,0,Math.Max(0,(count-1)/8));using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("Previous array page"))modelArrayPage=Math.Max(0,modelArrayPage-1);if(GUILayout.Button("Next array page"))modelArrayPage=Math.Min(Math.Max(0,(count-1)/8),modelArrayPage+1);}
   int start=modelArrayPage*8;for(int i=start;i<Math.Min(start+8,count);i++){if(grass){int index=(n.offset-graph.vertexOffset)/8+i;Field("Vertex "+index,string.Join(" ",Array.ConvertAll(graph.VertexBytes(bytes,index),v=>v.ToString())));}else{var words=graph.PointWords(bytes,group,i);Field("Point "+i,SourceTree.Floats(Array.ConvertAll(words,BitConverter.Int32BitsToSingle)));}}
  }
  void DrawModelSource(ModelSourceGraph graph,SourceNode n){
   var g=Array.Find(graph.groups,x=>x!=null&&x.offset==n.offset&&n.kind=="mesh descriptor");if(g!=null){Field("Source channels",g.channelStatus);Field("Original primitive weight code",g.primitiveWeightCode+" — "+g.primitiveWeightCodeEvidence);if(!string.IsNullOrEmpty(g.pcInputLayoutName)){Field("PC input layout",g.pcInputLayoutName+" — "+g.pcInputLayoutStatus);foreach(var el in g.pcInputElements)Field(el.name,$"Offset candidate {el.byteOffsetCandidate}; format 0x{el.formatWord:X}; packed 0x{unchecked((uint)el.packedWord):X8}; alternate stream {el.alternateStreamCandidate}; original format {el.originalFormat??"unresolved"}; member {el.originalMemberName}; Start {el.weightStart}");}Field("Descriptor words",string.Join(" ",Array.ConvertAll(g.descriptorWords,w=>unchecked((uint)w).ToString("X8"))));Field("Arrays",$"Indices {g.indices?.Length??0}; positions {g.positions?.Length??0}; quantized components {g.quantizedPosition?.Length??0}; candidate slots {g.candidateBoneSlots?.Length??0}; UV0 {g.uv0?.Length??0}; UV1 {g.uv1?.Length??0}");
    int max=Math.Max(g.indices?.Length??0,g.vertexCount);modelArrayPage=Mathf.Clamp(modelArrayPage,0,Math.Max(0,(max-1)/8));using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("Previous array page"))modelArrayPage=Math.Max(0,modelArrayPage-1);if(GUILayout.Button("Next array page"))modelArrayPage=Math.Min(Math.Max(0,(max-1)/8),modelArrayPage+1);}int start=modelArrayPage*8;for(int i=start;i<Math.Min(start+8,g.vertexCount);i++){string line="";if(g.positions!=null)line+=$"XYZ {g.positions[3*i]:R}, {g.positions[3*i+1]:R}, {g.positions[3*i+2]:R}; ";if(g.quantizedPosition!=null)line+=$"Quantized {g.quantizedPosition[3*i]}, {g.quantizedPosition[3*i+1]}, {g.quantizedPosition[3*i+2]}; slot {g.candidateBoneSlots[i]}; ";if(g.uv0!=null)line+=$"UV0 {g.uv0[2*i]:R}, {g.uv0[2*i+1]:R}; ";if(g.uv1!=null)line+=$"UV1 {g.uv1[2*i]:R}, {g.uv1[2*i+1]:R}";if(line.Length>0)Field($"Vertex {i}",line);if(bytes!=null&&g.vertexOffset>=0&&g.pcAttributeViews!=null)foreach(var view in g.pcAttributeViews){try{var words=view.ReadWords(bytes,g,i);var values=view.ReadFiniteValues(bytes,g,i);Field($"Vertex {i} / {view.name}",view.encoding+" (start "+view.destinationStart+"): "+string.Join(" ",Array.ConvertAll(words,w=>w.ToString("X")))+(values==null?"":" — "+SourceTree.Floats(values)));}catch(InvalidDataException){Field(view.name,"Unresolved byte window");}}}if(g.indices!=null)for(int i=start;i<Math.Min(start+8,g.indices.Length);i++)Field($"Raw index {i}",g.indices[i].ToString());}
   var bone=Array.Find(graph.bones,x=>x.offset==n.offset&&n.kind=="bone");if(bone!=null)Field("Source bone",$"ID {bone.id}; parent slot {bone.parentSlot}; matrix words retained in both banks");
  }
  void DrawAtlasPreview(SourceNode node){
   EditorGUILayout.Space();EditorGUILayout.LabelField("Atlas rectangle preview",EditorStyles.boldLabel);
   atlasPreview=(Texture2D)EditorGUILayout.ObjectField("Atlas texture",atlasPreview,typeof(Texture2D),false);
   flipAtlasV=EditorGUILayout.Toggle("Flip preview V",flipAtlasV);
   if(!atlasPreview)return;
   var v=node.floats;float w=v[2]-v[0],h=v[3]-v[1];if(w<=0||h<=0)return;
   float aspect=w*atlasPreview.width/(h*atlasPreview.height);
   float height=Mathf.Clamp(180f/Mathf.Max(aspect,0.01f),40f,180f);
   Rect area=GUILayoutUtility.GetRect(1,height,GUILayout.ExpandWidth(true));
   float dw=Mathf.Min(area.width,height*aspect),dh=dw/aspect;
   var rect=new Rect(area.x+(area.width-dw)*0.5f,area.y+(area.height-dh)*0.5f,dw,dh);
   // Flip only the selected region for top-origin atlases; never mutate source data.
   var uv=new Rect(v[0],flipAtlasV?1-v[1]:v[1],w,flipAtlasV?-h:h);
   if(Event.current.type==EventType.Repaint)GUI.DrawTextureWithTexCoords(rect,atlasPreview,uv,true);
   EditorGUILayout.HelpBox("Manual texture binding; source atlas origin and animation timing are not yet verified.",MessageType.Info);
  }
  static void ShowReferenceAssets(SourceDataAsset asset,SourceNode node){string path=node.resourcePath;string root;try{root=ImportPaths.Root(AssetDatabase.GetAssetPath(asset));path=ImportPaths.SafeRelative(path);}catch(InvalidDataException){EditorGUILayout.HelpBox("Path cannot be resolved under the resource root.",MessageType.Info);return;}string[] extensions=node.kind=="path candidate"?OtherResources.CandidateExtensions(path):TypedExtensions(node.resourceClass);foreach(string ext in extensions){string candidate=root+path+ext;var obj=AssetDatabase.LoadMainAssetAtPath(candidate);using(new EditorGUILayout.HorizontalScope()){EditorGUILayout.LabelField(candidate,EditorStyles.wordWrappedMiniLabel);if(obj){if(GUILayout.Button("Select",GUILayout.Width(55)))Selection.activeObject=obj;}else GUILayout.Label("Not imported",GUILayout.Width(85));}}}
  static string[] TypedExtensions(string cls)=>ResourceReferences.Typed(cls);
  static void Field(string label,string value){EditorGUILayout.LabelField(label,EditorStyles.miniBoldLabel);EditorGUILayout.SelectableLabel(value??"",EditorStyles.wordWrappedLabel,GUILayout.Height(Mathf.Max(18,EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(value??""),Mathf.Max(100,EditorGUIUtility.currentViewWidth-45)))));}
 }
}
namespace UnityMT {
 [UnityEditor.CustomEditor(typeof(SpatialResourceAsset))] internal sealed class SpatialResourceInspector:UnityEditor.Editor {
  public override void OnInspectorGUI(){var path=UnityEditor.AssetDatabase.GetAssetPath(target);foreach(var a in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))if(a is SourceDataAsset){if(UnityEngine.GUILayout.Button("Inspect source node tree"))UnityEditor.Selection.activeObject=a;break;}DrawDefaultInspector();}
 }
}
