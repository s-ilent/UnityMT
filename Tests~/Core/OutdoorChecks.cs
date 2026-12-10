using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;
internal static class OutdoorChecks {
 static void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
 static string Hash(Array a){Check(BitConverter.IsLittleEndian,"Expected little-endian host");var bytes=new byte[Buffer.ByteLength(a)];Buffer.BlockCopy(a,0,bytes,0,bytes.Length);return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();}
 internal static int Run(string fixture,string zipPath,string rom=null){using var expected=JsonDocument.Parse(File.ReadAllText(fixture));var root=expected.RootElement;using var zip=ZipFile.OpenRead(zipPath);var resources=new Dictionary<(string,string),byte[]>();var types=new Dictionary<(string,string),uint>();int archives=0;foreach(var member in zip.Entries.Where(e=>e.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var st=member.Open())st.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var e in arc.Entries){var b=arc.Read(e);var key=(e.Path.Replace('/','\\'),new Bin(b).Text(0,4));if(resources.TryGetValue(key,out var old))Check(old.SequenceEqual(b)&&types[key]==e.Type,"Duplicate resource identity conflict");else{resources.Add(key,b);types.Add(key,e.Type);}}archives++;}
 Check(archives==root.GetProperty("archives").GetInt32()&&resources.Count==root.GetProperty("resources").GetInt32(),"Archive inventory");
 // Test the original numeric types required by the native area resolver, not only magic.
 foreach(var spec in new[]{("models","MOD",0x58a15856u),("models","MRL",0x2749c8a8u),("trees","plt",0x3efa7724u),("grass","GRS",0x2739b57cu),("textures","TEX",0x241f5debu),("scheduler","SDL",0x4c0db839u)})
  foreach(var row in root.GetProperty(spec.Item1).EnumerateObject())Check(types[(row.Name,spec.Item2)]==spec.Item3,"Original typed area dependency: "+row.Name+" "+spec.Item2);
 foreach(var row in root.GetProperty("collisions").EnumerateObject())Check(types[resources.Single(r=>r.Key.Item1==row.Name&&new Bin(r.Value).U32(0)==0xff434253u).Key]==0x51fc779fu,"Original SBC type: "+row.Name);
 foreach(var row in root.GetProperty("models").EnumerateObject()){var x=row.Value;var model=new Model(resources[(row.Name,"MOD")]);Check(model.Positions.Length/3==x.GetProperty("vertices").GetInt32()&&model.Indices.Length/3==x.GetProperty("triangles").GetInt32(),row.Name+" counts");Check(Hash(model.Positions)==x.GetProperty("positions_sha256").GetString()&&Hash(model.Indices)==x.GetProperty("indices_sha256").GetString(),row.Name+" geometry");var mat=new MaterialData(resources[(row.Name,"MRL")]);Check(model.Names.All(n=>mat.Records.Any(r=>r.Hash==Bin.NameHash(n))),row.Name+" material hashes");}
 foreach(var row in root.GetProperty("collisions").EnumerateObject()){var x=row.Value;var c=new Collision(resources.Single(r=>r.Key.Item1==row.Name&&new Bin(r.Value).U32(0)==0xff434253u).Value);Check(c.Positions.Length/3==x.GetProperty("vertices").GetInt32()&&c.Indices.Length/3==x.GetProperty("triangles").GetInt32(),row.Name+" counts");Check(Hash(c.Positions)==x.GetProperty("positions_sha256").GetString()&&Hash(c.Indices)==x.GetProperty("indices_sha256").GetString(),row.Name+" geometry");}
 foreach(var row in root.GetProperty("trees").EnumerateObject()){var x=row.Value;var t=new PlantTree(resources[(row.Name,"plt")]);Check(t.GroupCount==x.GetProperty("groups").GetArrayLength()&&t.Points.Length==x.GetProperty("points").GetInt32(),"PLT counts");int group=0;foreach(var g in x.GetProperty("groups").EnumerateArray()){var p=t.Points.Where(v=>v.Group==group++).ToArray();Check(p.Length==g[1].GetInt32()&&p.All(v=>v.Id==g[0].GetUInt32()),"PLT group");}}
 foreach(var row in root.GetProperty("grass").EnumerateObject()){var x=row.Value;var g=new Grass(resources[(row.Name,"GRS")]);Check(g.VertexCount==x.GetProperty("vertices").GetInt32()&&g.Cells.Length==x.GetProperty("cells").GetInt32()&&g.Tail.Length==x.GetProperty("tail_bytes").GetInt32(),row.Name+" counts");}
 foreach(var row in root.GetProperty("textures").EnumerateObject()){var x=row.Value;var t=new TextureData(resources[(row.Name,"TEX")]);Check(t.Width==x[0].GetInt32()&&t.Height==x[1].GetInt32()&&t.Mips==x[2].GetInt32()&&t.Format==x[3].GetInt32(),row.Name+" texture");}
 foreach(var row in root.GetProperty("scheduler").EnumerateObject()){var x=row.Value;var d=new Scheduler(resources[(row.Name,"SDL")]);Check(d.Tracks.Length==x.GetProperty("tracks").GetInt32(),"SDL tracks");var models=d.Tracks.Where(t=>t.Name=="mpModel"&&t.Resource!=null).ToArray();var rows=x.GetProperty("models").EnumerateArray().ToArray();Check(models.Length==rows.Length,"SDL models");for(int i=0;i<models.Length;i++)Check(models[i].Resource==rows[i].GetProperty("path").GetString()&&models[i].Parent==rows[i].GetProperty("parent").GetUInt32(),"SDL model ref");var pos=d.Tracks.Where(t=>t.Name=="mPos"&&t.Floats!=null).SelectMany(t=>t.Floats);Check(pos.SequenceEqual(x.GetProperty("positions").EnumerateArray().SelectMany(t=>t.EnumerateArray().Select(v=>v.GetSingle()))),"SDL positions");}
 // Use the original SJA slots, not fixture key order, to prove that the
 // retail collision names actually form the three-pair profile.
 var joints=resources.Where(x=>x.Key.Item2=="sja"&&x.Key.Item1.StartsWith("scr\\st0100\\etc\\",StringComparison.Ordinal)).Select(x=>(path:x.Key.Item1,data:x.Value)).ToList();
 if(rom!=null){
  Check(Directory.Exists(Path.Combine(rom,"stage","st0100")),"Expected original nativePC/rom directory");
  foreach(string name in new[]{"st0100.arc","st0100_nonfreq.arc"}){
   string arc=Path.Combine(rom,"stage","st0100",name);
   if(!File.Exists(arc)||new FileInfo(arc).Length==0)continue;
   foreach(string stem in Arc.ReadIndex(arc).Where(x=>x.Type==0x5d25e20au&&x.Path.StartsWith("scr/st0100/etc/",StringComparison.Ordinal)).Select(x=>x.Path).Distinct(StringComparer.Ordinal)){
    foreach(var data in Arc.ReadExactCopies(arc,stem,0x5d25e20au,16*1024*1024))joints.Add((stem.Replace('/','\\'),data));
   }
  }
 }
 if(joints.Count==0){
  Check(rom==null,"No original st0100 SJA found in supplied ROM directory");
  Console.WriteLine("Outdoor payload checks passed; SJA collision selection not checked (supply original nativePC/rom as fourth argument).");
  return 0;
 }
 Check(joints.Select(x=>x.path).Distinct(StringComparer.Ordinal).Count()==1&&joints.All(x=>x.data.SequenceEqual(joints[0].data)),"Mysree SJA identity and copy agreement");
 var region=new StageJoints(joints[0].data).Regions[5];
 Check(region.Model.Replace('\\','/').EndsWith("/ma005_m00",StringComparison.Ordinal),"Mysree region scheduler identity");
 var expectedCollisions=root.GetProperty("collisions");
 var actualPaths=region.Collision.Where(x=>!string.IsNullOrEmpty(x)).Select(x=>x.Replace('/','\\')).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
 Check(actualPaths.SequenceEqual(expectedCollisions.EnumerateObject().Select(x=>x.Name).OrderBy(x=>x,StringComparer.Ordinal)),"Mysree actual SJA collision identity set");
 for(int mode=0;mode<3;mode++){
  var active=StageCollisionPreviewPolicy.Select(region.Collision,mode,out bool paired);
  Check(paired,"Mysree paired SJA collision profile");
  int count=0,vertices=0,triangles=0;
  for(int i=0;i<active.Length;i++)if(active[i]){
   string key=region.Collision[i].Replace('/','\\');
   Check(key.EndsWith(mode==1?"_h00":"_e00",StringComparison.Ordinal)||key.EndsWith(mode==1?"_h01":"_e01",StringComparison.Ordinal)||key.EndsWith(mode==1?"_h02":"_e02",StringComparison.Ordinal),"Selected correct collision family");
   var row=expectedCollisions.GetProperty(key);count++;vertices+=row.GetProperty("vertices").GetInt32();triangles+=row.GetProperty("triangles").GetInt32();
  }
  Check(count==(mode==0?0:3)&&vertices==(mode==0?0:mode==1?7230:22519)&&triangles==(mode==0?0:mode==1?13031:38629),"Mysree selected topology");
 }
 Console.WriteLine($"PASS outdoor: {archives} archives, {resources.Count} unique resources, models/collision/trees/grass/textures/scheduler and selected SJA collision topology");return 0;}
}
