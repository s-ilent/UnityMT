using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using UnityMT;
static class OtherChecks {
 static void Eq(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
 internal static int Run(string expectedPath,string root){using var expected=JsonDocument.Parse(File.ReadAllText(expectedPath));var e=expected.RootElement;var all=new Dictionary<(string,string),byte[]>();foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){using var zip=ZipFile.OpenRead(file);foreach(var entry in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var s=entry.Open())s.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var resource in arc.Entries){var bytes=arc.Read(resource);if(bytes.Length>=4)all[(resource.Path,new Bin(bytes).Text(0,4))]=bytes;}}}
 var counts=new Dictionary<string,int>();var totals=new Dictionary<string,int>();void Add(string key,int n){totals.TryGetValue(key,out int old);totals[key]=old+n;}
 foreach(var row in all){var k=row.Key.Item2;var bytes=row.Value;if(k!="NAV"&&k!="gpl"&&OtherResources.Extension(k)==null)continue;counts.TryGetValue(k,out int n);counts[k]=n+1;var tree=OtherResources.Build(bytes);for(int i=0;i<tree.Nodes.Count;i++){var node=tree.Nodes[i];Eq(node.offset>=0&&node.length>=0&&node.offset<=bytes.Length-node.length,"Invalid source range "+row.Key);Eq(node.parent>=-1&&node.parent<i,"Invalid source parent "+row.Key);}
 Add("ean_entries",tree.Nodes.Count(x=>x.kind=="animation entry"));Add("ean_records",tree.Nodes.Count(x=>x.kind=="animation record"));Add("nav_vertices",tree.Nodes.Count(x=>x.kind=="vertex"));Add("nav_triangles",tree.Nodes.Count(x=>x.kind=="triangle"));Add("nav_links",tree.Nodes.Count(x=>x.kind=="adjacency"));Add("path_candidates",tree.Nodes.Count(x=>x.kind=="path candidate"));}
 foreach(var row in e.GetProperty("counts").EnumerateObject())Eq(counts.TryGetValue(row.Name,out int n)&&n==row.Value.GetInt32(),row.Name+" resource count");foreach(var row in totals)Eq(e.GetProperty(row.Key).GetInt32()==row.Value,row.Key+" total");Console.WriteLine("PASS non-audio source structure: "+counts.Values.Sum()+" resources");return 0;
 }
}
