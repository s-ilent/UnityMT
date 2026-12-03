using System;
namespace UnityMT {
 internal sealed class ObjectParameters {
  internal readonly uint Id,ModelHash,CollisionHHash,CollisionEHash;
  internal ObjectParameters(byte[] bytes){var b=new Bin(bytes);b.Magic("OMPP");Bin.Require(b.U32(4)==69&&bytes.Length==406,"Unsupported OMPP revision/size");Id=b.U32(8);ModelHash=b.U32(12);CollisionHHash=b.U32(337);CollisionEHash=b.U32(353);Bin.Require(Id>=100000&&Id<=999999,"Invalid OMPP object ID");}
  internal string ObjectId=>"om"+Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
  internal bool MatchesModel(string path)=>ModelHash!=0&&Bin.NameHash(path.Replace('/','\\'))==ModelHash;
 }
}
