"""Apply the validation-side patches to an upstream package revision.

Upstream zips replace two files the validation harness depends on:
  - SceneBrowser.cs needs the batch facade (ValidationBatch calls it).
  - SourceDataInspector.cs calls TreeView.ExpandItem, which does not compile on Unity 6.

Usage: python integrate_package.py <package root> [--with-sourcedata]
Idempotent: running it twice is safe.
"""
import io
import os
import sys

FACADE = """
  // Batch-mode validation entry point. Drives the same import path as the browser
  // without creating or showing a window, so a headless run exercises shipped code.
  internal static string ImportForValidation(string installRoot,string stageId,int regionIndex,int collisionIndex,bool resolveProps,bool populateTrees,bool includeLights,bool includeGrass,bool includeOutdoorProps,bool animatedProps,out string message,out bool outdoor){
   var window=CreateInstance<SceneBrowser>();
   try{
    window.rom=NormalizeRoot(installRoot);
    window.selected=stageId;window.region=regionIndex;window.collision=collisionIndex;
    window.props=resolveProps;window.trees=populateTrees;window.lights=includeLights;window.grass=includeGrass;window.outdoorProps=includeOutdoorProps;window.experimentalAnimatedProps=animatedProps;
    window.LoadStage(stageId);
    if(!window.loaded)throw new InvalidDataException("Stage definition unavailable: "+window.status);
    outdoor=window.joints!=null;
    string result=window.ImportPreview();
    message=window.status+(string.IsNullOrEmpty(window.renderDiagnostic)?"":"\\n"+window.renderDiagnostic);
    return result;
   }finally{DestroyImmediate(window);}
  }
"""


def patch_scene_browser(root: str) -> bool:
    path = os.path.join(root, "Editor", "Tools", "SceneBrowser.cs")
    text = io.open(path, encoding="utf-8", newline="").read()
    if "ImportForValidation" in text:
        print("  scene browser facade already present")
        return True
    newline = "\r\n" if "\r\n" in text else "\n"
    anchor = newline + " }" + newline + "}"
    index = text.rfind(anchor)
    if index < 0:
        print("  ERROR: class close anchor not found")
        return False
    facade = FACADE.replace("\n", newline) if newline != "\n" else FACADE
    io.open(path, "w", encoding="utf-8", newline="").write(text[:index] + facade + text[index + len(newline):])
    print("  scene browser facade inserted")
    return True


def patch_source_data(root: str) -> bool:
    path = os.path.join(root, "Editor", "Tools", "SourceDataInspector.cs")
    if not os.path.exists(path):
        print("  source data inspector absent")
        return True
    text = io.open(path, encoding="utf-8", newline="").read()
    if "TreeViewCompat.ExpandFirst" in text:
        print("  source data inspector already patched")
        return True
    if "tree.ExpandItem(0);" not in text:
        print("  WARNING: ExpandItem call not found; check this file by hand")
        return False
    text = text.replace("tree.ExpandItem(0);", "TreeViewCompat.ExpandFirst(tree,0);")
    io.open(path, "w", encoding="utf-8", newline="").write(text)
    print("  source data inspector routed through TreeViewCompat")
    return True


def main() -> int:
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    ok = patch_scene_browser(root) and patch_source_data(root)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
