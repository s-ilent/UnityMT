using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;
static class ModelWindowChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
 static string ArrayHash(Array a){var b=new byte[Buffer.ByteLength(a)];Buffer.BlockCopy(a,0,b,0,b.Length);return Hash(b);}
 internal static int Run(string fixture,string mod,string mrl){using var json=JsonDocument.Parse(File.ReadAllText(fixture));var r=json.RootElement;var b=File.ReadAllBytes(mod);var m=File.ReadAllBytes(mrl);Check(Hash(b)==r.GetProperty("model_sha256").GetString()&&Hash(m)==r.GetProperty("mrl_sha256").GetString(),"Fixture payload hashes");var model=new Model(b);var lib=new MaterialData(m);var d=r.GetProperty("model");Check(model.Groups.Length==94&&model.Positions.Length/3==d.GetProperty("vertices").GetInt32()&&model.Indices.Length/3==d.GetProperty("triangles").GetInt32(),"MOD counts");Check(model.Groups.Select(g=>g.BaseVertex).SequenceEqual(r.GetProperty("windows").EnumerateArray().Select(x=>x.GetInt32())),"Base vertex windows");Check(ArrayHash(model.Positions)==d.GetProperty("positions_sha256").GetString()&&ArrayHash(model.Indices)==d.GetProperty("indices_sha256").GetString(),"Geometry array hashes");Check(lib.Records.Length==r.GetProperty("materials").GetInt32()&&lib.Textures.Length==r.GetProperty("textures").GetInt32()&&model.Names.All(n=>lib.Records.Any(x=>x.Hash==Bin.NameHash(n))),"MRL material binding");Console.WriteLine("PASS Black Grape Inn model: 94 groups, two draw windows, geometry and material hashes");return 0;}
}
