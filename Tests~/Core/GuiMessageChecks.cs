using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityMT;
internal static class GuiMessageChecks {
 static void Check(bool pass,string label){if(!pass)throw new InvalidDataException(label);}
 static void Reject(byte[] d,string label){try{GuiMessageSource.Build(d);}catch(InvalidDataException){return;}throw new InvalidDataException(label);}
 internal static int Run(){
  // Two named keys and three messages, including an empty and undecodable message.
  // Nonidentity message index, duplicate name reference and high-bit flag survive.
  byte[] d=new byte[41+40+1024+2+5];
  void W(int p,uint v){for(int j=0;j<4;j++)d[p+j]=(byte)(v>>(8*j));}
  W(0,0x444d47);W(4,0x10302);W(20,2);W(24,3);W(28,2);W(32,5);
  W(41,0x80000002);W(45,0x12345678);W(57,1);W(61,0);W(81,uint.MaxValue);
  int names=1105;d[names]=(byte)'K';d[names+2]=(byte)'A';d[names+4]=0xff; // A NUL, FF NUL, empty NUL
  var t=GuiMessageSource.Build(d);var n=t.Nodes;
  var keys=n.Where(x=>x.kind=="gmd index").ToArray();
  var msgs=n.Where(x=>x.kind=="gmd message").ToArray();
  Check(keys.Length==2&&msgs.Length==3&&n[0].status=="Framed","Framed source");
  Check(n[keys[0].targetNode-1]==msgs[2]&&n[keys[1].targetNode-1]==msgs[0],"Numeric message links");
  Check(msgs[1].status=="Opaque"&&msgs[1].length==2&&msgs[2].value=="","Unknown encoding and empty message");
  var refs=n.Where(x=>x.name=="Name pool offset").ToArray();
  Check(refs.Length==2&&refs[0].targetNode==refs[1].targetNode&&refs[0].targetNode>0,"Shared name offset");
  Check(n[n.Single(x=>x.name=="Bucket 0").targetNode-1]==keys[0],"First-index sentinel");
  Check(n[n.First(x=>x.name=="Link index candidate").targetNode-1]==keys[1],"Candidate chain link");
  Check(Arc.Extension(d,GuiMessageSource.ArcType)==".mtgmd"&&Arc.Extension(d,0)!=".mtgmd","Exact type dispatch");
  var bad=(byte[])d.Clone();bad[bad.Length-1]=1;Reject(bad,"Missing terminator accepted");
  bad=(byte[])d.Clone();bad[40]=1;Reject(bad,"Missing package terminator accepted");
  Reject(d.Take(d.Length-1).ToArray(),"Truncated pool accepted");
  byte[] unkeyed=new byte[43];unkeyed[0]=71;unkeyed[1]=77;unkeyed[2]=68;unkeyed[4]=2;unkeyed[5]=3;unkeyed[6]=1;unkeyed[24]=1;unkeyed[32]=2;unkeyed[41]=65;
  Check(GuiMessageSource.Build(unkeyed).Nodes.Count(x=>x.kind=="gmd message")==1,"Unkeyed package has no bucket table");
  Console.WriteLine("PASS GMD synthetic source graph");return 0;
 }
 internal static int Retail(string root,string manifest){
  using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllText(manifest));
  int count=0;
  foreach(var r in doc.RootElement.GetProperty("samples").EnumerateArray()){
   string path=Path.Combine(root,r.GetProperty("file").GetString());
   string relative=Path.GetRelativePath(Path.GetFullPath(root),Path.GetFullPath(path));
   Check(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar),"Sample outside root");
   byte[] bytes=File.ReadAllBytes(path);
   var prefix=Encoding.ASCII.GetBytes("blob "+bytes.Length+"\0");
   Check(Convert.ToHexString(SHA1.HashData(prefix.Concat(bytes).ToArray())).ToLowerInvariant()==r.GetProperty("git_blob").GetString(),"Fixture digest");
   var n=GuiMessageSource.Build(bytes).Nodes;
   foreach(string kind in new[]{"gmd index","gmd name","gmd message"}){
    var expected=r.GetProperty(kind);var actual=n.Where(x=>x.kind==kind).ToArray();
    Check(actual.Length==expected.GetArrayLength(),"Source count "+kind);
    for(int i=0;i<actual.Length;i++)Check(actual[i].offset==expected[i][0].GetInt32()&&actual[i].length==expected[i][1].GetInt32(),"Source span "+kind);
   }
   count++;
  }
  Check(count>0,"No fixtures");Console.WriteLine("PASS "+count+" GMD span fixtures");return 0;
 }
}
