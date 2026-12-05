using System;
using System.Collections.Generic;
using System.IO;
namespace UnityMT {
 // PC SPK v36: offset base +36, not the PS4 pointer-width layout.
 [Serializable] public sealed class CompiledShaderVariant {
  public int offset,parameterWordIndex,parameterCandidateCount,vertexProgramIndex,pixelProgramIndex,inputIndex,resourceIndex,resourceCount;
  public int[] words;
  public PcShaderStageBindings vertexBindings,pixelBindings;
 }
 [Serializable] public sealed class CompiledShaderInput {
  public int offset;public int[] words;
  public int[] layoutSlots=new int[4];public string[] layoutNames=new string[4];
 }
 [Serializable] public sealed class CompiledShaderKey {
  public int offset,keyLow,keyHigh,nextIndex,variantIndex;
 }
 [Serializable] public sealed class CompiledShaderMetadata {
  public bool complete;public string status,bindingStatus,mfxSha256;
  public int variantOffset,parameterOffset,resourceOffset,inputOffset,vertexOffset,pixelOffset,keyOffset;
  public int[] directoryWords,buckets,parameterWords,resourceSlots,vertexWords,pixelWords;
  public string[] resourceNames;
  public string pcBindingProfileStatus;
  public CompiledShaderVariant[] variants;public CompiledShaderInput[] inputs;public CompiledShaderKey[] keys;
  static int[] Words(Bin b,int p,int n){var w=new int[n];for(int i=0;i<n;i++)w[i]=unchecked((int)b.U32(p+4*i));return w;}
  static int Offset(Bin b,int p)=>checked(36+b.I(p));
  internal static CompiledShaderMetadata Read(Bin b,CompiledShaderPackage g){var m=new CompiledShaderMetadata();try{
   int nv=b.U16(10),ni=b.U16(18),nk=b.I(20),nr=b.I(24);Bin.Require(b.U16(16)==0&&nv>0&&ni>0&&nk>0&&nr>0,"SPK PC metadata counts");
   m.variantOffset=0x4040;m.parameterOffset=Offset(b,36);m.resourceOffset=Offset(b,40);m.inputOffset=Offset(b,44);m.vertexOffset=Offset(b,48);m.pixelOffset=Offset(b,52);m.keyOffset=Offset(b,56);
   Bin.Require(m.parameterOffset==m.variantOffset+36L*nv&&m.resourceOffset>=m.parameterOffset&&(m.resourceOffset-m.parameterOffset)%4==0&&m.inputOffset==m.resourceOffset+4L*nr&&m.vertexOffset==m.inputOffset+24L*ni&&m.pixelOffset==m.vertexOffset+12L*g.vertexCount&&m.keyOffset==m.pixelOffset+12L*g.pixelCount&&Offset(b,60)==m.keyOffset&&g.codeOffset==m.keyOffset+16L*nk,"SPK PC metadata section boundaries");
   b.Range(0,g.codeOffset);m.directoryWords=Words(b,36,7);m.buckets=Words(b,64,4096);m.parameterWords=Words(b,m.parameterOffset,(m.resourceOffset-m.parameterOffset)/4);m.resourceSlots=Words(b,m.resourceOffset,nr);m.resourceNames=new string[nr];
   foreach(int slot in m.resourceSlots)Bin.Require(slot>0&&slot<=4095,"SPK resource slot range");
   m.vertexWords=Words(b,m.vertexOffset,3*g.vertexCount);m.pixelWords=Words(b,m.pixelOffset,3*g.pixelCount);
   for(int i=0;i<g.programs.Length;i++){var words=i<g.vertexCount?m.vertexWords:m.pixelWords;int j=i<g.vertexCount?i:i-g.vertexCount;Bin.Require(words[j*3+1]==0&&words[j*3+2]==g.programs[i].offset-g.codeOffset,"SPK program directory mismatch");}
   m.inputs=new CompiledShaderInput[ni];for(int i=0;i<ni;i++){int p=m.inputOffset+24*i;var w=Words(b,p,6);for(int j=0;j<4;j++)Bin.Require((w[j]&4095)==0,"SPK input hash packing");m.inputs[i]=new CompiledShaderInput{offset=p,words=w};}
   var starts=new SortedSet<int>();m.variants=new CompiledShaderVariant[nv];for(int i=0;i<nv;i++){int p=m.variantOffset+36*i;var w=Words(b,p,9);Bin.Require(w[1]>=0&&w[1]<m.parameterWords.Length&&w[4]>=0&&w[4]<g.vertexCount&&w[5]>=0&&w[5]<g.pixelCount&&w[6]>=0&&w[6]<ni&&w[7]>=0&&w[8]>0&&w[7]+(long)w[8]<=nr,"SPK variant index bounds");starts.Add(w[1]);m.variants[i]=new CompiledShaderVariant{offset=p,words=w,parameterWordIndex=w[1],vertexProgramIndex=w[4],pixelProgramIndex=g.vertexCount+w[5],inputIndex=w[6],resourceIndex=w[7],resourceCount=w[8]};}
   // Bound a candidate window by the next distinct referenced start; not a proven parameter count.
   var ends=new Dictionary<int,int>();int last=-1;foreach(int start in starts){if(last>=0)ends[last]=start;last=start;}ends[last]=m.parameterWords.Length;foreach(var v in m.variants)v.parameterCandidateCount=ends[v.parameterWordIndex]-v.parameterWordIndex;
   m.keys=new CompiledShaderKey[nk];for(int i=0;i<nk;i++){int p=m.keyOffset+16*i;var w=Words(b,p,4);Bin.Require(w[2]>=0&&w[2]<nk&&w[3]>=0&&w[3]<nv,"SPK key link or variant bounds");m.keys[i]=new CompiledShaderKey{offset=p,keyLow=w[0],keyHigh=w[1],nextIndex=w[2],variantIndex=w[3]};}
   Bin.Require(m.buckets[0]==0&&m.keys[0].keyLow==0&&m.keys[0].keyHigh==0,"SPK zero-key sentinel");var seen=new bool[nk];seen[0]=true;var uniqueKeys=new HashSet<ulong>();
   for(int k=0;k<4096;k++){int i=k==0?m.keys[0].nextIndex:m.buckets[k];while(i!=0){Bin.Require(i>0&&i<nk&&!seen[i]&&(m.keys[i].keyLow&4095)==k,"SPK invalid hash chain");var key=m.keys[i];Bin.Require(uniqueKeys.Add((ulong)unchecked((uint)key.keyHigh)<<32|unchecked((uint)key.keyLow)),"SPK duplicate key");seen[i]=true;i=key.nextIndex;}}
   foreach(bool hit in seen)Bin.Require(hit,"SPK unreachable key record");m.complete=true;m.status="PC variant directories, input combinations, resource slots and key chains framed";m.FramePcBindings(g);
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException){return new CompiledShaderMetadata{status=e.Message};}return m;}
  void FramePcBindings(CompiledShaderPackage g){
   // Limit to the corroborated original PC package identity, never apply the
   // PS4 parameter bitfields to these words. Each stage fails independently.
   if(g.packageIdentity!=0x4363cdf4){pcBindingProfileStatus="PC binding profile not established for this package identity";return;}
   long declared=0;foreach(var v in variants)declared+=(v.words[2]&255)+(v.words[3]&255);
   if(declared>1000000){pcBindingProfileStatus="PC stage binding budget exceeded; original words retained";return;}
   int framed=0;foreach(var v in variants){
    v.vertexBindings=PcShaderStageBindings.Counts(v.words[2],v.parameterWordIndex,v.vertexProgramIndex);
    v.pixelBindings=PcShaderStageBindings.Counts(v.words[3],v.parameterWordIndex+v.vertexBindings.total,v.pixelProgramIndex);
    v.vertexBindings.Frame(this,v,g.programs[v.vertexProgramIndex]);
    if(v.vertexBindings.CountsCorroborable)v.pixelBindings.Frame(this,v,g.programs[v.pixelProgramIndex]);else v.pixelBindings.status="VS count layout unresolved; PS start not promoted";
    if(v.vertexBindings.framed)framed++;if(v.pixelBindings.framed)framed++;
   }
   pcBindingProfileStatus=framed+" / "+(2*variants.Length)+" CTAB-corroborated PC stage slices";
  }
  // Resolves an already-known original 64-bit key; does not synthesize runtime keys.
  public bool TryResolveKey(ulong key,out int variantIndex){variantIndex=-1;if(!complete||key==0||keys==null||buckets==null||buckets.Length!=4096||keys.Length==0)return false;int bucket=(int)(key&4095);int index=bucket==0?keys[0].nextIndex:buckets[bucket];for(int step=0;index>0&&index<keys.Length&&step<keys.Length;step++){var k=keys[index];if(k==null||(k.keyLow&4095)!=bucket)return false;ulong packed=((ulong)unchecked((uint)k.keyHigh)<<32)|unchecked((uint)k.keyLow);if(packed==key){if(k.variantIndex<0||k.variantIndex>=variants.Length)return false;variantIndex=k.variantIndex;return true;}index=k.nextIndex;}return false;}
  internal void Bind(ShaderPackageSourceGraph mfx,int identity,string sha){if(!complete)return;bindingStatus="MFX package identity mismatch or incomplete graph";mfxSha256=null;foreach(var v in variants){v.vertexBindings?.Bind(null);v.pixelBindings?.Bind(null);}Array.Clear(resourceNames,0,resourceNames.Length);foreach(var input in inputs){Array.Clear(input.layoutSlots,0,4);Array.Clear(input.layoutNames,0,4);}if(mfx==null||mfx.headerWords==null||mfx.headerWords.Length<3||mfx.headerWords[2]!=identity||mfx.records.Length==0)return;
   var hash=new Dictionary<int,ShaderPackageRecord>();var ambiguous=new HashSet<int>();foreach(var r in mfx.records)if(r.typeCode==137){int h=r.handleWord&unchecked((int)0xfffff000);if(hash.ContainsKey(h))ambiguous.Add(h);else hash.Add(h,r);}
   int resolved=0,total=0;for(int i=0;i<resourceSlots.Length;i++){int s=resourceSlots[i];total++;if(s<=mfx.records.Length){var r=mfx.records[s-1];if(r.slot==s&&(r.typeCode==0||r.typeCode==1||r.typeCode==3||r.typeCode==10)){resourceNames[i]=r.name;resolved++;}}}
   foreach(var input in inputs)for(int j=0;j<4;j++){int h=input.words[j];if(h==0)continue;total++;if(!ambiguous.Contains(h)&&hash.TryGetValue(h,out var r)){input.layoutSlots[j]=r.slot;input.layoutNames[j]=r.name;resolved++;}}
   foreach(var v in variants){v.vertexBindings?.Bind(mfx);v.pixelBindings?.Bind(mfx);}
   mfxSha256=sha;bindingStatus=resolved+" / "+total+" resource-slot and unique input-hash references resolved; identity matched";
  }
  internal void AddTree(SourceTree t,int parent,int[] programNodes){int root=t.Add(parent,"PC variant metadata","SPK metadata",36,keyOffset+16*keys.Length-36,"Framed",status+"; "+bindingStatus);
   t.Add(root,"Relative table directory","SPK directory",36,28);t.Add(root,"4096 key buckets","SPK buckets",64,16384,"Framed","Bucket zero starts at the zero-key sentinel; chains retain original indices");
   t.Add(root,"Packed parameter words","SPK parameter table",parameterOffset,4*parameterWords.Length,"Partial","Original words; PC stage interpretations are variant-specific");
   int resources=t.Add(root,"Resource slot table","SPK resource table",resourceOffset,4*resourceSlots.Length,"Framed",bindingStatus);
   for(int i=0;i<resourceSlots.Length;i++){int n=t.Add(resources,resourceNames[i]??("Slot "+resourceSlots[i]),"SPK resource slot",resourceOffset+4*i,4,"Decoded");t.Nodes[n].integer=resourceSlots[i];}
   int inputRoot=t.Add(root,"Input combinations","SPK input table",inputOffset,24*inputs.Length);var inodes=new int[inputs.Length];for(int i=0;i<inputs.Length;i++){var s=inputs[i];inodes[i]=t.Add(inputRoot,"Input "+i,"SPK input",s.offset,24,"Partial",string.Join(", ",s.layoutNames));}
   int vn=t.Add(root,"Vertex program directory","SPK program directory",vertexOffset,12*(vertexWords.Length/3));int pn=t.Add(root,"Pixel program directory","SPK program directory",pixelOffset,12*(pixelWords.Length/3));
   for(int i=0;i<programNodes.Length;i++){bool vs=i<vertexWords.Length/3;int j=vs?i:i-vertexWords.Length/3;int n=t.Add(vs?vn:pn,"Program "+i,"SPK program reference",(vs?vertexOffset:pixelOffset)+12*j,12,"Framed");t.Nodes[n].targetNode=programNodes[i]+1;}
   int vr=t.Add(root,"Shader variants","SPK variant table",variantOffset,36*variants.Length);var nodes=new int[variants.Length];for(int i=0;i<variants.Length;i++){var v=variants[i];int n=nodes[i]=t.Add(vr,"Variant "+i,"SPK variant",v.offset,36,"Partial","Original packed fields; program and resource indices verified");int a=t.Add(n,"Vertex program","SPK program reference",v.offset+16,4);t.Nodes[a].targetNode=programNodes[v.vertexProgramIndex]+1;a=t.Add(n,"Pixel program","SPK program reference",v.offset+20,4);t.Nodes[a].targetNode=programNodes[v.pixelProgramIndex]+1;a=t.Add(n,"Input combination","SPK input reference",v.offset+24,4);t.Nodes[a].targetNode=inodes[v.inputIndex]+1;t.Add(n,"Candidate parameter window","SPK parameter view",parameterOffset+4*v.parameterWordIndex,4*v.parameterCandidateCount,"Partial","Next distinct start bound, not declared count");t.Add(n,"Resource list","SPK resource view",resourceOffset+4*v.resourceIndex,4*v.resourceCount,"Framed");t.Nodes[n].objectId=i;foreach(var stage in new[]{v.vertexBindings,v.pixelBindings})if(stage!=null&&stage.framed){int k=t.Add(n,stage==v.vertexBindings?"Vertex bindings":"Pixel bindings","SPK stage bindings",parameterOffset+4*stage.wordIndex,4*stage.total,"Framed",stage.status);t.Nodes[k].objectId=i;t.Nodes[k].typeCode=stage==v.vertexBindings?0:1;}}
   int kr=t.Add(root,"Shader key records","SPK key table",keyOffset,16*keys.Length);for(int i=0;i<keys.Length;i++){var k=keys[i];int n=t.Add(kr,i==0?"Zero-key sentinel":SourceTree.Hex(unchecked((uint)k.keyHigh))+":"+SourceTree.Hex(unchecked((uint)k.keyLow)),"SPK key",k.offset,16,"Framed","Next "+k.nextIndex+"; variant "+k.variantIndex);if(i!=0)t.Nodes[n].targetNode=nodes[k.variantIndex]+1;}
  }
 }
}
