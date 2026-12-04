using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace UnityMT.Validation {

// Per-placement dependency audit over every supported LOT in the corpus.
// Each unresolved placement gets exactly one primary reason, traced through the
// object archive rather than inferred from a failed lookup.
internal static class PlacementAudit {

  internal sealed class Result {
    internal string Stage, Lot, Object;
    internal int Index, Type;
    internal string Status = "unknown", Reason = "unknown", Evidence = "";
    internal string ModelStem = "";
    internal string Mod = "", Mrl = "";
    internal int TexturesMissing = -1;
    internal bool HasEffect, HasAudio, HasMotion, InSiteTable;
  }

  sealed class ObjectEvidence {
    internal bool ArcFound, HasOmpp, HasModelHash;
    internal string ModelStem;
    internal int Mods, Sbcs, Textures;
    internal bool HasEffectPaths, HasAudioPaths, HasMotionPaths;
    internal string ReadError;
  }

  internal static int Run(string nativePc, string outDir, string auditPath) {
    var sw = System.Diagnostics.Stopwatch.StartNew();
    string rom = Path.Combine(nativePc, "rom");
    var audit = StageGraph.AuditBucket.Load(auditPath);
    var idx = StageGraph.ResourceIndex.Build(nativePc);
    var engine = new StageGraph.Engine(idx, new StageGraph.Resolver(idx, new StageGraph.ArchiveCache(idx)), rom);
    Console.WriteLine($"index: {idx.Archives.Count} archives; LOT ok records: {audit.AllOfKind("LOT").Count(r => r.Status == "ok")} ({sw.Elapsed.TotalSeconds:F1}s)");

    var siteIds = LoadSiteIds(rom);
    Console.WriteLine($"site tables: {siteIds.Count} object ids referenced ({sw.Elapsed.TotalSeconds:F1}s)");

    var lots = audit.AllOfKind("LOT").Where(r => r.Status == "ok").Select(r => r.Path)
      .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.Ordinal).ToList();
    Console.WriteLine($"{lots.Count} supported layouts to walk");

    var evidence = new Dictionary<string, ObjectEvidence>(StringComparer.OrdinalIgnoreCase);
    var results = new List<Result>();
    int n = 0;
    foreach (string lot in lots) {
      var layout = engine.LotOf(lot);
      if (layout == null || !layout.Supported) continue;
      string stage = StageOf(lot);
      foreach (var p in layout.Placements) {
        var r = new Result { Stage = stage, Lot = lot, Index = p.Index, Type = p.Type, Object = p.ObjectId };
        Classify(rom, engine, evidence, siteIds, p.ObjectId, r);
        if (r.Status != "resolved") r.Status = "unresolved";
        results.Add(r);
      }
      if (++n % 2000 == 0) Console.Error.WriteLine($"[{sw.Elapsed:mm\\:ss}] {n}/{lots.Count} layouts, {results.Count} placements");
    }

    string jsonl = Path.Combine(outDir, "placements.jsonl");
    using (var w = new StreamWriter(jsonl, false, new UTF8Encoding(false), 1 << 20)) {
      foreach (var r in results) w.WriteLine(Line(r));
    }
    WriteSummary(Path.Combine(outDir, "placement-summary.json"), results, sw.Elapsed.TotalSeconds);
    Console.WriteLine($"placements: {results.Count}; elapsed {sw.Elapsed.TotalSeconds:F1}s -> {jsonl}");
    return 0;
  }

  static string StageOf(string stem) {
    string[] p = stem.Split('/');
    return p.Length >= 2 ? p[1] : "(root)";
  }

  // Object ids referenced by the gameplay site tables. Presence here is evidence that
  // an object without a model is a gameplay actor, not a lost model reference.
  static HashSet<string> LoadSiteIds(string rom) {
    var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string dir = Path.Combine(rom, "site");
    if (!Directory.Exists(dir)) return ids;
    var matcher = new System.Text.RegularExpressions.Regex("om[0-9]{6}");
    foreach (string file in Directory.GetFiles(dir, "*.arc")) {
      try {
        var arc = new Arc(File.ReadAllBytes(file));
        foreach (var e in arc.Entries) {
          byte[] d;
          try { d = arc.Read(e); } catch (Exception) { continue; }
          foreach (System.Text.RegularExpressions.Match m in matcher.Matches(Encoding.ASCII.GetString(d)))
            ids.Add(m.Value);
        }
      } catch (Exception) { }
    }
    return ids;
  }

  static ObjectEvidence EvidenceFor(string rom, Dictionary<string, ObjectEvidence> cache, string id) {
    if (cache.TryGetValue(id, out var hit)) return hit;
    var ev = new ObjectEvidence();
    string path = Path.Combine(rom, "om", id + ".arc");
    if (!File.Exists(path)) { ev.ReadError = "object archive absent: rom/om/" + id + ".arc"; cache[id] = ev; return ev; }
    ev.ArcFound = true;
    try {
      var arc = new Arc(File.ReadAllBytes(path));
      foreach (var e in arc.Entries) {
        string p = e.Path;
        string lower = p.ToLowerInvariant();
        if (lower.StartsWith("obj/om/ompp/")) { ev.HasOmpp = true; continue; }
        if (lower.Contains("/model/")) {
          if (lower.Contains("_bm") || lower.Contains("_nm") || lower.Contains("_cm") || lower.Contains("_pm")) ev.Textures++;
          else ev.Mods++;
        }
        if (lower.Contains("/collision/")) ev.Sbcs++;
        if (lower.Contains("effect/efl/")) ev.HasEffectPaths = true;
        if (lower.Contains("/sound/") || lower.StartsWith("sound/")) ev.HasAudioPaths = true;
        if (lower.Contains("/anim/") || lower.Contains("motion") || lower.Contains("_lmt")) ev.HasMotionPaths = true;
      }
    } catch (Exception ex) { ev.ReadError = ex.Message; }
    cache[id] = ev;
    return ev;
  }

  static void Classify(string rom, StageGraph.Engine engine, Dictionary<string, ObjectEvidence> cache,
                       HashSet<string> siteIds, string objectId, Result r) {
    var ev = EvidenceFor(rom, cache, objectId);
    r.HasEffect = ev.HasEffectPaths;
    r.HasAudio = ev.HasAudioPaths;
    r.HasMotion = ev.HasMotionPaths;
    r.InSiteTable = siteIds.Contains(objectId);
    if (!ev.ArcFound) {
      r.Reason = "missing-object-definition";
      r.Evidence = ev.ReadError;
      return;
    }
    if (!ev.HasOmpp) {
      r.Reason = "missing-object-definition";
      r.Evidence = "archive has no OMPP record (" + ev.Mods + " model entries, " + ev.Textures + " texture entries)";
      return;
    }

    var oi = engine.ObjectOf(objectId);
    if (!oi.OmppOk) {
      r.Reason = "missing-object-definition";
      r.Evidence = "OMPP parse failed: " + oi.Error;
      return;
    }
    if (!oi.HasModel) {
      // No model hash is a property of the object, not a lookup failure. Classify by
      // what the archive actually contains, and by site-table membership.
      string contents = ev.Mods + " model, " + ev.Sbcs + " collision, " + ev.Textures + " texture entries";
      if (ev.HasEffectPaths) { r.Reason = "environmental-effect"; r.Evidence = "ModelHash=0; effect payload paths present; " + contents; }
      else if (ev.HasAudioPaths) { r.Reason = "audio-only"; r.Evidence = "ModelHash=0; sound payload paths present; " + contents; }
      else if (ev.HasMotionPaths) { r.Reason = "animated-object"; r.Evidence = "ModelHash=0; motion payload paths present; " + contents; }
      else if (ev.Mods + ev.Sbcs + ev.Textures == 0) {
        // Defined object with no visual, collision, texture or audio payload of its own.
        // Not a lookup failure: the archive holds nothing but the parameter record.
        r.Reason = "model-less-object";
        r.Evidence = "ModelHash=0; archive holds only the OMPP record";
      }
      else { r.Reason = "model-less-object"; r.Evidence = "ModelHash=0; archive holds " + contents; }
      return;
    }
    if (!oi.ModelFound) {
      r.Reason = "missing-model-resource";
      r.Evidence = "ModelHash=0x" + oi.ModelHash.ToString("X8") + " has no matching MOD in " + (ev.Mods == 1 ? "a single-model archive (lookup mismatch)" : ev.Mods + " model entries");
      if (ev.Mods == 1) r.Reason = "resource-lookup-mismatch";
      return;
    }
    r.ModelStem = oi.ModelStem;
    if (oi.Skeletal) { r.Reason = "skeletal-model"; r.Evidence = (oi.Error ?? "bones>0") + (ev.HasMotionPaths ? "; motion payload present" : "; no motion payload"); r.Mod = "skinned"; return; }
    if (!oi.ModelOk) {
      r.Mod = "fail";
      r.Reason = (oi.Error ?? "").IndexOf("layout hash", StringComparison.OrdinalIgnoreCase) >= 0
        ? "unsupported-mod-variant" : "model-parse-failure";
      r.Evidence = oi.Error ?? "MOD rejected";
      return;
    }
    r.Mod = "ok";
    if (ev.HasMotionPaths && ev.Mods > 0) { r.Reason = "animated-object"; r.Evidence = "MOD parses; motion payload paths present"; }

    var mi = engine.ModelOf(oi.ModelStem);
    if (!mi.MrlFound) { r.Reason = "missing-material"; r.Evidence = "MOD parses; no MRL beside it"; r.Mrl = "missing"; return; }
    if (!mi.MrlOk) { r.Reason = "material-parse-failure"; r.Evidence = mi.Error ?? "MRL rejected"; r.Mrl = "fail"; return; }
    r.Mrl = "ok";
    if (mi.MissingTextures > 0) {
      r.Reason = "missing-texture";
      r.Evidence = mi.MissingTextures + " of " + mi.Textures + " texture references unresolved";
      r.TexturesMissing = mi.MissingTextures;
      return;
    }
    r.Status = "resolved"; r.Reason = "resolved"; r.Evidence = "";
  }

  static string Line(Result r) {
    var sb = new StringBuilder(320);
    sb.Append("{\"stage\":").Append(J(r.Stage)).Append(",\"lot\":").Append(J(r.Lot))
      .Append(",\"index\":").Append(r.Index).Append(",\"type\":").Append(r.Type)
      .Append(",\"object\":").Append(J(r.Object)).Append(",\"status\":").Append(J(r.Status))
      .Append(",\"reason\":").Append(J(r.Reason)).Append(",\"evidence\":").Append(J(r.Evidence))
      .Append(",\"model\":").Append(J(r.ModelStem)).Append(",\"mod\":").Append(J(r.Mod))
      .Append(",\"mrl\":").Append(J(r.Mrl)).Append(",\"texturesMissing\":").Append(r.TexturesMissing)
      .Append(",\"site\":").Append(r.InSiteTable ? "true" : "false")
      .Append(",\"effect\":").Append(r.HasEffect ? "true" : "false")
      .Append(",\"audio\":").Append(r.HasAudio ? "true" : "false")
      .Append(",\"motion\":").Append(r.HasMotion ? "true" : "false")
      .Append('}');
    return sb.ToString();
  }

  static void WriteSummary(string path, List<Result> results, double elapsed) {
    var byReason = results.GroupBy(r => r.Reason).OrderByDescending(g => g.Count()).ToList();
    var sb = new StringBuilder();
    sb.Append("{\n  \"elapsedSeconds\": ").Append(elapsed.ToString("F1", CultureInfo.InvariantCulture)).Append(",\n");
    sb.Append("  \"placements\": ").Append(results.Count).Append(",\n");
    sb.Append("  \"resolved\": ").Append(results.Count(r => r.Status == "resolved")).Append(",\n");
    sb.Append("  \"reasons\": [\n");
    for (int i = 0; i < byReason.Count; i++) {
      var g = byReason[i];
      var top = g.GroupBy(r => r.Object).OrderByDescending(x => x.Count()).Take(5)
        .Select(x => "{\"object\":" + J(x.Key) + ",\"placements\":" + x.Count() + "}");
      sb.Append("    {\"reason\": ").Append(J(g.Key)).Append(", \"placements\": ").Append(g.Count())
        .Append(", \"uniqueObjects\": ").Append(g.Select(r => r.Object).Distinct(StringComparer.OrdinalIgnoreCase).Count())
        .Append(", \"stages\": ").Append(g.Select(r => r.Stage).Distinct(StringComparer.OrdinalIgnoreCase).Count())
        .Append(", \"topObjects\": [").Append(string.Join(",", top)).Append("]}");
      sb.Append(i + 1 < byReason.Count ? ",\n" : "\n");
    }
    sb.Append("  ],\n  \"stages\": [\n");
    var byStage = results.Where(r => r.Status != "resolved").GroupBy(r => r.Stage).OrderByDescending(g => g.Count()).Take(40).ToList();
    for (int i = 0; i < byStage.Count; i++) {
      var g = byStage[i];
      sb.Append("    {\"stage\": ").Append(J(g.Key)).Append(", \"unresolved\": ").Append(g.Count())
        .Append(", \"reasons\": {").Append(string.Join(", ", g.GroupBy(r => r.Reason).OrderByDescending(x => x.Count()).Select(x => J(x.Key) + ": " + x.Count()))).Append("}}");
      sb.Append(i + 1 < byStage.Count ? ",\n" : "\n");
    }
    sb.Append("  ]\n}\n");
    File.WriteAllText(path, sb.ToString());
  }

  static string J(string s) {
    if (s == null) return "null";
    var sb = new StringBuilder(s.Length + 2); sb.Append('"');
    foreach (char c in s) {
      if (c == '"' || c == '\\') sb.Append('\\').Append(c);
      else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
      else sb.Append(c);
    }
    sb.Append('"'); return sb.ToString();
  }
}
}
