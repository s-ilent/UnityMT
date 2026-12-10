using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class HashedResourceChecks {
 static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
 static void W(byte[] b,int p,uint v){for(int j=0;j<4;j++)b[p+j]=(byte)(v>>(8*j));}
 internal static int Run(string manifest,string props){
  using var doc=JsonDocument.Parse(File.ReadAllText(manifest));
  foreach(var v in doc.RootElement.GetProperty("vectors").EnumerateArray()){
   string path=v.GetProperty("path").GetString();uint hash=Convert.ToUInt32(v.GetProperty("hash").GetString(),16);
   Check(ResourcePathHash.Compute(path)==hash,"Independent CRC vector "+path);
  }
  var index=new HashedResourceIndex(8);
  const uint model=0x58a15856u,tex=0x241f5debu;
  string a="synthetic/d83dd58d3b274577",b="synthetic/e5c306fe478f7db2";
  const uint collision=0x11669e71;
  index.Add(a,model,"archive-a");index.Add(a,model,"archive-b");index.Add(b,tex,"archive-c");
  Check(index.Find(collision,model).Length==2&&HashedResourceIndex.DistinctPaths(index.Find(collision,model)).SequenceEqual(new[]{a}),"Repeated stem is not a hash collision");
  Check(index.Find(collision,tex).Single().Path==b,"Separate ARC types");
  var copies=index.Find(collision,model);
  byte[] good={1,2,3},bad={1,2,4};
  Check(HashedResourceIndex.VerifyCopies(copies,_=>new[]{good},out var verifiedBytes)==HashedResourceIndex.CopyStatus.Verified&&verifiedBytes.SequenceEqual(good),"Verified all indexed copies");
  Check(HashedResourceIndex.VerifyCopies(copies,archive=>archive=="archive-b"?Array.Empty<byte[]>():new[]{good},out var missing)==HashedResourceIndex.CopyStatus.MissingOrChangedCopies&&missing==null,"Late missing copy cannot publish earlier payload");
  Check(HashedResourceIndex.VerifyCopies(copies,archive=>new[]{archive=="archive-b"?bad:good},out var divergent)==HashedResourceIndex.CopyStatus.ConflictingPayload&&divergent==null,"Divergent copy cannot publish earlier payload");
  Check(HashedResourceIndex.VerifyCopies(copies,_=>new[]{good,good},out var excess)==HashedResourceIndex.CopyStatus.MissingOrChangedCopies&&excess==null,"New duplicate invalidates directory count");
  byte[] failed=null;
  bool threw=false;
  try{HashedResourceIndex.VerifyCopies(copies,archive=>archive=="archive-b"?throw new IOException("Synthetic failed read"):new[]{good},out failed);}
  catch(IOException){threw=true;}
  Check(threw&&failed==null,"Late I/O failure cannot publish earlier payload");
  var duplicates=new[]{new HashedResourceIndex.Location(a,"archive-a"),new HashedResourceIndex.Location(a,"archive-a")};
  Check(HashedResourceIndex.VerifyCopies(duplicates,_=>new[]{good,good},out var duplicate)==HashedResourceIndex.CopyStatus.Verified&&duplicate.SequenceEqual(good),"Same-archive occurrences verified individually");
  Check(HashedResourceIndex.VerifyCopies(duplicates,_=>new[]{good},out var removed)==HashedResourceIndex.CopyStatus.MissingOrChangedCopies&&removed==null,"Removed same-archive occurrence is not verified");
  var primaryBytes=new byte[406];W(primaryBytes,0,0x50504d4f);W(primaryBytes,4,69);W(primaryBytes,8,500001);W(primaryBytes,12,collision);W(primaryBytes,16,model);
  var primary=new ObjectParameters(primaryBytes);
  var right=new Arc.Entry{Path=a,Type=model};
  var wrong=new Arc.Entry{Path=a,Type=tex};
  Check(ObjectModelIdentity.Local(primary,new[]{right,wrong}).SequenceEqual(new[]{right}),"Native object projection requires authored ARC type");
  Check(ObjectModelIdentity.External(primary,index,out _)==a,"Unique external typed path despite duplicate copies");
  W(primaryBytes,16,tex);
  Check(ObjectModelIdentity.External(new ObjectParameters(primaryBytes),index,out _)==null,"Non-MOD primary type not projected");
  index.Add(b,model,"archive-d");
  Check(ObjectModelIdentity.External(primary,index,out _)==null,"Ambiguous external hash must not choose a model");
  index.MarkIncomplete();
  Check(ObjectModelIdentity.External(primary,index,out _)==null,"Incomplete index must not publish a model");
  Check(index.FindExactPath(a,model).Length==2&&index.FindExactPath(b,model).Length==1,"Authored path disambiguates same-type hash collision");
  Check(index.TypesAtPath(b).SequenceEqual(new[]{tex,model}.OrderBy(x=>x))&&index.TypesAtPath(a.ToUpperInvariant()).Length==0,"Exact stem and all original numeric types");
  Check(HashedResourceIndex.DistinctPaths(index.Find(collision,model)).SequenceEqual(new[]{a,b}),"Same-type CRC collision is ambiguous");
  Check(index.Find(0,model).Length==0&&index.Find(collision,0).Length==0,"Null and exact unknown type");
  Check(ResourcePathHash.Compute("Synthetic/model")!=ResourcePathHash.Compute("synthetic/model"),"Case preserved");
  var limited=new HashedResourceIndex(1);Check(limited.Add(a,model,"a")&&!limited.Add(b,model,"b")&&!limited.Complete,"Directory budget marks incomplete");
  var invalid=new HashedResourceIndex();Check(!invalid.Add("synthetic/\uFFFD",model,"a")&&!invalid.Complete,"Unverified path encoding prevents exact index claim");
  var obj=new byte[406];W(obj,0,0x50504d4f);W(obj,4,69);W(obj,8,0);
  W(obj,12,collision);W(obj,16,model);W(obj,337,collision);W(obj,341,tex);
  W(obj,120,collision);W(obj,124,0x69a5c538);W(obj,168,collision);W(obj,172,tex);
  var edges=ResourceReferences.ReadDetailed("test.mtompp",obj);
  Check(edges.Edges.Count==3&&edges.Edges.Count(e=>!e.LookupOnly)==2&&edges.Edges.Any(e=>e.Offset==337&&e.PathHash==collision&&e.TypeId==tex),"OMPP invalid ID, unaligned and null slots");
  Check(edges.Edges.Single(e=>e.LookupOnly).Offset==120&&edges.Issues.Any(e=>e.Contains("168")),"Candidate-only matching type; mismatch stays unresolved");
  Check(ResourceReferences.GroupForCollection(edges.Edges).Count()==3,"Different hash types not collapsed");
  Check(!ResourceReferences.Matches(edges.Edges[0],a+".mtmod",model),"Hash edge cannot match by extension alone");
  Check(ResourceReferences.ReadDetailed("test.mtompp",obj.Take(405).ToArray()).Edges.Count==0,"Unsupported OMPP envelope not scanned");
  var ik=new byte[64];W(ik,0,2);W(ik,4,0x1299aeea);W(ik,8,0x5a7fea62);
  W(ik,12,0x5a7fea62);W(ik,16,0xcd498709);
  Check(ResourcePathHash.Compute("obj/pl/pl000000/ik/human_r_arm")==0x1299aeea,"Retail IK metadata hash");
  var ikRefs=ResourceReferences.ReadDetailed("test.mtikctrl",ik);
  Check(ikRefs.Edges.Count==1&&ikRefs.Edges[0].LookupOnly&&ikRefs.Edges[0].Candidate&&ikRefs.Edges[0].Offset==4&&ikRefs.Edges[0].TypeId==0x5a7fea62&&ikRefs.Issues.Count==1,"IK candidate order; reversed pair unresolved");
  Check(ResourceReferences.ReadDetailed("test.mtikctrl",ik.Take(63).ToArray()).Edges.Count==0,"Malformed IK source not scanned");
  foreach(var spec in new (string ext,int stride,uint target)[]{("mod",28,model),("tex",28,tex),("pset",24,0x06b6711au)}){
   var palette=new byte[8+2*spec.stride];W(palette,0,35);W(palette,4,2);
   W(palette,24,collision);W(palette,28,spec.target);
   W(palette,24+spec.stride,collision);W(palette,28+spec.stride,spec.target);
   var references=ResourceReferences.ReadDetailed("test.mtedt_"+spec.ext+"_pal",palette);
   Check(references.Edges.Count==2&&references.Edges.All(e=>e.LookupOnly&&e.Candidate&&e.TypeId==spec.target)&&references.Edges[1].Offset==24+spec.stride,"Palette row candidate offsets");
   Check(ResourceReferences.GroupForCollection(references.Edges).Count()==1,"Repeated candidate grouping");
   W(palette,28,0);Check(ResourceReferences.ReadDetailed("test.mtedt_"+spec.ext+"_pal",palette).Edges.Count==1,"Mismatched type not followed");
  }
  using var old=JsonDocument.Parse(File.ReadAllText(props));int verified=0;
  foreach(var row in old.RootElement.GetProperty("archives").EnumerateArray()){
   if(row.TryGetProperty("path",out var path)){Check(ResourcePathHash.Compute(path.GetString())==Convert.ToUInt32(row.GetProperty("hash").GetString(),16),"Existing prop reference metadata");verified++;}
   if(row.TryGetProperty("collisions",out var collisions))foreach(var c in collisions.EnumerateArray()){Check(ResourcePathHash.Compute(c.GetProperty("path").GetString())==Convert.ToUInt32(c.GetProperty("hash").GetString(),16),"Existing collision reference metadata");verified++;}
  }
  Check(verified>0,"No earlier prop evidence");
  Console.WriteLine("PASS hash collision, typed lookup, candidate OMPP and "+verified+" existing reference metadata checks");return 0;
 }
}
