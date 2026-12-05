using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace UnityMT.Validation {

// Census of the shipped PC decoder, not an independent wire-format specification.
// Counts are per archive occurrence, including duplicate payloads.
internal static class XfsCensus {
  sealed class TypeCounts {
    public long entries, readFailures, xfs, zon;
  }

  sealed class FieldCounts {
    public int ordinal, code, flags, width, serializerWidthCandidate;
    public bool serializerDisableCandidate;
    public string name;
    public long reached, framed, unresolved, elements, opaqueElements, markers;
  }

  static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };
  static string Hash(uint value) => "0x" + value.ToString("x8");
  static void Emit(StreamWriter writer, object row) => writer.WriteLine(JsonSerializer.Serialize(row, Json));
  static bool DataError(Exception ex) => ex is InvalidDataException || ex is IOException ||
    ex is OverflowException || ex is ArgumentException || ex is IndexOutOfRangeException;
  static int? U16(byte[] d, int p) => p >= 0 && p <= d.Length - 2 ?
    BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(p, 2)) : (int?)null;
  static uint? U32(byte[] d, int p) => p >= 0 && p <= d.Length - 4 ?
    BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(p, 4)) : (uint?)null;

  internal static int Run(Dictionary<string, List<string>> opt) {
    string root = Opts.Root(opt);
    string output = Opts.Get(opt, "out", null);
    if (string.IsNullOrWhiteSpace(output)) throw new ArgumentException("--out <report directory> is required");
    if (!Directory.Exists(root)) throw new DirectoryNotFoundException("Client root not found");
    string section = Opts.Get(opt, "section", "all");
    int limit = Opts.Int(opt, "limit", 0);
    if (limit < 0) throw new ArgumentException("--limit must be nonnegative");
    var files = Corpus.Enumerate(root, section);
    int selected = limit == 0 ? files.Count : Math.Min(files.Count, limit);
    Directory.CreateDirectory(output);
    var types = new SortedDictionary<uint, TypeCounts>();
    long entries = 0, readable = 0, readFailures = 0, emptyArchives = 0, archiveFailures = 0;
    long xfs = 0, zon = 0, schemaRejected = 0, traversalRejected = 0, framed = 0, partial = 0;
    using (var writer = new StreamWriter(Path.Combine(output, "xfs-census.jsonl"))) {
      for (int i = 0; i < selected; i++) {
        string file = files[i], archive = Corpus.Relative(root, file);
        Arc arc;
        try {
          byte[] bytes = File.ReadAllBytes(file);
          if (bytes.Length == 0) {
            emptyArchives++;
            Emit(writer, new { kind = "empty-archive", archive });
            continue;
          }
          arc = new Arc(bytes);
          readable++;
        } catch (Exception ex) when (DataError(ex)) {
          archiveFailures++;
          Emit(writer, new { kind = "archive-error", archive, error = ex.Message });
          continue;
        }
        for (int ordinal = 0; ordinal < arc.Entries.Count; ordinal++) {
          var e = arc.Entries[ordinal];
          entries++;
          if (!types.TryGetValue(e.Type, out var counts)) types.Add(e.Type, counts = new TypeCounts());
          counts.entries++;
          byte[] d;
          try { d = arc.Read(e); }
          catch (Exception ex) when (DataError(ex)) {
            counts.readFailures++; readFailures++;
            Emit(writer, new { kind = "payload-error", archive, ordinal, path = e.Path, arcType = Hash(e.Type), error = ex.Message });
            continue;
          }
          string kind = Audit.Detect(d);
          if (kind != "XFS" && kind != "ZON") continue;
          if (kind == "XFS") { xfs++; counts.xfs++; } else { zon++; counts.zon++; }

          XfsSchema schema;
          try {
            schema = kind == "XFS" ? new XfsSchema(d, 0) : new ZoneEnvelope(d).Schema;
          } catch (Exception ex) when (DataError(ex)) {
            schemaRejected++;
            // Do not treat an arbitrary magic hit inside a rejected ZON as a schema.
            Emit(writer, new { kind, archive, ordinal, path = e.Path, arcType = Hash(e.Type),
              bytes = d.Length, status = "schema-rejected",
              major = kind == "XFS" ? U16(d, 4) : null,
              flags = kind == "XFS" ? U16(d, 6) : null,
              headerWord12 = kind == "XFS" ? U32(d, 12) : null, error = ex.Message });
            continue;
          }
          try {
            var tree = XfsValues.Build(d, schema);
            var nodes = tree.Nodes.ToArray();
            var graph = XfsSourceGraph.Build(d, nodes);
            var fieldCounts = schema.Types.Select(t => t.Fields.Select((f, j) =>
              new FieldCounts { ordinal = j, name = f.Name, code = f.Descriptor[4],
                flags = f.Descriptor[5], width = f.Descriptor[6] | (f.Descriptor[7] << 8),
                serializerWidthCandidate = XfsSerializerEvidence.PropertyWidth(BinaryPrimitives.ReadUInt32LittleEndian(f.Descriptor.AsSpan(4, 4))),
                serializerDisableCandidate = XfsSerializerEvidence.PropertyDisable(BinaryPrimitives.ReadUInt32LittleEndian(f.Descriptor.AsSpan(4, 4))) }).ToArray()).ToArray();
            var objectCounts = new int[schema.Types.Count];
            var ownFramedCounts = new int[schema.Types.Count];
            var stops = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var o in graph.objects) {
              objectCounts[o.typeIndex]++;
              if (o.framed) ownFramedCounts[o.typeIndex]++;
              foreach (var p in o.properties) {
                var f = fieldCounts[o.typeIndex][p.index];
                f.reached++;
                if (!p.framed) {
                  f.unresolved++;
                  continue;
                }
                f.framed++;
                f.elements += p.valueNodes.Length;
                foreach (int link in p.valueNodes) {
                  var n = nodes[link - 1];
                  if (n.kind == "object marker") f.markers++;
                  else if (n.status == "Opaque") f.opaqueElements++;
                }
              }
            }
            foreach (var n in nodes) {
              if (n.kind != "opaque" || n.status != "Opaque" ||
                !(n.name.StartsWith("Unresolved from ", StringComparison.Ordinal) ||
                  n.name == "Unresolved root stream" || n.name == "Unresolved trailing bytes")) continue;
              string reason = n.name + ": " + (n.value ?? "");
              stops[reason] = stops.TryGetValue(reason, out int count) ? count + 1 : 1;
            }
            var stream = nodes[graph.streamNode - 1];
            // Nested opaque nodes can cover the same bytes; count merged coverage so the
            // total can never exceed the stream, and keep the raw sum for comparison.
            long opaqueBytesSum = 0;
            var spans = new List<(long start, long end)>();
            foreach (var n in nodes) {
              if (n.status != "Opaque" || n.kind == "object marker") continue;
              if (n.offset < stream.offset || (long)n.offset + n.length > (long)stream.offset + stream.length) continue;
              opaqueBytesSum += n.length;
              spans.Add((n.offset, (long)n.offset + n.length));
            }
            spans.Sort((a, b) => a.start.CompareTo(b.start));
            long opaqueBytes = 0, mergedEnd = -1;
            foreach (var span in spans) {
              if (span.start > mergedEnd) { opaqueBytes += span.end - span.start; mergedEnd = span.end; }
              else if (span.end > mergedEnd) { opaqueBytes += span.end - mergedEnd; mergedEnd = span.end; }
            }
            var markerTags = graph.markerNodes.Select(link => Hash(unchecked((uint)nodes[link - 1].integer)))
              .GroupBy(v => v).ToDictionary(g => g.Key, g => g.Count());
            var definitions = XfsSerializerEvidence.DefinitionIndex(graph.objects);
            var markerCandidates = graph.markerNodes.Select(link => {
              var n = nodes[link - 1];
              uint tag = unchecked((uint)n.integer);
              string candidate = XfsSerializerEvidence.ReferenceCandidate(tag, graph.types.Length, definitions, out var target);
              return new { offset = n.offset, tag = Hash(tag), propertyCode = n.parent >= 0 ? nodes[n.parent].typeCode : -1,
                candidate, typeIndex = XfsSerializerEvidence.TagType(tag), objectId = XfsSerializerEvidence.TagId(tag),
                definitionOffset = target == null ? (int?)null : target.offset };
            }).ToArray();
            if (graph.streamFramed) framed++; else partial++;
            Emit(writer, new { kind, archive, ordinal, path = e.Path, arcType = Hash(e.Type), bytes = d.Length,
              status = graph.streamFramed ? "framed" : "partial", schemaOffset = schema.Offset,
              major = U16(d, schema.Offset + 4), flags = schema.Flags, headerWord12 = U32(d, schema.Offset + 12),
              dataOffset = schema.DataOffset, streamBytes = stream.length,
              trailingBytes = d.Length - stream.offset - stream.length, opaqueBytes, opaqueBytesSum,
              declaredObjects = schema.DeclaredCount, recoveredObjects = graph.objects.Length,
              ownFramedObjects = graph.objects.Count(o => o.framed),
              uniqueObjectIds = graph.objects.Select(o => o.objectId).Distinct().Count(), markerTags, markerCandidates, stops,
              classes = schema.Types.Select((t, j) => new { index = j, hash = Hash(t.Hash),
                objects = objectCounts[j], ownFramedObjects = ownFramedCounts[j], fields = fieldCounts[j] }) });
          } catch (Exception ex) when (DataError(ex)) {
            traversalRejected++;
            Emit(writer, new { kind, archive, ordinal, path = e.Path, arcType = Hash(e.Type),
              bytes = d.Length, status = "traversal-rejected", schemaOffset = schema.Offset,
              major = U16(d, schema.Offset + 4), flags = schema.Flags, declaredObjects = schema.DeclaredCount,
              error = ex.Message });
          }
        }
        if ((i + 1) % 500 == 0) Console.Error.WriteLine($"XFS census: {i + 1}/{selected} archives");
      }
    }
    var summary = new { profile = "DDON PC (existing v15 decoder)", section, limit,
      enumeratedArchives = files.Count, selectedArchives = selected, readableArchives = readable,
      emptyArchives, archiveFailures, entries, readFailures, xfs, zon, schemaRejected, traversalRejected, framed, partial,
      types = types.Select(kv => new { arcType = Hash(kv.Key), kv.Value.entries, kv.Value.readFailures, kv.Value.xfs, kv.Value.zon }) };
    File.WriteAllText(Path.Combine(output, "xfs-census-summary.json"),
      JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
    Console.WriteLine($"XFS={xfs}, ZON={zon}, framed={framed}, partial={partial}, schema rejected={schemaRejected}, traversal rejected={traversalRejected}");
    // Partial/unsupported content is the subject of the census, not a command failure.
    return archiveFailures != 0 || readFailures != 0 ? 1 : 0;
  }
}
}
