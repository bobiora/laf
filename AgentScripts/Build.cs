using System; using System.IO; using System.Linq; using UnityEngine; using UnityEngine.UI; using UnityEditor; using UnityEditor.Events; using UnityEditor.SceneManagement; using TMPro; using UnityEngine.TextCore.LowLevel;
public static class Build {
 const string FontPath="Assets/Fonts/Orbitron/Orbitron SDF.asset", SP="Assets/Sprites/Tutorial/", PF="Assets/Prefabs/";
 static Color H(string h){ ColorUtility.TryParseHtmlString("#"+h,out var c); return c; }
 static readonly Color Ink=H("3A4252"),Paper=H("F6F1E4"),Muted=H("6B6F78"),Light=H("E2D9C4"),Edge=H("CFC5AE");
 static TMP_FontAsset font; static Sprite S(string p)=>AssetDatabase.LoadAssetAtPath<Sprite>(p);
 static Sprite Rounded=>S("Assets/Sprites/BottomHud/Rounded.png"); static Sprite Circle=>S("Assets/Sprites/MainMenu/Circle.png");

 public static string Faces(){ AssetDatabase.Refresh(); var f=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Orbitron/Orbitron.ttf"); FontEngine.InitializeFontEngine(); FontEngine.LoadFontFace(f,90); return string.Join(" | ",FontEngine.GetFontFaces()); }

 public static string Font(int face){
  AssetDatabase.Refresh(); AssetDatabase.DeleteAsset(FontPath);
  var src=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Orbitron/Orbitron.ttf");
  var fa=TMP_FontAsset.CreateFontAsset(src,90,9,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,false);
  fa.name="Orbitron SDF"; var chars=new string(Enumerable.Range(32,95).Select(i=>(char)i).ToArray())+"\u00A0\u2026\u200B";
  fa.TryAddCharacters(chars,out string miss);
  AssetDatabase.CreateAsset(fa,FontPath); fa.atlasTexture.name="Orbitron Atlas"; fa.material.name="Orbitron Material";
  AssetDatabase.AddObjectToAsset(fa.atlasTexture,fa); AssetDatabase.AddObjectToAsset(fa.material,fa);
  fa.atlasPopulationMode=AtlasPopulationMode.Static;
  fa.fallbackFontAssetTable=new System.Collections.Generic.List<TMP_FontAsset>{AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset")};
  EditorUtility.SetDirty(fa); AssetDatabase.SaveAssets(); return "glyphs "+fa.characterTable.Count+" missing '"+miss+"' face "+fa.faceInfo.styleName; }

 // ---- sprites ----
 static float Cap(Vector2 p,Vector2 a,Vector2 b,float r){ var ab=b-a; float t=Mathf.Clamp01(Vector2.Dot(p-a,ab)/Mathf.Max(1e-5f,ab.sqrMagnitude)); return (p-a-ab*t).magnitude-r; }
 static float Box(Vector2 p,Vector2 c,Vector2 h,float r){ var q=new Vector2(Mathf.Abs(p.x-c.x),Mathf.Abs(p.y-c.y))-h+Vector2.one*r; return Vector2.Max(q,Vector2.zero).magnitude+Mathf.Min(Mathf.Max(q.x,q.y),0)-r; }
 static Color Over(Color b,Color t,float a){ a*=t.a; float o=a+b.a*(1-a); if(o<=0) return new Color(t.r,t.g,t.b,0); var c=(t*a+b*b.a*(1-a))/o; c.a=o; return c; }
 static void Save(string n,int w,int h,Func<Vector2,Color> f,Vector2 pivot){ var t=new Texture2D(w,h,TextureFormat.RGBA32,false); var px=new Color[w*h]; for(int y=0;y<h;y++)for(int x=0;x<w;x++)px[y*w+x]=f(new Vector2(x+.5f,y+.5f)); t.SetPixels(px); File.WriteAllBytes(SP+n+".png",t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
  AssetDatabase.ImportAsset(SP+n+".png"); var im=(TextureImporter)AssetImporter.GetAtPath(SP+n+".png"); im.textureType=TextureImporterType.Sprite; im.spriteImportMode=SpriteImportMode.Single; im.mipmapEnabled=false; im.alphaIsTransparency=true; var s=new TextureImporterSettings(); im.ReadTextureSettings(s); s.spriteAlignment=(int)SpriteAlignment.Custom; s.spritePivot=pivot; s.spriteMeshType=SpriteMeshType.FullRect; im.SetTextureSettings(s); im.SaveAndReimport(); }
 static void Shape(string n,Color c,params Vector2Int[] v){ int w=300,h=180; float u=110; var o=new Vector2(40,35); Vector2 P(Vector2Int g)=>o+(Vector2)g*u;
  Save(n,w,h,p=>{ Color r=new Color(c.r,c.g,c.b,0); bool ins=false; float d=1e9f; for(int i=0,j=v.Length-1;i<v.Length;j=i++){ var a=P(v[i]);var b=P(v[j]); if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x) ins=!ins; d=Mathf.Min(d,Cap(p,a,b,5)); }
   if(ins) r=Over(r,new Color(c.r,c.g,c.b,.4f),1); r=Over(r,c,Mathf.Clamp01(.5f-d)); for(int x=0;x<3;x++)for(int y=0;y<2;y++) r=Over(r,H("29333F"),Mathf.Clamp01(.5f-((p-P(new Vector2Int(x,y))).magnitude-13))); return r; },Vector2.one*.5f); }
 static Vector2 V(float x,float y)=>new Vector2(x,y); static Vector2Int G(int x,int y)=>new Vector2Int(x,y);
 public static string Sprites(){ Directory.CreateDirectory(SP); var g=H("2E9E5B");
  Shape("ShapeSmallTriangle",g,G(0,0),G(1,0),G(0,1)); Shape("ShapeBigTriangle",g,G(0,0),G(2,0),G(1,1)); Shape("ShapeSquare",g,G(0,0),G(1,0),G(1,1),G(0,1)); Shape("ShapeParallelogram",g,G(0,0),G(1,0),G(2,1),G(1,1));
  Save("Hand",256,256,p=>{ float d=Cap(p,V(110,222),V(110,110),20); d=Mathf.Min(d,Cap(p,V(146,132),V(146,90),19)); d=Mathf.Min(d,Cap(p,V(181,122),V(181,85),18)); d=Mathf.Min(d,Cap(p,V(213,108),V(213,75),16)); d=Mathf.Min(d,Box(p,V(160,62),V(70,46),34)); d=Mathf.Min(d,Cap(p,V(52,118),V(104,56),18));
   var c=new Color(Ink.r,Ink.g,Ink.b,0); c=Over(c,Ink,Mathf.Clamp01(.5f-(d-4))); c=Over(c,Color.white,Mathf.Clamp01(.5f-(d+4))); float l=Mathf.Min(Cap(p,V(128,122),V(128,96),2.5f),Mathf.Min(Cap(p,V(164,116),V(164,92),2.5f),Cap(p,V(198,106),V(198,86),2.5f))); return Over(c,Ink,Mathf.Clamp01(.5f-l)); },V(110/256f,240/256f)); return "ok"; }

 // ---- ui helpers ----
 static RectTransform R(string n,Transform p,Vector2 aMin,Vector2 aMax,Vector2 piv,Vector2 pos,Vector2 size){ var g=new GameObject(n,typeof(RectTransform)); g.layer=5; var r=(RectTransform)g.transform; r.SetParent(p,false); r.anchorMin=aMin;r.anchorMax=aMax;r.pivot=piv;r.anchoredPosition=pos;r.sizeDelta=size; return r; }
 static RectTransform Top(string n,Transform p,float y,float w,float h,float x=0)=>R(n,p,V(.5f,1),V(.5f,1),V(.5f,1),V(x,-y),V(w,h));
 static RectTransform Fill(string n,Transform p,float inset=0)=>R(n,p,V(0,0),V(1,1),V(.5f,.5f),V(0,0),V(-inset,-inset));
 static Image Img(RectTransform r,Sprite s,Color c,bool ray=false){ var i=r.gameObject.AddComponent<Image>(); i.sprite=s;i.color=c;i.raycastTarget=ray; if(s!=null&&s==Rounded) i.type=Image.Type.Sliced; return i; }
 static TMP_Text T(RectTransform r,string s,float z,Color c,bool bold=false,bool wrap=false,TextAlignmentOptions al=TextAlignmentOptions.Center){ var t=r.gameObject.AddComponent<TextMeshProUGUI>(); t.font=font;t.text=s;t.fontSize=z;t.color=c;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;t.alignment=al;t.raycastTarget=false; Fit(t,wrap); return t; }
 static void Fit(TMP_Text t,bool wrap){ float z=t.fontSize; t.textWrappingMode=wrap?TextWrappingModes.Normal:TextWrappingModes.NoWrap; t.enableAutoSizing=true; t.fontSizeMax=z; t.fontSizeMin=Mathf.Floor(z*.4f); }
 static Button Btn(RectTransform r,Sprite s,Color bg,string label,float z,Color fg){ var i=Img(r,s,bg,true); var b=r.gameObject.AddComponent<Button>(); b.targetGraphic=i; if(label!=null) T(Fill("Label",r,24),label,z,fg,true); return b; }
 static GameObject Root(string n,int order){ var g=new GameObject(n,typeof(RectTransform)); g.layer=5; var c=g.AddComponent<Canvas>(); c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=order; var s=g.AddComponent<CanvasScaler>(); s.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;s.referenceResolution=V(1080,1920);s.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand; g.AddComponent<GraphicRaycaster>(); return g; }
 static RectTransform Card(RectTransform r){ Img(r,Rounded,Edge,true); var f=Fill("Fill",r,6); Img(f,Rounded,Paper); return r; }
 static void Set(UnityEngine.Object o,params (string,UnityEngine.Object)[] v){ var s=new SerializedObject(o); foreach(var (k,x) in v){ var p=s.FindProperty(k); if(p==null) throw new Exception("no "+k); p.objectReferenceValue=x; } s.ApplyModifiedPropertiesWithoutUndo(); }
 static void SaveP(GameObject g,string n){ PrefabUtility.SaveAsPrefabAsset(g,PF+n+".prefab"); UnityEngine.Object.DestroyImmediate(g); }

 public static string Prefabs(){ font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
  // RulesDialog
  var g=Root("RulesDialog",20); var d=g.AddComponent<RulesDialog>(); var panel=Fill("Panel",g.transform); Img(panel,null,H("2126308C"),true);
  var safe=Fill("SafeArea",panel); safe.gameObject.AddComponent<SafeAreaFitter>();
  var card=Card(R("Card",safe,V(.5f,.5f),V(.5f,.5f),V(.5f,.5f),V(0,0),V(960,1560)));
  T(Top("Title",card,50,860,84),"How to play",64,Ink,true);
  T(Top("Rules",card,158,840,290),"Take turns connecting neighboring dots.\nClose a shape to score and go again.\nNo moves left? Most points wins!",38,Muted,false,true).lineSpacing=18;
  var names=new[]{("ShapeSmallTriangle","Small triangle",1),("ShapeBigTriangle","Big triangle",2),("ShapeSquare","Square",3),("ShapeParallelogram","Parallelogram",4)};
  var so=new SerializedObject(d); var rows=so.FindProperty("rows"); rows.arraySize=4;
  for(int i=0;i<4;i++){ var r=Top("Row "+names[i].Item2,card,470+i*184,860,168); Img(r,Rounded,H("EDE5D2")); Img(R("Picture",r,V(0,.5f),V(0,.5f),V(0,.5f),V(24,0),V(230,138)),S(SP+names[i].Item1+".png"),Color.white).preserveAspect=true;
   T(R("Name",r,V(0,0),V(1,1),V(.5f,.5f),V(50,0),V(-440,-40)),names[i].Item2,40,Ink,false,false,TextAlignmentOptions.Left);
   var pt=T(R("Points",r,V(1,.5f),V(1,.5f),V(1,.5f),V(-30,0),V(150,90)),"+0",56,Ink,true,false,TextAlignmentOptions.Right);
   var e=rows.GetArrayElementAtIndex(i); e.FindPropertyRelative("type").enumValueIndex=names[i].Item3; e.FindPropertyRelative("points").objectReferenceValue=pt; }
  so.ApplyModifiedPropertiesWithoutUndo();
  var bar=R("Buttons",card,V(.5f,0),V(.5f,0),V(.5f,0),V(0,60),V(860,140)); var hl=bar.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing=24; hl.childControlWidth=hl.childControlHeight=hl.childForceExpandWidth=hl.childForceExpandHeight=true;
  var rep=Btn(R("ReplayButton",bar,V(0,0),V(0,0),V(.5f,.5f),V(0,0),V(100,100)),Rounded,Light,"Replay tutorial",40,Ink); var cl=Btn(R("CloseButton",bar,V(0,0),V(0,0),V(.5f,.5f),V(0,0),V(100,100)),Rounded,Ink,"Got it",44,Paper);
  Set(d,("panel",panel.gameObject),("closeButton",cl),("replayButton",rep)); panel.gameObject.SetActive(false); SaveP(g,"RulesDialog");
  // RuleHints
  g=Root("RuleHints",5); var rh=g.AddComponent<RuleHints>(); safe=Fill("SafeArea",g.transform); safe.gameObject.AddComponent<SafeAreaFitter>(); var toast=Top("Toast",safe,40,940,150); Img(toast,Rounded,H("3A4252F2")); var cg=toast.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts=false;cg.interactable=false;cg.alpha=0;
  var tl=T(Fill("Label",toast,56),"Lines can't cross each other",40,Paper,false,true); Set(rh,("toast",cg),("label",tl)); SaveP(g,"RuleHints");
  // TutorialUI
  g=Root("TutorialUI",5); var tc=g.AddComponent<TutorialController>(); safe=Fill("SafeArea",g.transform); safe.gameObject.AddComponent<SafeAreaFitter>();
  var sk=Btn(R("SkipButton",safe,V(1,1),V(1,1),V(1,1),V(-40,-30),V(200,100)),null,H("FFFFFF00"),"Skip",42,Muted);
  var tcard=Card(Top("Card",safe,140,960,310)); var ti=T(Top("Title",tcard,40,860,80),"Draw a line",56,Ink,true); var me=T(Top("Message",tcard,132,860,140),"Drag from dot to dot",38,Muted,false,true);
  var hand=R("Hand",g.transform,V(0,0),V(0,0),V(110/256f,240/256f),V(0,0),V(200,200)); Img(hand,S(SP+"Hand.png"),Color.white); hand.localRotation=Quaternion.Euler(0,0,18); var hg=hand.gameObject.AddComponent<CanvasGroup>(); hg.blocksRaycasts=false;hg.alpha=0;
  var fin=Fill("FinishPanel",g.transform); Img(fin,null,H("2126308C"),true); var fc=Card(R("Card",fin,V(.5f,.5f),V(.5f,.5f),V(.5f,.5f),V(0,0),V(900,640)));
  T(Top("Title",fc,60,800,90),"You're ready!",68,Ink,true); T(Top("Message",fc,175,780,230),"The game ends when no moves are left. Most points wins!\n\nTap ? to see all shapes and points",40,Muted,false,true);
  var pl=Btn(R("PlayButton",fc,V(.5f,0),V(.5f,0),V(.5f,0),V(0,56),V(780,150)),Rounded,Ink,"Play",60,Paper); fin.gameObject.SetActive(false);
  Set(tc,("card",tcard),("title",ti),("message",me),("skipButton",sk),("hand",hand),("handGroup",hg),("finishPanel",fin.gameObject),("playButton",pl)); SaveP(g,"TutorialUI");
  // HUD: "?" next to Menu
  using(var sc=new PrefabUtility.EditPrefabContentsScope(PF+"BottomHud.prefab")){ var c=sc.prefabContentsRoot.transform.Find("Panel/Content"); var m=(RectTransform)c.Find("MenuButton"); m.anchoredPosition=V(-56,-2); m.sizeDelta=V(112,150);
   var old=c.Find("RulesButton"); if(old) UnityEngine.Object.DestroyImmediate(old.gameObject); var q=Btn(R("RulesButton",c,V(.5f,.5f),V(.5f,.5f),V(.5f,.5f),V(56,-2),V(112,150)),null,H("FFFFFF00"),"?",76,H("7C7A72")); 
   foreach(var (n,s) in new[]{("Player1",-1),("Player2",1)}){ var r=(RectTransform)c.Find(n); r.anchoredPosition=V(s*37,-2); r.sizeDelta=V(-154,-36); } }
  foreach(var n in new[]{"BottomHud","ScorePopup","IconCell"}) using(var sc=new PrefabUtility.EditPrefabContentsScope(PF+n+".prefab")) Restyle(sc.prefabContentsRoot,n!="ScorePopup");
  var ts=new SerializedObject(TMP_Settings.instance); ts.FindProperty("m_defaultFontAsset").objectReferenceValue=font; ts.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); return "ok"; }
 static void Restyle(GameObject root,bool fit){ foreach(var t in root.GetComponentsInChildren<TMP_Text>(true)){ if(PrefabUtility.IsPartOfPrefabInstance(t)) continue; t.font=font; var inp=t.GetComponentInParent<TMP_InputField>(true); if(inp!=null){ inp.fontAsset=font; inp.pointSize=36; t.fontSize=36; } else if(fit&&!t.enableAutoSizing) Fit(t,false); EditorUtility.SetDirty(t); } }
 static GameObject Inst(string n){ var e=GameObject.Find(n); if(e) return e; return (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PF+n+".prefab")); }
 static void Wire(Button b,RulesDialog d){ while(b.onClick.GetPersistentEventCount()>0) UnityEventTools.RemovePersistentListener(b.onClick,0); UnityEventTools.AddPersistentListener(b.onClick,d.Open); EditorUtility.SetDirty(b); PrefabUtility.RecordPrefabInstancePropertyModifications(b); }
 public static string Scenes(){ font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath); if(EditorSceneManager.GetActiveScene().isDirty) throw new Exception("dirty scene");
  var s=EditorSceneManager.OpenScene("Assets/Scenes/Game.unity"); var rd=Inst("RulesDialog").GetComponent<RulesDialog>(); Inst("RuleHints"); Inst("TutorialUI"); Wire(GameObject.Find("BottomHud").transform.Find("Panel/Content/RulesButton").GetComponent<Button>(),rd); foreach(var g in s.GetRootGameObjects()) Restyle(g,true); EditorSceneManager.SaveScene(s);
  s=EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity"); rd=Inst("RulesDialog").GetComponent<RulesDialog>(); var c=GameObject.Find("Canvas").transform.Find("Content"); var o=c.Find("RulesButton"); if(o) UnityEngine.Object.DestroyImmediate(o.gameObject);
  Wire(Btn(R("RulesButton",c,V(.5f,.5f),V(.5f,.5f),V(.5f,.5f),V(425,830),V(110,110)),Circle,Light,"?",64,Ink),rd); foreach(var g in s.GetRootGameObjects()) Restyle(g,true); EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s); return "ok"; }
}
