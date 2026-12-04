"""Print a compact summary of Rendering/stage-unity.json for the last batch run."""
import json
import sys

path = sys.argv[1] if len(sys.argv) > 1 else r"Validation~\Results\stage-unity.json"
document = json.load(open(path, encoding="utf-8"))
for stage in document["stages"]:
    inspection = stage.get("inspection")
    if not inspection:
        print("{0:10s} ERROR {1}".format(stage["id"], (stage.get("error") or "")[:100]))
        continue
    render = inspection["render"]
    print("{0:10s} renderers={1} populated={2} skinned={3}/{4} skinnedVerts={5} fallback={6} verts={7} stable={8}".format(
        stage["id"], render["renderers"], render["populated"],
        render.get("skinnedRendered", "?"), render.get("skinnedProps", "?"),
        render.get("skinnedVertices", "?"), render.get("skinnedFallbackMaterials", "?"),
        render["vertices"], stage["reimport"]["stable"]))
