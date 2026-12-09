"""Check the evidence of a matched stage preview; never score visual fidelity."""
import argparse
import collections
import json
from pathlib import Path
import tempfile


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def check(before, after, preview, persistence, stage):
    problems = []

    def require(test, reason):
        if not test:
            problems.append(reason)

    def stage_entry(directory):
        batch = read(directory / "stage-unity.json")
        matches = [entry for entry in batch["stages"] if entry["id"] == stage]
        require(batch.get("exitCode") == 0, f"{directory.name}: batch failed")
        if len(matches) != 1:
            raise ValueError(f"{directory.name}: expected exactly one {stage} entry")
        entry = matches[0]
        require(not entry.get("error") and entry.get("inspection") and entry.get("path"),
                f"{directory.name}: missing successful stage inspection")
        require(entry.get("reimport", {}).get("stable") is True,
                f"{directory.name}: stage topology reimport not stable")
        return batch, entry

    old_batch, old_entry = stage_entry(before)
    new_batch, new_entry = stage_entry(after)
    require(old_batch["unityVersion"] == new_batch["unityVersion"], "Unity versions differ")
    require(old_batch["outdoorRegion"] == new_batch["outdoorRegion"], "Regions differ")
    require(old_batch["collisionPreview"] == new_batch["collisionPreview"], "Collision options differ")
    require(old_entry["path"] == new_entry["path"] == preview["stageAsset"] == persistence["stageAsset"],
            "Stage asset paths differ")
    require(preview.get("applyRemaps") is True, "Generation-only preview")
    require(preview.get("prefabAvailableBefore") and preview.get("prefabAvailableAfter"), "Missing prefab snapshot")
    require(preview.get("verifiedAppliedSlots", 0) > 0, "No actual newly remapped renderer slots")
    require(preview.get("unresolvedSlots") == 0 and preview.get("assignmentIssues") == [], "Assignment issues or unresolved slots")
    require(preview.get("packageSha256") == "0a93cc47ca84fa686b734da6c1c0ee82d4b5787d1a716aa127c0f290a178d5ef", "Unexpected PC shader package")
    require(persistence.get("issues") == [], "Persistence issues")
    require(persistence.get("checkedSlots") == len(preview["afterSlots"]) > 0, "Incomplete persisted slot inventory")
    inventory = []
    for library in preview["libraries"]:
        require(not library.get("error"), "Library failure: " + library["assetPath"])
        for material in library["materials"]:
            require(material.get("sourceIdentityBefore") and material["sourceIdentityBefore"] == material.get("sourceIdentityAfter"),
                    "Original material identity changed: " + library["assetPath"] + ":" + material["hash"])
            require(material.get("status") in {"ExistingOverride", "Unsupported", "Generated"}, "Material generation failure")
            inventory.append((library["assetPath"], material))
    require(persistence.get("checkedMaterials") == len(inventory) > 0, "Incomplete persisted library inventory")

    def render_metadata(directory):
        matches = list(directory.glob(stage + "-*-render.json"))
        if len(matches) != 1:
            raise ValueError(f"{directory.name}: expected one matching render metadata file")
        data = read(matches[0])
        require(data.get("stage") == stage and data.get("prefab") == preview["stageAsset"], "Render metadata stage mismatch")
        require(data.get("width", 0) > 0 and data.get("height", 0) > 0, "Invalid render dimensions")
        require(len(data["views"]) == 3, "Expected all three standard camera views")
        for view in data["views"]:
            name = view["file"]
            if Path(name).name != name:
                raise ValueError("Unsafe render filename")
            with (directory / name).open("rb") as image:
                header = image.read(24)
            require(len(header) == 24 and header[:8] == b"\x89PNG\r\n\x1a\n" and header[12:16] == b"IHDR" and
                    int.from_bytes(header[16:20], "big") == data["width"] and int.from_bytes(header[20:24], "big") == data["height"],
                    "Missing or invalid render header: " + name)
        return data

    old_render, new_render = render_metadata(before), render_metadata(after)
    require(old_render == new_render, "Camera metadata, bounds, or render dimensions differ")
    statuses = collections.Counter((m["status"], m.get("reason", "")) for _, m in inventory)
    summary = {
        "stage": stage,
        "verifiedAppliedSlots": preview.get("verifiedAppliedSlots"),
        "unchangedSlots": preview.get("unchangedSlots"),
        "unusedAppliedMaterials": preview.get("unusedAppliedMaterials"),
        "materialOutcomes": [{"status": status, "reason": reason, "count": count}
                             for (status, reason), count in sorted(statuses.items())],
        "cameraPairs": [[str(before / v["file"]), str(after / v["file"])] for v in old_render["views"]],
        "problems": problems,
        "visualAcceptance": "NOT ASSESSED: inspect images, cutouts, normals and UVs manually",
    }
    return summary


def selftest():
    # Synthetic report and PNG headers only: exercise evidence rejection, not rendering.
    with tempfile.TemporaryDirectory() as tmp:
        before, after = (Path(tmp) / name for name in ("before", "after"))
        stage = "st0322"
        asset = "Assets/test.sti"
        batch = {"exitCode": 0, "unityVersion": "test", "outdoorRegion": 5, "collisionPreview": 1,
                 "stages": [{"id": stage, "path": asset, "inspection": {"test": True}, "reimport": {"stable": True}}]}
        render = {"stage": stage, "prefab": asset, "width": 1, "height": 1,
                  "views": [{"file": f"view{i}.png", "position": str(i)} for i in range(3)]}
        for directory in (before, after):
            directory.mkdir()
            (directory / "stage-unity.json").write_text(json.dumps(batch))
            (directory / (stage + "-region5-render.json")).write_text(json.dumps(render))
            for view in render["views"]:
                (directory / view["file"]).write_bytes(b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR" + b"\x00\x00\x00\x01" * 2)
        preview = {"stageAsset": asset, "applyRemaps": True, "prefabAvailableBefore": True, "prefabAvailableAfter": True,
                   "verifiedAppliedSlots": 1, "unresolvedSlots": 0, "assignmentIssues": [], "afterSlots": [{}],
                   "packageSha256": "0a93cc47ca84fa686b734da6c1c0ee82d4b5787d1a716aa127c0f290a178d5ef",
                   "libraries": [{"assetPath": "Assets/test.mrl", "materials": [{"hash": "00000001", "status": "Generated",
                                  "sourceIdentityBefore": "same", "sourceIdentityAfter": "same"}]}]}
        persistence = {"stageAsset": asset, "issues": [], "checkedSlots": 1, "checkedMaterials": 1}
        assert not check(before, after, preview, persistence, stage)["problems"]
        for obj, key, value, expected in (
            (preview, "verifiedAppliedSlots", 0, "No actual"),
            (preview, "unresolvedSlots", 1, "Assignment issues"),
            (preview, "packageSha256", "bad", "Unexpected PC"),
            (persistence, "checkedSlots", 0, "Incomplete persisted slot"),
            (persistence, "issues", ["changed"], "Persistence issues"),
            (preview["libraries"][0]["materials"][0], "sourceIdentityAfter", "changed", "Original material identity"),
        ):
            original = obj[key]
            obj[key] = value
            assert any(expected in p for p in check(before, after, preview, persistence, stage)["problems"])
            obj[key] = original
        render["views"][0]["position"] = "different"
        (after / (stage + "-region5-render.json")).write_text(json.dumps(render))
        assert "Camera metadata, bounds, or render dimensions differ" in check(before, after, preview, persistence, stage)["problems"]
        print("PASS: positive report and seven negative evidence cases (synthetic only)")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--before", type=Path)
    parser.add_argument("--after", type=Path)
    parser.add_argument("--preview", type=Path)
    parser.add_argument("--persistence", type=Path)
    parser.add_argument("--stage", default="st0322")
    parser.add_argument("--selftest", action="store_true")
    args = parser.parse_args()
    if args.selftest:
        selftest()
        return 0
    if not all((args.before, args.after, args.preview, args.persistence)):
        parser.error("--before, --after, --preview and --persistence are required")
    try:
        summary = check(args.before, args.after, read(args.preview), read(args.persistence), args.stage)
    except (OSError, ValueError, TypeError, KeyError, AttributeError) as exc:
        parser.exit(1, f"Invalid or incomplete evidence: {exc}\n")
    print(json.dumps(summary, indent=2))
    return 1 if summary["problems"] else 0


if __name__ == "__main__":
    raise SystemExit(main())
