using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
using UnityMT;
static class SceneChecks {
 internal static int Check(string archive,string path,byte[] bytes,JsonElement rows){int count=0;foreach(var r in rows.EnumerateArray()){if(r.GetProperty("archive").GetString()!=archive||r.GetProperty("path").GetString()!=path)continue;
  switch(r.GetProperty("kind").GetString()){
   case "sbc":var c=new Collision(bytes);Eq(c.Positions.Length/3==r.GetProperty("vertices").GetInt32()&&c.Indices.Length/3==r.GetProperty("triangles").GetInt32()&&c.Parts.Length==r.GetProperty("parts").GetInt32(),"SBC counts");Hash(c.Positions,r,"positions");Hash(c.Indices,r,"indices");Hash(c.Materials,r,"materials");Hash(c.Attributes,r,"attributes");break;
   case "sti":var s=new StageInfo(bytes);Eq(s.Model==S(r,"model")&&s.Filter==S(r,"filter")&&s.Navigation==S(r,"navigation")&&s.Light==S(r,"light")&&s.Collisions.SequenceEqual(r.GetProperty("collisions").EnumerateArray().Select(x=>x.GetString())),"STI references");break;
   case "sdl":var d=new Scheduler(bytes);var ts=r.GetProperty("tracks");Eq(d.Tracks.Length==ts.GetArrayLength(),"SDL track count");foreach(var t in d.Tracks){var e=ts[t.Index];Eq(t.Index==e.GetProperty("index").GetInt32()&&t.Name==S(e,"name")&&t.Kind==e.GetProperty("kind").GetInt32()&&t.Parent==e.GetProperty("parent_or_object_count").GetUInt32()&&t.Count==e.GetProperty("key_count").GetInt32()&&t.KeyOffset==e.GetProperty("key_offset").GetInt32()&&t.ValueOffset==e.GetProperty("value_offset").GetInt32(),"SDL metadata");bool has=e.TryGetProperty("value",out var v);Eq(t.Decoded==has,"SDL decoded flag");if(!has)continue;if(t.Resource!=null){Eq(t.Resource==S(v,"path")&&t.ResourceType==Convert.ToUInt32(S(v,"type_hash").Substring(2),16),"SDL resource");}else if(t.Floats!=null){if(v.ValueKind==JsonValueKind.Array)Eq(t.Floats.SequenceEqual(v.EnumerateArray().Select(x=>x.GetSingle())),"SDL vector");else Eq(t.Floats.Length==1&&t.Floats[0]==v.GetSingle(),"SDL float");}else Eq(t.UInt==v.GetUInt32(),"SDL scalar");}
    foreach(var obj in d.Tracks.Where(t=>t.Kind==2)){var draw=d.Property(obj,"mDrawMode");if(draw==null||d.Property(obj,"mpModel")==null)continue;var oldName=obj.Name;var oldMode=draw.UInt;try{draw.UInt=7;obj.Name="ScrBaseModel";Eq(d.PreviewModelActive(obj,false),"Mode 7 base model active");obj.Name="SpecialModel";Eq(!d.PreviewModelActive(obj,false)&&d.PreviewModelActive(obj,true),"Mode 7 special model opt-in");draw.UInt=8207;Eq(d.PreviewModelActive(obj,false),"Ordinary draw mode active");}finally{obj.Name=oldName;draw.UInt=oldMode;}}break;
   case "lot":var lot=new Layout(bytes);Eq(lot.Supported==r.GetProperty("supported").GetBoolean()&&lot.DeclaredCount==r.GetProperty("count").GetInt32(),"LOT header");var placements=r.GetProperty("placements");Eq(lot.Placements.Length==placements.GetArrayLength(),"LOT count");for(int i=0;i<lot.Placements.Length;i++){var p=lot.Placements[i];var q=placements[i];Eq(p.Index==q.GetProperty("index").GetInt32()&&p.Type==q.GetProperty("type").GetInt32()&&p.ObjectId==S(q,"id")&&p.Position.SequenceEqual(q.GetProperty("position").EnumerateArray().Select(x=>x.GetSingle()))&&p.Rotation.SequenceEqual(q.GetProperty("rotation").EnumerateArray().Select(x=>x.GetSingle()))&&p.Scale.SequenceEqual(q.GetProperty("scale").EnumerateArray().Select(x=>x.GetSingle())),"LOT transform");}break;
   case "distant":var model=new Model(bytes);Eq(model.Positions.Length/3==r.GetProperty("vertices").GetInt32()&&model.Indices.Length/3==r.GetProperty("triangles").GetInt32()&&model.Groups.Length==r.GetProperty("groups").GetArrayLength(),"Distant model counts");Hash(model.Positions,r,"positions_sha256");Hash(model.Indices,r,"indices_sha256");break;
   default:throw new InvalidDataException("Unknown fixture kind");
  }count++;Console.WriteLine("PASS scene "+path);
 }return count;}
 static string S(JsonElement r,string k)=>r.GetProperty(k).GetString();
 static void Hash(Array a,JsonElement r,string k){var b=new byte[Buffer.ByteLength(a)];Buffer.BlockCopy(a,0,b,0,b.Length);Eq(BitConverter.IsLittleEndian&&Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant()==S(r,k),"SBC "+k);}
 static void Eq(bool b,string m){if(!b)throw new InvalidDataException(m);}
}
