using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace UnityMT.Validation {

internal enum Status { Ok, Unsupported, Fail }

// One audited resource. Status distinguishes a genuine format-coverage gap
// ("unsupported": the variant is outside the documented supported set) from a
// defect in a variant the parser claims to support ("fail"). Never inflated.
internal sealed class Rec {
  internal string Archive, Entry, Kind, Cls, Message, Signature;
  internal long Size;
  internal Status Status;
  internal Dictionary<string, object> Metrics = new Dictionary<string, object>();

  internal string ToJson() {
    var sb = new StringBuilder(320);
    sb.Append('{');
    J(sb, "archive", Archive); sb.Append(',');
    J(sb, "path", Entry); sb.Append(',');
    J(sb, "kind", Kind); sb.Append(',');
    sb.Append("\"size\":").Append(Size).Append(',');
    J(sb, "status", Status == Status.Ok ? "ok" : Status == Status.Unsupported ? "unsupported" : "fail"); sb.Append(',');
    J(sb, "class", Cls); sb.Append(',');
    J(sb, "message", Message); sb.Append(',');
    J(sb, "signature", Signature); sb.Append(',');
    sb.Append("\"metrics\":{");
    bool first = true;
    foreach (var kv in Metrics) {
      if (!first) sb.Append(',');
      first = false;
      Quote(sb, kv.Key); sb.Append(':');
      AppendValue(sb, kv.Value);
    }
    sb.Append("}}");
    return sb.ToString();
  }

  static void AppendValue(StringBuilder sb, object v) {
    switch (v) {
      case null: sb.Append("null"); break;
      case bool b: sb.Append(b ? "true" : "false"); break;
      case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
      case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
      case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
      case string s: J(sb, null, s); break;
      case IEnumerable<string> list: {
        sb.Append('['); bool f = true;
        foreach (string s in list) { if (!f) sb.Append(','); f = false; J(sb, null, s); }
        sb.Append(']'); break;
      }
      default: J(sb, null, v.ToString()); break;
    }
  }

  static void J(StringBuilder sb, string key, string value, bool quote = false) {
    if (key != null) { Quote(sb, key); sb.Append(':'); }
    if (value == null) sb.Append("null");
    else Quote(sb, value);
  }

  static void Quote(StringBuilder sb, string s) {
    sb.Append('"');
    foreach (char c in s) {
      switch (c) {
        case '"': sb.Append("\\\""); break;
        case '\\': sb.Append("\\\\"); break;
        case '\n': sb.Append("\\n"); break;
        case '\r': sb.Append("\\r"); break;
        case '\t': sb.Append("\\t"); break;
        default:
          if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
          break;
      }
    }
    sb.Append('"');
  }
}

internal static class Audit {
  // Kinds the brief asks about. Everything else is counted but not parsed.
  internal static readonly string[] AuditedKinds = { "MOD", "MRL", "TEX", "SBC", "SDL", "LOT", "STI", "SJA", "PLT", "GRS", "OMPP", "WAVE", "XFS", "ZON", "SAR", "EFL", "EFS", "EPV", "EAN", "SBKR", "SRQR", "GPL", "STQR", "LMT", "WEP", "REVR", "NAV", "WSI", "SPK", "GMD" };

  internal static string Detect(byte[] d) {
    if (d == null || d.Length < 4) return null;
    uint m = (uint)(d[0] | d[1] << 8 | d[2] << 16 | d[3] << 24);
    switch (m) {
      case 0x46464952: // "RIFF", only a WAVE container for this client
        return d.Length >= 12 && d[8] == (byte)'W' && d[9] == (byte)'A' && d[10] == (byte)'V' && d[11] == (byte)'E' ? "WAVE" : null;
      case 0x00444f4d: return "MOD";   // "MOD\0"
      case 0x004c524d: return "MRL";
      case 0x00584554: return "TEX";
      case 0x004c4453: return "SDL";
      case 0xff434253: return "SBC";
      case 0x00697473: return "STI";
      case 0x616a73:   return "SJA";   // "sja\0"
      case 0x00746f6c: return "LOT";
      case 0x00746c70: return "PLT";
      case 0x00535247: return "GRS";
      case 0x50504d4f: return "OMPP";  // "OMPP"
      case 0x00534658: return "XFS";   // "XFS\0"
      case 0x004c4645: return "EFL";   // "EFL\0"
      case 0x00534645: return "EFS";   // "EFS\0"
      case 0x00767065: return "EPV";   // "epv\0"
      case 0x006e6f7a: return "ZON";   // "zon\0"
      case 0x00726173: return "SAR";   // "sar\0"
      default: return ExtendedAudit.Detect(m);
    }
  }

  // Structural header facts, read defensively so a rejection still carries its
  // exact format signature into the failure family.
  static int I16(byte[] d, int o) => o + 2 <= d.Length ? (d[o] | d[o + 1] << 8) : -1;
  static long I32(byte[] d, int o) => o + 4 <= d.Length ? (uint)(d[o] | d[o + 1] << 8 | d[o + 2] << 16 | d[o + 3] << 24) : -1;
  static int S32(byte[] d, int o) => o + 4 <= d.Length ? (int)(uint)(d[o] | d[o + 1] << 8 | d[o + 2] << 16 | d[o + 3] << 24) : -1;

  static Rec Base(string archive, Arc.Entry e, string kind, byte[] d) {
    return new Rec { Archive = archive, Entry = e.Path, Kind = kind, Size = e.Size };
  }

  static void Fail(Rec r, string cls, string message, string facts) {
    r.Status = Status.Fail; r.Cls = cls; r.Message = message;
    r.Signature = r.Kind + "|" + cls + "|" + facts + "|" + message;
  }

  static void Unsupported(Rec r, string cls, string message, string facts) {
    r.Status = Status.Unsupported; r.Cls = cls; r.Message = message;
    r.Signature = r.Kind + "|" + cls + "|" + facts;
  }

  internal static Rec Evaluate(string archive, Arc.Entry e, byte[] d) {
    string kind = Detect(d);
    if (kind == null) return null;
    var r = Base(archive, e, kind, d);
    try {
      switch (kind) {
        case "MOD": Mod(r, d); break;
        case "MRL": Mrl(r, d); break;
        case "TEX": Tex(r, d); break;
        case "SBC": Sbc(r, d); break;
        case "SDL": Sdl(r, d); break;
        case "LOT": Lot(r, d); break;
        case "STI": Sti(r, d); break;
        case "SJA": Sja(r, d); break;
        case "PLT": Plt(r, d); break;
        case "GRS": Grs(r, d); break;
        case "OMPP": Ompp(r, d); break;
        case "WAVE": Wave(r, d); break;
        case "XFS": Xfs(r, d); break;
        case "ZON": Zone(r, d); break;
        case "SAR": SoundAreaCheck(r, d); break;
        case "EFL": Effect(r, d, "EFL"); break;
        case "EFS": Effect(r, d, "EFS"); break;
        case "EPV": Effect(r, d, "EPV"); break;
        default: ExtendedAudit.Evaluate(r, e, d); break;
      }
    } catch (Exception ex) when (ex is InvalidDataException || ex is OverflowException || ex is ArgumentException || ex is IndexOutOfRangeException || ex is OutOfMemoryException || ex is FormatException || ex is NullReferenceException) {
      Fail(r, "parse", ex.GetType().Name + ": " + ex.Message, HeaderFacts(kind, d));
    }
    if (r.Signature == null) { r.Cls = "ok"; r.Signature = kind + "|ok"; }
    return r;
  }

  static string HeaderFacts(string kind, byte[] d) {
    switch (kind) {
      case "MOD": return $"v{I16(d, 4)} bones{I16(d, 6)} groups{I16(d, 8)}";
      case "MRL": return $"v{I32(d, 4)}";
      case "TEX": return $"faces{(d.Length > 12 ? d[12] : -1)} fmt{(d.Length > 13 ? "0x" + d[13].ToString("x2") : "-")}";
      case "SBC": return $"rev{I32(d, 4):x8} div{I32(d, 8)},{I32(d, 12)}";
      case "SDL": return $"v{I16(d, 4)}";
      case "LOT": return $"v{I32(d, 4)}";
      case "STI": return $"v{I32(d, 4):x8}";
      case "SJA": return $"v{I32(d, 4)}";
      case "PLT": return $"v{I32(d, 4)}";
      case "GRS": return $"v{I16(d, 4):x4}";
      case "OMPP": return $"v{I32(d, 4)} len{d.Length}";
      case "XFS": return $"v{I16(d, 4)} flags{I16(d, 6)}";
      case "ZON": return $"len{d.Length}";
      case "SAR": return $"v{I32(d, 4)}";
      case "EFL": return $"len{d.Length}";
      case "EFS": return $"len{d.Length}";
      case "EPV": return $"len{d.Length}";
      case "GMD": return $"v{I32(d, 4):x8} language{I32(d, 8)} keys{I32(d, 20)} messages{I32(d, 24)}";
      default: return "";
    }
  }

  // ---- MOD ---------------------------------------------------------------
  static void Mod(Rec r, byte[] d) {
    int version = I16(d, 4), bones = I16(d, 6);
    r.Metrics["version"] = version; r.Metrics["bones"] = bones;
    if (bones > 0) {
      // 0.4.40 adds an experimental rigid candidate. Measure whether it validates,
      // without treating it as projection support.
      try {
        var rigid = new RigidModel(d);
        r.Metrics["rigidBones"] = rigid.Parents.Length;
        r.Metrics["rigidGroups"] = rigid.Groups.Length;
        r.Metrics["rigidQuantum"] = rigid.Quantum;
        r.Metrics["rigidMatrixResidual"] = rigid.MatrixResidual;
        r.Metrics["rigidBoundsResidual"] = rigid.BoundsResidual;
        Unsupported(r, "skinned-rigid-candidate", "Skinned MOD (bones>0): rigid candidate validates", HeaderFacts("MOD", d));
      } catch (Exception rex) when (rex is InvalidDataException || rex is OverflowException) {
        Unsupported(r, "skinned", "Skinned MOD (bones>0): rigid candidate rejected: " + rex.Message, HeaderFacts("MOD", d));
      }
      return;
    }
    if (version != 210) { Unsupported(r, "revision", "MOD version " + version, HeaderFacts("MOD", d)); return; }
    var m = new Model(d);
    var strides = m.Groups.Select(g => g.Stride).Distinct().OrderBy(x => x).ToList();
    var decls = m.Groups.Select(g => g.Declaration).Distinct().OrderBy(x => x).ToList();
    int windows = m.Groups.Count(g => g.BaseVertex > 0);
    r.Status = Status.Ok; r.Cls = "static";
    r.Metrics["groups"] = m.Groups.Length;
    r.Metrics["vertices"] = m.Positions.Length / 3;
    r.Metrics["triangles"] = m.Indices.Length / 3;
    r.Metrics["strides"] = strides.Select(s => s.ToString()).ToList();
    r.Metrics["declarations"] = decls.Select(x => "0x" + x.ToString("x2")).ToList();
    r.Metrics["materialSlots"] = m.Groups.Select(g => g.Material).Distinct().Count();
    r.Metrics["modelMaterials"] = m.Names.Length;
    r.Metrics["vertexWindows"] = windows;
    r.Metrics["maxBaseVertex"] = m.Groups.Length == 0 ? 0 : m.Groups.Max(g => g.BaseVertex);
    r.Metrics["mixedStride"] = strides.Count > 1;
    r.Metrics["hasSecondaryUV"] = m.SecondaryUV != null;
  }

  // ---- MRL ---------------------------------------------------------------
  static void Mrl(Rec r, byte[] d) {
    long v = I32(d, 4);
    r.Metrics["version"] = v;
    if (v != 34) { Unsupported(r, "revision", "MRL version " + v, HeaderFacts("MRL", d)); return; }
    var m = new MaterialData(d);
    var kinds = new SortedDictionary<int, int>();
    var slots = new SortedDictionary<int, int>();
    var textureRefs = new HashSet<int>();
    foreach (var rec in m.Records) {
      for (int i = 0; i < rec.Commands.Length; i += 3) {
        uint tag = rec.Commands[i];
        int k = (int)(tag & 15); kinds[k] = kinds.TryGetValue(k, out int c) ? c + 1 : 1;
        int slot = (int)(tag >> 20);
        if (slot != 0) slots[slot] = slots.TryGetValue(slot, out int s) ? s + 1 : 1;
        if (k == 3) textureRefs.Add((int)rec.Commands[i + 1] - 1);
      }
    }
    r.Status = Status.Ok; r.Cls = "v34";
    r.Metrics["materials"] = m.Records.Length;
    r.Metrics["textures"] = m.Textures.Length;
    r.Metrics["commandKinds"] = string.Join(",", kinds.Select(k => k.Key + ":" + k.Value));
    r.Metrics["slots"] = string.Join(",", slots.Take(24).Select(k => "0x" + k.Key.ToString("x") + ":" + k.Value));
    r.Metrics["slotCount"] = slots.Count;
    r.Metrics["textureRefs"] = textureRefs.Count;
  }

  // ---- TEX ---------------------------------------------------------------
  static void Tex(Rec r, byte[] d) {
    int faces = d.Length > 12 ? d[12] : -1, fmt = d.Length > 13 ? d[13] : -1;
    uint dim = (uint)Math.Max(0, I32(d, 8));
    int w = (int)(dim >> 6 & 8191), h = (int)(dim >> 19), mips = (int)(dim & 63);
    r.Metrics["faces"] = faces; r.Metrics["format"] = "0x" + fmt.ToString("x2");
    r.Metrics["width"] = w; r.Metrics["height"] = h; r.Metrics["mips"] = mips;
    // The supported set is the package's, not this harness's: 0.4.14 accepts 0x13 as a
    // BC1 payload, 0x28/0x0e as uncompressed RGBA8, 0x2b as a 16-byte block format, and
    // 0x14 cubemaps with six faces. A stale gate here would hide real coverage.
    bool cubemap = faces == 6;
    bool known = fmt == 0x13 || fmt == 0x14 || fmt == 0x18 || fmt == 0x19 || fmt == 0x1f || fmt == 0x28 || fmt == 0x2b || fmt == 0x0e;
    if (faces != 1 && !(cubemap && fmt == 0x14 && w == h)) {
      Unsupported(r, "cubemap/array", "TEX faces " + faces + " format 0x" + fmt.ToString("x2"), HeaderFacts("TEX", d)); return;
    }
    if (!known) {
      Unsupported(r, "compression", "TEX format 0x" + fmt.ToString("x2"), HeaderFacts("TEX", d)); return;
    }
    var t = new TextureData(d);
    r.Status = Status.Ok; r.Cls = t.Uncompressed ? "rgba8" : (t.BC1 ? "bc1" : (t.Format == 0x18 ? "bc2" : "bc3"));
    r.Metrics["payloadBytes"] = t.Payload.Length;
    r.Metrics["faces"] = t.Faces;
    string stem = Path.GetFileNameWithoutExtension(e(r).Replace('\\', '/')); 
    r.Metrics["sname"] = NameClass(stem);
  }

  static string e(Rec r) => r.Entry ?? "";

  internal static string NameClass(string stem) {
    string s = stem.ToUpperInvariant();
    if (s.EndsWith("_NUKI")) return "nuki";
    if (s.EndsWith("_NM")) return "normal";
    if (s.EndsWith("_BM")) return "albedo";
    return "other";
  }

  // ---- SBC ---------------------------------------------------------------
  static void Sbc(Rec r, byte[] d) {
    long rev = I32(d, 4), divA = I32(d, 8), divB = I32(d, 12);
    r.Metrics["revision"] = rev.ToString("x8");
    if (rev != 0x77df43d8) { Unsupported(r, "revision", "SBC revision 0x" + rev.ToString("x8"), HeaderFacts("SBC", d)); return; }
    if (divA != 0 || divB != 0) { Unsupported(r, "division", "SBC division " + divA + "/" + divB, HeaderFacts("SBC", d)); return; }
    var c = new Collision(d);
    r.Status = Status.Ok; r.Cls = "static";
    r.Metrics["parts"] = c.Parts.Length;
    r.Metrics["vertices"] = c.Positions.Length / 3;
    r.Metrics["triangles"] = c.Materials.Length;
    r.Metrics["materials"] = c.MaterialRecords.Length;
    r.Metrics["attributes"] = c.Attributes.Distinct().Count();
  }

  // ---- SDL ---------------------------------------------------------------
  static void Sdl(Rec r, byte[] d) {
    int v = I16(d, 4), n = I16(d, 6);
    r.Metrics["version"] = v; r.Metrics["tracks"] = n;
    if (v != 22) { Unsupported(r, "revision", "SDL version " + v, HeaderFacts("SDL", d)); return; }
    var s = new Scheduler(d);
    var kinds = new SortedDictionary<int, int>();
    var resTypes = new SortedDictionary<uint, int>();
    int decoded = 0, res = 0;
    foreach (var t in s.Tracks) {
      kinds[t.Kind] = kinds.TryGetValue(t.Kind, out int c) ? c + 1 : 1;
      if (t.Decoded) decoded++;
      if (t.Resource != null) { res++; resTypes[t.ResourceType] = resTypes.TryGetValue(t.ResourceType, out int x) ? x + 1 : 1; }
    }
    r.Status = Status.Ok; r.Cls = "v22";
    r.Metrics["kinds"] = string.Join(",", kinds.Select(k => k.Key + ":" + k.Value));
    r.Metrics["decoded"] = decoded;
    r.Metrics["resources"] = res;
    r.Metrics["resourceTypes"] = string.Join(",", resTypes.Take(8).Select(k => k.Key.ToString("x8") + ":" + k.Value));
    r.Metrics["objects"] = s.Tracks.Count(t => t.Kind == 2);
  }

  // ---- LOT ---------------------------------------------------------------
  static void Lot(Rec r, byte[] d) {
    long v = I32(d, 4);
    r.Metrics["version"] = v;
    if (v != 138) { Unsupported(r, "revision", "LOT version " + v, HeaderFacts("LOT", d)); return; }
    var l = new Layout(d);
    r.Metrics["declared"] = l.DeclaredCount;
    if (!l.Supported) { Unsupported(r, "record-variant", "LOT record layout outside observed types 40/8/6", HeaderFacts("LOT", d)); r.Metrics["placements"] = 0; return; }
    var byType = l.Placements.GroupBy(p => p.Type).ToDictionary(g => g.Key, g => g.Count());
    r.Status = Status.Ok; r.Cls = "v138";
    r.Metrics["placements"] = l.Placements.Length;
    r.Metrics["types"] = string.Join(",", byType.Select(k => k.Key + ":" + k.Value));
  }

  // ---- STI ---------------------------------------------------------------
  static void Sti(Rec r, byte[] d) {
    long v = I32(d, 4);
    r.Metrics["version"] = v.ToString("x8");
    if (v != 0x109) { Unsupported(r, "revision", "STI revision 0x" + v.ToString("x8"), HeaderFacts("STI", d)); return; }
    var s = new StageInfo(d);
    r.Status = Status.Ok; r.Cls = "v109";
    r.Metrics["hasModel"] = !string.IsNullOrEmpty(s.Model);
    r.Metrics["hasFilter"] = !string.IsNullOrEmpty(s.Filter);
    r.Metrics["hasLight"] = !string.IsNullOrEmpty(s.Light);
    r.Metrics["collisions"] = s.Collisions.Count(x => !string.IsNullOrEmpty(x));
    r.Metrics["hasNav"] = !string.IsNullOrEmpty(s.Navigation);
    r.Metrics["paths"] = s.Paths.Length;
    r.Metrics["model"] = s.Model;
  }

  // ---- SJA ---------------------------------------------------------------
  static void Sja(Rec r, byte[] d) {
    long v = I32(d, 4);
    r.Metrics["version"] = v;
    if (v != 19) { Unsupported(r, "revision", "SJA version " + v, HeaderFacts("SJA", d)); return; }
    StageJoints s;
    try { s = new StageJoints(d); }
    catch (InvalidDataException strict) {
      // 0.4.35 can walk a joints file with an unexpected tail in inspection mode.
      // That is a degraded capability, not projection support: record it as
      // unsupported with the diagnostic, and keep the strict failure visible.
      try {
        var inspected = new StageJoints(d, true);
        r.Metrics["inspectRegions"] = inspected.Regions.Length;
        r.Metrics["tail"] = inspected.TailOffset;
        r.Metrics["diagnostics"] = string.Join("; ", inspected.Diagnostics);
        Unsupported(r, "inspect-only", "SJA inspected only: " + strict.Message, HeaderFacts("SJA", d));
        return;
      } catch (Exception) { throw strict; }
    }
    r.Status = Status.Ok; r.Cls = "v19";
    r.Metrics["grid"] = s.Width + "x" + s.Height;
    r.Metrics["declaredRegions"] = s.DeclaredRegionCount;
    r.Metrics["additionalRegion"] = s.Regions.Length > s.DeclaredRegionCount;
    r.Metrics["regions"] = s.Regions.Length;
    r.Metrics["withModel"] = s.Regions.Count(x => !string.IsNullOrEmpty(x.Model));
    r.Metrics["withCollision"] = s.Regions.Count(x => x.Collision.Any(c => !string.IsNullOrEmpty(c)));
    r.Metrics["withMetadata"] = s.Regions.Count(x => !string.IsNullOrEmpty(x.Metadata));
    r.Metrics["withLight"] = s.Regions.Count(x => !string.IsNullOrEmpty(x.Light));
  }

  // ---- PLT ---------------------------------------------------------------
  static void Plt(Rec r, byte[] d) {
    long v = I32(d, 4);
    r.Metrics["version"] = v;
    if (v != 2) { Unsupported(r, "revision", "PLT version " + v, HeaderFacts("PLT", d)); return; }
    var p = new PlantTree(d);
    r.Status = Status.Ok; r.Cls = "v2";
    r.Metrics["groups"] = p.GroupCount;
    r.Metrics["points"] = p.Points.Length;
    r.Metrics["groupIds"] = string.Join(",", p.Points.Select(x => x.Id).Distinct().OrderBy(x => x).Take(16).Select(x => x.ToString()));
  }

  // ---- GRS ---------------------------------------------------------------
  static void Grs(Rec r, byte[] d) {
    int v = I16(d, 4);
    r.Metrics["version"] = "0x" + v.ToString("x4");
    if (v != 0x0fd0) { Unsupported(r, "revision", "GRS version 0x" + v.ToString("x4"), HeaderFacts("GRS", d)); return; }
    var g = new Grass(d);
    r.Status = Status.Ok; r.Cls = "0x0fd0";
    r.Metrics["quads"] = g.VertexCount / 4;
    r.Metrics["cells"] = g.Cells.Length;
    r.Metrics["tailBytes"] = g.Tail.Length;
  }

  // ---- WAVE --------------------------------------------------------------
  static void Wave(Rec r, byte[] d) {
    int format = -1, channels = -1, bits = -1;
    long end = Math.Min(d.Length, I32(d, 4) + 8);
    for (int p = 12; p + 8 <= end;) {
      string kind = Encoding.ASCII.GetString(d, p, 4);
      int n = (int)I32(d, p + 4), o = p + 8;
      if (o + n > end) break;
      if (kind == "fmt ") { format = I16(d, o); channels = I16(d, o + 2); bits = I16(d, o + 14); }
      p = o + n + (n & 1);
    }
    r.Metrics["format"] = format; r.Metrics["channels"] = channels; r.Metrics["bits"] = bits;
    if (format != 2 || channels != 1 || bits != 4) {
      Unsupported(r, "codec/channel", $"WAVE format {format} channels {channels} bits {bits}", $"fmt{format}/ch{channels}");
      return;
    }
    var w = new AdpcmWave(d);
    r.Status = Status.Ok; r.Cls = "msadpcm-mono";
    r.Metrics["rate"] = w.Rate;
    r.Metrics["blockAlign"] = w.BlockAlign;
    r.Metrics["samplesPerBlock"] = w.SamplesPerBlock;
    r.Metrics["samples"] = w.Samples.Length;
    r.Metrics["seconds"] = Math.Round(w.Samples.Length / (double)Math.Max(1, w.Rate), 3);
    r.Metrics["loops"] = w.Loops.Count;
  }

  // ---- XFS / ZON / SAR ---------------------------------------------------
  // 0.4.13 adds source-tree decoding for these containers. Classification keeps the
  // same rule: a schema envelope the reader does not advertise is unsupported, a
  // partially decoded object stream the reader claims to support is a failure.
  static void Xfs(Rec r, byte[] d) {
    XfsSchema schema;
    try { schema = new XfsSchema(d, 0); }
    catch (Exception ex) when (ex is InvalidDataException || ex is OverflowException || ex is ArgumentException) {
      Unsupported(r, "schema-envelope", "XFS schema: " + ex.Message, HeaderFacts("XFS", d));
      return;
    }
    var tree = new SourceTree(d, "xfs");
    var values = new XfsValues(tree, schema);
    values.ReadRoot(0, d.Length);
    r.Metrics["types"] = schema.Types.Count;
    r.Metrics["objects"] = values.Objects;
    r.Metrics["markers"] = values.Markers;
    r.Metrics["nodes"] = tree.Nodes.Count;
    r.Metrics["partial"] = values.Partial;
    if (values.Partial > 0) {
      // ReadRoot records the decode error on the opaque node it emitted; report that
      // text so a partial stream is attributable instead of one anonymous family.
      string cause = "";
      for (int i = tree.Nodes.Count - 1; i >= 0; i--) { if (tree.Nodes[i].status == "Opaque") { cause = tree.Nodes[i].value ?? ""; break; } }
      Fail(r, "partial", "XFS partial: " + cause, HeaderFacts("XFS", d));
      return;
    }
    r.Status = Status.Ok; r.Cls = "xfs" + BitConverter.ToUInt16(d, 4);
  }

  static void Zone(Rec r, byte[] d) {
    ZoneEnvelope zone;
    try { zone = new ZoneEnvelope(d); }
    catch (Exception ex) when (ex is InvalidDataException || ex is OverflowException || ex is ArgumentException || ex is DecoderFallbackException || ex is System.Text.DecoderFallbackException) {
      Unsupported(r, "envelope", "ZON: " + ex.Message, HeaderFacts("ZON", d));
      return;
    }
    r.Status = Status.Ok; r.Cls = "zon";
    r.Metrics["category"] = zone.Category;
    r.Metrics["layouts"] = zone.LayoutCount;
    r.Metrics["hasSchema"] = zone.Schema != null;
    r.Metrics["references"] = zone.References.Count;
  }

  static void SoundAreaCheck(Rec r, byte[] d) {
    SoundArea area;
    try { area = new SoundArea(d); }
    catch (Exception ex) when (ex is InvalidDataException || ex is OverflowException || ex is ArgumentException) {
      Unsupported(r, "version", "SAR: " + ex.Message, HeaderFacts("SAR", d));
      return;
    }
    r.Status = Status.Ok; r.Cls = "sar" + I32(d, 4);
    r.Metrics["stage"] = area.Stage;
    r.Metrics["area"] = area.Area;
    r.Metrics["references"] = area.References.Count;
  }

  // ---- EFL / EFS / EPV ----------------------------------------------------
  // 0.4.40 extends effect parameter decoding. The container envelope is decoded by
  // OtherResources; a rejected envelope is unsupported, not a parser defect.
  static void Effect(Rec r, byte[] d, string label) {
    try {
      var tree = OtherResources.Build(d);
      r.Status = Status.Ok; r.Cls = label.ToLowerInvariant();
      r.Metrics["nodes"] = tree.Nodes.Count;
      r.Metrics["paths"] = tree.Nodes.Count(n => n.resourcePath != null);
      var nodes=tree.Nodes.ToArray();string format=label=="EPV"?"epv":label;
      var graph=EffectRecordGraph.Build(d,nodes,format,label=="EFL"?EffectSourceGraph.Build(nodes):null);
      r.Metrics["typedEntries"]=graph.indices.Length;r.Metrics["typedBlocks"]=graph.blocks.Length;
      r.Metrics["typedCurves"]=graph.curves.Length;r.Metrics["typedKeys"]=graph.curves.Sum(x=>(long)x.keys.Length);
      r.Metrics["providerGroups"]=graph.providerGroups.Length;r.Metrics["providerEntries"]=graph.providerGroups.Sum(x=>(long)x.entries.Length);
      r.Metrics["sourceTreeFramed"]=graph.sourceTreeFramed;
    } catch (Exception ex) when (ex is InvalidDataException || ex is OverflowException || ex is ArgumentException) {
      Unsupported(r, "envelope", label + ": " + ex.Message, HeaderFacts(label, d));
    }
  }

  // ---- OMPP --------------------------------------------------------------
  static void Ompp(Rec r, byte[] d) {
    long v = I32(d, 4);
    r.Metrics["version"] = v; r.Metrics["length"] = d.Length;
    if (v != 69 || d.Length != 406) { Unsupported(r, "revision", "OMPP v" + v + " len" + d.Length, HeaderFacts("OMPP", d)); return; }
    var o = new ObjectParameters(d);
    r.Status = Status.Ok; r.Cls = "v69";
    r.Metrics["objectId"] = o.ObjectId;
    r.Metrics["hasModel"] = o.ModelHash != 0;
    r.Metrics["hasCollisionH"] = o.CollisionHHash != 0;
    r.Metrics["hasCollisionE"] = o.CollisionEHash != 0;
  int authored = 0;
  foreach (var reference in o.References) if (reference.Hash != 0) authored++;
  r.Metrics["authoredReferences"] = authored;
  r.Metrics["hasEffectProvider"] = o.EffectProvider.Hash != 0;
  r.Metrics["hasMotionList"] = o.Motion.Hash != 0;
  }
}
}
