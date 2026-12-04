using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class SkeletonRegionChecks {
 static void Eq(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static byte[] Read(ZipArchiveEntry e){using var ms=new MemoryStream();using(var input=e.Open())input.CopyTo(ms);return ms.ToArray();}
 internal static int CheckRigidForest(string bundle){
  using var zip=ZipFile.OpenRead(bundle);var bytes=Read(zip.GetEntry("mod/om513051_skeletal.mtmod"));var d=new RigidModel(bytes);
  Eq(d.Parents.Length==2&&d.Parents.All(p=>p==255)&&d.Ids.SequenceEqual(new[]{1,2}),"Original two-root skeleton");
  Eq(d.Groups.Length==6&&d.Groups.Sum(g=>g.Count)==1731&&d.MatrixResidual<=1e-5,"Rigid forest geometry and shared decompression");
  var tree=ModelSourceTree.Build(bytes,"rigid forest fixture");Eq(tree.Nodes.Count(n=>n.kind=="rigid model")==1,"Rigid forest inspection");
  var b=new Bin(bytes);int bo=b.I(36),matrix=bo+24*d.Parents.Length;
  void Reject(byte[] mutated,string reason){bool rejected=false;try{new RigidModel(mutated);}catch(InvalidDataException){rejected=true;}Eq(rejected,reason);}
  var cycle=(byte[])bytes.Clone();cycle[bo+1]=1;cycle[bo+25]=0;Reject(cycle,"Rootless cycle must reject");
  var invalid=(byte[])bytes.Clone();invalid[bo+1]=2;Reject(invalid,"Out-of-range parent must reject");
  var mismatch=(byte[])bytes.Clone();Buffer.BlockCopy(BitConverter.GetBytes((float)(d.Local[1][12]+100)),0,mismatch,matrix+64+48,4);Reject(mismatch,"Inconsistent second root decompression must reject");
  Console.WriteLine("PASS rigid forest and three negative cases");return 0;
 }
 internal static int CheckSjaVariants(string root){
  using(var zip=ZipFile.OpenRead(Path.Combine(root,"unitymt-research-0.4.14.zip")))foreach(var fixture in new[]{(name:"st0103",regions:1,invalid:12,tail:117),(name:"st4703",regions:44,invalid:0,tail:255)}){
   var bytes=Read(zip.GetEntry("sja/"+fixture.name+".sja"));var d=new StageJoints(bytes);Eq(d.DeclaredRegionCount==fixture.regions&&d.Regions.Length==fixture.regions+1&&d.TailOffset==bytes.Length,"SJA additional record");Eq(d.Regions[fixture.regions].End-d.Regions[fixture.regions].Start==fixture.tail,"SJA additional record extent");Eq(d.Grid.Count(v=>v==fixture.regions)==fixture.invalid,"SJA additional region grid references");var tree=StageJointTree.Build(bytes,d);Eq(tree.Nodes.Count(n=>n.kind=="region")==fixture.regions+1&&d.Diagnostics.Count==0,"SJA complete source tree");
   foreach(var malformed in new[]{bytes.Take(bytes.Length-1).ToArray(),bytes.Concat(new byte[]{0}).ToArray()}){bool rejected=false;try{new StageJoints(malformed);}catch(InvalidDataException){rejected=true;}Eq(rejected,"SJA strict malformed tail rejection");var partial=new StageJoints(malformed,true);Eq(partial.Regions.Length==fixture.regions&&partial.Diagnostics.Count>0,"SJA malformed tail inspection fallback");}
   var invalidGrid=(byte[])bytes.Clone();invalidGrid[32]=128;bool gridRejected=false;try{new StageJoints(invalidGrid);}catch(InvalidDataException){gridRejected=true;}Eq(gridRejected,"SJA invalid grid rejection");
  }
  Console.WriteLine("PASS SJA additional region fixtures and malformed tails");return 0;
 }
 internal static int Run(string expectedPath,string root,bool rigidOnly=false){using var doc=JsonDocument.Parse(File.ReadAllText(expectedPath));var models=new Dictionary<string,byte[]>();var lots=new Dictionary<string,byte[]>();StageJoints joints=null;
  foreach(string file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){using var zip=ZipFile.OpenRead(file);foreach(var member in zip.Entries.Where(e=>e.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){var arc=new Arc(Read(member));foreach(var entry in arc.Entries){var bytes=arc.Read(entry);if(bytes.Length<8)continue;var b=new Bin(bytes);string path=entry.Path.Replace('/','\\'),magic=b.Text(0,4);if(magic=="MOD"&&b.U16(6)>0)models[path]=bytes;if(magic=="sja"&&path.EndsWith("st0100",StringComparison.Ordinal))joints=new StageJoints(bytes);if(Path.GetFileName(file)=="ddon-mysree-probe.zip"&&member.FullName.Contains("/lot/")&&magic=="lot")lots[path]=bytes;}}}
  using(var zip=ZipFile.OpenRead(Path.Combine(root,"unitymt-research-0.4.14.zip")))foreach(var entry in zip.Entries.Where(e=>e.Name.EndsWith(".mod",StringComparison.OrdinalIgnoreCase))){var bytes=Read(entry);if(new Bin(bytes).U16(6)>0)models[entry.FullName]=bytes;}
  if(!rigidOnly)CheckSjaVariants(root);
  Eq(joints!=null,"Lestania SJA absent");int bones=0,matrices=0,selected=0;var ids=new HashSet<string>();
  foreach(var e in doc.RootElement.GetProperty("skeletons").EnumerateArray()){string path=e.GetProperty("path").GetString();var bytes=models[path];if(rigidOnly){var rigid=new RigidModel(bytes);Eq(rigid.Groups.Length==e.GetProperty("groups").GetInt32()&&rigid.Parents.Length==e.GetProperty("bones").GetInt32(),"Rigid candidate counts");Eq(rigid.BoundsResidual<=rigid.Quantum+Math.Max(1e-5,rigid.Quantum*32767*1e-6),"Rigid candidate bounds");var invalid=(byte[])bytes.Clone();int slot=rigid.Groups[0].VertexOffset+6;invalid[slot]=255;invalid[slot+1]=255;bool rejected=false;try{new RigidModel(invalid);}catch(InvalidDataException){rejected=true;}Eq(rejected,"Rigid out-of-range slot must reject");}var tree=ModelSourceTree.Build(bytes,"inspection fixture");if(rigidOnly)Eq(tree.Nodes.Count(n=>n.kind=="rigid model")==1,"Rigid candidate inspection");int N(string name)=>e.GetProperty(name).GetInt32();var nodes=tree.Nodes;Eq(nodes.All(n=>n.kind!="diagnostic"||n.name=="Projection diagnostic"),"Skeleton diagnostic");for(int i=0;i<nodes.Count;i++){var n=nodes[i];Eq(n.parent>=-1&&n.parent<i&&n.offset>=0&&n.length>=0&&n.offset<=bytes.Length-n.length,"Node range/order: "+path);}var b=nodes.Where(n=>n.kind=="bone").OrderBy(n=>n.offset).ToArray();Eq(b.Length==N("bones"),"Bone count "+path);Eq(nodes.Count(n=>n.kind=="matrix")==N("matrix_count"),"Matrix count");Eq(nodes.Count(n=>n.kind=="mesh descriptor")==N("groups"),"Mesh descriptor count");Eq(nodes.Count(n=>n.kind=="name")==N("materials"),"Material count");Eq(b.Select(n=>n.objectId).SequenceEqual(e.GetProperty("ids").EnumerateArray().Select(n=>n.GetInt32())),"Bone IDs");int[] parents=e.GetProperty("parents").EnumerateArray().Select(n=>n.GetInt32()).ToArray();for(int i=0;i<b.Length;i++)Eq(nodes[b[i].parent].kind==(parents[i]==255?"skeleton":"bone")&&(parents[i]==255||ReferenceEquals(nodes[b[i].parent],b[parents[i]])),"Bone parents");bones+=b.Length;matrices+=N("matrix_count");}
  if(rigidOnly){Console.WriteLine($"PASS rigid model corpus: {bones} bones, {matrices} matrices");return 0;}
  foreach(var e in doc.RootElement.GetProperty("layouts").EnumerateArray()){string path=e.GetProperty("path").GetString();var bytes=lots[path];var layout=new Layout(bytes);Eq(layout.Supported==e.GetProperty("supported").GetBoolean(),"LOT support "+path);Eq(layout.DecodedPrefix.Count==e.GetProperty("prefix").GetInt32()&&layout.PrefixEnd==e.GetProperty("prefix_end").GetInt32(),"LOT prefix "+path);var tree=LayoutSourceTree.Build(bytes,layout);Eq(tree.Nodes.Count(n=>n.kind=="layout record")==PlacementSourceGraph.Build(bytes).records.Length,"LOT source graph tree");var placements=layout.Placements.Where(p=>joints.RegionAt(p.Position[0],p.Position[2])==5).ToArray();Eq(placements.Length==e.GetProperty("selected").GetInt32(),"Selected region "+path);selected+=placements.Length;foreach(var p in placements)ids.Add(p.ObjectId);}
  Eq(ids.SetEquals(doc.RootElement.GetProperty("selected_ids").EnumerateArray().Select(n=>n.GetString())),"Selected prop IDs");Console.WriteLine($"PASS skeleton/region: {bones} bones, {matrices} matrices, {selected} placements, {ids.Count} IDs");return 0;
 }
}
