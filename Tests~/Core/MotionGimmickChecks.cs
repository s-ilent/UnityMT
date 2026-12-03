using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using UnityMT;
static class MotionGimmickChecks {
 static void Eq(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 internal static int Run(string expectedPath,string root){using var expected=JsonDocument.Parse(File.ReadAllText(expectedPath));var all=new Dictionary<(string,string),byte[]>();foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){using var zip=ZipFile.OpenRead(file);foreach(var entry in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var s=entry.Open())s.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var resource in arc.Entries){var bytes=arc.Read(resource);if(bytes.Length>=4)all[(resource.Path.Replace('/','\\'),new Bin(bytes).Text(0,4))]=bytes;}}}
 int count=0;foreach(var e in expected.RootElement.EnumerateArray()){string path=e.GetProperty("path").GetString(),kind=e.GetProperty("kind").GetString();var bytes=all[(path,kind=="GPL"?"gpl":"LMT")];var tree=OtherResources.Build(bytes);for(int i=0;i<tree.Nodes.Count;i++){var n=tree.Nodes[i];Eq(n.parent>=-1&&n.parent<i&&n.offset>=0&&n.length>=0&&n.offset<=bytes.Length-n.length,"Node bounds "+path);}int N(string p)=>e.GetProperty(p).GetInt32();if(kind=="LMT"){Eq(tree.Nodes.Count(n=>n.kind=="motion slot")==N("slots"),"Motion slots");Eq(tree.Nodes.Count(n=>n.kind=="motion track")==N("tracks"),"Motion tracks");var keys=tree.Nodes.Where(n=>n.name=="Encoded keys");Eq(keys.Count()==N("keyed")&&keys.Sum(n=>n.length)==N("keybytes"),"Encoded key spans");}else{Eq(tree.Nodes.Count(n=>n.kind=="index / flag word")==N("slots"),"GPL slots");Eq(tree.Nodes.Single(n=>n.name=="Flagged slot count").integer==N("flagged"),"GPL flags");}count++;}
 // Basic typed-edge and candidate distinction, even without Unity or filesystem resolution.
 Eq(ResourceReferences.Typed("rTexture").SequenceEqual(new[]{".tex"}),"Typed texture extension");Eq(ResourceReferences.Typed("unknown").Length==0,"Unknown type preserved");var candidate=ResourceReferences.Read("obj/example.mtmod",Array.Empty<byte>()).Single();Eq(candidate.Candidate&&candidate.Path=="obj/example"&&candidate.Extensions.Single()==".mrl","Model material candidate");Console.WriteLine("PASS motion/gimmick source trees: "+count+" fixtures; reference registry smoke checks");return 0;}
}
