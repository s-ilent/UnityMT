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
  const string MysreeEntry="st0100:05";
  const string Destination="Assets/DDON/nativePC/rom/";
  static readonly Dictionary<string,string> Names=new Dictionary<string,string>{
   {"st0100","Lestania"},{"st0322","White Deer Inn — Lynwood"},{"st0330","Black Grape Inn — Tel"},{"st0331","Sea Dragon Inn — Rotes"},{"st0370","Singing Winds Inn — Jingen"},{"st0380","Red Crystal Inn — Kinoza"},{"st0381","Sleeping Wolf Inn — Drawan"},{"st0620","Golden Tankard Inn — Zoma"},{"st0630","Piremoth Traveler's Inn"},{"st0631","Rothgill Traveler's Inn"},{"st0635","Mephite Traveler's Inn"}};
  [SerializeField] string rom="", search="", selected="", selectedEntry="", resultPath="";
  [SerializeField] bool props=true,trees=true,lights=true,grass=false,collectSourceGraph=false,outdoorProps=false,experimentalAnimatedProps=false;
  [SerializeField] int region=5,collision=1,treeLodPreview=0;
  StageCatalogue catalogue=new StageCatalogue();
  [SerializeField] string localizationCsv="";
  string catalogueStatus="";
  string[] stages=Array.Empty<string>(), filtered=Array.Empty<string>();
  ListView stageList; Label countLabel; TextField pathField; VisualElement details; HelpBox statusBox; bool refreshing; StageInfo info; StageJoints joints; string stiResource,sjaResource; string status="",renderDiagnostic="",stiWarning=""; string[] renderSources=Array.Empty<string>(); bool loaded; PropBundleTools.ImportResult propResult; bool propWarning,renderWarning;
  string PrefKey=>"UnityMT.SceneBrowser.Rom."+Application.dataPath;
  [MenuItem("Tools/UnityMT/Scene Browser")]
  public static void Open()=>GetWindow<SceneBrowser>("UnityMT Scenes");
  void OnEnable(){minSize=new Vector2(300,380);if(string.IsNullOrEmpty(rom))rom=EditorPrefs.GetString(PrefKey,"");if(!string.IsNullOrEmpty(rom))Scan();}
  string Label(string id){if(id==MysreeEntry)return "Mysree Forest — Lestania (st0100 / 05)";if(Names.TryGetValue(id,out var name))return id+" — "+name;if(catalogue.Entries.TryGetValue(id,out var entry))return id+" — "+(string.IsNullOrWhiteSpace(entry.English)?entry.Japanese:entry.English);return id;}
  bool Matches(string id){if(Label(id).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)return true;return catalogue.Entries.TryGetValue(id,out var e)&&(e.Japanese.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||e.English.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0);}
  void LoadCatalogue(){catalogue=new StageCatalogue();try{string csv=string.IsNullOrEmpty(localizationCsv)?StageCatalogue.FindLocalCsv(rom):localizationCsv;catalogue=StageCatalogue.Read(csv);catalogueStatus=csv==null?"Choose English localisation CSV to label stages.":$"{stages.Count(id=>catalogue.Entries.ContainsKey(id))} / {stages.Length} localised stages";}catch(Exception ex){catalogueStatus="Localisation unavailable: "+ex.Message;}}
  void ChooseCatalogue(){string path=EditorUtility.OpenFilePanel("Choose stage_list.csv",rom,"csv");if(string.IsNullOrEmpty(path))return;localizationCsv=path;LoadCatalogue();RefreshList();RefreshDetails();}
  void LoadEntry(string entry){selectedEntry=entry;if(entry==MysreeEntry){region=5;LoadStage("st0100");if(loaded&&(joints==null||joints.Regions.Length<=5||!joints.Regions[5].Model.Replace('\\','/').EndsWith("/ma005_m00",StringComparison.OrdinalIgnoreCase))){loaded=false;status="Mysree region does not match the expected Season 3 stage definition.";}else if(loaded)status="Mysree Forest: region 05 ready to import.";}else LoadStage(entry);}

  void Scan(){stiWarning="";catalogueStatus="";catalogue=new StageCatalogue();renderDiagnostic="";renderSources=Array.Empty<string>();propWarning=false;renderWarning=false;propResult=null;stages=Array.Empty<string>();loaded=false;info=null;joints=null;resultPath="";try{var folder=Path.Combine(rom,"stage");if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Select a DDON installation or nativePC/rom directory.");stages=Directory.GetDirectories(folder).Select(Path.GetFileName).Where(id=>id.Length==6&&id.StartsWith("st",StringComparison.OrdinalIgnoreCase)&&id.Skip(2).All(char.IsDigit)&&File.Exists(Path.Combine(folder,id,id+".arc"))).OrderBy(id=>id,StringComparer.Ordinal).ToArray();LoadCatalogue();EditorPrefs.SetString(PrefKey,rom);status=$"{stages.Length} stage archives found. Select a stage.";if(string.IsNullOrEmpty(selectedEntry))selectedEntry=selected;if((selectedEntry==MysreeEntry&&stages.Contains("st0100"))||stages.Contains(selectedEntry))LoadEntry(selectedEntry);}catch(Exception ex){status=ex.Message;}}
  static string NormalizeRoot(string path){foreach(var p in new[]{Path.Combine(path,"nativePC","rom"),Path.Combine(path,"rom"),path})if(Directory.Exists(Path.Combine(p,"stage"))&&Directory.Exists(Path.Combine(p,"scr")))return Path.GetFullPath(p);throw new DirectoryNotFoundException("Expected DDON installation, nativePC, or rom directory.");}
  void LoadStage(string id){renderDiagnostic="";renderSources=Array.Empty<string>();propWarning=false;renderWarning=false;propResult=null;selected=id;loaded=false;info=null;joints=null;resultPath="";stiWarning="";stiResource=sjaResource=null;try{
   var a=new Arc(File.ReadAllBytes(StageArchive(id)));byte[] stiBytes=null;
   foreach(var e in a.Entries){ // Collect both definitions before parsing STI. Archive order is irrelevant.
    if(!string.Equals(Path.GetFileName(e.Path),id,StringComparison.OrdinalIgnoreCase))continue;var data=a.Read(e);switch(Arc.Extension(data,e.Type)){
    case ".sti":if(stiBytes!=null)throw new InvalidDataException("Multiple STI resources");stiBytes=data;stiResource=e.Path;break;
    case ".sja":if(joints!=null)throw new InvalidDataException("Multiple SJA resources");joints=new StageJoints(data);sjaResource=e.Path;break;}}
   if(stiBytes!=null){try{info=new StageInfo(stiBytes);}catch(Exception ex) when(joints!=null&&(ex is InvalidDataException||ex is OverflowException)){stiWarning="STI unsupported: "+ex.Message+"; using independently validated SJA. Global STI metadata not assembled.";}}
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
   countLabel=new Label();header.Add(countLabel);header.Add(new Button(ChooseCatalogue){text="Load localisation CSV…"});root.Add(header);
   stageList=new ListView{fixedItemHeight=22,selectionType=SelectionType.Single,virtualizationMethod=CollectionVirtualizationMethod.FixedHeight};
   stageList.style.flexGrow=1;stageList.style.flexShrink=1;stageList.style.flexBasis=0;stageList.style.minHeight=0;
   stageList.makeItem=()=>{var l=new Label();l.style.unityTextAlign=TextAnchor.MiddleLeft;l.style.paddingLeft=6;return l;};
   stageList.bindItem=(element,index)=>{var l=(Label)element;l.text=Label(filtered[index]);l.tooltip=catalogue.Entries.TryGetValue(filtered[index],out var e)?l.text+" — "+e.Japanese:l.text;};
   stageList.selectionChanged+=items=>{if(refreshing)return;var id=items.OfType<string>().FirstOrDefault();if(id!=null&&(id!=selectedEntry||!loaded)){LoadEntry(id);RefreshDetails();}};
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
   var entries=stages.Contains("st0100")?new[]{MysreeEntry}.Concat(stages):stages.AsEnumerable();
   filtered=entries.Where(Matches).ToArray();
   pathField.SetValueWithoutNotify(rom);pathField.tooltip=rom;countLabel.text=$"{filtered.Length} / {stages.Length+(stages.Contains("st0100")?1:0)} entries (stages and named regions)\n{catalogueStatus}";
   stageList.itemsSource=filtered;stageList.Rebuild();int index=Array.IndexOf(filtered,selectedEntry);stageList.SetSelectionWithoutNotify(index<0?Array.Empty<int>():new[]{index});
   }finally{refreshing=false;}}
  void RefreshDetails(){if(details==null)return;details.Clear();if(loaded){
   var label=new Label(Label(selectedEntry));label.style.unityFontStyleAndWeight=FontStyle.Bold;label.style.whiteSpace=WhiteSpace.Normal;details.Add(label);
   if(joints!=null){var labels=joints.Regions.Select((r,i)=>$"{i:D2} — {Path.GetFileName(r.Model.Replace('\\','/'))}"+(selected=="st0100"&&i==5?" — Mysree Forest":"")).ToList();var choice=new PopupField<string>("Region",labels,region);choice.RegisterValueChangedCallback(e=>{region=choice.index;selectedEntry=selected=="st0100"&&region==5?MysreeEntry:selected;RefreshList();resultPath="";renderDiagnostic="";renderSources=Array.Empty<string>();RefreshDetails();});details.Add(choice);AddToggle("Populate trees",trees,v=>trees=v);if(selected=="st0100")AddToggle("Resolve regional static props (experimental)",outdoorProps,v=>outdoorProps=v);AddToggle("Grass preview (experimental)",grass,v=>grass=v);
    var lod=new PopupField<string>("Tree LOD preview",new List<string>{"All source groups (legacy)","Near (bit 0)","Middle (bit 1)","Far (bit 2; nearer fallback)"},treeLodPreview);lod.RegisterValueChangedCallback(e=>treeLodPreview=lod.index);details.Add(lod);
    details.Add(new HelpBox("Outdoor preview: terrain, water, collision and mapped trees. Lestania supports experimental region-filtered static props; mixed layouts and distant scenery remain incomplete. Grass preview uses approximate billboard geometry. Region selection updates the shared SJA asset.",HelpBoxMessageType.Info));
   }else AddToggle("Resolve static props",props,v=>props=v);
   AddToggle("Resolve rigid props and native motion clips (experimental)",experimentalAnimatedProps,v=>experimentalAnimatedProps=v);
   AddToggle("Include authored lights",lights,v=>lights=v);
   AddToggle("Collect additional source resources (experimental)",collectSourceGraph,v=>collectSourceGraph=v);
   var collisionField=new PopupField<string>("Collision",new List<string>{"None","H / first reference","E / second reference"},collision);collisionField.RegisterValueChangedCallback(e=>collision=collisionField.index);details.Add(collisionField);
   var row=Horizontal();details.Add(row);AddButton(row,"Import / refresh prefab",()=>{Run(false);RefreshDetails();});AddButton(row,"Import + add to scene",()=>{Run(true);RefreshDetails();});
   if(!string.IsNullOrEmpty(resultPath)){var resultRow=Horizontal();details.Add(resultRow);AddButton(resultRow,"Select imported prefab",()=>{var a=AssetDatabase.LoadAssetAtPath<GameObject>(resultPath);if(a){Selection.activeObject=a;EditorGUIUtility.PingObject(a);}});AddButton(resultRow,"Add existing prefab",()=>{try{var a=AssetDatabase.LoadAssetAtPath<GameObject>(resultPath);RequireScenery(a);AddToScene(a);}catch(Exception ex){status=ex.Message;RefreshDetails();}});}
   var diagnosticRow=Horizontal();details.Add(diagnosticRow);AddButton(diagnosticRow,"Copy render diagnostic",()=>EditorGUIUtility.systemCopyBuffer=RenderDiagnostic());AddButton(diagnosticRow,"Export render probe…",ExportRenderProbe);
   }
   if(!string.IsNullOrEmpty(selected)&&File.Exists(StageArchive(selected)))AddButton(details,"Collect source graph only (copy report)",CollectSourceOnly);
   statusBox.text=status+(string.IsNullOrEmpty(stiWarning)?"":"\n"+stiWarning);statusBox.messageType=propWarning||renderWarning||!string.IsNullOrEmpty(stiWarning)||status.StartsWith("Import incomplete:",StringComparison.Ordinal)?HelpBoxMessageType.Warning:loaded?HelpBoxMessageType.Info:HelpBoxMessageType.None;
  }
  void AddToggle(string label,bool value,Action<bool> change){var t=new Toggle(label){value=value};t.RegisterValueChangedCallback(e=>change(e.newValue));details.Add(t);}
  static void AddButton(VisualElement parent,string label,Action action){var b=new Button(action){text=label};b.style.flexGrow=1;b.style.minWidth=0;parent.Add(b);}
  string ModelResource()=>joints!=null?joints.Regions[region].Model:info.Model;
  string RenderDiagnostic(){string model=ModelResource();return "Stage: "+selected+"\nMain archive: "+StageArchive(selected)+"\nRender scheduler: "+ModelResource()+"\nRender archive: "+(string.IsNullOrEmpty(model)?"(none declared)":Path.Combine(rom,ImportPaths.SafeRelative(model)+".arc"))+"\n"+renderDiagnostic+"\n"+status+(string.IsNullOrEmpty(stiWarning)?"":"\n"+stiWarning);}
  void ExportRenderProbe(){try{
   string output=EditorUtility.SaveFilePanel("Export stage render probe",Directory.GetCurrentDirectory(),"ddon-"+selected+"-render-probe","zip");if(string.IsNullOrEmpty(output))return;
   var archives=new HashSet<string>(StringComparer.OrdinalIgnoreCase){StageArchive(selected)};string model=ModelResource();if(!string.IsNullOrEmpty(model))archives.Add(Path.Combine(rom,ImportPaths.SafeRelative(model)+".arc"));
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
  void Run(bool add){try{resultPath="";propResult=null;propWarning=false;renderWarning=false;string path=ImportPreview();var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);RequireScenery(prefab);resultPath=path;Selection.activeObject=prefab;EditorGUIUtility.PingObject(prefab);if(add)AddToScene(prefab);status="Imported "+path+". No scene was saved."+(propResult==null?"":"\n"+propResult.Summary);if(renderWarning)status+="\nSome scenery or vegetation dependencies are incomplete. See render diagnostic and Console.";if(propWarning)status+="\nProp assembly incomplete. See Console for individual layout and model diagnostics.";}catch(Exception ex){status="Import incomplete: "+ex.Message.Split('\n')[0];Debug.LogException(ex);}finally{EditorUtility.ClearProgressBar();}}
  static void AddToScene(GameObject prefab){if(!prefab)throw new InvalidOperationException("Preview prefab unavailable");var instance=PrefabUtility.InstantiatePrefab(prefab) as GameObject;if(!instance)throw new InvalidOperationException("Unity could not instantiate the imported prefab");Undo.RegisterCreatedObjectUndo(instance,"Add DDON preview");Selection.activeGameObject=instance;}
  HashSet<string> SourceGraphSeeds(){var seeds=new HashSet<string>(StringComparer.OrdinalIgnoreCase);void Add(string path){if(File.Exists(path))seeds.Add(path);}
   foreach(string prefix in joints==null?new[]{selected}:new[]{selected,selected+"_"+region.ToString("D2")})foreach(string suffix in new[]{".arc","_nonfreq.arc","_sbc.arc","_sound.arc","_effect.arc"})Add(Path.Combine(StageFolder(),prefix+suffix));
   string lotFolder=Path.Combine(StageFolder(),"lot");if(Directory.Exists(lotFolder)){if(joints==null){foreach(string path in Directory.GetFiles(lotFolder,selected+"_*.arc"))Add(path);}else{
    // Observed Lestania archive convention: row (Z) m column (X) n. Include
    // stage-wide zero-cell layout separately, even if the grid marks it unassigned.
    Add(Path.Combine(lotFolder,selected+"_00m00n.arc"));
    for(int i=0;i<joints.Grid.Length;i++)if(joints.Grid[i]==region)Add(Path.Combine(lotFolder,$"{selected}_{i/joints.Width:D2}m{i%joints.Width:D2}n.arc"));
   }}
   return seeds;
  }
  void CollectSourceOnly(){try{var graph=StageSourceGraph.Collect(rom,SourceGraphSeeds(),new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase),joints==null?null:joints.Regions[region]);ArchiveTools.WriteResources(graph.Resources,Destination);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);renderDiagnostic=graph.Report;renderSources=graph.Archives.ToArray();status=graph.Summary+" No scene was saved.";EditorGUIUtility.systemCopyBuffer=graph.Report;Debug.Log("UnityMT "+graph.Report);}catch(Exception e){status="Source collection incomplete: "+e.Message;Debug.LogWarning(status);}finally{EditorUtility.ClearProgressBar();RefreshDetails();}}
  string ImportPreview(){renderDiagnostic="";renderSources=Array.Empty<string>();if(string.IsNullOrEmpty(ModelResource()))throw new InvalidDataException("Selected stage or region declares no render scheduler; choose a populated region or collect source data only.");var sources=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var missing=new List<string>();
   void Add(string path,bool required=false){if(File.Exists(path)&&(required||new FileInfo(path).Length>0))sources.Add(path);else if(required)throw new FileNotFoundException("Required archive missing",path);}
   void StageFiles(string prefix){foreach(string suffix in new[]{".arc","_nonfreq.arc","_sbc.arc"})Add(Path.Combine(StageFolder(),prefix+suffix));}
   void ResourceArchive(string resource,bool required=false){if(string.IsNullOrEmpty(resource))return;string p=Path.Combine(rom,ImportPaths.SafeRelative(resource)+".arc");Add(p,required);}
   Add(StageArchive(selected),true);StageFiles(selected);
   if(joints!=null){var r=joints.Regions[region];StageFiles(selected+"_"+region.ToString("D2"));ResourceArchive(r.Model);ResourceArchive(r.Light);if(outdoorProps&&selected=="st0100"){string folder=Path.Combine(StageFolder(),"lot");Add(Path.Combine(folder,selected+"_00m00n.arc"));for(int i=0;i<joints.Grid.Length;i++)if(joints.Grid[i]==region)Add(Path.Combine(folder,$"{selected}_{i/joints.Width:D2}m{i%joints.Width:D2}n.arc"));}}
   else {ResourceArchive(info.Model);ResourceArchive(info.Light);ResourceArchive(info.Filter);string folder=Path.Combine(StageFolder(),"lot");if(Directory.Exists(folder))foreach(string p in Directory.GetFiles(folder,selected+"_*.arc"))Add(p);}
   var allowed=new HashSet<string>{".sti",".sja",".sdl",".sbc",".mtmod",".mrl",".tex",".lot",".plt",".grs"};var resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);int done=0;
   foreach(string source in sources.OrderBy(x=>x,StringComparer.Ordinal)){EditorUtility.DisplayProgressBar("UnityMT scene import",Path.GetFileName(source),(float)done++/sources.Count);var a=new Arc(File.ReadAllBytes(source));foreach(var e in a.Entries){if(e.Path.StartsWith("effect/",StringComparison.OrdinalIgnoreCase))continue;var bytes=a.Read(e);string ext=Arc.Extension(bytes,e.Type);if(!allowed.Contains(ext))continue;
    // Do not invoke the unsupported STI importer during an otherwise valid outdoor preview.
    // Original payload remains in the source ARC; no extracted file is removed or overwritten.
    if(ext==".sti"&&joints!=null&&info==null&&string.Equals(e.Path,stiResource,StringComparison.OrdinalIgnoreCase))continue;
    string key=e.Path+ext;if(resources.TryGetValue(key,out var prior)&&!ArchiveTools.Equal(prior,bytes))throw new InvalidDataException("Conflicting stage resource: "+key);resources[key]=bytes;}}
   string Key(string resource,string ext)=>ImportPaths.SafeRelative(resource)+ext;
   string renderKey=Key(ModelResource(),".sdl");
   RenderDependencies.Plan renderPlan;try{renderPlan=RenderDependencies.Prepare(rom,StageFolder(),renderKey,resources,Destination);}catch(Exception ex){renderDiagnostic=ex.Message;throw;}
   var regionalLotKeys=resources.Keys.Where(k=>k.StartsWith("scr/"+selected+"/etc/"+selected+"_",StringComparison.OrdinalIgnoreCase)&&k.EndsWith(".lot",StringComparison.OrdinalIgnoreCase)).ToArray();
   string graphReport="";
   if(collectSourceGraph){
    var graphSeeds=SourceGraphSeeds();graphSeeds.UnionWith(sources);graphSeeds.UnionWith(renderPlan.Sources);
    var graph=StageSourceGraph.Collect(rom,graphSeeds,resources,joints==null?null:joints.Regions[region]);
    foreach(var pair in graph.Resources){if(pair.Key.EndsWith(".sti",StringComparison.OrdinalIgnoreCase)&&joints!=null&&info==null&&string.Equals(pair.Key,Key(stiResource,".sti"),StringComparison.OrdinalIgnoreCase)){resources[Path.ChangeExtension(pair.Key,".sti.mtres")]=pair.Value;continue;}resources[pair.Key]=pair.Value;}
    graphReport="\n"+graph.Report;Debug.Log("UnityMT "+graph.Summary);renderPlan.Sources.UnionWith(graph.Archives);
   }
   renderDiagnostic=renderPlan.Report+graphReport;renderSources=renderPlan.Sources.ToArray();
   Debug.Log("UnityMT scenery dependency report:\n"+renderDiagnostic);
   ArchiveTools.WriteResources(resources,Destination);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   try{RenderDependencies.Import(renderKey,renderPlan,Destination);}catch(Exception ex){renderDiagnostic=renderPlan.Report+graphReport+"\n"+ex.Message;throw;}renderDiagnostic=renderPlan.Report+graphReport;renderWarning=renderPlan.Incomplete||!string.IsNullOrEmpty(stiWarning);

   if(joints!=null){var r=joints.Regions[region];if(trees&&!string.IsNullOrEmpty(r.Metadata)){string plt=Destination+Key(r.Metadata,".plt");if(File.Exists(plt)){EditorUtility.DisplayProgressBar("UnityMT scene import","Tree models",0.9f);TreeBundleTools.Populate(plt,ObjectArchives.FromInstall(rom,TreeBundleTools.Ids(plt),missing));var plantImporter=AssetImporter.GetAtPath(plt) as PltImporter;if(plantImporter){plantImporter.lodPreview=(PltImporter.LodPreview)treeLodPreview;ImporterSettings.Commit(plantImporter);}}else missing.Add(plt);}
    string path=Destination+Key(sjaResource,".sja");var importer=AssetImporter.GetAtPath(path) as SjaImporter;if(!importer)throw new InvalidDataException("SJA importer unavailable");importer.regions=new[]{region};importer.collision=(SjaImporter.CollisionPreview)collision;importer.includeLights=lights;importer.includeTreeAnchors=trees;importer.includeGrass=grass;ImporterSettings.Commit(importer);if(missing.Count>0){renderWarning=true;Debug.LogWarning("UnityMT: missing tree resources: "+string.Join(", ",missing));}
    if(selected=="st0100"&&outdoorProps){var layouts=OutdoorProps.Find(Destination,regionalLotKeys,joints,region);var ids=layouts.Values.SelectMany(l=>l.Placements).Where(p=>joints.RegionAt(p.Position[0],p.Position[2])==region).Select(p=>p.ObjectId).Distinct().ToArray();var missingProps=new List<string>();if(layouts.Count>0){propResult=PropBundleTools.ImportObjectsWithRigidPreview(path,ObjectArchives.FromInstall(rom,ids,missingProps),layouts,p=>joints.RegionAt(p.Position[0],p.Position[2])==region,region,experimentalAnimatedProps);propWarning=propResult.Rendered<propResult.Expected||propResult.Attached!=propResult.Layouts||missingProps.Count>0;}else OutdoorProps.SetLayouts(path,region,Array.Empty<string>());}
    else OutdoorProps.SetLayouts(path,region,Array.Empty<string>());return path;
   }else{string path=Destination+Key(stiResource,".sti");var importer=AssetImporter.GetAtPath(path) as StiImporter;if(!importer)throw new InvalidDataException("STI importer unavailable");importer.collision=(StiImporter.CollisionPreview)collision;importer.includeLights=lights;
    // Save stage options before mapping, but attach layouts only after their prefab mappings
    // have been imported. The final check must inspect the assembled STI, not architecture alone.
    ImporterSettings.Commit(importer);
    if(props){
     var layouts=PropBundleTools.FindLayouts(path);
     var ids=layouts.Values.SelectMany(l=>l.Placements).Select(p=>p.ObjectId).Distinct().ToArray();
     Debug.Log($"UnityMT: {selected}: found {layouts.Count} supported layouts, {ids.Length} unique prop IDs.");
     EditorUtility.DisplayProgressBar("UnityMT scene import","Prop models",0.9f);
     propResult=PropBundleTools.ImportObjectsWithRigidPreview(path,ObjectArchives.FromInstall(rom,ids,missing),experimentalAnimatedProps:experimentalAnimatedProps);
     propWarning=propResult.Rendered<propResult.Mapped||propResult.Attached!=propResult.Layouts||missing.Count>0||(propResult.Expected>0&&propResult.Rendered==0)||(selected=="st0322"&&propResult.Rendered<95);
     if(propWarning)Debug.LogWarning("UnityMT: "+propResult.Summary+" Check layout and model diagnostics."+(selected=="st0322"?" White Deer Inn reference expects 95 static placements across 8 layouts.":""));
    }
    if(missing.Count>0)Debug.LogWarning("UnityMT: missing prop archives: "+string.Join(", ",missing));return path;}
  }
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
    message=window.status+(string.IsNullOrEmpty(window.renderDiagnostic)?"":"\n"+window.renderDiagnostic);
    return result;
   }finally{DestroyImmediate(window);}
  }
 }
}
