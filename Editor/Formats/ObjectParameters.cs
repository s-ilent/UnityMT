using System;
namespace UnityMT {
 internal sealed class ObjectParameters {
  // Serialized resource references, not PS4 in-memory member offsets.
  internal sealed class Reference {
   internal readonly int Offset;internal readonly string Name;internal readonly uint Hash,Type;
   internal Reference(Bin b,int offset,string name){Offset=offset;Name=name;Hash=b.U32(offset);Type=b.U32(offset+4);}
   internal bool Matches(string path,uint type)=>Hash!=0&&Type==type&&Bin.NameHash(path.Replace('/','\\'))==Hash;
  }
  internal readonly uint Id,ModelHash,CollisionHHash,CollisionEHash;
  internal readonly Reference[] References;
  internal Reference Motion=>References[2];
  internal Reference EffectProvider=>References[4];
  internal ObjectParameters(byte[] bytes){var b=new Bin(bytes);b.Magic("OMPP");Bin.Require(b.U32(4)==69&&bytes.Length==406,"Unsupported OMPP revision/size");Id=b.U32(8);ModelHash=b.U32(12);CollisionHHash=b.U32(337);CollisionEHash=b.U32(353);Bin.Require(Id>=100000&&Id<=999999,"Invalid OMPP object ID");
   References=new[]{new Reference(b,12,"Primary model"),new Reference(b,20,"Object collision"),new Reference(b,28,"Motion list"),new Reference(b,36,"Motion sound table"),new Reference(b,60,"Effect provider"),new Reference(b,68,"Sound request"),new Reference(b,112,"Swing model"),new Reference(b,128,"Rigid body A"),new Reference(b,136,"Rigid body B"),new Reference(b,144,"Secondary model"),new Reference(b,160,"Additional resource"),new Reference(b,337,"H collision"),new Reference(b,353,"E collision")};
  }
  internal string ObjectId=>"om"+Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
  internal bool MatchesModel(string path)=>ModelHash!=0&&Bin.NameHash(path.Replace('/','\\'))==ModelHash;
  internal static void Inspect(SourceTree t,ObjectParameters o){int p=12;foreach(var r in o.References){if(r.Offset>p)t.Add(0,"Unresolved object parameters","opaque",p,r.Offset-p,"Opaque");int n=t.Add(0,r.Name,"resource hash pair",r.Offset,8,"Partial",SourceTree.Hex(r.Hash)+" / "+SourceTree.Hex(r.Type));int h=t.Add(n,"Path hash","word",r.Offset,4,"Decoded",SourceTree.Hex(r.Hash));t.Nodes[h].integer=r.Hash;int k=t.Add(n,"ARC resource type","word",r.Offset+4,4,"Decoded",SourceTree.Hex(r.Type));t.Nodes[k].integer=r.Type;p=r.Offset+8;}if(p<t.Bytes.Length)t.Add(0,"Unresolved payload","opaque",p,t.Bytes.Length-p,"Opaque");}
 }
}
