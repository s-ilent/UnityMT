using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace UnityMT {
 public sealed class SceneBrowser : EditorWindow {
  const string Destination="Assets/DDON/nativePC/rom/";
  static readonly Dictionary<string,string> Names=new Dictionary<string,string>{
   {"st0100","Lestania"},{"st0322","White Deer Inn — Lynwood"},{"st0330","Black Grape Inn — Tel"},{"st0331","Sea Dragon Inn — Rotes"},{"st0370","Singing Winds Inn — Jingen"},{"st0380","Red Crystal Inn — Kinoza"},{"st0381","Sleeping Wolf Inn — Drawan"},{"st0620","Golden Tankard Inn — Zoma"},{"st0630","Piremoth Traveler's Inn"},{"st0631","Rothgill Traveler's Inn"},{"st0635","Mephite Traveler's Inn"}};
  [SerializeField] string rom="", search="", selected="", resultPath="";
  [SerializeField] bool props=true,trees=true,lights=true;
  [SerializeField] int region=5,collision=1;
  string[] stages=Array.Empty<string>(), filtered=Array.Empty<string>();
  ListView stageList; Label countLabel; TextField pathField; VisualElement details; HelpBox statusBox; bool refreshing; StageInfo info; StageJoints joints; string stiResource,sjaResource; string status="",renderDiagnostic=""; string[] renderSources=Array.Empty<string>(); bool loaded; PropBundleTools.ImportResult propResult; bool propWarning,renderWarning;
  string PrefKey=>"UnityMT.SceneBrowser.Rom."+Application.dataPath;
  [MenuItem("Tools/UnityMT/Scene Browser")]
  public static void Open()=>GetWindow<SceneBrowser>("UnityMT Scenes");
  void OnEnable(){minSize=new Vector2(300,380);if(string.IsNullOrEmpty(rom))rom=EditorPrefs.GetString(PrefKey,"");if(!string.IsNullOrEmpty(rom))Scan();}
  static string Label(string id)=>Names.TryGetValue(id,out var name)?id+" — "+name:id;
  void Scan(){renderDiagnostic="";renderSources=Array.Empty<string>();propWarning=false;renderWarning=false;propResult=null;stages=Array.Empty<string>();loaded=false;info=null;joints=null;resultPath="";try{var folder=Path.Combine(rom,"stage");if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Select a DDON installation or nativePC/rom directory.");stages=Directory.GetDirectories(folder).Select(Path.GetFileName).Where(id=>id.Length==6&&id.StartsWith("st",StringComparison.OrdinalIgnoreCase)&&id.Skip(2).All(char.IsDigit)&&File.Exists(Path.Combine(folder,id,id+".arc"))).OrderBy(id=>id,StringComparer.Ordinal).ToArray();EditorPrefs.SetString(PrefKey,rom);status=$"{stages.Length} stage archives found. Select a stage.";if(stages.Contains(selected))LoadStage(selected);}catch(Exception ex){status=ex.Message;}}
  static string NormalizeRoot(string path){foreach(var p in new[]{Path.Combine(path,"nativePC","rom"),Path.Combine(path,"rom"),path})if(Directory.Exists(Path.Combine(p,"stage"))&&Directory.Exists(Path.Combine(p,"scr")))return Path.GetFullPath(p);throw new DirectoryNotFoundException("Expected DDON installation, nativePC, or rom directory.");}
  void LoadStage(string id){renderDiagnostic="";renderSources=Array.Empty<string>();propWarning=false;renderWarning=false;propResult=null;selected=id;loaded=false;info=null;joints=null;resultPath="";stiResource=sjaResource=null;try{var a=new Arc(File.ReadAllBytes(StageArchive(id)));foreach(var e in a.Entries){ // Type is validated by actual payload, not just filename.
    if(!string.Equals(Path.GetFileName(e.Path),id,StringComparison.OrdinalIgnoreCase))continue;var data=a.Read(e);switch(Arc.Extension(data,e.Type)){case ".sti":if(info!=null)throw new InvalidDataException("Multiple STI resources");info=new StageInfo(data);stiResource=e.Path;break;case ".sja":if(joints!=null)throw new InvalidDataException("Multiple SJA resources");joints=new StageJoints(data);sjaResource=e.Path;break;}}
   if(info==null&&joints==null)throw new InvalidDataException("No supported stage definition in main ARC");if(joints!=null&&(region<0||region>=joints.Regions.Length))region=0;loaded=true;status=joints!=null?$"{joints.Regions.Length} regions; choose one to preview.":"Stage ready to import.";
  }catch(Exception ex){status="Stage metadata unavailable: "+ex.Message;}}
  string StageFolder()=>Path.Combine(rom,"stage",selected);
  string StageArchive(string id)=>Path.Combine(rom,"stage",id,id+".arc");
  // The list owns the remaining space in a real flex layout. No IMGUI scroll-view
  // measurement or arbitrary stage-list height is involved.
  public void CreateGUI(){
   var root=rootVisualElement;root.Clear();root.style.flexDirection=FlexDirection.Column;root.style.flexGrow=1;root.style.minHeight=0;
   var header=new VisualElement();header.style.flexShrink=0;header.style.paddingLeft=4;header.style.paddingRight=4;
   var title=new Label("DDON scene browser");title.style.unityFontStyleAndWeight=FontStyle.Bold;header.Add(title);
   header.Add(new Label("Local game installation"));var row=Horizontal();header.Add(row);
   pathField=new TextField{isReadOnly=true,value=rom};pathField.style.flexGrow=1;pathField.style.minWidth=0;pathField.tooltip=rom;row.Add(pathField);
   row.Add(new Button(()=>{string p=EditorUtility.OpenFolderPanel("Select DDON installation",rom,"");if(string.IsNullOrEmpty(p))return;try{rom=NormalizeRoot(p);Scan();}catch(Exception ex){status=ex.Message;}RefreshList();RefreshDetails();}){text="Browse…"});
   row.Add(new Button(()=>{Scan();RefreshList();RefreshDetails();}){text="Rescan"});
   var searchField=new TextField("Search"){value=search};header.Add(searchField);searchField.RegisterValueChangedCallback(e=>{search=e.newValue;RefreshList();if(filtered.Length>0)stageList.ScrollToItem(0);});
   countLabel=new Label();header.Add(countLabel);root.Add(header);
   stageList=new ListView{fixedItemHeight=22,selectionType=SelectionType.Single,virtualizationMethod=CollectionVirtualizationMethod.FixedHeight};
   stageList.style.flexGrow=1;stageList.style.flexShrink=1;stageList.style.flexBasis=0;stageList.style.minHeight=0;
   stageList.makeItem=()=>{var l=new Label();l.style.unityTextAlign=TextAnchor.MiddleLeft;l.style.paddingLeft=6;return l;};
   stageList.bindItem=(element,index)=>{var l=(Label)element;l.text=Label(filtered[index]);l.tooltip=l.text;};
   stageList.selectionChanged+=items=>{if(refreshing)return;var id=items.OfType<string>().FirstOrDefault();if(id!=null&&(id!=selected||!loaded)){LoadStage(id);RefreshDetails();}};
   root.Add(stageList);
   // The footer takes only its natural content height; the virtualized list fills the rest.
   var footer=new VisualElement();footer.style.flexGrow=0;footer.style.flexShrink=0;footer.style.paddingLeft=4;footer.style.paddingRight=4;root.Add(footer);
   details=new VisualElement();footer.Add(details);
   statusBox=new HelpBox("",HelpBoxMessageType.None);footer.Add(statusBox);
   var note=new Label("Existing material remaps are preserved. Uses the normal ScriptedImporters.");note.style.whiteSpace=WhiteSpace.Normal;footer.Add(note);
   RefreshList();RefreshDetails();
  }
  static VisualElement Horizontal(){var r=new VisualElement();r.style.flexDirection=FlexDirection.Row;return r;}
  void RefreshList(){if(stageList==null)return;refreshing=true;try{
   filtered=stages.Where(s=>Label(s).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||(s=="st0100"&&"Mysree Forest".IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)).ToArray();
   pathField.SetValueWithoutNotify(rom);pathField.tooltip=rom;countLabel.text=$"{filtered.Length} / {stages.Length} stages (names where known)";
   stageList.itemsSource=filtered;stageList.Rebuild();int index=Array.IndexOf(filtered,selected);stageList.SetSelectionWithoutNotify(index<0?Array.Empty<int>():new[]{index});
   }finally{refreshing=false;}}
  void RefreshDetails(){if(details==null)return;details.Clear();if(loaded){
   var label=new Label(Label(selected));label.style.unityFontStyleAndWeight=FontStyle.Bold;label.style.whiteSpace=WhiteSpace.Normal;details.Add(label);
   if(joints!=null){var labels=joints.Regions.Select((r,i)=>$"{i:D2} — {Path.GetFileName(r.Model.Replace('\\','/'))}"+(selected=="st0100"&&i==5?" — Mysree Forest":"")).ToList();var choice=new PopupField<string>("Region",labels,region);choice.RegisterValueChangedCallback(e=>{region=choice.index;resultPath="";renderDiagnostic="";renderSources=Array.Empty<string>();RefreshDetails();});details.Add(choice);AddToggle("Populate trees",trees,v=>trees=v);
    details.Add(new HelpBox("Outdoor preview: terrain, water, collision and mapped trees. Cell props, distant scenery and grass are not assembled yet. Region selection updates the shared SJA asset.",HelpBoxMessageType.Info));
   }else AddToggle("Resolve static props",props,v=>props=v);
   AddToggle("Include authored lights",lights,v=>lights=v);
   var collisionField=new PopupField<string>("Collision",new List<string>{"None","H / first reference","E / second reference"},collision);collisionField.RegisterValueChangedCallback(e=>collision=collisionField.index);details.Add(collisionField);
   var row=Horizontal();details.Add(row);AddButton(row,"Import / refresh prefab",()=>{Run(false);RefreshDetails();});AddButton(row,"Import + add to scene",()=>{Run(true);RefreshDetails();});
   if(!string.IsNullOrEmpty(resultPath)){var resultRow=Horizontal();details.Add(resultRow);AddButton(resultRow,"Select imported prefab",()=>{var a=AssetDatabase.LoadAssetAtPath<GameObject>(resultPath);if(a){Selection.activeObject=a;EditorGUIUtility.PingObject(a);}});AddButton(resultRow,"Add existing prefab",()=>{try{var a=AssetDatabase.LoadAssetAtPath<GameObject>(resultPath);RequireScenery(a);AddToScene(a);}catch(Exception ex){status=ex.Message;RefreshDetails();}});}
   var diagnosticRow=Horizontal();details.Add(diagnosticRow);AddButton(diagnosticRow,"Copy render diagnostic",()=>EditorGUIUtility.systemCopyBuffer=RenderDiagnostic());AddButton(diagnosticRow,"Export render probe…",ExportRenderProbe);
   }
   statusBox.text=status;statusBox.messageType=propWarning||renderWarning||status.StartsWith("Import incomplete:",StringComparison.Ordinal)?HelpBoxMessageType.Warning:loaded?HelpBoxMessageType.Info:HelpBoxMessageType.None;
  }
  void AddToggle(string label,bool value,Action<bool> change){var t=new Toggle(label){value=value};t.RegisterValueChangedCallback(e=>change(e.newValue));details.Add(t);}
  static void AddButton(VisualElement parent,string label,Action action){var b=new Button(action){text=label};b.style.flexGrow=1;b.style.minWidth=0;parent.Add(b);}
  string ModelResource()=>joints!=null?joints.Regions[region].Model:info.Model;
  string RenderDiagnostic(){return "Stage: "+selected+"\nMain archive: "+StageArchive(selected)+"\nRender scheduler: "+ModelResource()+"\nRender archive: "+Path.Combine(rom,ImportPaths.SafeRelative(ModelResource())+".arc")+"\n"+renderDiagnostic+"\n"+status;}
  void ExportRenderProbe(){try{
   string output=EditorUtility.SaveFilePanel("Export stage render probe",Directory.GetCurrentDirectory(),"ddon-"+selected+"-render-probe","zip");if(string.IsNullOrEmpty(output))return;
   var archives=new HashSet<string>(StringComparer.OrdinalIgnoreCase){StageArchive(selected),Path.Combine(rom,ImportPaths.SafeRelative(ModelResource())+".arc")};
   archives.Add(Path.Combine(StageFolder(),selected+"_nonfreq.arc"));
   foreach(string source in renderSources)archives.Add(source);
   using(var stream=File.Create(output))using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)){
    foreach(string source in archives.Where(File.Exists)){string relative=Path.GetRelativePath(rom,source).Replace('\\','/');var entry=zip.CreateEntry(ImportPaths.SafeRelative(relative),System.IO.Compression.CompressionLevel.Fastest);using(var src=File.OpenRead(source))using(var dst=entry.Open())src.CopyTo(dst);}
    var report=zip.CreateEntry("render-diagnostic.txt");using(var writer=new StreamWriter(report.Open()))writer.Write(RenderDiagnostic());
   }
   status="Exported render probe: "+Path.GetFileName(output);RefreshDetails();
   }catch(Exception ex){Debug.LogException(ex);status="Probe export failed: "+ex.Message;RefreshDetails();}}
  static bool HasActiveMesh(Transform root){return root&&root.GetComponentsInChildren<MeshRenderer>(false).Any(r=>r.enabled&&r.GetComponent<MeshFilter>()&&r.GetComponent<MeshFilter>().sharedMesh&&r.GetComponent<MeshFilter>().sharedMesh.vertexCount>0);}
  void RequireScenery(GameObject prefab){if(!prefab)throw new InvalidDataException("Stage prefab unavailable");Transform root=prefab.transform;if(joints!=null)root=root.Find("Region_"+region.ToString("D2"));
   if(root)for(int i=0;i<root.childCount;i++){var child=root.GetChild(i);if(child.name.StartsWith("Render_",StringComparison.Ordinal)&&child.gameObject.activeSelf&&HasActiveMesh(child))return;}
   throw new InvalidDataException("No active architectural scenery under the Render_ subtree. Props and collision alone are not a successful stage import. "+renderDiagnostic);
  }
  void Run(bool add){try{resultPath="";propResult=null;propWarning=false;renderWarning=false;string path=ImportPreview();var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);RequireScenery(prefab);resultPath=path;Selection.activeObject=prefab;EditorGUIUtility.PingObject(prefab);if(add)AddToScene(prefab);status="Imported "+path+". No scene was saved."+(propResult==null?"":"\n"+propResult.Summary);if(renderWarning)status+="\nScenery incomplete. See render diagnostic for missing active models.";if(propWarning)status+="\nProp assembly incomplete. See Console for individual layout and model diagnostics.";}catch(Exception ex){status="Import incomplete: "+ex.Message.Split('\n')[0];Debug.LogException(ex);}finally{EditorUtility.ClearProgressBar();}}
  static void AddToScene(GameObject prefab){if(!prefab)throw new InvalidOperationException("Preview prefab unavailable");var instance=PrefabUtility.InstantiatePrefab(prefab) as GameObject;if(!instance)throw new InvalidOperationException("Unity could not instantiate the imported prefab");Undo.RegisterCreatedObjectUndo(instance,"Add DDON preview");Selection.activeGameObject=instance;}
  string ImportPreview(){renderDiagnostic="";renderSources=Array.Empty<string>();var sources=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var missing=new List<string>();
   void Add(string path,bool required=false){if(File.Exists(path))sources.Add(path);else if(required)throw new FileNotFoundException("Required archive missing",path);}
   void StageFiles(string prefix){foreach(string suffix in new[]{".arc","_nonfreq.arc","_sbc.arc"})Add(Path.Combine(StageFolder(),prefix+suffix));}
   void ResourceArchive(string resource,bool required=false){if(string.IsNullOrEmpty(resource))return;string p=Path.Combine(rom,ImportPaths.SafeRelative(resource)+".arc");Add(p,required);}
   Add(StageArchive(selected),true);StageFiles(selected);
   if(joints!=null){var r=joints.Regions[region];StageFiles(selected+"_"+region.ToString("D2"));ResourceArchive(r.Model);ResourceArchive(r.Light);}
   else {ResourceArchive(info.Model);ResourceArchive(info.Light);ResourceArchive(info.Filter);string folder=Path.Combine(StageFolder(),"lot");if(Directory.Exists(folder))foreach(string p in Directory.GetFiles(folder,selected+"_*.arc"))Add(p);}
   var allowed=new HashSet<string>{".sti",".sja",".sdl",".sbc",".mtmod",".mrl",".tex",".lot",".plt",".grs"};var resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);int done=0;
   foreach(string source in sources.OrderBy(x=>x,StringComparer.Ordinal)){EditorUtility.DisplayProgressBar("UnityMT scene import",Path.GetFileName(source),(float)done++/sources.Count);var a=new Arc(File.ReadAllBytes(source));foreach(var e in a.Entries){if(e.Path.StartsWith("effect/",StringComparison.OrdinalIgnoreCase))continue;var bytes=a.Read(e);string ext=Arc.Extension(bytes,e.Type);if(!allowed.Contains(ext))continue;string key=e.Path+ext;if(resources.TryGetValue(key,out var prior)&&!ArchiveTools.Equal(prior,bytes))throw new InvalidDataException("Conflicting stage resource: "+key);resources[key]=bytes;}}
   string Key(string resource,string ext)=>ImportPaths.SafeRelative(resource)+ext;
   string renderKey=Key(ModelResource(),".sdl");
   RenderDependencies.Plan renderPlan;try{renderPlan=RenderDependencies.Prepare(rom,StageFolder(),renderKey,resources,Destination);}catch(Exception ex){renderDiagnostic=ex.Message;throw;}
   renderDiagnostic=renderPlan.Report;renderSources=renderPlan.Sources.ToArray();
   Debug.Log("UnityMT scenery dependency report:\n"+renderDiagnostic);
   ArchiveTools.WriteResources(resources,Destination);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   try{RenderDependencies.Import(renderKey,renderPlan,Destination);}catch(Exception ex){renderDiagnostic=renderPlan.Report+"\n"+ex.Message;throw;}renderDiagnostic=renderPlan.Report;renderWarning=renderPlan.Incomplete;

   if(joints!=null){var r=joints.Regions[region];if(trees&&!string.IsNullOrEmpty(r.Metadata)){string plt=Destination+Key(r.Metadata,".plt");if(File.Exists(plt)){EditorUtility.DisplayProgressBar("UnityMT scene import","Tree models",0.9f);TreeBundleTools.Populate(plt,ObjectArchives.FromInstall(rom,TreeBundleTools.Ids(plt),missing));}else missing.Add(plt);}
    string path=Destination+Key(sjaResource,".sja");var importer=AssetImporter.GetAtPath(path) as SjaImporter;if(!importer)throw new InvalidDataException("SJA importer unavailable");importer.regions=new[]{region};importer.collision=(SjaImporter.CollisionPreview)collision;importer.includeLights=lights;importer.includeTreeAnchors=trees;ImporterSettings.Commit(importer);if(missing.Count>0)Debug.LogWarning("UnityMT: missing tree resources: "+string.Join(", ",missing));return path;
   }else{string path=Destination+Key(stiResource,".sti");var importer=AssetImporter.GetAtPath(path) as StiImporter;if(!importer)throw new InvalidDataException("STI importer unavailable");importer.collision=(StiImporter.CollisionPreview)collision;importer.includeLights=lights;
    // Save stage options before mapping, but attach layouts only after their prefab mappings
    // have been imported. The final check must inspect the assembled STI, not architecture alone.
    ImporterSettings.Commit(importer);
    if(props){
     var layouts=PropBundleTools.FindLayouts(path);
     var ids=layouts.Values.SelectMany(l=>l.Placements).Select(p=>p.ObjectId).Distinct().ToArray();
     Debug.Log($"UnityMT: {selected}: found {layouts.Count} supported layouts, {ids.Length} unique prop IDs.");
     EditorUtility.DisplayProgressBar("UnityMT scene import","Prop models",0.9f);
     propResult=PropBundleTools.ImportObjects(path,ObjectArchives.FromInstall(rom,ids,missing));
     propWarning=propResult.Rendered<propResult.Mapped||propResult.Attached!=propResult.Layouts||missing.Count>0||(propResult.Expected>0&&propResult.Rendered==0)||(selected=="st0322"&&propResult.Rendered<95);
     if(propWarning)Debug.LogWarning("UnityMT: "+propResult.Summary+" Check layout and model diagnostics."+(selected=="st0322"?" White Deer Inn reference expects 95 static placements across 8 layouts.":""));
    }
    if(missing.Count>0)Debug.LogWarning("UnityMT: missing prop archives: "+string.Join(", ",missing));return path;}
  }
  // Batch-mode validation entry point. Drives the same import path as the browser
  // without creating or showing a window, so a headless run exercises shipped code.
  internal static string ImportForValidation(string installRoot,string stageId,int regionIndex,int collisionIndex,bool resolveProps,bool populateTrees,bool includeLights,out string message,out bool outdoor){
   var window=CreateInstance<SceneBrowser>();
   try{
    window.rom=NormalizeRoot(installRoot);
    window.selected=stageId;window.region=regionIndex;window.collision=collisionIndex;
    window.props=resolveProps;window.trees=populateTrees;window.lights=includeLights;
    window.LoadStage(stageId);
    if(!window.loaded)throw new InvalidDataException("Stage definition unavailable: "+window.status);
    outdoor=window.joints!=null;
    string result=window.ImportPreview();
    message=window.status+(string.IsNullOrEmpty(window.renderDiagnostic)?"":"\n"+window.renderDiagnostic);
    return result;
   }finally{DestroyImmediate(window);}
  }
 }
}
