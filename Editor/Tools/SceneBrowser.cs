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
  [SerializeField] string rom="", search="", selected="", selectedEntry="";
  string resultPath="";
  [SerializeField] bool props=true,trees=true,lights=true,grass=false,collectSourceGraph=false,outdoorProps=false,experimentalAnimatedProps=false,graphlitMaterials=false;
  [SerializeField] int region=5,collision=1,treeLodPreview=0;
  StageCatalogue catalogue=new StageCatalogue();
  [SerializeField] string localizationCsv="";
  string catalogueStatus="";
  string[] stages=Array.Empty<string>();
  MultiColumnTreeView stageList; Label countLabel; TextField pathField; VisualElement details;
  bool refreshing,selectionVisible,diagnosticsOpen,experimentalOpen;
  StageInfo info; StageJoints joints; string stiResource,sjaResource;
  string status="",renderDiagnostic="",stiWarning="",scanStatus="";
  string[] renderSources=Array.Empty<string>();
  bool loaded; PropBundleTools.ImportResult propResult; bool propWarning,renderWarning;
  readonly Dictionary<string,StageMetadata> metadata=new Dictionary<string,StageMetadata>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,SchedulerMetadata> schedulers=new Dictionary<string,SchedulerMetadata>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,ImportOutcome> outcomes=new Dictionary<string,ImportOutcome>(StringComparer.OrdinalIgnoreCase);
  readonly HashSet<int> expanded=new HashSet<int>();
  readonly HashSet<int> visibleRoots=new HashSet<int>();
  readonly HashSet<int> visibleRows=new HashSet<int>();
  sealed class StageMetadata {
   internal StageInfo Info; internal StageJoints Joints;
   internal string Sti,Sja,Warning="",Error="";
   internal int? LotArchives;
  }
  sealed class SchedulerMetadata {
   internal int? Models;
   internal string Error="",Status="";
  }
  sealed class ImportOutcome {
   internal string Path,Summary,Diagnostic,Status;
   internal string[] Sources;
   internal bool Warning;
  }
  sealed class BrowserRow {
   internal readonly string Stage;
   internal readonly int Region; // -1 = stage; -2 = lazy expansion placeholder.
   internal BrowserRow(string stage,int region=-1){Stage=stage;Region=region;}
   internal int Id=>int.Parse(Stage.Substring(2))*256+(Region==-2?255:Region+2);
   internal string Key=>Region>=0?Stage+":"+Region.ToString("D2"):Stage;
  }
  string PrefKey=>"UnityMT.SceneBrowser.Rom."+Application.dataPath;
  [MenuItem("Tools/UnityMT/Scene Browser")]
  public static void Open()=>GetWindow<SceneBrowser>("UnityMT Scenes");
  void OnEnable(){
   minSize=new Vector2(340,400);
   if(string.IsNullOrEmpty(rom))rom=EditorPrefs.GetString(PrefKey,"");
   if(!string.IsNullOrEmpty(rom))Scan();
  }
  static BrowserRow ParseRow(string key){
   if(string.IsNullOrEmpty(key))return null;
   var parts=key.Split(':');
   if(parts[0].Length!=6||!parts[0].StartsWith("st",StringComparison.OrdinalIgnoreCase)||!parts[0].Skip(2).All(char.IsDigit))return null;
   if(parts.Length==1)return new BrowserRow(parts[0]);
   return parts.Length==2&&int.TryParse(parts[1],out int index)&&index>=0&&index<=128?new BrowserRow(parts[0],index):null;
  }
  string StageName(string id){
   if(Names.TryGetValue(id,out var name))return name;
   if(catalogue.Entries.TryGetValue(id,out var entry))return string.IsNullOrWhiteSpace(entry.English)?entry.Japanese:entry.English;
   return id;
  }
  string SceneName(BrowserRow row){
   if(row.Region==-2)return "Inspect stage…";
   if(row.Region<0)return StageName(row.Stage);
   if(row.Key==MysreeEntry)return "Mysree Forest";
   if(metadata.TryGetValue(row.Stage,out var m)&&m.Joints!=null&&row.Region<m.Joints.Regions.Length){
    string model=m.Joints.Regions[row.Region].Model;
    if(!string.IsNullOrEmpty(model))return Path.GetFileName(model.Replace('\\','/'));
   }
   return "Region "+row.Region.ToString("D2");
  }
  string Label(string key){
   var row=ParseRow(key);
   return row==null?"":SceneName(row)+" — "+row.Stage+(row.Region<0?"":" / "+row.Region.ToString("D2"));
  }
  bool Contains(string value)=>!string.IsNullOrEmpty(value)&&value.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;
  bool Matches(BrowserRow row){
   if(string.IsNullOrWhiteSpace(search))return true;
   if(row.Region==-2)return false;
   if(Contains(SceneName(row))||Contains(row.Key)||Contains(row.Stage+(row.Region<0?"":" / "+row.Region.ToString("D2"))))return true;
   return row.Region<0&&catalogue.Entries.TryGetValue(row.Stage,out var e)&&(Contains(e.Japanese)||Contains(e.English));
  }
  void LoadCatalogue(){
   catalogue=new StageCatalogue();
   try{
    string csv=string.IsNullOrEmpty(localizationCsv)?StageCatalogue.FindLocalCsv(rom):localizationCsv;
    catalogue=StageCatalogue.Read(csv);
    catalogueStatus=csv==null?"Optional: load localisation CSV for more names.":$"{stages.Count(id=>catalogue.Entries.ContainsKey(id))} / {stages.Length} localised stages";
   }catch(Exception ex){catalogueStatus="Localisation unavailable: "+ex.Message;}
  }
  void ChooseCatalogue(){
   string path=EditorUtility.OpenFilePanel("Choose stage_list.csv",rom,"csv");
   if(string.IsNullOrEmpty(path))return;
   localizationCsv=path;LoadCatalogue();RefreshList();RefreshDetails();
  }
  void Scan(){
   metadata.Clear();schedulers.Clear();expanded.Clear();visibleRoots.Clear();
   stages=Array.Empty<string>();loaded=false;info=null;joints=null;resultPath="";status="";stiWarning="";
   try{
    var folder=Path.Combine(rom,"stage");
    if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Select a DDON installation or nativePC/rom directory.");
    stages=Directory.GetDirectories(folder).Select(Path.GetFileName).Where(id=>id.Length==6&&id.StartsWith("st",StringComparison.OrdinalIgnoreCase)&&id.Skip(2).All(char.IsDigit)&&File.Exists(Path.Combine(folder,id,id+".arc"))).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
    LoadCatalogue();scanStatus=$"{stages.Length} stage archives found.";
    if(string.IsNullOrEmpty(selectedEntry))selectedEntry=selected;
    var row=ParseRow(selectedEntry);
    if(row!=null&&stages.Contains(row.Stage))LoadEntry(row.Key);
   }catch(Exception ex){scanStatus=ex.Message;}
  }
  static string NormalizeRoot(string path){
   foreach(var p in new[]{Path.Combine(path,"nativePC","rom"),Path.Combine(path,"rom"),path})
    if(Directory.Exists(Path.Combine(p,"stage"))&&Directory.Exists(Path.Combine(p,"scr")))return Path.GetFullPath(p);
   throw new DirectoryNotFoundException("Expected DDON installation, nativePC, or rom directory.");
  }
  StageMetadata Inspect(string id){
   if(metadata.TryGetValue(id,out var cached))return cached;
   var m=new StageMetadata();metadata.Add(id,m);
   try{
    var a=new Arc(File.ReadAllBytes(StageArchive(id)));byte[] stiBytes=null;
    foreach(var e in a.Entries){
     if(!string.Equals(Path.GetFileName(e.Path),id,StringComparison.OrdinalIgnoreCase))continue;
     var data=a.Read(e);
     switch(Arc.Extension(data,e.Type)){
      case ".sti":if(stiBytes!=null)throw new InvalidDataException("Multiple STI resources");stiBytes=data;m.Sti=e.Path;break;
      case ".sja":if(m.Joints!=null)throw new InvalidDataException("Multiple SJA resources");m.Joints=new StageJoints(data);m.Sja=e.Path;break;
     }
    }
    if(stiBytes!=null){
     try{m.Info=new StageInfo(stiBytes);}
     catch(Exception ex) when(m.Joints!=null&&(ex is InvalidDataException||ex is OverflowException)){
      m.Warning="STI unsupported: "+ex.Message+"; using independently validated SJA. Global STI metadata not assembled.";
     }
    }
    if(m.Info==null&&m.Joints==null)throw new InvalidDataException("No supported stage definition in main ARC");
   }catch(Exception ex){m.Error=ex.Message;m.Info=null;m.Joints=null;}
   if(m.Info!=null&&m.Joints==null){
    try{string folder=Path.Combine(rom,"stage",id,"lot");m.LotArchives=Directory.Exists(folder)?Directory.GetFiles(folder,id+"_*.arc").Length:0;}
    catch(IOException){}catch(UnauthorizedAccessException){}
   }
   return m;
  }
  string StageFolder()=>Path.Combine(rom,"stage",selected);
  string StageArchive(string id)=>Path.Combine(rom,"stage",id,id+".arc");
  string SchedulerResource(BrowserRow row,StageMetadata m){
   if(m.Joints!=null)return row.Region>=0&&row.Region<m.Joints.Regions.Length?m.Joints.Regions[row.Region].Model:null;
   return row.Region<0?m.Info?.Model:null;
  }
  // Inspect only the selected area's expected scheduler. Import may resolve
  // a missing scheduler elsewhere; browsing does not build that global index.
  void InspectScheduler(BrowserRow row,StageMetadata m){
   if(!ValidArea(row,m)||schedulers.ContainsKey(row.Key))return;
   string model=SchedulerResource(row,m);
   if(string.IsNullOrEmpty(model))return;
   var result=new SchedulerMetadata();schedulers.Add(row.Key,result);
   try{
    string stem=ImportPaths.SafeRelative(model);
    string archive=Path.Combine(rom,stem+".arc");
    if(!File.Exists(archive)||new FileInfo(archive).Length==0)return;
    byte[] payload=null;
    foreach(var match in Arc.ReadIndex(archive).Where(e=>string.Equals(e.Path,stem,StringComparison.OrdinalIgnoreCase)).GroupBy(e=>new{e.Path,e.Type})){
     foreach(byte[] data in Arc.ReadExactCopies(archive,match.Key.Path,match.Key.Type,32*1024*1024)){
      if(Arc.Extension(data,match.Key.Type)!=".sdl")continue;
      if(payload!=null&&!ArchiveTools.Equal(payload,data))throw new InvalidDataException("Conflicting scheduler payloads in expected archive.");
      payload=data;
     }
    }
    if(payload==null){result.Status="Scheduler not in expected archive";return;}
    var scheduler=new Scheduler(payload);
    var models=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(var track in scheduler.Tracks.Where(t=>t.Kind==2)){
     var modelTrack=scheduler.Property(track,"mpModel");
     if(modelTrack?.Resource!=null&&modelTrack.ResourceType==0x58a15856u)models.Add(modelTrack.Resource);
    }
    result.Models=models.Count;
    if(models.Count==0)result.Status="No supported model bindings";
   }catch(Exception ex){result.Error=ex.Message;result.Status="Scheduler metadata unreadable / unsupported";}
  }
  bool ValidArea(BrowserRow row,StageMetadata m){
   if(!string.IsNullOrEmpty(m.Error))return false;
   if(m.Joints==null)return row.Region==-1&&m.Info!=null;
   if(row.Region<0||row.Region>=m.Joints.Regions.Length)return false;
   return row.Key!=MysreeEntry||m.Joints.Regions[row.Region].Model.Replace('\\','/').EndsWith("/ma005_m00",StringComparison.OrdinalIgnoreCase);
  }
  string AreaStatus(BrowserRow row){
   if(row.Region==-2)return "";
   if(!metadata.TryGetValue(row.Stage,out var m))return "Not checked";
   if(!string.IsNullOrEmpty(m.Error))return "Metadata unreadable / unsupported";
   if(m.Joints!=null&&row.Region<0)return "Choose a region";
   if(!ValidArea(row,m))return "Region unavailable";
   string model=SchedulerResource(row,m);
   if(string.IsNullOrEmpty(model))return "No scheduler declared";
   try{
    string archive=Path.Combine(rom,ImportPaths.SafeRelative(model)+".arc");
    if(!File.Exists(archive))return "Scheduler archive missing";
    if(new FileInfo(archive).Length==0)return "Scheduler archive empty";
    if(schedulers.TryGetValue(row.Key,out var probe)&&!string.IsNullOrEmpty(probe.Status))return probe.Status;
    return "No known blocker";
   }catch(Exception){return "Scheduler reference unreadable";}
  }
  int? EvidenceCount(BrowserRow row,string column){
   if(row.Region==-2||!metadata.TryGetValue(row.Stage,out var m)||!ValidArea(row,m))return null;
   switch(column){
    case "geometry":return schedulers.TryGetValue(row.Key,out var probe)?probe.Models:null;
    case "props":return m.Joints==null?m.LotArchives:null;
    case "collision":return (m.Joints==null?m.Info.Collisions:m.Joints.Regions[row.Region].Collision).Count(c=>!string.IsNullOrEmpty(c));
    default:return null;
   }
  }
  string Cell(BrowserRow row,string column){
   if(row.Region==-2)return column=="scene"?SceneName(row):"";
   switch(column){
    case "scene":return SceneName(row);
    case "stage":return row.Stage;
    case "region":return row.Region<0?"—":row.Region.ToString("D2");
    case "status":return AreaStatus(row);
   }
   if(!metadata.TryGetValue(row.Stage,out var m)||!ValidArea(row,m))return "—";
   switch(column){
    case "geometry":return string.IsNullOrEmpty(SchedulerResource(row,m))?"No scheduler":schedulers.TryGetValue(row.Key,out var probe)&&probe.Models.HasValue?probe.Models.Value+" MOD references":"Scheduler declared";
    case "props":return m.Joints==null&&m.LotArchives.HasValue?m.LotArchives.Value+" LOT archives":"—";
    case "collision":return (m.Joints==null?m.Info.Collisions:m.Joints.Regions[row.Region].Collision).Count(c=>!string.IsNullOrEmpty(c))+" references";
    default:return "—";
   }
  }
  void LoadEntry(string entry){
   var row=ParseRow(entry);if(row==null)return;
   selectedEntry=row.Key;selected=row.Stage;region=row.Region;
   LoadStage(row.Stage);
   var m=metadata[row.Stage];
   loaded=ValidArea(row,m);
   if(loaded)InspectScheduler(row,m);
   status=AreaStatus(row);
   if(row.Region>=0&&loaded)expanded.Add(new BrowserRow(row.Stage).Id);
   if(outcomes.TryGetValue(row.Key,out var outcome)){
    resultPath=outcome.Path;renderDiagnostic=outcome.Diagnostic;renderSources=outcome.Sources;status=outcome.Status;renderWarning=outcome.Warning;
   }
  }
  // The batch facade and the window share the same metadata reader and import path.
  void LoadStage(string id){
   selected=id;resultPath="";renderDiagnostic="";renderSources=Array.Empty<string>();propResult=null;propWarning=false;renderWarning=false;
   var m=Inspect(id);info=m.Info;joints=m.Joints;stiResource=m.Sti;sjaResource=m.Sja;stiWarning=m.Warning;
   loaded=string.IsNullOrEmpty(m.Error)&&(joints==null?info!=null:region>=0&&region<joints.Regions.Length);
   status=loaded?"Metadata read. Prefab not verified.":string.IsNullOrEmpty(m.Error)?"Choose an available region.":"Stage metadata unavailable: "+m.Error;
  }
  public void CreateGUI(){
   var root=rootVisualElement;root.Clear();root.style.flexDirection=FlexDirection.Column;root.style.flexGrow=1;root.style.minHeight=0;
   var header=new VisualElement();header.style.flexShrink=0;header.style.paddingLeft=4;header.style.paddingRight=4;
   var row=Horizontal();header.Add(row);
   pathField=new TextField{isReadOnly=true,value=rom};pathField.style.flexGrow=1;pathField.style.minWidth=0;pathField.tooltip=rom;row.Add(pathField);
   row.Add(new Button(()=>{
    string p=EditorUtility.OpenFolderPanel("Select DDON installation",rom,"");if(string.IsNullOrEmpty(p))return;
    try{string next=NormalizeRoot(p);if(!string.Equals(rom,next,StringComparison.OrdinalIgnoreCase))outcomes.Clear();rom=next;EditorPrefs.SetString(PrefKey,rom);Scan();}catch(Exception ex){scanStatus=ex.Message;}
    RefreshList();RefreshDetails();
   }){text="Browse…"});
   row.Add(new Button(()=>{Scan();RefreshList();RefreshDetails();}){text="Rescan"});
   var searchField=new TextField("Search"){value=search};header.Add(searchField);
   searchField.RegisterValueChangedCallback(e=>{search=e.newValue;RefreshList();RefreshDetails();});
   var catalogueRow=Horizontal();header.Add(catalogueRow);countLabel=new Label();countLabel.style.flexGrow=1;countLabel.style.whiteSpace=WhiteSpace.Normal;catalogueRow.Add(countLabel);
   catalogueRow.Add(new Button(ChooseCatalogue){text="Localisation…"});root.Add(header);

   // Vertical split keeps both the table and scrolling details usable when docked.
   var split=new TwoPaneSplitView(0,220,TwoPaneSplitViewOrientation.Vertical);split.style.flexGrow=1;split.style.minHeight=0;root.Add(split);
   stageList=new MultiColumnTreeView{fixedItemHeight=22,selectionType=SelectionType.Single,virtualizationMethod=CollectionVirtualizationMethod.FixedHeight,horizontalScrollingEnabled=true};
#if UNITY_6000_0_OR_NEWER
   stageList.sortingMode=ColumnSortingMode.Custom;
#else
   stageList.sortingEnabled=true;
#endif
   stageList.style.flexGrow=1;stageList.style.minHeight=0;
   AddColumn("scene","Scene",180,false);
   AddColumn("stage","Stage ID",68,false);
   AddColumn("region","Region",55,false);
   AddColumn("status","Import Status",175,false);
   AddColumn("geometry","Geometry",135,true);
   AddColumn("props","Props",110,true);
   AddColumn("collision","Collision",95,true);
   stageList.columnSortingChanged+=()=>{if(!refreshing){RefreshList();RefreshDetails();}};
   stageList.selectedIndicesChanged+=indices=>{
    if(refreshing)return;
    int index=indices.DefaultIfEmpty(-1).First();
    if(index<0){selectionVisible=false;RefreshDetails();return;}
    var item=stageList.GetItemDataForIndex<BrowserRow>(index);
    if(item==null||item.Region==-2){RefreshList();RefreshDetails();return;}
    LoadEntry(item.Key);RefreshList();RefreshDetails();
   };
   // TwoPaneSplitView sizes its direct children itself, by setting their height.
   // A CollectionView carries flex-basis 0, which takes precedence over height in
   // flex layout and clamps it to min-height. Give the split plain containers and
   // let the tree and the details scroll view fill them.
   var treePane=new VisualElement();treePane.style.minHeight=0;treePane.Add(stageList);split.Add(treePane);
   var detailPane=new VisualElement();detailPane.style.minHeight=0;split.Add(detailPane);
   var scroll=new ScrollView();scroll.style.flexGrow=1;scroll.style.minHeight=0;detailPane.Add(scroll);
   details=new VisualElement();details.style.paddingLeft=8;details.style.paddingRight=8;details.style.paddingBottom=8;scroll.Add(details);
   // Unity 2022.3 does not expose the newer expansion event. Poll only visible
   // stage root IDs; no archive IO unless the user actually expands an unchecked stage.
   stageList.schedule.Execute(InspectExpanded).Every(150);
   RefreshList();RefreshDetails();
  }
  static VisualElement Horizontal(){var r=new VisualElement();r.style.flexDirection=FlexDirection.Row;return r;}
  void AddColumn(string name,string title,int width,bool optional){
   stageList.columns.Add(new Column{name=name,title=title,width=width,minWidth=45,optional=optional,visible=!optional,sortable=true,resizable=true,stretchable=name=="scene"||name=="status",
    makeCell=()=>{var l=new Label();l.style.unityTextAlign=TextAnchor.MiddleLeft;return l;},
    bindCell=(element,index)=>{var l=(Label)element;var row=stageList.GetItemDataForIndex<BrowserRow>(index);l.text=row==null?"":Cell(row,name);l.tooltip=l.text;}
   });
  }
  void RememberExpansion(){
   foreach(int id in visibleRoots){if(stageList.IsExpanded(id))expanded.Add(id);else if(string.IsNullOrWhiteSpace(search))expanded.Remove(id);}
  }
  void InspectExpanded(){
   if(refreshing||stageList==null)return;
   var pending=stages.Where(id=>!metadata.ContainsKey(id)&&visibleRoots.Contains(new BrowserRow(id).Id)&&stageList.IsExpanded(new BrowserRow(id).Id)).ToArray();
   if(pending.Length==0)return;
   foreach(string id in pending){var m=Inspect(id);if(m.Joints==null)InspectScheduler(new BrowserRow(id),m);}
   RefreshList();RefreshDetails();
  }
  List<BrowserRow> SortRows(IEnumerable<BrowserRow> rows){
   var result=rows.ToList();var sorts=stageList.sortedColumns.ToArray();
   result.Sort((a,b)=>{
    foreach(var sort in sorts){
     string column=sort.columnName;
     int cmp;
     if(column=="geometry"||column=="props"||column=="collision"){
      int? left=EvidenceCount(a,column),right=EvidenceCount(b,column);
      if(left.HasValue!=right.HasValue)return left.HasValue?-1:1; // Unknown is not zero.
      cmp=left.HasValue?left.Value.CompareTo(right.Value):StringComparer.OrdinalIgnoreCase.Compare(Cell(a,column),Cell(b,column));
     }else cmp=column=="region"?a.Region.CompareTo(b.Region):StringComparer.OrdinalIgnoreCase.Compare(Cell(a,column),Cell(b,column));
     if(cmp!=0)return sort.direction==SortDirection.Descending?-cmp:cmp;
    }
    int stage=StringComparer.Ordinal.Compare(a.Stage,b.Stage);return stage!=0?stage:a.Region.CompareTo(b.Region);
   });return result;
  }
  IEnumerable<BrowserRow> Children(BrowserRow parent){
   if(metadata.TryGetValue(parent.Stage,out var m)){
    if(m.Joints!=null)for(int i=0;i<m.Joints.Regions.Length;i++)yield return new BrowserRow(parent.Stage,i);
    // Keep the named catalogue region discoverable even when its definition is unreadable.
    if(parent.Stage=="st0100"&&(m.Joints==null||m.Joints.Regions.Length<=5))yield return new BrowserRow(parent.Stage,5);
   }else{
    if(parent.Stage=="st0100")yield return new BrowserRow(parent.Stage,5);
    yield return new BrowserRow(parent.Stage,-2);
   }
  }
  void RefreshList(){
   if(stageList==null)return;
   refreshing=true;
   try{
    RememberExpansion();visibleRoots.Clear();visibleRows.Clear();
    var roots=new List<TreeViewItemData<BrowserRow>>();var open=new HashSet<int>();
    foreach(var parent in SortRows(stages.Select(id=>new BrowserRow(id)))){
     bool parentMatches=Matches(parent);
     var children=SortRows(Children(parent).Where(c=>parentMatches||Matches(c)));
     if(!parentMatches&&children.Count==0)continue;
     visibleRoots.Add(parent.Id);visibleRows.Add(parent.Id);
     foreach(var child in children)if(child.Region!=-2)visibleRows.Add(child.Id);
     roots.Add(new TreeViewItemData<BrowserRow>(parent.Id,parent,children.Select(c=>new TreeViewItemData<BrowserRow>(c.Id,c)).ToList()));
     if(expanded.Contains(parent.Id)||!string.IsNullOrWhiteSpace(search)&&children.Any(c=>c.Region>=0&&Matches(c)))open.Add(parent.Id);
    }
    pathField.SetValueWithoutNotify(rom);pathField.tooltip=rom;
    countLabel.text=$"{roots.Count} / {stages.Length} stages · {catalogueStatus}";
    if(stages.Length==0)countLabel.text=string.IsNullOrEmpty(scanStatus)?"Choose a DDON installation.":scanStatus;
    stageList.SetRootItems(roots);stageList.Rebuild();
    foreach(int id in visibleRoots){if(open.Contains(id))stageList.ExpandItem(id);else stageList.CollapseItem(id);}
    var current=ParseRow(selectedEntry);
    selectionVisible=current!=null&&visibleRows.Contains(current.Id)&&(current.Region<0||stageList.IsExpanded(new BrowserRow(current.Stage).Id));
    stageList.SetSelectionByIdWithoutNotify(selectionVisible?new[]{current.Id}:Array.Empty<int>());
   }finally{refreshing=false;}
  }
  string LikelyPath(){
   string resource=joints==null?stiResource:sjaResource;
   try{return string.IsNullOrEmpty(resource)?"":Destination+ImportPaths.SafeRelative(resource)+(joints==null?".sti":".sja");}catch(InvalidDataException){return "";}
  }
  string ExistingPath(){
   if(!loaded||string.IsNullOrEmpty(ModelResource()))return "";
   string path=LikelyPath();
   if(string.IsNullOrEmpty(path))return "";
   if(joints!=null){
    var importer=AssetImporter.GetAtPath(path) as SjaImporter;
    if(!importer||!(importer.regions??Array.Empty<int>()).Contains(region))return "";
   }
   try{RequireScenery(AssetDatabase.LoadAssetAtPath<GameObject>(path));return path;}catch(InvalidDataException){return "";}
  }
  bool SharedRegionChange(string path){
   if(joints==null||string.IsNullOrEmpty(path))return false;
   var importer=AssetImporter.GetAtPath(path) as SjaImporter;
   return importer&&!(importer.regions??Array.Empty<int>()).SequenceEqual(new[]{region});
  }
  static readonly Color MutedText=new Color(.68f,.68f,.68f),Hairline=new Color(0f,0f,0f,.35f),CardBack=new Color(0f,0f,0f,.18f);
  void RefreshDetails(){
   if(details==null)return;details.Clear();
   if(!selectionVisible){Muted(string.IsNullOrEmpty(selectedEntry)?"Select a stage or region to inspect its source.":"Selection is hidden or unavailable. Clear the filter or choose another row.");return;}
   var row=ParseRow(selectedEntry);if(row==null)return;
   if(!metadata.TryGetValue(row.Stage,out var m)){Header("Not checked");Muted("Select this row to inspect its metadata.");return;}
   string areaStatus=AreaStatus(row);
   Header(areaStatus);
   if(!loaded){
    string reason=!string.IsNullOrEmpty(m.Error)?m.Error:m.Joints!=null&&row.Region<0?"This stage has "+m.Joints.Regions.Length+" regions. Expand it and select a region.":"The selected region is unavailable or does not match the source definition.";
    details.Add(new HelpBox(areaStatus+": "+reason,HelpBoxMessageType.Warning));
   }else{
    string path=LikelyPath(),model=ModelResource();
    bool canImport=!string.IsNullOrEmpty(path)&&!string.IsNullOrEmpty(model)&&areaStatus!="Scheduler reference unreadable"&&areaStatus!="No supported model bindings";
    if(!canImport)details.Add(new HelpBox((string.IsNullOrEmpty(path)?"Stage asset path unavailable":areaStatus)+". This area cannot build a prefab. Select another region or collect the source data.",HelpBoxMessageType.Warning));
    else if(areaStatus!="No known blocker"){
     string issue=schedulers.TryGetValue(row.Key,out var probe)&&!string.IsNullOrEmpty(probe.Error)?" "+probe.Error:"";
     details.Add(new HelpBox(areaStatus+"."+issue+" Check the installation. Another copy may be resolved during import.",HelpBoxMessageType.Warning));
    }

    Section("Source");
    Field("Prefab",path);
    Field("Render Scheduler",model);
    Field("Light Scheduler",joints!=null?joints.Regions[region].Light:info.Light);
    if(joints!=null)Field("Tree Placement",joints.Regions[region].Metadata);

    Section("Evidence");
    var stats=Horizontal();details.Add(stats);
    Stat(stats,"Geometry",Cell(row,"geometry"));
    Stat(stats,"Props",Cell(row,"props"));
    Stat(stats,"Collision",Cell(row,"collision"));
    Muted("Counts are source references, not rendered output.");

    if(!string.IsNullOrEmpty(stiWarning))details.Add(new HelpBox(stiWarning,HelpBoxMessageType.Warning));
    if(SharedRegionChange(path))details.Add(new HelpBox("Importing another region updates the shared SJA asset and its linked prefabs. Browsing does not change them.",HelpBoxMessageType.Warning));

    Section("Import Options");
    if(joints!=null){
     AddToggle(details,"Populate Trees",trees,v=>trees=v);
     var lod=new PopupField<string>("Tree LOD Preview",new List<string>{"All source groups (legacy)","Near (bit 0)","Middle (bit 1)","Far (bit 2; nearer fallback)"},treeLodPreview);
     lod.SetEnabled(trees);lod.RegisterValueChangedCallback(e=>treeLodPreview=lod.index);details.Add(lod);
    }else AddToggle(details,"Resolve Static Props",props,v=>props=v);
    AddToggle(details,"Include Authored Lights",lights,v=>lights=v);
    bool pairedCollision=false;
    if(joints!=null)StageCollisionPreviewPolicy.Select(joints.Regions[region].Collision,0,out pairedCollision);
    var collisionField=new PopupField<string>("Collision",pairedCollision?new List<string>{"None","H / all matched chunks","E / all matched chunks"}:new List<string>{"None","H / first reference","E / second reference"},collision);
    if(pairedCollision)collisionField.tooltip="Complete matched H/E source path profile. Gameplay collision masks and sidedness are not verified.";
    collisionField.RegisterValueChangedCallback(e=>collision=collisionField.index);details.Add(collisionField);
    var experimental=new Foldout{text="Experimental Options",value=experimentalOpen};experimental.RegisterValueChangedCallback(e=>experimentalOpen=e.newValue);details.Add(experimental);
    if(joints!=null){
     AddToggle(experimental,"Resolve Regional Static Props",outdoorProps,v=>{outdoorProps=v;RefreshDetails();});
      if(outdoorProps&&selected!="st0100")experimental.Add(new HelpBox("Uses the selected SJA grid region and supported LOT placements. Retail area validation currently covers st0100 / 05 only.",HelpBoxMessageType.Info));
     AddToggle(experimental,"Grass Preview",grass,v=>grass=v);
    }
    if(joints==null||outdoorProps)AddToggle(experimental,"Resolve Rigid Props and Native Motion Clips",experimentalAnimatedProps,v=>experimentalAnimatedProps=v);
    AddToggle(experimental,"Graphlit Material Preview",graphlitMaterials,v=>{graphlitMaterials=v;RefreshDetails();});
    if(graphlitMaterials)experimental.Add(new HelpBox("Prepares shared shaders and enables Graphlit projection on stage material libraries. Existing external overrides and custom shader settings are preserved. Disable per MRL importer to restore its fallback.",HelpBoxMessageType.Info));
    var primary=AddButton(details,"Import Prefab",()=>{Run(false);RefreshList();RefreshDetails();});primary.style.height=28;primary.SetEnabled(canImport);
    var actions=Horizontal();actions.style.flexWrap=Wrap.Wrap;details.Add(actions);
    AddButton(actions,"Import and Add to Scene",()=>{Run(true);RefreshList();RefreshDetails();}).SetEnabled(canImport);

    string existing=ExistingPath();
    if(!string.IsNullOrEmpty(existing)){
     Section("Existing Prefab");
     Field("Asset",existing);
     var existingActions=Horizontal();existingActions.style.flexWrap=Wrap.Wrap;details.Add(existingActions);
     AddButton(existingActions,"Select Prefab",()=>{var a=AssetDatabase.LoadAssetAtPath<GameObject>(existing);if(a){Selection.activeObject=a;EditorGUIUtility.PingObject(a);}});
     AddButton(existingActions,"Add Prefab",()=>{try{if(ExistingPath()!=existing)throw new InvalidDataException("The existing prefab no longer represents this area.");var a=AssetDatabase.LoadAssetAtPath<GameObject>(existing);RequireScenery(a);AddToScene(a);}catch(Exception ex){status=ex.Message;RefreshDetails();}});
    }else Muted("No prefab for this area.");
   }
   if(outcomes.TryGetValue(row.Key,out var result)){
    Section("Last Import");
    details.Add(new HelpBox(result.Status,result.Warning?HelpBoxMessageType.Warning:HelpBoxMessageType.Info));
    foreach(string line in (result.Summary??"").Split('\n')){
     int colon=line.IndexOf(": ",StringComparison.Ordinal);
     if(colon>0)Field(line.Substring(0,colon),line.Substring(colon+2));else if(!string.IsNullOrWhiteSpace(line))Muted(line);
    }
    if(!string.IsNullOrEmpty(result.Path)&&ExistingPath()!=result.Path)Muted("This result no longer matches the current prefab.");
   }
   if(!string.IsNullOrEmpty(status)&&status!=areaStatus&&(!outcomes.TryGetValue(row.Key,out var prior)||status!=prior.Status))Muted(status);
   var diagnostic=new Foldout{text="Diagnostics",value=diagnosticsOpen};diagnostic.style.marginTop=10;diagnostic.RegisterValueChangedCallback(e=>diagnosticsOpen=e.newValue);details.Add(diagnostic);
   if(loaded){
    AddToggle(diagnostic,"Collect Source Resources During Import (Experimental)",collectSourceGraph,v=>collectSourceGraph=v);
    AddButton(diagnostic,"Copy Diagnostic",()=>EditorGUIUtility.systemCopyBuffer=RenderDiagnostic());
    AddButton(diagnostic,"Export Probe…",ExportRenderProbe);
   }
   if((m.Joints==null||loaded)&&File.Exists(StageArchive(selected)))AddButton(diagnostic,"Collect Source Graph",CollectSourceOnly);
   Muted("Material remaps are preserved.");
  }
  void Header(string areaStatus){
   var head=Horizontal();head.style.alignItems=Align.Center;head.style.marginBottom=4;
   var title=new Label(Label(selectedEntry));title.style.unityFontStyleAndWeight=FontStyle.Bold;title.style.fontSize=13;title.style.flexGrow=1;title.style.whiteSpace=WhiteSpace.Normal;head.Add(title);
   head.Add(StatusPill(areaStatus));details.Add(head);
  }
  void Section(string title){
   var head=new VisualElement();head.style.marginTop=10;head.style.paddingTop=6;head.style.marginBottom=2;head.style.borderTopWidth=1;head.style.borderTopColor=Hairline;
   var label=new Label(title);label.style.fontSize=10;label.style.unityFontStyleAndWeight=FontStyle.Bold;label.style.color=MutedText;head.Add(label);details.Add(head);
  }
  void Field(string name,string value){
   var row=new VisualElement();row.style.flexDirection=FlexDirection.Row;row.style.marginBottom=1;
   var key=new Label(name);key.style.minWidth=120;key.style.flexShrink=0;key.style.color=MutedText;key.style.unityTextAlign=TextAnchor.UpperLeft;
   var val=new Label(string.IsNullOrEmpty(value)?"None":value);val.style.flexGrow=1;val.style.flexShrink=1;val.style.whiteSpace=WhiteSpace.Normal;val.style.unityTextAlign=TextAnchor.UpperLeft;
   row.Add(key);row.Add(val);details.Add(row);
  }
  static void Stat(VisualElement parent,string caption,string value){
   var box=new VisualElement();box.style.flexGrow=1;box.style.flexBasis=0;box.style.marginRight=6;box.style.paddingLeft=6;box.style.paddingRight=6;box.style.paddingTop=4;box.style.paddingBottom=4;box.style.backgroundColor=CardBack;
   box.style.borderTopLeftRadius=3f;box.style.borderTopRightRadius=3f;box.style.borderBottomLeftRadius=3f;box.style.borderBottomRightRadius=3f;
   var label=new Label(caption);label.style.fontSize=10;label.style.unityFontStyleAndWeight=FontStyle.Bold;label.style.color=MutedText;box.Add(label);
   var text=new Label(string.IsNullOrEmpty(value)?"None":value);text.style.whiteSpace=WhiteSpace.Normal;box.Add(text);parent.Add(box);
  }
  static Label StatusPill(string status){
   var pill=new Label(status);pill.style.fontSize=10;pill.style.unityFontStyleAndWeight=FontStyle.Bold;pill.style.color=Color.white;pill.style.whiteSpace=WhiteSpace.Normal;pill.style.marginLeft=8;
   pill.style.paddingLeft=7;pill.style.paddingRight=7;pill.style.paddingTop=2;pill.style.paddingBottom=2;pill.style.backgroundColor=StatusColor(status);
   pill.style.borderTopLeftRadius=8f;pill.style.borderTopRightRadius=8f;pill.style.borderBottomLeftRadius=8f;pill.style.borderBottomRightRadius=8f;return pill;
  }
  static Color StatusColor(string status){
   if(status=="No known blocker")return new Color(.16f,.45f,.22f);
   if(status.IndexOf("unreadable",StringComparison.OrdinalIgnoreCase)>=0||status.IndexOf("unavailable",StringComparison.OrdinalIgnoreCase)>=0||status.IndexOf("missing",StringComparison.OrdinalIgnoreCase)>=0||status.IndexOf("No scheduler",StringComparison.Ordinal)>=0||status.IndexOf("No supported",StringComparison.Ordinal)>=0)return new Color(.52f,.2f,.18f);
   return new Color(.42f,.34f,.12f);
  }
  void Muted(string message){var l=new Label(message);l.style.whiteSpace=WhiteSpace.Normal;l.style.color=MutedText;details.Add(l);}
  void AddToggle(VisualElement parent,string label,bool value,Action<bool> change){
   var t=new Toggle(label){value=value};t.RegisterValueChangedCallback(e=>{change(e.newValue);if(label=="Populate Trees")RefreshDetails();});parent.Add(t);
  }
  static Button AddButton(VisualElement parent,string label,Action action){var b=new Button(action){text=label};b.style.flexGrow=1;parent.Add(b);return b;}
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
  string OutputSummary(GameObject prefab){
   Transform root=joints==null?prefab.transform:prefab.transform.Find("Region_"+region.ToString("D2"));
   var children=Enumerable.Range(0,root.childCount).Select(root.GetChild).ToArray();
   int ActiveMeshes(Transform t)=>t.GetComponentsInChildren<MeshRenderer>(false).Count(r=>r.enabled&&r.GetComponent<MeshFilter>()&&r.GetComponent<MeshFilter>().sharedMesh&&r.GetComponent<MeshFilter>().sharedMesh.vertexCount>0);
   int scenery=children.Where(t=>t.name.StartsWith("Render_",StringComparison.Ordinal)&&t.gameObject.activeSelf).Sum(ActiveMeshes);
   IEnumerable<Transform> ActiveRoots(string prefix)=>children.Where(t=>t.name.StartsWith(prefix,StringComparison.Ordinal)&&t.gameObject.activeSelf);
   int Roots(string prefix)=>ActiveRoots(prefix).Count();
   string Requested(bool requested,int count,string noun)=>!requested?"Not requested"+(count>0?"; "+count+" existing active "+noun+" retained":""):count==0?"Requested; none built":count+" active "+noun;
   var lines=new List<string>{
    "Geometry: "+scenery+" active architectural mesh renderers",
    "Collision: "+Requested(collision!=0,ActiveRoots("Collision_").Sum(t=>t.GetComponentsInChildren<Collider>(false).Count(c=>c.enabled)),"colliders"),
    "Lights: "+Requested(lights,ActiveRoots("Lighting_").Sum(t=>t.GetComponentsInChildren<Light>(false).Count(l=>l.enabled)),"lights")
   };
   bool resolve=joints==null?props:outdoorProps;
   lines.Add("Props: "+(!resolve?Requested(false,Roots("Layout_"),"layout roots"):propResult==null||propResult.Layouts==0?"Requested; no supported layouts resolved":propResult.Summary));
   if(joints!=null){
    lines.Add("Trees: "+Requested(trees,Roots("Trees_"),"tree roots"));
    lines.Add("Grass: "+Requested(grass,Roots("Grass_"),"grass roots"));
   }
   lines.Add("Additional source graph: "+(collectSourceGraph?"Requested":"Not requested"));
   if(renderWarning)lines.Add("Scenery or vegetation dependencies incomplete; see Diagnostics.");
   if(propWarning)lines.Add("Prop assembly incomplete; see Diagnostics and Console.");
   return string.Join("\n",lines);
  }
  void Run(bool add){
   if(!loaded||string.IsNullOrEmpty(ModelResource())||!selectionVisible)return;
   if(SharedRegionChange(LikelyPath())&&!EditorUtility.DisplayDialog("Update shared region prefab?",
    "Importing "+Label(selectedEntry)+" changes the shared SJA asset and updates existing linked prefab instances. Unpack an independent copy first if needed.","Import region","Cancel"))return;
   string summary="";
   try{
    resultPath="";propResult=null;propWarning=false;renderWarning=false;
    string path=ImportPreview();
    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);RequireScenery(prefab);
    resultPath=path;summary=OutputSummary(prefab);
    status="Imported "+path+". No scene was saved.";
    Selection.activeObject=prefab;EditorGUIUtility.PingObject(prefab);if(add)AddToScene(prefab);
   }catch(Exception ex){status="Import incomplete: "+ex.Message.Split('\n')[0];Debug.LogException(ex);}
   finally{
    EditorUtility.ClearProgressBar();
    outcomes[selectedEntry]=new ImportOutcome{Path=resultPath,Status=status,Summary=summary,Diagnostic=renderDiagnostic,Sources=renderSources.ToArray(),Warning=propWarning||renderWarning||status.StartsWith("Import incomplete:",StringComparison.Ordinal)};
   }
  }
  static void AddToScene(GameObject prefab){if(!prefab)throw new InvalidOperationException("Preview prefab unavailable");var instance=PrefabUtility.InstantiatePrefab(prefab) as GameObject;if(!instance)throw new InvalidOperationException("Unity could not instantiate the imported prefab");Undo.RegisterCreatedObjectUndo(instance,"Add DDON preview");Selection.activeGameObject=instance;}
  HashSet<string> SourceGraphSeeds()=>StageSourceGraph.Seeds(rom,selected,joints,region);
  static void SourceGraphProgress(string message){if(EditorUtility.DisplayCancelableProgressBar("UnityMT source graph",message,0.5f))throw new OperationCanceledException("Source graph collection cancelled; no additional resources written.");}
  void CollectSourceOnly(){try{var graph=StageSourceGraph.Collect(rom,SourceGraphSeeds(),new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase),joints==null?null:joints.Regions[region],SourceGraphProgress,joints==null?null:new StageSourceGraph.RegionScope(selected,joints,region));ArchiveTools.WriteResources(graph.Resources,Destination);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);renderDiagnostic=graph.Report;renderSources=graph.Archives.ToArray();status=graph.Summary+" No scene was saved.";EditorGUIUtility.systemCopyBuffer=graph.Report;Debug.Log("UnityMT "+graph.Report);}catch(Exception e){status="Source collection incomplete: "+e.Message;Debug.LogWarning(status);}finally{EditorUtility.ClearProgressBar();RefreshDetails();}}
  string ImportPreview(){renderDiagnostic="";renderSources=Array.Empty<string>();if(string.IsNullOrEmpty(ModelResource()))throw new InvalidDataException("Selected stage or region declares no render scheduler; choose a populated region or collect source data only.");var sources=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var missing=new List<string>();
   void Add(string path,bool required=false){if(File.Exists(path)&&(required||new FileInfo(path).Length>0))sources.Add(path);else if(required)throw new FileNotFoundException("Required archive missing",path);}
   void StageFiles(string prefix){foreach(string suffix in new[]{".arc","_nonfreq.arc","_sbc.arc"})Add(Path.Combine(StageFolder(),prefix+suffix));}
   void ResourceArchive(string resource,bool required=false){if(string.IsNullOrEmpty(resource))return;string p=Path.Combine(rom,ImportPaths.SafeRelative(resource)+".arc");Add(p,required);}
   Add(StageArchive(selected),true);StageFiles(selected);
   if(joints!=null){var r=joints.Regions[region];StageFiles(selected+"_"+region.ToString("D2"));ResourceArchive(r.Model);ResourceArchive(r.Light);if(outdoorProps){foreach(string archive in RegionalLayoutInventory.CellArchives(rom,selected,joints,region))Add(archive);}}
   else {ResourceArchive(info.Model);ResourceArchive(info.Light);ResourceArchive(info.Filter);string folder=Path.Combine(StageFolder(),"lot");if(Directory.Exists(folder))foreach(string p in Directory.GetFiles(folder,selected+"_*.arc"))Add(p);}
   var allowed=new HashSet<string>{".sti",".sja",".sdl",".sbc",".mtmod",".mrl",".tex",".lot",".plt",".grs",".gpl"};var resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);var resourceTypes=new Dictionary<string,uint>(StringComparer.Ordinal);int done=0;
   foreach(string source in sources.OrderBy(x=>x,StringComparer.Ordinal)){EditorUtility.DisplayProgressBar("UnityMT scene import",Path.GetFileName(source),(float)done++/sources.Count);var a=new Arc(File.ReadAllBytes(source));foreach(var e in a.Entries){if(e.Path.StartsWith("effect/",StringComparison.OrdinalIgnoreCase))continue;var bytes=a.Read(e);string ext=Arc.Extension(bytes,e.Type);if(!allowed.Contains(ext))continue;
    // Do not invoke the unsupported STI importer during an otherwise valid outdoor preview.
    // Original payload remains in the source ARC; no extracted file is removed or overwritten.
    if(ext==".sti"&&joints!=null&&info==null&&string.Equals(e.Path,stiResource,StringComparison.OrdinalIgnoreCase))continue;
    string key=e.Path+ext;if(resources.TryGetValue(key,out var prior)&&(!ArchiveTools.Equal(prior,bytes)||!resourceTypes.TryGetValue(key,out uint originalType)||originalType!=e.Type))throw new InvalidDataException("Conflicting stage resource identity: "+key);resources[key]=bytes;resourceTypes[key]=e.Type;}}
   string Key(string resource,string ext)=>ImportPaths.SafeRelative(resource)+ext;
   string renderKey=Key(ModelResource(),".sdl");
   var textureResolver=new RenderDependencies.DependencyResolver(rom,Destination);
   RenderDependencies.Plan renderPlan;try{renderPlan=RenderDependencies.Prepare(renderKey,resources,resourceTypes,Destination,textureResolver,joints!=null&&grass);}catch(Exception ex){renderDiagnostic=ex.Message+"\n"+string.Join("\n",textureResolver.Notes);throw;}
   // Collect the same direct resource slots consumed by the native stage importers.
   // All collision slots are retained, but only the requested family is required.
   void Direct(string owner,string resource,string ext,uint type,bool required){if(!string.IsNullOrEmpty(resource))textureResolver.StageResource(owner,Key(resource,ext),type,resources,resourceTypes,required);}
   if(joints!=null){
    var r=joints.Regions[region];var active=StageCollisionPreviewPolicy.Select(r.Collision,collision,out _);
    for(int i=0;i<r.Collision.Length;i++)Direct("Region collision "+i,r.Collision[i],".sbc",0x51fc779fu,active[i]);
    if(lights)Direct("Region lighting",r.Light,".sdl",0x4c0db839u,true);
    if(trees&&!string.IsNullOrEmpty(r.Metadata)&&StageDefinitionSourceGraph.RegionSlotClass("Metadata",r.Metadata)=="rPlantTree")Direct("Region vegetation",r.Metadata,".plt",0x3efa7724u,true);
   }else{
    for(int i=0;i<info.Collisions.Length;i++)Direct("Stage collision "+i,info.Collisions[i],".sbc",0x51fc779fu,collision==i+1&&i<2);
    Direct("Stage filter",info.Filter,".sdl",0x4c0db839u,false);
    Direct("Stage lighting",info.Light,".sdl",0x4c0db839u,lights);
   }
   string[] regionalLotKeys=Array.Empty<string>();
   string regionalLayoutReport="";
   string graphReport="";
   if(collectSourceGraph){
    var graphSeeds=SourceGraphSeeds();graphSeeds.UnionWith(sources);graphSeeds.UnionWith(renderPlan.Sources); // Recovered payloads are already in resources; do not seed their entire external archives.
    var graph=StageSourceGraph.Collect(rom,graphSeeds,resources,joints==null?null:joints.Regions[region],SourceGraphProgress,joints==null?null:new StageSourceGraph.RegionScope(selected,joints,region));
    foreach(var pair in graph.Resources){if(pair.Key.EndsWith(".sti",StringComparison.OrdinalIgnoreCase)&&joints!=null&&info==null&&string.Equals(pair.Key,Key(stiResource,".sti"),StringComparison.OrdinalIgnoreCase)){resources[Path.ChangeExtension(pair.Key,".sti.mtres")]=pair.Value;continue;}resources[pair.Key]=pair.Value;}
    graphReport="\n"+graph.Report;Debug.Log("UnityMT "+graph.Summary);renderPlan.Sources.UnionWith(graph.Archives);
   }
   if(joints!=null&&outdoorProps){
    var layoutInventory=RegionalLayoutInventory.Inventory(selected,joints,region,resources);
    if(layoutInventory.Missing.Length>0){textureResolver.CompleteLayouts(resources,layoutInventory.Missing);layoutInventory=RegionalLayoutInventory.Inventory(selected,joints,region,resources);}
    regionalLotKeys=layoutInventory.Keys;
    regionalLayoutReport="\n"+layoutInventory.Report;
   }
   renderDiagnostic=renderPlan.Report+graphReport+regionalLayoutReport;renderSources=renderPlan.Sources.Concat(sources).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   Debug.Log("UnityMT scenery dependency report:\n"+renderDiagnostic);
   textureResolver.Complete(resources,renderPlan.Materials);
   ArchiveTools.WriteResources(resources,Destination);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   textureResolver.RefreshAffectedLibraries();
   try{RenderDependencies.Import(renderKey,renderPlan,Destination);}catch(Exception ex){renderDiagnostic=renderPlan.Report+graphReport+regionalLayoutReport+"\n"+ex.Message;throw;}renderDiagnostic=renderPlan.Report+graphReport+regionalLayoutReport;renderWarning=renderPlan.Incomplete||!string.IsNullOrEmpty(stiWarning);

   if(joints!=null){var r=joints.Regions[region];if(trees&&!string.IsNullOrEmpty(r.Metadata)){
    string pltKey=Key(r.Metadata,".plt"),plt=Destination+pltKey;
    if(!resources.ContainsKey(pltKey))missing.Add(pltKey+": PLT source not collected");
    else{
     string[] ids=null;
     try{ids=TreeBundleTools.Ids(plt);}
     catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is OverflowException){missing.Add(pltKey+": PLT retained as source; "+ex.Message);}
     if(ids!=null){
      EditorUtility.DisplayProgressBar("UnityMT scene import","Tree models",0.9f);
      var treeResult=TreeBundleTools.Populate(plt,ObjectArchives.FromInstall(rom,ids,missing),textureResolver);
      renderDiagnostic+="\n"+treeResult.Report;renderWarning|=treeResult.Rendered<treeResult.Expected||treeResult.Notes.Count>0;
      var plantImporter=AssetImporter.GetAtPath(plt) as PltImporter;
      if(plantImporter){plantImporter.lodPreview=(PltImporter.LodPreview)treeLodPreview;ImporterSettings.Commit(plantImporter);}
     }
    }
   }
    string path=Destination+Key(sjaResource,".sja");var importer=AssetImporter.GetAtPath(path) as SjaImporter;if(!importer)throw new InvalidDataException("SJA importer unavailable");importer.regions=new[]{region};importer.collision=(SjaImporter.CollisionPreview)collision;importer.includeLights=lights;importer.includeTreeAnchors=trees;importer.includeGrass=grass;ImporterSettings.Commit(importer);if(missing.Count>0){renderWarning=true;renderDiagnostic+="\nMissing tree resources: "+string.Join(", ",missing);Debug.LogWarning("UnityMT: missing tree resources: "+string.Join(", ",missing));}
    if(outdoorProps){var layoutNotes=new List<string>();var layouts=OutdoorProps.Find(Destination,regionalLotKeys,joints,region,layoutNotes);if(layoutNotes.Count>0)renderDiagnostic+="\n"+string.Join("\n",layoutNotes);var ids=layouts.Values.SelectMany(l=>l.Placements).Where(p=>joints.RegionAt(p.Position[0],p.Position[2])==region).Select(p=>p.ObjectId).Distinct().ToArray();var missingProps=new List<string>();if(layouts.Count>0){propResult=PropBundleTools.ImportObjectsWithRigidPreview(path,ObjectArchives.FromInstall(rom,ids,missingProps),layouts,p=>joints.RegionAt(p.Position[0],p.Position[2])==region,region,experimentalAnimatedProps,textureResolver);renderDiagnostic+="\n"+propResult.Diagnostic;propWarning=propResult.MaterialNotes.Count>0||propResult.Rendered<propResult.Expected||propResult.Attached!=propResult.Layouts||missingProps.Count>0;if(missingProps.Count>0)renderDiagnostic+="\nMissing regional prop archives: "+string.Join(", ",missingProps);}else {propWarning=true;renderDiagnostic+="\nNo supported placements in selected region; inspect regional LOT inventory.";OutdoorProps.SetLayouts(path,region,Array.Empty<string>());}}
    else OutdoorProps.SetLayouts(path,region,Array.Empty<string>());return FinishMaterials(path,textureResolver,renderPlan);
   }else{string path=Destination+Key(stiResource,".sti");var importer=AssetImporter.GetAtPath(path) as StiImporter;if(!importer)throw new InvalidDataException("STI importer unavailable");importer.collision=(StiImporter.CollisionPreview)collision;importer.includeLights=lights;
    // Save stage options before mapping, but attach layouts only after their prefab mappings
    // have been imported. The final check must inspect the assembled STI, not architecture alone.
    ImporterSettings.Commit(importer);
    if(props){
     var layoutNotes=new List<string>();var layouts=PropBundleTools.FindLayouts(path,layoutNotes,resources.Keys.Where(k=>k.EndsWith(".lot",StringComparison.OrdinalIgnoreCase)).Select(k=>Destination+k));if(layoutNotes.Count>0)renderDiagnostic+="\n"+string.Join("\n",layoutNotes);
     var ids=layouts.Values.SelectMany(l=>l.Placements).Select(p=>p.ObjectId).Distinct().ToArray();
     Debug.Log($"UnityMT: {selected}: found {layouts.Count} supported layouts, {ids.Length} unique prop IDs.");
     EditorUtility.DisplayProgressBar("UnityMT scene import","Prop models",0.9f);
     propResult=PropBundleTools.ImportObjectsWithRigidPreview(path,ObjectArchives.FromInstall(rom,ids,missing),selectedLayouts:layouts,experimentalAnimatedProps:experimentalAnimatedProps,textureResolver:textureResolver);
     renderDiagnostic+="\n"+propResult.Diagnostic;
     propWarning=propResult.MaterialNotes.Count>0||propResult.Rendered<propResult.Expected||propResult.Attached!=propResult.Layouts||missing.Count>0;
     if(propWarning)Debug.LogWarning("UnityMT: "+propResult.Summary+" Check layout and model diagnostics.");
    }
    if(missing.Count>0){renderDiagnostic+="\nMissing prop archives: "+string.Join(", ",missing);Debug.LogWarning("UnityMT: missing prop archives: "+string.Join(", ",missing));}return FinishMaterials(path,textureResolver,renderPlan);}
  }
  string FinishMaterials(string path,RenderDependencies.DependencyResolver resolver,RenderDependencies.Plan plan){
   if(graphlitMaterials){
    try{string report=GraphlitProbe.PrepareStageImportedMaterials(path,rom,Destination,out bool incomplete);renderWarning|=incomplete;renderDiagnostic+="\n"+report;Debug.Log(report);}
    catch(Exception ex) when(ex is InvalidDataException||ex is InvalidOperationException||ex is IOException||ex is ArgumentException||ex is UnauthorizedAccessException){renderWarning=true;renderDiagnostic+="\nGraphlit material preview incomplete: "+ex.Message;Debug.LogWarning(ex.Message);}
   }
   return FinishTextureDependencies(path,resolver,plan);
  }
  string FinishTextureDependencies(string path,RenderDependencies.DependencyResolver resolver,RenderDependencies.Plan plan){
   resolver.InspectStage(path);
   InspectSelectedCollision(path);
   InspectOptionalNativeRoots(path,plan);
   renderSources=renderSources.Concat(resolver.Sources).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   renderWarning|=resolver.Incomplete;
   if(resolver.Notes.Count>0){string report="Area dependencies and material bindings:\n"+string.Join("\n",resolver.Notes);renderDiagnostic+="\n"+report;if(resolver.Incomplete)Debug.LogWarning(report);else Debug.Log(report);}
   return path;
  }
  // Inspect the final assembled stage, not merely imported PLT/GRS/SDL assets.
  // An empty root is not evidence of a native projection.
  void InspectOptionalNativeRoots(string path,RenderDependencies.Plan plan){
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)return;
   var scope=joints==null?prefab.transform:prefab.transform.Find("Region_"+region.ToString("D2"));if(!scope)return;
   Transform[] Roots(string prefix)=>Enumerable.Range(0,scope.childCount).Select(scope.GetChild).Where(t=>t.gameObject.activeSelf&&t.name.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
   string light=joints==null?info.Light:joints.Regions[region].Light;
   if(lights&&!string.IsNullOrEmpty(light)){
    int count=Roots("Lighting_").Sum(t=>t.GetComponentsInChildren<Light>(false).Count(l=>l.enabled));
    renderDiagnostic+="\nLighting: "+count+" enabled native lights from "+light;
    if(count==0){renderWarning=true;renderDiagnostic+="; no enabled lights in requested scheduler projection";}
   }
   if(joints==null)return;
   var r=joints.Regions[region];
   if(trees&&!string.IsNullOrEmpty(r.Metadata)){
    var roots=Roots("Trees_");int populated=roots.Sum(t=>Enumerable.Range(0,t.childCount).Select(t.GetChild).Count(a=>HasActiveMesh(a)||a.GetComponentsInChildren<SkinnedMeshRenderer>(false).Any(x=>x.enabled&&x.sharedMesh&&x.sharedMesh.vertexCount>0)));
    renderDiagnostic+="\nTrees in final stage: "+populated+" active mesh anchors from "+r.Metadata;
    if(populated==0){renderWarning=true;renderDiagnostic+="; requested native tree projection empty";}
   }
   if(grass){
    var roots=Roots("Grass_");int populated=0;
    foreach(string key in plan.Grass){
     string name="Grass_"+Path.GetFileNameWithoutExtension(key);
     var matches=roots.Where(t=>t.name==name).ToArray();
     if(matches.Length==1&&HasActiveMesh(matches[0]))populated++;
     else{renderWarning=true;renderDiagnostic+="\nRequested grass projection absent, empty or ambiguous: "+key;}
    }
    renderDiagnostic+="\nGrass in final stage: "+populated+"/"+plan.Grass.Count+" requested identities with active native meshes; "+roots.Length+" active roots.";
    if(roots.Length!=plan.Grass.Count)renderWarning=true;
    if(plan.Grass.Count==0)renderDiagnostic+=" No supported enabled grass bindings in the original scheduler.";
   }
  }
  // Check the selected direct collision roots in the final prefab, without
  // counting retained inactive chunks or collisions attached to LOT props.
  void InspectSelectedCollision(string path){
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
   if(!prefab)return;
   var scope=joints==null?prefab.transform:prefab.transform.Find("Region_"+region.ToString("D2"));
   if(!scope)return;
   var paths=joints==null?info.Collisions:joints.Regions[region].Collision;
   bool paired=false;bool[] desired;
   if(joints!=null)desired=StageCollisionPreviewPolicy.Select(paths,collision,out paired);
   else{desired=new bool[paths.Length];if(collision>0&&collision<=paths.Length)desired[collision-1]=!string.IsNullOrEmpty(paths[collision-1]);}
   int active=0,vertices=0,triangles=0;
   for(int i=0;i<paths.Length;i++){
    string prefix="Collision_"+i+"_";
    var roots=Enumerable.Range(0,scope.childCount).Select(scope.GetChild).Where(t=>t.name.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
    var colliders=roots.Where(t=>t.gameObject.activeSelf).SelectMany(t=>t.GetComponentsInChildren<MeshCollider>(false)).Where(c=>c.enabled&&c.sharedMesh).ToArray();
    if(desired[i]&&colliders.Length==0||!desired[i]&&colliders.Length>0){
     renderWarning=true;renderDiagnostic+="\nUnexpected active stage collision slot "+i+": "+paths[i]+"; requested "+desired[i]+", active colliders "+colliders.Length;
    }
    active+=colliders.Length;foreach(var c in colliders){vertices+=c.sharedMesh.vertexCount;triangles+=(int)c.sharedMesh.GetIndexCount(0)/3;}
   }
   renderDiagnostic+="\nStage collision: "+active+" active mesh colliders; "+vertices+" vertices; "+triangles+" triangles; "+(paired?"matched H/E chunk profile":"legacy first/second slot");
  }
  // Batch-mode validation entry point. Drives the same import path as the browser
  // without creating or showing a window, so a headless run exercises shipped code.
  internal static string ImportForValidation(string installRoot,string stageId,int regionIndex,int collisionIndex,bool resolveProps,bool populateTrees,bool includeLights,bool includeGrass,bool includeOutdoorProps,bool animatedProps,out string message,out bool outdoor,bool graphlitMaterials=false){
   var window=CreateInstance<SceneBrowser>();
   try{
    window.rom=NormalizeRoot(installRoot);
    window.selected=stageId;window.region=regionIndex;window.collision=collisionIndex;
    window.props=resolveProps;window.trees=populateTrees;window.lights=includeLights;window.grass=includeGrass;window.outdoorProps=includeOutdoorProps;window.experimentalAnimatedProps=animatedProps;window.graphlitMaterials=graphlitMaterials;
    window.LoadStage(stageId);
    if(!window.loaded)throw new InvalidDataException("Stage definition unavailable: "+window.status);
    outdoor=window.joints!=null;
    string result=window.ImportPreview();
    window.RequireScenery(AssetDatabase.LoadAssetAtPath<GameObject>(result));
    message=window.status+(string.IsNullOrEmpty(window.renderDiagnostic)?"":"\n"+window.renderDiagnostic);
    return result;
   }finally{DestroyImmediate(window);}
  }
 }
}
