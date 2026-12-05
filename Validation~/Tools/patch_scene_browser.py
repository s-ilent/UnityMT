"""Insert the batch-mode facade into SceneBrowser.cs (idempotent)."""
import io
import sys

import os
REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PATH = os.environ.get("SCENE_BROWSER", os.path.join(REPO_ROOT, "Editor", "Tools", "SceneBrowser.cs"))

FACADE = """
  // Batch-mode validation entry point. Drives the same import path as the browser
  // without creating or showing a window, so a headless run exercises shipped code.
  internal static string ImportForValidation(string installRoot,string stageId,int regionIndex,int collisionIndex,bool resolveProps,bool populateTrees,bool includeLights,bool includeGrass,out string message,out bool outdoor){
   var window=CreateInstance<SceneBrowser>();
   try{
    window.rom=NormalizeRoot(installRoot);
    window.selected=stageId;window.region=regionIndex;window.collision=collisionIndex;
    window.props=resolveProps;window.trees=populateTrees;window.lights=includeLights;window.grass=includeGrass;
    window.LoadStage(stageId);
    if(!window.loaded)throw new InvalidDataException("Stage definition unavailable: "+window.status);
    outdoor=window.joints!=null;
    string result=window.ImportPreview();
    message=window.status+(string.IsNullOrEmpty(window.renderDiagnostic)?"":"\\n"+window.renderDiagnostic);
    return result;
   }finally{DestroyImmediate(window);}
  }
"""

with io.open(PATH, "r", encoding="utf-8", newline="") as handle:
    text = handle.read()

if "ImportForValidation" in text:
    print("facade already present")
    sys.exit(0)

newline = "\r\n" if "\r\n" in text else "\n"
anchor = newline + " }" + newline + "}"
index = text.rfind(anchor)
if index < 0:
    print("class close anchor not found")
    sys.exit(1)

facade = FACADE.replace("\n", newline) if newline != "\n" else FACADE
updated = text[:index] + facade + text[index + len(newline):]
with io.open(PATH, "w", encoding="utf-8", newline="") as handle:
    handle.write(updated)
print("inserted facade; tail:")
for line in updated.splitlines()[-22:]:
    print("  |" + line)
