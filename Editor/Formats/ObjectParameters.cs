using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityMT {
 internal sealed class ObjectParameters {
  // Serialized resource references, not PS4 in-memory member offsets.
  internal sealed class Reference {
   internal readonly int Offset;internal readonly string Name;internal readonly uint Hash,Type;
   internal Reference(Bin b,int offset,string name){Offset=offset;Name=name;Hash=b.U32(offset);Type=b.U32(offset+4);}
   internal bool Matches(string path,uint type)=>ResourcePathHash.Matches(Hash,Type,path,type);
  }
  internal static readonly (int offset,string name)[] ReferenceSlots={(12,"Primary model"),(20,"Object collision"),(28,"Motion list"),(36,"Motion sound table"),(60,"Effect provider"),(68,"Sound request"),(112,"Swing model"),(128,"Rigid body A"),(136,"Rigid body B"),(144,"Secondary model"),(160,"Additional resource"),(337,"H collision"),(353,"E collision")};
  internal readonly uint Id,ModelHash,CollisionHHash,CollisionEHash;
  internal readonly Reference[] References;
  internal Reference ObjectCollision=>References[1];
  internal Reference Motion=>References[2];
  internal Reference EffectProvider=>References[4];
  internal ObjectParameters(byte[] bytes){var b=new Bin(bytes);b.Magic("OMPP");Bin.Require(b.U32(4)==69&&bytes.Length==406,"Unsupported OMPP revision/size");Id=b.U32(8);ModelHash=b.U32(12);CollisionHHash=b.U32(337);CollisionEHash=b.U32(353);Bin.Require(Id>=100000&&Id<=999999,"Invalid OMPP object ID");
   References=Array.ConvertAll(ReferenceSlots,r=>new Reference(b,r.offset,r.name));
  }
  internal string ObjectId=>"om"+Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
  internal bool MatchesModel(string path)=>ModelHash!=0&&ResourcePathHash.Compute(path)==ModelHash;
  // Source acquisition must not depend on primary-model or collider projection.
  // Return the original ARC entry even for an unsupported COL revision. Only
  // the authored type/hash and matching payload magic authorize retention.
  internal Arc.Entry ResolveObjectCollision(IEnumerable<Arc.Entry> source,Func<Arc.Entry,byte[]> read,out string diagnostic){
   var reference=ObjectCollision;diagnostic=null;
   if(reference.Hash==0)return null;
   if(reference.Type!=0x199c56c0u){diagnostic="Unsupported object collision reference type "+SourceTree.Hex(reference.Type);return null;}
   var matches=source.Where(e=>reference.Matches(e.Path,e.Type)).Take(2).ToArray();
   if(matches.Length!=1){diagnostic="Object collision reference "+SourceTree.Hex(reference.Hash)+": "+(matches.Length==0?"no":"multiple")+" exact local ARC matches";return null;}
   var entry=matches[0];var bytes=read(entry);
   if(bytes.Length<4||new Bin(bytes).U32(0)!=0x004c4f43u){diagnostic="Object collision type/magic mismatch: "+entry.Path;return null;}
   return entry;
  }
  // Direct auxiliary source acquisition is independent of projection. Primary
  // MOD, object COL and EPV have their own existing acquisition policies.
  // The numeric authored type is authoritative; no type is inferred from a
  // filename or a slot's candidate name. Retain unfamiliar payloads as source.
  internal (Reference reference,Arc.Entry entry)[] ResolveAuxiliarySources(IEnumerable<Arc.Entry> source,List<string> notes){
   var entries=source.ToArray();
   var result=new List<(Reference reference,Arc.Entry entry)>();
   foreach(var reference in References){
    if(reference.Hash==0||reference.Offset==12||reference.Offset==20||reference.Offset==60)continue;
    var matches=entries.Where(e=>reference.Matches(e.Path,e.Type)).Take(2).ToArray();
    if(matches.Length!=1){
     notes?.Add(reference.Name+" at "+reference.Offset+" ("+SourceTree.Hex(reference.Hash)+"/"+SourceTree.Hex(reference.Type)+"): "+(matches.Length==0?"no":"multiple")+" exact local ARC matches");
     continue;
    }
    result.Add((reference,matches[0]));
   }
   return result.ToArray();
  }
  internal static void Inspect(SourceTree t,ObjectParameters o){int p=12;foreach(var r in o.References){if(r.Offset>p)t.Add(0,"Unresolved object parameters","opaque",p,r.Offset-p,"Opaque");int n=t.Add(0,r.Name,"resource hash pair",r.Offset,8,"Partial",SourceTree.Hex(r.Hash)+" / "+SourceTree.Hex(r.Type));int h=t.Add(n,"Path hash","word",r.Offset,4,"Decoded",SourceTree.Hex(r.Hash));t.Nodes[h].integer=r.Hash;int k=t.Add(n,"ARC resource type","word",r.Offset+4,4,"Decoded",SourceTree.Hex(r.Type));t.Nodes[k].integer=r.Type;p=r.Offset+8;}if(p<t.Bytes.Length)t.Add(0,"Unresolved payload","opaque",p,t.Bytes.Length-p,"Opaque");}
 }
}
