using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
namespace UnityMT {
 [CustomEditor(typeof(SourceDataAsset))] internal sealed class SourceDataInspector:Editor {
  sealed class NodeTree:TreeView {
   readonly SourceNode[] nodes;readonly Action<int> select;
   internal NodeTree(TreeViewState state,SourceNode[] nodes,Action<int> select):base(state){this.nodes=nodes;this.select=select;showAlternatingRowBackgrounds=true;Reload();}
   protected override TreeViewItem BuildRoot(){var root=new TreeViewItem(-1,-1,"root");var items=new TreeViewItem[nodes.Length];for(int i=0;i<nodes.Length;i++){var n=nodes[i];var item=new TreeViewItem(i,0,n.name+"  ["+n.status+"]");items[i]=item;var parent=n.parent>=0&&n.parent<i?items[n.parent]:root;parent.AddChild(item);}SetupDepthsFromParentsAndChildren(root);return root;}
   protected override void SelectionChanged(IList<int> ids){if(ids.Count>0)select(ids[0]);}
   protected override bool DoesItemMatchSearch(TreeViewItem item,string search){if(item.id<0||item.id>=nodes.Length)return false;var n=nodes[item.id];return (n.name+" "+n.kind+" "+n.status+" "+n.value+" "+n.resourcePath+" "+n.projection).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;}
  }
  TreeViewState state;NodeTree tree;SearchField search;int selected,page;byte[] bytes;string rawError;Texture2D atlasPreview;bool flipAtlasV;const int PageSize=256;
  void OnEnable(){var a=(SourceDataAsset)target;if(state==null)state=new TreeViewState();search=new SearchField();tree=new NodeTree(state,a.nodes??Array.Empty<SourceNode>(),i=>{selected=i;page=0;Repaint();});TreeViewCompat.ExpandFirst(tree,0);try{bytes=File.ReadAllBytes(AssetDatabase.GetAssetPath(a));if(bytes.Length!=a.sourceLength||SourceDataAsset.Hash(bytes)!=a.sourceSha256){bytes=null;rawError="Source changed since import; reimport to refresh byte ranges.";}}catch(Exception e){rawError=e.Message;}}
  public override void OnInspectorGUI(){var a=(SourceDataAsset)target;var nodes=a.nodes??Array.Empty<SourceNode>();EditorGUILayout.LabelField(a.sourceFormat+" — "+nodes.Length+" nodes",EditorStyles.boldLabel);EditorGUILayout.HelpBox("Source representation, independent of scene generation. Opaque means known bytes, unresolved semantics. Read-only; source files remain authoritative.",MessageType.Info);if(tree==null||nodes.Length==0)return;tree.searchString=search.OnGUI(tree.searchString);tree.OnGUI(GUILayoutUtility.GetRect(0,Mathf.Clamp(nodes.Length*19f,160,340),GUILayout.ExpandWidth(true)));if(selected<0||selected>=nodes.Length)return;var n=nodes[selected];EditorGUILayout.Space();EditorGUILayout.LabelField(n.name,EditorStyles.boldLabel);Field("Kind",n.kind);Field("Status",n.status);Field("Byte range",$"0x{n.offset:x} — 0x{n.offset+n.length:x} (exclusive), {n.length} bytes");if(n.objectId>=0)Field("Object ID",n.objectId.ToString());if(n.typeCode>=0)Field("Type code / index",n.typeCode.ToString());if(!string.IsNullOrEmpty(n.value))Field("Value",n.value);if(!string.IsNullOrEmpty(n.projection))Field("Unity projection",n.projection);if(!string.IsNullOrEmpty(n.resourcePath)){Field("Resource class",n.resourceClass);Field("Resource path",n.resourcePath);ShowReferenceAssets(a,n);}if(n.kind=="atlas UV rectangle"&&n.floats!=null&&n.floats.Length==4)DrawAtlasPreview(n);if(bytes==null){EditorGUILayout.HelpBox(rawError??"Source unavailable",MessageType.Warning);return;}if(n.length==0)return;int pages=(n.length-1)/PageSize+1;page=Mathf.Clamp(page,0,pages-1);using(new EditorGUILayout.HorizontalScope()){GUI.enabled=page>0;if(GUILayout.Button("Previous"))page--;GUI.enabled=true;GUILayout.Label($"Raw bytes {page+1}/{pages}");GUI.enabled=page+1<pages;if(GUILayout.Button("Next"))page++;GUI.enabled=true;}int start=n.offset+page*PageSize,end=Math.Min(n.offset+n.length,start+PageSize);var sb=new StringBuilder();for(int p=start;p<end;p+=16){sb.Append(p.ToString("x8")).Append("  ");for(int q=p;q<Math.Min(p+16,end);q++)sb.Append(bytes[q].ToString("x2")).Append(' ');sb.AppendLine();}EditorGUILayout.SelectableLabel(sb.ToString(),EditorStyles.textArea,GUILayout.Height(Math.Min(16,(end-start+15)/16)*16+8));if(GUILayout.Button("Copy raw page"))EditorGUIUtility.systemCopyBuffer=sb.ToString();}
  void DrawAtlasPreview(SourceNode node){
   EditorGUILayout.Space();EditorGUILayout.LabelField("Atlas rectangle preview",EditorStyles.boldLabel);
   atlasPreview=(Texture2D)EditorGUILayout.ObjectField("Atlas texture",atlasPreview,typeof(Texture2D),false);
   flipAtlasV=EditorGUILayout.Toggle("Flip preview V",flipAtlasV);
   if(!atlasPreview)return;
   var v=node.floats;float w=v[2]-v[0],h=v[3]-v[1];if(w<=0||h<=0)return;
   float aspect=w*atlasPreview.width/(h*atlasPreview.height);
   float height=Mathf.Clamp(180f/Mathf.Max(aspect,0.01f),40f,180f);
   Rect area=GUILayoutUtility.GetRect(1,height,GUILayout.ExpandWidth(true));
   float dw=Mathf.Min(area.width,height*aspect),dh=dw/aspect;
   var rect=new Rect(area.x+(area.width-dw)*0.5f,area.y+(area.height-dh)*0.5f,dw,dh);
   // Flip only the selected region for top-origin atlases; never mutate source data.
   var uv=new Rect(v[0],flipAtlasV?1-v[1]:v[1],w,flipAtlasV?-h:h);
   if(Event.current.type==EventType.Repaint)GUI.DrawTextureWithTexCoords(rect,atlasPreview,uv,true);
   EditorGUILayout.HelpBox("Manual texture binding; source atlas origin and animation timing are not yet verified.",MessageType.Info);
  }
  static void ShowReferenceAssets(SourceDataAsset asset,SourceNode node){string path=node.resourcePath;string root;try{root=ImportPaths.Root(AssetDatabase.GetAssetPath(asset));path=ImportPaths.SafeRelative(path);}catch(InvalidDataException){EditorGUILayout.HelpBox("Path cannot be resolved under the resource root.",MessageType.Info);return;}string[] extensions=node.kind=="path candidate"?OtherResources.CandidateExtensions(path):TypedExtensions(node.resourceClass);foreach(string ext in extensions){string candidate=root+path+ext;var obj=AssetDatabase.LoadMainAssetAtPath(candidate);using(new EditorGUILayout.HorizontalScope()){EditorGUILayout.LabelField(candidate,EditorStyles.wordWrappedMiniLabel);if(obj){if(GUILayout.Button("Select",GUILayout.Width(55)))Selection.activeObject=obj;}else GUILayout.Label("Not imported",GUILayout.Width(85));}}}
  static string[] TypedExtensions(string cls)=>ResourceReferences.Typed(cls);
  static void Field(string label,string value){EditorGUILayout.LabelField(label,EditorStyles.miniBoldLabel);EditorGUILayout.SelectableLabel(value??"",EditorStyles.wordWrappedLabel,GUILayout.Height(Mathf.Max(18,EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(value??""),Mathf.Max(100,EditorGUIUtility.currentViewWidth-45)))));}
 }
}
namespace UnityMT {
 [UnityEditor.CustomEditor(typeof(SpatialResourceAsset))] internal sealed class SpatialResourceInspector:UnityEditor.Editor {
  public override void OnInspectorGUI(){var path=UnityEditor.AssetDatabase.GetAssetPath(target);foreach(var a in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))if(a is SourceDataAsset){if(UnityEngine.GUILayout.Button("Inspect source node tree"))UnityEditor.Selection.activeObject=a;break;}DrawDefaultInspector();}
 }
}
