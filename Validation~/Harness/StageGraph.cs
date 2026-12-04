using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace UnityMT.Validation {

// Stage dependency audit over the installed client.
// For every stage definition: which resources it references, whether they resolve
// in the archive set, whether they parse, and whether the architecture chain and
// the furnishing chain behave differently (the reported "props load, building
// does not" symptom).
internal static class StageGraph {

  internal sealed class Loc { internal int Archive; internal int Entry; internal uint Type; }

  // ---------------------------------------------------------------- index
  internal sealed class ResourceIndex {
    internal readonly List<string> Archives = new List<string>();
    internal readonly Dictionary<string, List<Loc>> Map = new Dictionary<string, List<Loc>>(StringComparer.OrdinalIgnoreCase);
    internal readonly Dictionary<string, HashSet<string>> ByStage = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
    internal int Unreadable;
    internal readonly List<string> Errors = new List<string>();

    internal static ResourceIndex Build(string nativePc) {
      var idx = new ResourceIndex();
      foreach (string f in Corpus.Enumerate(nativePc, "all")) {
        var a = Corpus.Index(nativePc, f);
        if (a.Error != null) { idx.Unreadable++; if (idx.Errors.Count < 40) idx.Errors.Add(a.Relative + ": " + a.Error); continue; }
        int id = idx.Archives.Count;
        idx.Archives.Add(f);
        for (int i = 0; i < a.Entries.Count; i++) {
          var e = a.Entries[i];
          if (!idx.Map.TryGetValue(e.Path, out var list)) idx.Map[e.Path] = list = new List<Loc>(2);
          list.Add(new Loc { Archive = id, Entry = i, Type = e.Type });
          string st = StageOf(e.Path);
          if (st != null) {
            if (!idx.ByStage.TryGetValue(st, out var stems)) idx.ByStage[st] = stems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            stems.Add(e.Path);
          }
        }
      }
      return idx;
    }
    static string StageOf(string stem) {
      string[] p = stem.Split('/');
      return p.Length >= 2 && p[0].Equals("scr", StringComparison.OrdinalIgnoreCase) ? p[1] : null;
    }
    internal bool Exists(string stem) => Map.ContainsKey(stem);
    internal IEnumerable<string> StageStems(string stage) => ByStage.TryGetValue(stage, out var s) ? (IEnumerable<string>)s : Enumerable.Empty<string>();
  }

  // --------------------------------------------------------------- access
  internal sealed class ArchiveCache {
    readonly Dictionary<int, byte[]> _bytes = new Dictionary<int, byte[]>();
    readonly Dictionary<int, Arc> _arcs = new Dictionary<int, Arc>();
    readonly List<int> _order = new List<int>();
    long _held;
    const long Budget = 320L << 20, MaxSingle = 160L << 20;
    readonly ResourceIndex _idx;
    internal ArchiveCache(ResourceIndex idx) { _idx = idx; }

    internal Arc Get(int id) {
      lock (_bytes) if (_arcs.TryGetValue(id, out var hit)) { _order.Remove(id); _order.Add(id); return hit; }
      string path = _idx.Archives[id];
      long length = new FileInfo(path).Length;
      byte[] raw = File.ReadAllBytes(path);
      var arc = new Arc(raw);
      if (length <= MaxSingle) {
        lock (_bytes) {
          if (_arcs.ContainsKey(id)) return _arcs[id];
          _bytes[id] = raw; _arcs[id] = arc; _order.Add(id); _held += raw.Length;
          while (_held > Budget && _order.Count > 1) {
            int evict = _order[0]; _order.RemoveAt(0);
            if (_bytes.TryGetValue(evict, out var b)) { _held -= b.Length; _bytes.Remove(evict); }
            _arcs.Remove(evict);
          }
        }
      }
      return arc;
    }
  }

  internal struct Found { internal byte[] Bytes; internal string Archive; internal string Error; }

  internal sealed class Resolver {
    readonly ResourceIndex _idx;
    readonly ArchiveCache _cache;
    readonly Dictionary<string, Found> _memo = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);
    internal Resolver(ResourceIndex idx, ArchiveCache cache) { _idx = idx; _cache = cache; }

    // wantExt disambiguates resources that share a stem (a MOD and its MRL do).
    internal Found Get(string stem, string wantExt) {
      if (stem == null) return new Found { Error = "no reference" };
      string key = stem + "|" + wantExt;
      lock (_memo) if (_memo.TryGetValue(key, out var cached)) return cached;
      var result = Resolve(stem, wantExt);
      lock (_memo) _memo[key] = result;
      return result;
    }

    Found Resolve(string stem, string wantExt) {
      if (!_idx.Map.TryGetValue(stem, out var locs)) return new Found { Error = "absent from corpus" };
      Found chosen = default;
      bool have = false;
      foreach (var loc in locs) {
        byte[] data;
        try {
          var arc = _cache.Get(loc.Archive);
          data = arc.Read(arc.Entries[loc.Entry]);
        } catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is OverflowException || ex is ArgumentException) { continue; }
        string ext = Arc.Extension(data, loc.Type);
        if (wantExt != null && !string.Equals(ext, wantExt, StringComparison.OrdinalIgnoreCase)) continue;
        if (!have) { chosen = new Found { Bytes = data, Archive = Relative(_idx.Archives[loc.Archive]) }; have = true; }
        else if (!Same(chosen.Bytes, data)) return new Found { Error = "ambiguous payloads across archives" };
      }
      return have ? chosen : new Found { Error = "no " + (wantExt ?? "payload") + " payload" };
    }

    static string Relative(string full) {
      int i = full.IndexOf("nativePC", StringComparison.OrdinalIgnoreCase);
      return i < 0 ? Path.GetFileName(full) : full.Substring(i + 9).Replace('\\', '/').TrimStart('/');
    }
    static bool Same(byte[] a, byte[] b) {
      if (a == null || b == null || a.Length != b.Length) return false;
      for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
      return true;
    }
  }

  // ---------------------------------------------------------------- facts
  internal sealed class ModelInfo {
    internal string Stem, Archive, Error;
    internal bool Found, Ok, Skeletal;
    internal int Groups, Vertices;
    internal bool MrlFound, MrlOk, MrlSameArchive;
    internal int Textures, MissingTextures;
  }

  internal sealed class ObjectInfo {
    internal string Id, Error, ModelStem, ModelArchive;
    internal uint ModelHash;
    internal bool ArcFound, OmppOk, HasModel, ModelFound, ModelOk, Skeletal;
    internal bool CollH, CollE, CollHOk, CollEOk;
  }

  internal sealed class SdlInfo {
    internal string Stem, Archive, Error;
    internal bool Found, Parsed;
    internal int Tracks, Objects;
    internal readonly List<string> Models = new List<string>();
    internal readonly List<string> Grass = new List<string>();
    internal readonly List<string> SkippedModels = new List<string>();
  }

  internal sealed class StageRecord {
    internal string Id, Definition = "none", DefinitionError;
    internal int RegionCount;
    internal string RenderResource;
    internal SdlInfo Render;
    internal int RenderModels, RenderOk, RenderSkeletal, RenderMissing, RenderNoMrl;
    internal int FilterFound, LightFound, CollisionsRequested, CollisionsFound, CollisionsParsed, NavFound;
    internal int LotsFound, LotsSupported, Placements, PlacementsOk, PlacementsSkeletal, PlacementsNoModel, PlacementsMissing;
    internal int TreePoints, TreeNodeIds, TreeModelsOk;
    internal int GrassResources, GrassParsed;
    internal readonly List<string> Notes = new List<string>();

    internal bool ArchitectureOk => Render != null && Render.Parsed && RenderOk > 0 && RenderOk == RenderModels - RenderSkeletal;
    internal bool PropsOk => LotsSupported > 0 && Placements > 0 && PlacementsOk == Placements;
  }

  // ---------------------------------------------------------------- engine
  internal sealed class Engine {
    internal readonly ResourceIndex Idx;
    internal readonly Resolver Res;
    readonly Dictionary<string, ModelInfo> _models = new Dictionary<string, ModelInfo>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, ObjectInfo> _objects = new Dictionary<string, ObjectInfo>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, SdlInfo> _sdls = new Dictionary<string, SdlInfo>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Layout> _lots = new Dictionary<string, Layout>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> _lotErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, PlantTree> _plts = new Dictionary<string, PlantTree>(StringComparer.OrdinalIgnoreCase);
    internal readonly string Rom;

    internal Engine(ResourceIndex idx, Resolver res, string rom) { Idx = idx; Res = res; Rom = rom; }

    internal ModelInfo ModelOf(string stem) {
      if (stem == null) return new ModelInfo { Error = "no reference" };
      if (_models.TryGetValue(stem, out var hit)) return hit;
      var mi = new ModelInfo { Stem = stem };
      var mod = Res.Get(stem, ".mtmod");
      if (mod.Bytes == null) { mi.Error = mod.Error; }
      else {
        mi.Found = true; mi.Archive = mod.Archive;
        try {
          var m = new Model(mod.Bytes);
          mi.Ok = true; mi.Groups = m.Groups.Length; mi.Vertices = m.Positions.Length / 3;
        } catch (Exception ex) { mi.Error = ex.Message; mi.Skeletal = ex.Message.IndexOf("unskinned", StringComparison.OrdinalIgnoreCase) >= 0; }
      }
      var mrl = Res.Get(stem, ".mrl");
      mi.MrlFound = mrl.Bytes != null;
      if (mrl.Bytes != null) {
        mi.MrlSameArchive = string.Equals(mrl.Archive, mi.Archive, StringComparison.OrdinalIgnoreCase);
        try {
          var md = new MaterialData(mrl.Bytes);
          mi.MrlOk = true;
          mi.Textures = md.Textures.Length;
          int missing = 0;
          foreach (string t in md.Textures) if (!Idx.Exists(t.Replace('\\', '/'))) missing++;
          mi.MissingTextures = missing;
        } catch (Exception ex) { mi.Error = (mi.Error == null ? "" : mi.Error + "; ") + "mrl: " + ex.Message; }
      }
      _models[stem] = mi;
      return mi;
    }

    internal SdlInfo SdlOf(string stem) {
      if (stem == null) return new SdlInfo { Stem = null, Error = "no reference" };
      if (_sdls.TryGetValue(stem, out var hit)) return hit;
      var si = new SdlInfo { Stem = stem };
      var f = Res.Get(stem, ".sdl");
      if (f.Bytes == null) { si.Error = f.Error; _sdls[stem] = si; return si; }
      si.Found = true; si.Archive = f.Archive;
      try {
        var s = new Scheduler(f.Bytes);
        si.Parsed = true; si.Tracks = s.Tracks.Length;
        foreach (var t in s.Tracks) {
          if (t.Kind == 2) si.Objects++;
          if (t.Name == "mpGrass" && t.Resource != null && t.ResourceType == 0x2739b57cu) si.Grass.Add(t.Resource.Replace('\\', '/'));
          if (t.Name == "mpModel" && t.Resource != null) {
            if (t.ResourceType == 0x58a15856u) si.Models.Add(t.Resource.Replace('\\', '/'));
            else si.SkippedModels.Add(t.Resource + " (type 0x" + t.ResourceType.ToString("x8") + ")");
          }
        }
      } catch (Exception ex) { si.Error = ex.Message; }
      _sdls[stem] = si;
      return si;
    }

    internal ObjectInfo ObjectOf(string id) {
      if (_objects.TryGetValue(id, out var hit)) return hit;
      var oi = new ObjectInfo { Id = id };
      string path = Path.Combine(Rom, "om", id + ".arc");
      if (!File.Exists(path)) { oi.Error = "object archive absent"; _objects[id] = oi; return oi; }
      oi.ArcFound = true;
      byte[] bytes;
      try { bytes = File.ReadAllBytes(path); } catch (IOException ex) { oi.Error = ex.Message; _objects[id] = oi; return oi; }
      Arc arc;
      try { arc = new Arc(bytes); } catch (Exception ex) { oi.Error = "arc: " + ex.Message; _objects[id] = oi; return oi; }

      // Object archives open with the OMPP record (obj/om/ompp/omp<id>). Only the
      // OMPP, primary model and two collision payloads are decompressed: the rest
      // of the archive is effect textures and shader data.
      Arc.Entry ompp = null;
      foreach (var e in arc.Entries) {
        if (e.Path.StartsWith("obj/om/ompp/", StringComparison.OrdinalIgnoreCase)) { ompp = e; break; }
      }
      ObjectParameters obj = null;
      if (ompp != null) {
        try {
          byte[] d = arc.Read(ompp);
          if (Audit.Detect(d) == "OMPP") { obj = new ObjectParameters(d); oi.OmppOk = true; }
        } catch (Exception) { }
      }
      if (obj == null) { oi.Error = "no OMPP"; _objects[id] = oi; return oi; }

      oi.HasModel = obj.ModelHash != 0;
      oi.ModelHash = obj.ModelHash;
      var wanted = new List<uint>();
      if (oi.HasModel) wanted.Add(obj.ModelHash);
      if (obj.CollisionHHash != 0) wanted.Add(obj.CollisionHHash);
      if (obj.CollisionEHash != 0) wanted.Add(obj.CollisionEHash);
      var matches = new Dictionary<uint, List<(Arc.Entry e, byte[] d)>>();
      foreach (var e in arc.Entries) {
        uint hash = Bin.NameHash(e.Path.Replace('/', '\\'));
        if (!wanted.Contains(hash)) continue;
        byte[] d;
        try { d = arc.Read(e); } catch (Exception) { continue; }
        if (!matches.TryGetValue(hash, out var list)) matches[hash] = list = new List<(Arc.Entry, byte[])>();
        list.Add((e, d));
      }

      if (oi.HasModel && matches.TryGetValue(obj.ModelHash, out var models)) {
        var model = models.Where(m => Audit.Detect(m.d) == "MOD").ToList();
        if (model.Count == 1) {
          oi.ModelFound = true; oi.ModelStem = model[0].e.Path;
          try { var m = new Model(model[0].d); oi.ModelOk = true; }
          catch (Exception ex) { oi.Skeletal = ex.Message.IndexOf("unskinned", StringComparison.OrdinalIgnoreCase) >= 0; oi.Error = ex.Message; }
        } else oi.Error = model.Count == 0 ? "primary model not in archive" : "ambiguous primary model";
      }
      uint[] hashes = { obj.CollisionHHash, obj.CollisionEHash };
      for (int i = 0; i < 2; i++) {
        if (hashes[i] == 0) continue;
        bool found = matches.TryGetValue(hashes[i], out var list);
        bool ok = false;
        if (found) {
          var sbc = list.Where(m => Audit.Detect(m.d) == "SBC").ToList();
          if (sbc.Count == 1) { try { new Collision(sbc[0].d); ok = true; } catch (Exception) { } }
        }
        if (i == 0) { oi.CollH = found; oi.CollHOk = ok; } else { oi.CollE = found; oi.CollEOk = ok; }
      }
      _objects[id] = oi;
      return oi;
    }

    internal Layout LotOf(string stem) {
      if (_lots.TryGetValue(stem, out var hit)) return hit;
      var f = Res.Get(stem, ".lot");
      Layout l = null;
      if (f.Bytes == null) _lotErrors[stem] = f.Error;
      else {
        try { l = new Layout(f.Bytes); } catch (Exception ex) { _lotErrors[stem] = ex.Message; }
      }
      if (l != null) _lots[stem] = l;
      return l;
    }
    internal string LotError(string stem) => _lotErrors.TryGetValue(stem, out var e) ? e : "unreadable";

    internal PlantTree PltOf(string stem) {
      if (_plts.TryGetValue(stem, out var hit)) return hit;
      var f = Res.Get(stem, ".plt");
      if (f.Bytes == null) return null;
      try { var p = new PlantTree(f.Bytes); _plts[stem] = p; return p; } catch (Exception) { return null; }
    }
  }

  // ------------------------------------------------------------------ run
  // Per-stage view of the corpus audit: which resources of which kind exist and
  // what the parser said about them. Driving stage discovery from the audit keeps
  // the stage pass off the texture payloads and consistent with the corpus pass.
  internal sealed class AuditEntry { internal string Path, Kind, Status, Cls; internal long Size; }

  internal sealed class AuditBucket {
    internal readonly Dictionary<string, List<AuditEntry>> ByStage = new Dictionary<string, List<AuditEntry>>(StringComparer.OrdinalIgnoreCase);
    internal readonly Dictionary<string, AuditEntry> ByPath = new Dictionary<string, AuditEntry>(StringComparer.OrdinalIgnoreCase);
    internal int Records;

    internal static AuditBucket Load(string jsonl) {
      var bucket = new AuditBucket();
      if (jsonl == null || !File.Exists(jsonl)) return bucket;
      foreach (string line in File.ReadLines(jsonl)) {
        if (line.Length < 40 || line.IndexOf("\"status\":\"ok\"", StringComparison.Ordinal) < 0 &&
            line.IndexOf("\"status\":\"unsupported\"", StringComparison.Ordinal) < 0 &&
            line.IndexOf("\"status\":\"fail\"", StringComparison.Ordinal) < 0) continue;
        try {
          using var doc = System.Text.Json.JsonDocument.Parse(line);
          var root = doc.RootElement;
          var entry = new AuditEntry {
            Path = root.GetProperty("path").GetString(),
            Kind = root.GetProperty("kind").GetString(),
            Status = root.GetProperty("status").GetString(),
            Cls = root.GetProperty("class").GetString(),
            Size = root.GetProperty("size").GetInt64(),
          };
          string[] parts = entry.Path.Split('/');
          if (parts.Length < 3 || !parts[0].Equals("scr", StringComparison.OrdinalIgnoreCase)) continue;
          if (!bucket.ByStage.TryGetValue(parts[1], out var list)) bucket.ByStage[parts[1]] = list = new List<AuditEntry>();
          list.Add(entry);
          bucket.ByPath[entry.Path] = entry;
          bucket.Records++;
        } catch (Exception) { }
      }
      return bucket;
    }

    internal IEnumerable<AuditEntry> Of(string stage, string kind) =>
      ByStage.TryGetValue(stage, out var list) ? list.Where(e => e.Kind == kind) : Enumerable.Empty<AuditEntry>();

    internal IEnumerable<AuditEntry> AllOfKind(string kind) => ByPath.Values.Where(e => e.Kind == kind);
  }

  internal static int Run(string nativePc, string outDir) {
    var sw = System.Diagnostics.Stopwatch.StartNew();
    string rom = Path.Combine(nativePc, "rom");
    string auditPath = Path.Combine(outDir, "audit-all.jsonl");
    var audit = AuditBucket.Load(auditPath);
    Console.WriteLine($"audit bucket: {audit.Records} resource records across {audit.ByStage.Count} stage names ({sw.Elapsed.TotalSeconds:F1}s)");

    var idx = ResourceIndex.Build(nativePc);
    Console.WriteLine($"index: {idx.Archives.Count} archives, {idx.Map.Count} resource paths, {idx.Unreadable} unreadable ({sw.Elapsed.TotalSeconds:F1}s)");
    var engine = new Engine(idx, new Resolver(idx, new ArchiveCache(idx)), rom);

    var stages = new List<string>();
    string stageRoot = Path.Combine(rom, "stage");
    if (Directory.Exists(stageRoot)) {
      foreach (string dir in Directory.GetDirectories(stageRoot)) {
        string id = Path.GetFileName(dir);
        if (id.Length != 6 || !id.StartsWith("st", StringComparison.OrdinalIgnoreCase)) continue;
        if (!id.Skip(2).All(char.IsDigit)) continue;
        if (!File.Exists(Path.Combine(dir, id + ".arc"))) continue;
        stages.Add(id);
      }
    }
    stages.Sort(StringComparer.Ordinal);
    Console.WriteLine($"{stages.Count} stage definitions with a main archive");

    var records = new List<StageRecord>();
    int n = 0;
    foreach (string id in stages) {
      records.Add(Analyse(engine, rom, id, audit));
      if (++n % 50 == 0) Console.Error.WriteLine($"[{sw.Elapsed:mm\\:ss}] {n}/{stages.Count} stages");
    }

    WriteJson(records, Path.Combine(outDir, "stages.json"));
    Console.WriteLine(Summarise(records, sw.Elapsed.TotalSeconds));
    return 0;
  }

  static StageRecord Analyse(Engine engine, string rom, string id, AuditBucket audit) {
    var r = new StageRecord { Id = id };
    string mainArc = Path.Combine(rom, "stage", id, id + ".arc");
    byte[] bytes;
    try { bytes = File.ReadAllBytes(mainArc); } catch (Exception ex) { r.DefinitionError = "main archive: " + ex.Message; return r; }
    Arc arc;
    try { arc = new Arc(bytes); } catch (Exception ex) { r.DefinitionError = "main archive: " + ex.Message; return r; }

    StageInfo sti = null; StageJoints sja = null;
    foreach (var e in arc.Entries) {
      if (!string.Equals(Path.GetFileName(e.Path), id, StringComparison.OrdinalIgnoreCase)) continue;
      byte[] d;
      try { d = arc.Read(e); } catch (Exception) { continue; }
      string kind = Audit.Detect(d);
      if (kind == "STI" && sti == null) { try { sti = new StageInfo(d); r.Definition = "STI"; } catch (Exception ex) { r.DefinitionError = "STI: " + ex.Message; } }
      if (kind == "SJA" && sja == null) { try { sja = new StageJoints(d); r.Definition = "SJA"; } catch (Exception ex) { r.DefinitionError = "SJA: " + ex.Message; } }
    }
    if (sti == null && sja == null) {
      if (r.DefinitionError == null) r.DefinitionError = "no sti/sja resource named " + id;
      return r;
    }

    // ---- render schedulers -------------------------------------------
    var renderStems = new List<string>();
    // The importer prefers the stage joints when a stage has both definitions, so the
    // audit must follow the same rule or it measures a path the importer never takes.
    if (sti != null && sja != null) r.Notes.Add("stage has both STI and SJA; SJA path measured");
    if (sti != null && sja == null) {
      if (!string.IsNullOrEmpty(sti.Model)) renderStems.Add(sti.Model.Replace('\\', '/'));
      r.FilterFound = !string.IsNullOrEmpty(sti.Filter) && engine.Idx.Exists(sti.Filter.Replace('\\', '/')) ? 1 : 0;
      r.LightFound = !string.IsNullOrEmpty(sti.Light) && engine.Idx.Exists(sti.Light.Replace('\\', '/')) ? 1 : 0;
      r.NavFound = !string.IsNullOrEmpty(sti.Navigation) && engine.Idx.Exists(sti.Navigation.Replace('\\', '/')) ? 1 : 0;
      r.CollisionsRequested = sti.Collisions.Count(c => !string.IsNullOrEmpty(c));
      foreach (string c in sti.Collisions) {
        if (string.IsNullOrEmpty(c)) continue;
        string stem = c.Replace('\\', '/');
        var f = engine.Res.Get(stem, ".sbc");
        if (f.Bytes == null) continue;
        r.CollisionsFound++;
        try { new Collision(f.Bytes); r.CollisionsParsed++; } catch (Exception) { r.Notes.Add("collision rejected: " + stem); }
      }
      var stemSet = new List<string>();
      foreach (string stem in renderStems) { if (!stemSet.Contains(stem)) stemSet.Add(stem); r.Render = engine.SdlOf(stem); r.RenderResource = stem; break; }
    } else {
      r.RegionCount = sja.Regions.Length;
      var perRegion = new List<string>();
      foreach (var region in sja.Regions) {
        if (string.IsNullOrEmpty(region.Model)) continue;
        string stem = region.Model.Replace('\\', '/');
        perRegion.Add(stem);
        if (r.Render == null) { r.Render = engine.SdlOf(stem); r.RenderResource = stem; }
        r.CollisionsRequested += region.Collision.Count(c => !string.IsNullOrEmpty(c));
        foreach (string c in region.Collision) {
          if (string.IsNullOrEmpty(c)) continue;
          var f = engine.Res.Get(c.Replace('\\', '/'), ".sbc");
          if (f.Bytes == null) continue;
          r.CollisionsFound++;
          try { new Collision(f.Bytes); r.CollisionsParsed++; } catch (Exception) { }
        }
        if (!string.IsNullOrEmpty(region.Metadata)) {
          var plt = engine.PltOf(region.Metadata.Replace('\\', '/'));
          if (plt != null) { r.TreePoints += plt.Points.Length; r.TreeNodeIds += plt.Points.Select(p => p.Id).Distinct().Count(); }
        }
        if (!string.IsNullOrEmpty(region.Light) && engine.Idx.Exists(region.Light.Replace('\\', '/'))) r.LightFound++;
      }
      // Every distinct region scheduler contributes to the architecture closure.
      foreach (string stem in perRegion.Distinct(StringComparer.OrdinalIgnoreCase)) {
        var s = engine.SdlOf(stem);
        if (!s.Parsed) continue;
        foreach (string m in s.Models) if (!r.Render.Models.Contains(m)) r.Render.Models.Add(m);
        foreach (string m in s.SkippedModels) if (!r.Render.SkippedModels.Contains(m)) r.Render.SkippedModels.Add(m);
      }
      r.GrassResources = engine.Idx.StageStems(id).Count(s => s.IndexOf("/grs/", StringComparison.OrdinalIgnoreCase) >= 0);
      // 0.4.9 drives grass from the render scheduler's mpGrass tracks, so resolve
      // them the same way and record whether each payload parses.
      foreach (string g in (r.Render?.Grass ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase)) {
        r.GrassResources++;
        var found = engine.Res.Get(g, ".grs");
        if (found.Bytes == null) continue;
        try { new Grass(found.Bytes); r.GrassParsed++; } catch (Exception) { }
      }
    }

    if (r.Render != null) {
      foreach (string m in r.Render.Models) {
        r.RenderModels++;
        var mi = engine.ModelOf(m);
        if (mi.Ok) { r.RenderOk++; if (!mi.MrlFound) r.RenderNoMrl++; }
        else if (mi.Skeletal) r.RenderSkeletal++;
        else { r.RenderMissing++; if (r.Notes.Count < 24) r.Notes.Add("render model " + (mi.Found ? "rejected" : "missing") + ": " + m + (mi.Error != null ? " (" + mi.Error + ")" : "")); }
      }
    }

    // ---- furnishing layouts ------------------------------------------
    // Layout resources live under the stage's etc/ directory with the stage stem
    // prefix; the corpus audit already classified every one of them.
    var lotStems = audit.Of(id, "LOT").Select(e => e.Path).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.Ordinal).ToList();
    var ids = new HashSet<string>(StringComparer.Ordinal);
    var perLot = new List<(string stem, Layout layout)>();
    foreach (string stem in lotStems) {
      var verdict = audit.ByPath.TryGetValue(stem, out var entry) ? entry : null;
      if (verdict != null && verdict.Status != "ok") { r.LotsFound++; if (r.Notes.Count < 40) r.Notes.Add("layout variant unsupported: " + stem); continue; }
      var l = engine.LotOf(stem);
      if (l == null) { if (r.Notes.Count < 40) r.Notes.Add("layout unreadable: " + stem + " (" + engine.LotError(stem) + ")"); continue; }
      r.LotsFound++;
      if (!l.Supported) { if (r.Notes.Count < 40) r.Notes.Add("layout variant unsupported: " + stem); continue; }
      if (l.Placements.Length == 0) continue;
      r.LotsSupported++;
      r.Placements += l.Placements.Length;
      foreach (var p in l.Placements) ids.Add(p.ObjectId);
      perLot.Add((stem, l));
    }
    foreach (string oid in ids) {
      var oi = engine.ObjectOf(oid);
      if (!oi.HasModel) r.PlacementsNoModel++;
      else if (oi.Skeletal) r.PlacementsSkeletal++;
      else if (!oi.ModelFound || !oi.ModelOk) r.PlacementsMissing++;
    }
    // Placements resolved = placements whose object resolves to a parseable static model.
    foreach (var (stem, layout) in perLot)
      foreach (var p in layout.Placements) {
        var oi = engine.ObjectOf(p.ObjectId);
        if (oi.HasModel && oi.ModelFound && oi.ModelOk) r.PlacementsOk++;
      }
    // tree models
    if (r.TreeNodeIds > 0) {
      var pltStems = sja == null ? new List<string>() : sja.Regions.Select(x => x.Metadata).Where(x => !string.IsNullOrEmpty(x)).Select(x => x.Replace('\\', '/')).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
      foreach (string stem in pltStems) {
        var plt = engine.PltOf(stem);
        if (plt == null) continue;
        foreach (uint pid in plt.Points.Select(p => p.Id).Distinct()) {
          var oi = engine.ObjectOf("om" + pid.ToString("D6"));
          if (oi.HasModel && oi.ModelFound && oi.ModelOk) r.TreeModelsOk++;
        }
      }
    }
    return r;
  }

  // ----------------------------------------------------------------- out
  static string E(string s) {
    if (s == null) return "null";
    var sb = new StringBuilder(s.Length + 8);
    sb.Append('"');
    foreach (char c in s) {
      if (c == '"' || c == '\\') sb.Append('\\').Append(c);
      else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
      else sb.Append(c);
    }
    sb.Append('"');
    return sb.ToString();
  }

  static void WriteJson(List<StageRecord> records, string path) {
    var sb = new StringBuilder(1 << 20);
    sb.Append("{\n  \"stages\": [\n");
    for (int i = 0; i < records.Count; i++) {
      var r = records[i];
      sb.Append("    {\"id\": ").Append(E(r.Id))
        .Append(", \"definition\": ").Append(E(r.Definition))
        .Append(", \"definitionError\": ").Append(E(r.DefinitionError))
        .Append(", \"regions\": ").Append(r.RegionCount)
        .Append(", \"render\": ").Append(E(r.RenderResource))
        .Append(", \"renderParsed\": ").Append(r.Render != null && r.Render.Parsed ? "true" : "false")
        .Append(", \"renderModels\": ").Append(r.RenderModels)
        .Append(", \"renderOk\": ").Append(r.RenderOk)
        .Append(", \"renderSkeletal\": ").Append(r.RenderSkeletal)
        .Append(", \"renderMissing\": ").Append(r.RenderMissing)
        .Append(", \"renderNoMrl\": ").Append(r.RenderNoMrl)
        .Append(", \"filter\": ").Append(r.FilterFound)
        .Append(", \"light\": ").Append(r.LightFound)
        .Append(", \"nav\": ").Append(r.NavFound)
        .Append(", \"collisions\": ").Append(r.CollisionsRequested)
        .Append(", \"collisionsFound\": ").Append(r.CollisionsFound)
        .Append(", \"collisionsParsed\": ").Append(r.CollisionsParsed)
        .Append(", \"lotsFound\": ").Append(r.LotsFound)
        .Append(", \"lotsSupported\": ").Append(r.LotsSupported)
        .Append(", \"placements\": ").Append(r.Placements)
        .Append(", \"placementsOk\": ").Append(r.PlacementsOk)
        .Append(", \"placementsSkeletal\": ").Append(r.PlacementsSkeletal)
        .Append(", \"placementsNoModel\": ").Append(r.PlacementsNoModel)
        .Append(", \"placementsMissing\": ").Append(r.PlacementsMissing)
        .Append(", \"treePoints\": ").Append(r.TreePoints)
        .Append(", \"treeModelsOk\": ").Append(r.TreeModelsOk)
        .Append(", \"grassResources\": ").Append(r.GrassResources).Append(", \"grassParsed\": ").Append(r.GrassParsed)
        .Append(", \"architectureOk\": ").Append(r.ArchitectureOk ? "true" : "false")
        .Append(", \"propsOk\": ").Append(r.PropsOk ? "true" : "false")
        .Append(", \"notes\": [").Append(string.Join(", ", r.Notes.Select(E))).Append("]}");
      sb.Append(i + 1 < records.Count ? ",\n" : "\n");
    }
    sb.Append("  ]\n}\n");
    File.WriteAllText(path, sb.ToString());
  }

  static string Summarise(List<StageRecord> records, double elapsed) {
    var sb = new StringBuilder();
    int withDef = records.Count(r => r.Definition != "none");
    int sti = records.Count(r => r.Definition == "STI"), sja = records.Count(r => r.Definition == "SJA");
    int archOk = records.Count(r => r.ArchitectureOk);
    int propsOk = records.Count(r => r.PropsOk);
    int both = records.Count(r => r.ArchitectureOk && r.PropsOk);
    int propsOnly = records.Count(r => r.PropsOk && !r.ArchitectureOk);
    int archOnly = records.Count(r => r.ArchitectureOk && !r.PropsOk);
    sb.AppendLine();
    sb.AppendLine($"stages: {records.Count} total, {withDef} with a parsed definition ({sti} STI, {sja} SJA, {records.Count - withDef} none)");
    sb.AppendLine($"architecture closure ok : {archOk}");
    sb.AppendLine($"furnishing closure ok   : {propsOk}");
    sb.AppendLine($"both ok                 : {both}");
    sb.AppendLine($"props ok, architecture NOT ok : {propsOnly}");
    sb.AppendLine($"architecture ok, props NOT ok : {archOnly}");
    sb.AppendLine($"render model totals: {records.Sum(r => r.RenderModels)} declared, {records.Sum(r => r.RenderOk)} parsed, {records.Sum(r => r.RenderSkeletal)} skeletal, {records.Sum(r => r.RenderMissing)} missing/rejected");
    sb.AppendLine($"placements: {records.Sum(r => r.Placements)} declared, {records.Sum(r => r.PlacementsOk)} resolved, {records.Sum(r => r.PlacementsSkeletal)} skeletal, {records.Sum(r => r.PlacementsNoModel)} no model, {records.Sum(r => r.PlacementsMissing)} missing");
    sb.AppendLine($"elapsed: {elapsed:F1}s");
    if (propsOnly > 0) {
      sb.AppendLine("stages where furnishings resolve but architecture does not:");
      foreach (var r in records.Where(x => x.PropsOk && !x.ArchitectureOk).Take(40))
        sb.AppendLine($"  {r.Id}: render={r.RenderResource ?? "(none)"} parsed={r.Render != null && r.Render.Parsed} models={r.RenderModels} ok={r.RenderOk} skeletal={r.RenderSkeletal} missing={r.RenderMissing} placements={r.Placements}/{r.PlacementsOk}");
    }
    return sb.ToString();
  }
}
}
