using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using UnityMT;
static class AtlasMotionChecks {
 static void Eq(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 internal static int Run(string expectedPath,string root){
  using var expected=JsonDocument.Parse(File.ReadAllText(expectedPath));var all=new Dictionary<(string,string),byte[]>();
  foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){
   using var zip=ZipFile.OpenRead(file);foreach(var entry in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var s=entry.Open())s.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var resource in arc.Entries){var bytes=arc.Read(resource);if(bytes.Length>=4)all[(resource.Path.Replace('/','\\'),new Bin(bytes).Text(0,4))]=bytes;}}
  }
  int atlasEntries=0,atlasGrid=0,atlasSequence=0,atlasReverse=0,atlasMalformed=0;
  int fixtures=0,rects=0,tracks=0,keys=0,common=0,rotationTracks=0,rotationKeys=0;
  foreach(var e in expected.RootElement.EnumerateArray()){
   string path=e.GetProperty("path").GetString(),kind=e.GetProperty("kind").GetString();var t=OtherResources.Build(all[(path,kind)]);var nodes=t.Nodes;
   for(int i=0;i<nodes.Count;i++){var n=nodes[i];Eq(n.parent>=-1&&n.parent<i&&n.offset>=0&&n.length>=0&&n.offset<=t.Bytes.Length-n.length,"Node bounds "+path);}
   if(kind=="EAN"){
    byte[] raw=all[(path,kind)];var opts=new JsonSerializerOptions{IncludeFields=true};var imported=JsonSerializer.Deserialize<SourceNode[]>(JsonSerializer.Serialize(nodes.ToArray(),opts),opts);var previews=ParticleAtlasPreview.Read(imported);
    var framed=nodes.Where(x=>x.kind=="animation record").ToArray();foreach(var record in framed){int id=nodes.IndexOf(record);Eq(nodes.Count(x=>x.parent==id&&x.kind=="atlas raw word")==2&&nodes.Count(x=>x.parent==id&&x.kind=="atlas raw component")==4,"DD95 all EAN source words retained");}
    foreach(var preview in previews){atlasEntries++;if(preview.Grid){atlasGrid++;for(int frame=0;frame<preview.Count;frame++){Eq(preview.TryTile(frame,false,out int aTile),"Grid frame");Eq(preview.TryTile(frame,true,out int rTile),"Reversed grid frame");Eq(aTile%preview.Columns==rTile%preview.Columns&&aTile/preview.Columns+rTile/preview.Columns==preview.Rows-1,"Row reversal");}Eq(!preview.TryTile(-1,false,out _)&&!preview.TryTile(preview.Count,false,out _),"Out of range frame");}if(preview.Count>1&&preview.TrySequence(false,out _))atlasSequence++;if(preview.Count>1&&preview.TrySequence(true,out _))atlasReverse++;}
    Eq(previews.Sum(x=>x.Count)==e.GetProperty("rectangles").GetInt32(),"Preview rectangle count");
    if(atlasMalformed==0){int q=16+new Bin(raw).I(16);var mutations=new List<byte[]>{raw.Take(raw.Length-1).ToArray(),raw.Concat(new byte[]{0}).ToArray()};foreach(var mutation in new (int offset,uint value)[]{(4,0),(12,0),(16,0),(20,0),(44,0),(q+4,0),(q+8,0x7fc00000),(q+16,0),(q,0xffffffff)}){var copy=(byte[])raw.Clone();for(int j=0;j<4;j++)copy[mutation.offset+j]=(byte)(mutation.value>>(8*j));mutations.Add(copy);}foreach(var mutation in mutations){bool rejected=false;try{ParticleAtlasPreview.Read(mutation);}catch(InvalidDataException){rejected=true;}catch(OverflowException){rejected=true;}Eq(rejected,"Malformed preview atlas");atlasMalformed++;}}

    var a=nodes.Where(n=>n.kind=="atlas UV rectangle").ToArray();Eq(a.Length==e.GetProperty("rectangles").GetInt32(),"Atlas rectangle count "+path);rects+=a.Length;
    foreach(var n in a){var v=n.floats;var packed=nodes.Single(x=>x.parent==n.parent&&x.kind=="atlas packed rectangle").floats;Eq(Math.Abs(packed[2]/(v[2]-v[0])-e.GetProperty("extent")[0].GetInt32())<0.01&&Math.Abs(packed[3]/(v[3]-v[1])-e.GetProperty("extent")[1].GetInt32())<0.01,"Atlas extent "+path);}
   }else if(kind=="LMT"){
    foreach(var table in nodes.Where(n=>n.kind=="packed rotation key table")){
     var payloadNode=nodes[table.parent];var tr=nodes[payloadNode.parent];var b=new Bin(t.Bytes);
     var kk=nodes.Where(n=>n.parent==nodes.IndexOf(table)&&n.kind=="packed rotation key").ToArray();
     Eq(kk.Length>0,"Packed rotation keys");rotationTracks++;rotationKeys+=kk.Length;
     foreach(var k in kk)Eq(k.floats!=null&&k.floats.Length==4&&Math.Abs(Math.Sqrt(k.floats.Sum(x=>(double)x*x))-1)<0.001,"Packed rotation norm "+path);
     var first=kk[0].floats;var reference=Enumerable.Range(0,4).Select(i=>b.F(tr.offset+16+4*i)).ToArray();
     double dot=Enumerable.Range(0,4).Sum(i=>(double)first[i]*reference[i]);double denom=Math.Sqrt(first.Sum(x=>(double)x*x)*reference.Sum(x=>(double)x*x));
     Eq(2*Math.Acos(Math.Min(1,Math.Abs(dot)/denom))*180/Math.PI<0.1,"Packed rotation first reference "+path);
    }
    var slots=nodes.Where(n=>n.kind=="motion slot").ToArray();int actual=nodes.Count(n=>n.kind=="vector key table");Eq(actual==e.GetProperty("tracks").GetArrayLength(),"Vector tracks "+path);tracks+=actual;
    foreach(var row in e.GetProperty("tracks").EnumerateArray()){
     var slot=slots[row.GetProperty("motion").GetInt32()];var table=nodes.Single(n=>n.parent==nodes.IndexOf(slot)&&n.name=="Tracks");var tr=nodes.Where(n=>n.parent==nodes.IndexOf(table)&&n.kind=="motion track").ElementAt(row.GetProperty("track").GetInt32());
     Eq(tr.typeCode==row.GetProperty("encoding").GetInt32(),"Encoding");var payload=nodes.Single(n=>n.parent==nodes.IndexOf(tr)&&n.name=="Encoded keys");var kt=nodes.Single(n=>n.parent==nodes.IndexOf(payload)&&n.kind=="vector key table");var kk=nodes.Where(n=>n.parent==nodes.IndexOf(kt)&&n.kind=="quantized vector key").ToArray();
     Eq(kk.Length==row.GetProperty("keys").GetInt32()&&kk.Last().integer==row.GetProperty("last_frame").GetInt32(),"Frame timing "+path);keys+=kk.Length;
     for(int j=0;j<4;j++){Eq(kk[0].floats[j]==row.GetProperty("first")[j].GetInt32(),"First key");Eq(kk.Last().floats[j]==row.GetProperty("last")[j].GetInt32(),"Last key");}
     for(int j=1;j<kk.Length;j++)Eq(kk[j].integer==kk[j-1].integer+(int)kk[j-1].floats[3],"Frame delta");
    }
   }else if(kind=="EFL"){
    var groups=nodes.Where(n=>n.kind=="effect common fields").ToArray();Eq(groups.Select(n=>n.offset).SequenceEqual(e.GetProperty("common_offsets").EnumerateArray().Select(x=>x.GetInt32())),"Common EFL offsets "+path);common+=groups.Length;
    foreach(var n in groups){Eq(nodes.Count(x=>x.parent==nodes.IndexOf(n)&&x.kind=="effect word")==48,"Common words");Eq(nodes.Count(x=>x.parent==nodes.IndexOf(n)&&x.kind=="effect float candidates")==2,"Common float groups");}
   }
   fixtures++;
  }
  Eq(atlasEntries==90&&atlasGrid==87&&atlasSequence==17&&atlasReverse==7&&atlasMalformed==11,"Particle atlas preview corpus totals");
  Console.WriteLine($"PASS {atlasEntries} atlas entries, {atlasGrid} grid candidates, {atlasSequence} contiguous sequences, {atlasReverse} reversed contiguous sequences, {atlasMalformed} malformed variants");
  Eq(rotationTracks==40&&rotationKeys==5464,"Packed rotation corpus totals");
  Console.WriteLine($"PASS {rotationTracks} rotation tracks, {rotationKeys} rotation keys");
  Console.WriteLine($"PASS atlas/motion/common effects: {fixtures} fixtures; {rects} rectangles; {tracks} tracks, {keys} keys; {common} common effect spans");return 0;
 }
}
