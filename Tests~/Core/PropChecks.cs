using System;
using System.IO;
using System.Collections.Generic;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;
internal static class PropChecks {
 internal static int Run(string fixture,string zipPath){using var expected=JsonDocument.Parse(File.ReadAllText(fixture));using var zip=ZipFile.OpenRead(zipPath);var rows=expected.RootElement.GetProperty("archives");int count=0,staticCount=0,entries=0;foreach(var member in zip.Entries.Where(e=>e.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var st=member.Open())st.CopyTo(ms);var arc=new Arc(ms.ToArray());var resources=arc.Entries.Select(e=>(e,bytes:arc.Read(e))).ToArray();var obj=new ObjectParameters(resources.Single(r=>new Bin(r.bytes).Text(0,4)=="OMPP").bytes);var row=rows.EnumerateArray().Single(r=>r.GetProperty("id").GetString()==obj.ObjectId);Check(obj.ModelHash.ToString("x8")==row.GetProperty("hash").GetString()&&resources.Length==row.GetProperty("entries").GetInt32(),"OMPP/ARC");var cols=row.GetProperty("collisions");foreach(var slot in new[]{("h",obj.CollisionHHash),("e",obj.CollisionEHash)}){var expectedCols=cols.EnumerateArray().Where(c=>c.GetProperty("slot").GetString()==slot.Item1).ToArray();Check(expectedCols.Length==(slot.Item2==0?0:1),"Collision reference count");if(slot.Item2==0)continue;var col=expectedCols[0];var entry=resources.Single(r=>r.e.Path==col.GetProperty("path").GetString()&&r.bytes.Length>=4&&new Bin(r.bytes).U32(0)==0xff434253u);Check(Bin.NameHash(entry.e.Path.Replace('/','\\'))==slot.Item2&&slot.Item2.ToString("x8")==col.GetProperty("hash").GetString(),"Collision path hash");var collision=new Collision(entry.bytes);Check(collision.Positions.Length/3==col.GetProperty("vertices").GetInt32()&&collision.Indices.Length/3==col.GetProperty("triangles").GetInt32()&&Hash(collision.Positions)==col.GetProperty("positions").GetString()&&Hash(collision.Indices)==col.GetProperty("indices").GetString(),"Prop collision arrays");}var matches=resources.Where(r=>new Bin(r.bytes).Text(0,4)=="MOD"&&ObjectModelIdentity.Matches(obj,r.e)).ToArray();Check(matches.Length==(obj.ModelHash==0?0:1),"OMPP resolution");string status=matches.Length==0?"no-model":new Bin(matches[0].bytes).U16(6)!=0?"skeletal":"static";Check(status==row.GetProperty("status").GetString(),"OMPP status");if(matches.Length>0)Check(matches[0].e.Path==row.GetProperty("path").GetString(),"OMPP path");if(status=="static"){var model=new Model(matches[0].bytes);var mat=new MaterialData(resources.Single(r=>r.e.Path==matches[0].e.Path&&new Bin(r.bytes).Text(0,4)=="MRL").bytes);Check(model.Names.All(n=>mat.Records.Any(r=>r.Hash==Bin.NameHash(n))),"MRL material binding");var m=row.GetProperty("model");Check(model.Positions.Length/3==m.GetProperty("vertices").GetInt32()&&model.Indices.Length/3==m.GetProperty("triangles").GetInt32(),"MOD counts");Check(Hash(model.Positions)==m.GetProperty("positions_sha256").GetString()&&Hash(model.Indices)==m.GetProperty("indices_sha256").GetString(),"MOD arrays");var groups=m.GetProperty("groups");Check(groups.GetArrayLength()==model.Groups.Length,"Group count");for(int i=0;i<model.Groups.Length;i++){var g=model.Groups[i];Check(new[]{g.Stride,g.Declaration,g.SourceFirst,g.ByteOffset,g.Count,g.Material,g.Start,g.IndexCount}.SequenceEqual(groups[i].EnumerateArray().Select(x=>x.GetInt32())),"Group fields");}staticCount++;}entries+=resources.Length;count++;}Check(count==rows.GetArrayLength(),"Archive coverage");Console.WriteLine($"PASS {count} object archives, {entries} resources, {staticCount} static primary models");return 0;}
 // Original 69-object reference census already independently established by
 // check_ompp_references.py. Exercise the source-only consumer API for every
 // auxiliary slot, including opaque type identities and model-less objects.
 internal static int AuxiliarySources(string root){
  var counts=new Dictionary<int,int>();var seen=new HashSet<string>();int negatives=0;
  foreach(string file in new[]{"ddon-inn-props.zip","ddon-mysree-trees.zip"}){
   using var zip=ZipFile.OpenRead(Path.Combine(root,file));
   foreach(var member in zip.Entries.Where(e=>e.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){
    using var ms=new MemoryStream();using(var stream=member.Open())stream.CopyTo(ms);
    var arc=new Arc(ms.ToArray());
    foreach(var definition in arc.Entries.Where(e=>e.Type==0x52650ba4u)){
     var bytes=arc.Read(definition);if(!seen.Add(Convert.ToHexString(SHA256.HashData(bytes))))continue;
     var obj=new ObjectParameters(bytes);var notes=new List<string>();
     var rows=obj.ResolveAuxiliarySources(arc.Entries,notes);
     Check(notes.Count==0,"Original auxiliary references match: "+obj.ObjectId);
     var expected=obj.References.Where(x=>x.Hash!=0&&x.Offset!=12&&x.Offset!=20&&x.Offset!=60).ToArray();
     Check(rows.Length==expected.Length,"Every original nonzero auxiliary slot");
     foreach(var reference in expected){
      var row=rows.Single(x=>x.reference.Offset==reference.Offset);
      var target=arc.Entries.Single(x=>reference.Matches(x.Path,x.Type));
      Check(ReferenceEquals(row.entry,target),"Exact original ARC identity");
      if(!counts.ContainsKey(reference.Offset))counts[reference.Offset]=0;counts[reference.Offset]++;
      var absent=obj.ResolveAuxiliarySources(arc.Entries.Where(x=>x!=target),null);
      Check(!absent.Any(x=>x.reference.Offset==reference.Offset),"Missing target not inferred");
      var duplicate=obj.ResolveAuxiliarySources(arc.Entries.Concat(new[]{target}),null);
      Check(!duplicate.Any(x=>x.reference.Offset==reference.Offset),"Ambiguous target not selected");
      var wrong=new Arc.Entry{Path=target.Path,Type=target.Type^1u};
      Check(!obj.ResolveAuxiliarySources(new[]{wrong},null).Any(x=>x.reference.Offset==reference.Offset),"Wrong ARC type rejected");negatives+=3;
      var payload=arc.Read(target);
      string ext=Arc.Extension(payload,target.Type),key=ArcAssetPath.ForExtraction(target.Path,ext);
      if(ext.StartsWith(".res_",StringComparison.Ordinal)){
       Check(ArcAssetPath.TryOpaqueIdentity(key,out var stem,out var type)&&stem==target.Path&&type==target.Type,"Opaque auxiliary identity retained");
      }
     }
     var modelLess=(byte[])bytes.Clone();Array.Clear(modelLess,12,8);
     var retained=new ObjectParameters(modelLess).ResolveAuxiliarySources(arc.Entries,null);
     Check(retained.Select(x=>x.entry).SequenceEqual(rows.Select(x=>x.entry)),"Independent of primary model");
    }
   }
  }
  var expectedCounts=new[]{(28,2),(36,2),(68,14),(112,10),(128,3),(136,5),(144,5),(160,3),(337,20),(353,24)};
  Check(seen.Count==69&&counts.Count==expectedCounts.Length&&expectedCounts.All(x=>counts.TryGetValue(x.Item1,out int n)&&n==x.Item2)&&negatives==264,"Original auxiliary census");
  Console.WriteLine("PASS 69 original OMPP definitions; 88 auxiliary source references; 264 negative identity controls");return 0;
 }
 static string Hash(Array a){Check(BitConverter.IsLittleEndian,"Expected little-endian host");var bytes=new byte[Buffer.ByteLength(a)];Buffer.BlockCopy(a,0,bytes,0,bytes.Length);return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();}
 static void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
}
