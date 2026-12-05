using System;
using System.Collections.Generic;
using System.IO;

namespace UnityMT {
 // PS4 Season 2 calcShaderID research. NOT a PC MRL-to-SPKG resolver.
 // Keep the caller's runtime state explicit: material selections alone do not
 // establish the state words (some carry values or combined name hashes).
 public sealed class ShaderKeyWord {
  public uint value;
  public int stageIndex=-1,inputIndex=-1,ownerSlot,dependencySlot,effectiveSlot;
  public string kind;
 }
 public static class ShaderKeyResearch {
  const uint NameMask=0xfffff000u;
  static readonly int[] StageOrder={0,3,4,2,1,5}; // VS, HS, DS, GS, PS, CS
  public const int MaxWords=256; // original calcShaderID local word buffer
  // Exact arithmetic at PS4 file-backed VA 0x127e2c0..0x127e383:
  // uncomplemented CRC32 of big-endian words, and salted FNV-1 of little-endian words.
  public static ulong ReducePs4Words(IReadOnlyList<uint> words) {
   if(words==null)throw new ArgumentNullException(nameof(words));
   if(words.Count>MaxWords)throw new ArgumentOutOfRangeException(nameof(words));
   uint crc=0xffffffffu,fnv=0x811c9dc5u;
   unchecked {
    for(int i=0;i<words.Count;i++){
     uint w=words[i],salted=w^0x14da14dau;
     for(int j=0;j<4;j++){
      crc^=(w>>(24-8*j))&255u;
      for(int bit=0;bit<8;bit++)crc=(crc>>1)^((crc&1u)!=0?0xedb88320u:0u);
      fnv=(fnv*0x01000193u)^((salted>>(8*j))&255u);
     }
    }
   }
   return ((ulong)crc<<32)|fnv;
  }
  // Candidate traversal of PC source declarations using the recovered PS4
  // traversal rules. State is an explicit slot-indexed array including slot 0;
  // there is no inferred default or automatic MRL substitution. Preserve order,
  // repeated occurrences, input positions and original state words.
  public static bool TryTracePs4Candidate(ShaderPackageSourceGraph graph,ShaderTechniquePass pass,
   IReadOnlyList<uint> inputHandles,IReadOnlyList<uint> stateWords,uint encodeTargets,out ShaderKeyWord[] trace,out string status){
   trace=Array.Empty<ShaderKeyWord>();status="Missing or inconsistent explicit input/state";
   if(graph?.records==null||graph.records.Length==0||pass?.words==null||pass.words.Length<6||inputHandles==null||inputHandles.Count!=4||stateWords==null||stateWords.Count!=graph.records.Length+1||stateWords[0]!=0)return false;
   var list=new List<ShaderKeyWord>();var active=new HashSet<int>();int visits=0;
   ShaderPackageRecord Record(int slot){if(slot<=0||slot>graph.records.Length)throw new InvalidDataException("Invalid shader slot");var r=graph.records[slot-1];if(r==null||r.slot!=slot)throw new InvalidDataException("Invalid shader record");return r;}
   void Add(uint word,string kind,int stage,int owner,int dep,int effective,int input=-1){if(list.Count>=MaxWords)throw new InvalidDataException("Shader word budget exceeded");list.Add(new ShaderKeyWord{value=word,kind=kind,stageIndex=stage,inputIndex=input,ownerSlot=owner,dependencySlot=dep,effectiveSlot=effective});}
   void Visit(uint word,int stage,int owner,int dep){
    if(++visits>65536)throw new InvalidDataException("Shader traversal budget exceeded");
    if(word==0)return;
    int slot=(int)(word&4095);var r=Record(slot);
    if(r.typeCode!=2||r.function?.ast?.dependencySlots==null)throw new InvalidDataException("Function state target unavailable");
    if(!active.Add(slot))throw new InvalidDataException("Cyclic shader dependency");
    if(active.Count>MaxWords)throw new InvalidDataException("Shader traversal depth exceeded");
    if((word&NameMask)!=0)Add(word&NameMask,"function hash",stage,owner,dep,slot);
    var deps=r.function.ast.dependencySlots;
    int nf=0,nn=0;
    foreach(int d in deps){if(Record(d).typeCode==2)nf++;else nn++;}
    if(nf>63||nn>63)throw new InvalidDataException("Dependency partition exceeds original six-bit counts");
    foreach(int d in deps)if(Record(d).typeCode==2)Visit(stateWords[d],stage,slot,d);
    foreach(int d in deps)if(Record(d).typeCode!=2&&stateWords[d]!=0)Add(stateWords[d],"non-function state",stage,slot,d,0);
    active.Remove(slot);
   }
   try{
    for(int i=0;i<4;i++)if(inputHandles[i]!=0)Add((inputHandles[i]&NameMask)|(uint)i,"input hash",-1,0,0,0,i);
    // calcShaderID appends this word unconditionally, including zero.
    // DMC4SE Master/ROM PDBs name the matching argument encode_targets.
    Add(encodeTargets,"encode_targets",-1,0,0,0);
    foreach(int stage in StageOrder){uint root=unchecked((uint)pass.words[stage]);if(root==0)continue;var r=Record((int)(root&4095));if(unchecked((uint)r.handleWord)!=root||r.typeCode!=2)throw new InvalidDataException("Invalid original pass root handle");Visit(root,stage,0,0);}
    trace=list.ToArray();status="PS4-derived candidate; explicit runtime state and encode_targets; PC compatibility limited to audited cases";return true;
   }catch(InvalidDataException e){status=e.Message;return false;}
  }
 }
}
