"""Summarise the Unity batch validation result.

Usage: python analyze_unity.py <stage-unity.json>
"""
import json
import sys


def main() -> int:
    path = sys.argv[1] if len(sys.argv) > 1 else "stage-unity.json"
    data = json.load(open(path, encoding="utf-8"))
    print(f"unity {data['unityVersion']}  outdoor region {data['outdoorRegion']}")
    for stage in data["stages"]:
        head = f"{stage['id']:8s} {stage['seconds']:6.1f}s "
        if stage["error"]:
            print(head + "ERROR " + stage["error"][:110])
            continue
        ins = stage["inspection"]
        render = ins["render"]
        layouts = ins["layouts"]
        anchors = sum(l["anchors"] for l in layouts)
        with_mesh = sum(l["anchorsWithMesh"] for l in layouts)
        print(
            head
            + f"renderers={render['populated']}/{render['renderers']} meshes={render['meshes']} "
            + f"verts={render['vertices']} tris={render['triangles']} "
            + f"nonFiniteV={render['nonFiniteVertices']} nonFiniteN={render['nonFiniteNormals']} "
            + f"nonUnitN={render['nonUnitNormals']} nonFiniteUV={render['nonFiniteUv']}"
        )
        print(
            f"{'':15s}props: layouts={len(layouts)} anchors={anchors} populated={with_mesh} "
            + f"propMeshRenderers={sum(l['meshRenderers'] for l in layouts)} "
            + f"materials={len(render['materials'])} shaders={render['shaders']}"
        )
        print(
            f"{'':15s}collision: slots={ins['collision']['slots']} meshColliders={ins['collision']['meshColliders']} "
            + f"meshes={ins['collision']['meshes']['meshes']} verts={ins['collision']['meshes']['vertices']} "
            + f"lights={ins['lights']['count']} trees={ins['trees']['meshes']} "
            + f"transforms={ins['transforms']} reimport={stage['reimport']}"
        )
        for layout in layouts:
            if layout["anchors"] and layout["anchorsWithMesh"] < layout["anchors"]:
                print(f"{'':15s}  partial layout {layout['name']}: {layout['anchorsWithMesh']}/{layout['anchors']}")
    print("\nremapTest:", json.dumps(data.get("remapTest"))[:400])
    return 0


if __name__ == "__main__":
    sys.exit(main())
