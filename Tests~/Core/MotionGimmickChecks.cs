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
 int count=0;foreach(var e in expected.RootElement.EnumerateArray()){string path=e.GetProperty("path").GetString(),kind=e.GetProperty("kind").GetString();var bytes=all[(path,kind=="GPL"?"gpl":"LMT")];var tree=OtherResources.Build(bytes);for(int i=0;i<tree.Nodes.Count;i++){var n=tree.Nodes[i];Eq(n.parent>=-1&&n.parent<i&&n.offset>=0&&n.length>=0&&n.offset<=bytes.Length-n.length,"Node bounds "+path);}int N(string p)=>e.GetProperty(p).GetInt32();if(kind=="LMT"){Eq(tree.Nodes.Count(n=>n.kind=="motion slot")==N("slots"),"Motion slots");Eq(tree.Nodes.Count(n=>n.kind=="motion track")==N("tracks"),"Motion tracks");var keys=tree.Nodes.Where(n=>n.name=="Encoded keys");Eq(keys.Count()==N("keyed")&&keys.Sum(n=>n.length)==N("keybytes"),"Encoded key spans");
 var opts=new JsonSerializerOptions{IncludeFields=true};var source=tree.Nodes.ToArray();var graph=MotionSourceGraph.Build(source);
 var restored=JsonSerializer.Deserialize<MotionSourceGraph>(JsonSerializer.Serialize(graph,opts),opts);
 var restoredNodes=JsonSerializer.Deserialize<SourceNode[]>(JsonSerializer.Serialize(source,opts),opts);
 var raw=new Bin(bytes);Eq(restored.slots.Length==N("slots")&&restored.slots.Sum(m=>m.tracks.Length)==N("tracks"),"Typed graph slot and track coverage");
 Eq(restored.slots.Sum(m=>m.tracks.Sum(t=>t.payloadLength))==N("keybytes"),"Typed graph payload bytes");
 foreach(var slot in restored.slots){Eq(restoredNodes[slot.node-1].kind=="motion slot"&&slot.index>=0&&slot.index<restored.slots.Length,"Source slot identity");if(slot.descriptorNode==0){Eq(slot.tracks.Length==0,"Empty slot");continue;}
 Eq(slot.descriptorWords.Length==15,"Typed descriptor words");
 for(int w=0;w<15;w++)Eq(unchecked((uint)slot.descriptorWords[w])==raw.U32(slot.descriptorOffset+4*w),"Motion descriptor original word");
 foreach(var track in slot.tracks){int q=restoredNodes[track.node-1].offset;Eq(track.encoding==raw.B(q)&&track.channel==raw.B(q+1)&&track.flags==raw.B(q+2)&&track.targetId==raw.B(q+3),"Original track header");Eq(track.descriptorWords.Length==9,"Typed track descriptor words");
 for(int w=0;w<9;w++)Eq(unchecked((uint)track.descriptorWords[w])==raw.U32(q+4*w),"Track descriptor original word");
 Eq(track.payloadLength==raw.I(q+8)&&track.payloadOffset==raw.I(q+12)&&track.auxOffset==raw.I(q+32),"Original track offsets");
 if(track.payloadLength>0){var payload=restoredNodes[track.payloadNode-1];Eq(payload.offset==track.payloadOffset&&payload.length==track.payloadLength,"Opaque payload retained");foreach(var key in track.keys){var keyNode=restoredNodes[key.node-1];Eq(keyNode.offset>=payload.offset&&keyNode.offset+keyNode.length<=payload.offset+payload.length&&key.frame==keyNode.integer&&key.offset==keyNode.offset&&key.length==keyNode.length,"Key source provenance");if(key.valueNode!=0)Eq(restoredNodes[key.valueNode-1].floats!=null,"Decoded value link");}}
 }}
 // Unknown encoding still imports its descriptor and original payload, with no fabricated keys.
 var first=restored.slots.SelectMany(m=>m.tracks).FirstOrDefault(t=>t.payloadLength>0);if(first!=null){var mutated=(byte[])bytes.Clone();int q=restoredNodes[first.node-1].offset;mutated[q]=254;var unknownTree=OtherResources.Build(mutated);var unknown=MotionSourceGraph.Build(unknownTree.Nodes.ToArray()).slots.SelectMany(m=>m.tracks).Single(t=>unknownTree.Nodes[t.node-1].offset==q);Eq(unknown.encoding==254&&unknown.payloadLength==first.payloadLength&&unknown.payloadNode>0&&unknown.keys.Length==0,"Unknown encoding retained");}
 }else{Eq(tree.Nodes.Count(n=>n.kind=="index / flag word")==N("slots"),"GPL slots");Eq(tree.Nodes.Single(n=>n.name=="Flagged slot count").integer==N("flagged"),"GPL flags");var b=new Bin(bytes);bool simple=bytes.Length>=2100&&Enumerable.Range(1,8).All(i=>b.U32(2064+4*i)==0);if(simple){Eq(tree.Nodes.Count(n=>n.kind=="gpl group")==N("flagged"),"GPL framed groups");Eq(tree.Nodes.Count(n=>n.kind=="gpl child")==b.I(2064),"GPL children");Eq(tree.Nodes.Single(n=>n.name=="Gimmick group records").offset==2100,"GPL payload start");Eq(tree.Nodes.Single(n=>n.name=="Gimmick group records").length==bytes.Length-2100,"GPL payload end");var truncated=bytes.Take(bytes.Length-1).ToArray();Eq(!OtherResources.Build(truncated).Nodes.Any(n=>n.kind=="gpl group"),"Truncated GPL must not expose guessed groups");}else Eq(!tree.Nodes.Any(n=>n.kind=="gpl group"),"Extended GPL remains opaque");}count++;}
 // Basic typed-edge and candidate distinction, even without Unity or filesystem resolution.
 Eq(ResourceReferences.Typed("rTexture").SequenceEqual(new[]{".tex"}),"Typed texture extension");Eq(ResourceReferences.Typed("unknown").Length==0,"Unknown type preserved");var candidate=ResourceReferences.Read("obj/example.mtmod",Array.Empty<byte>()).Single();Eq(candidate.Candidate&&candidate.Path=="obj/example"&&candidate.Extensions.Single()==".mrl","Model material candidate");Console.WriteLine("PASS motion/gimmick source trees: "+count+" fixtures; reference registry smoke checks");return 0;}
}
