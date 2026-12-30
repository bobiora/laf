using System; using UnityEngine; using UnityEngine.UI; using UnityEditor; using UnityEditor.SceneManagement; using TMPro;
// Builds Assets/Prefabs/GameOver.prefab and swaps it into Game.unity.
public static class BuildGameOver {
 const string PF="Assets/Prefabs/GameOver.prefab";
 static Color H(string h){ ColorUtility.TryParseHtmlString("#"+h,out var c); return c; }
 static readonly Color Ink=H("3A4252"),Paper=H("F6F1E4"),Muted=H("6B6F78"),Light=H("E2D9C4"),Edge=H("CFC5AE");
 static TMP_FontAsset font; static Sprite S(string p)=>AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/"+p+".png");
 static Vector2 V(float x,float y)=>new Vector2(x,y);
 static RectTransform R(string n,Transform p,Vector2 aMin,Vector2 aMax,Vector2 piv,Vector2 pos,Vector2 size){ var g=new GameObject(n,typeof(RectTransform)); g.layer=5; var r=(RectTransform)g.transform; r.SetParent(p,false); r.anchorMin=aMin;r.anchorMax=aMax;r.pivot=piv;r.anchoredPosition=pos;r.sizeDelta=size; return r; }
 static RectTransform Top(string n,Transform p,float y,float w,float h)=>R(n,p,V(.5f,1),V(.5f,1),V(.5f,1),V(0,-y),V(w,h));
 static RectTransform Fill(string n,Transform p,float inset=0)=>R(n,p,V(0,0),V(1,1),V(.5f,.5f),V(0,0),V(-inset,-inset));
 static Image Img(RectTransform r,Sprite s,Color c,bool ray=false){ var i=r.gameObject.AddComponent<Image>(); i.sprite=s;i.color=c;i.raycastTarget=ray; if(s!=null&&s.border!=Vector4.zero) i.type=Image.Type.Sliced; return i; }
 static TMP_Text T(RectTransform r,string s,float z,Color c,bool bold,TextAlignmentOptions al=TextAlignmentOptions.Center){ var t=r.gameObject.AddComponent<TextMeshProUGUI>(); t.font=font;t.text=s;t.fontSize=z;t.color=c;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;t.alignment=al;t.raycastTarget=false; t.textWrappingMode=TextWrappingModes.NoWrap; t.enableAutoSizing=true; t.fontSizeMax=z; t.fontSizeMin=Mathf.Floor(z*.4f); return t; }
 static Button Btn(RectTransform r,Color bg,string label,float z,Color fg){ var i=Img(r,S("BottomHud/Rounded"),bg,true); var b=r.gameObject.AddComponent<Button>(); b.targetGraphic=i; T(Fill("Label",r,24),label,z,fg,true); return b; }
 public static string All(){
  if(EditorSceneManager.GetActiveScene().isDirty) throw new Exception("dirty scene");
  font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Orbitron/Orbitron SDF.asset"); var rounded=S("BottomHud/Rounded");
  var g=new GameObject("GameOver",typeof(RectTransform)); g.layer=5; var c=g.AddComponent<Canvas>(); c.renderMode=RenderMode.ScreenSpaceOverlay; c.sortingOrder=10; var sc=g.AddComponent<CanvasScaler>(); sc.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution=V(1080,1920); sc.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand; g.AddComponent<GraphicRaycaster>();
  var ui=g.AddComponent<GameOverUI>();
  var panel=Fill("Panel",g.transform); Img(panel,null,H("1B2029F0"),true); var pg=panel.gameObject.AddComponent<CanvasGroup>();
  var fr=Fill("Fireworks",panel); fr.gameObject.AddComponent<CanvasRenderer>(); var fw=fr.gameObject.AddComponent<FireworksUI>(); fw.raycastTarget=false;
  var fs=new SerializedObject(fw); fs.FindProperty("sparkTexture").objectReferenceValue=S("MainMenu/Circle").texture; fs.ApplyModifiedPropertiesWithoutUndo();
  var safe=Fill("SafeArea",panel); safe.gameObject.AddComponent<SafeAreaFitter>();
  var card=R("Card",safe,V(.5f,.5f),V(.5f,.5f),V(.5f,.5f),V(0,-60),V(900,960)); Img(card,rounded,Edge,true); Img(Fill("Fill",card,6),rounded,Paper);
  var so=new SerializedObject(ui); void Set(string k,UnityEngine.Object o)=>so.FindProperty(k).objectReferenceValue=o;
  var ms=so.FindProperty("medals"); ms.arraySize=2;
  for(int i=0;i<2;i++){ var m=R("Medal"+(i+1),card,V(.5f,1),V(.5f,1),V(.5f,.5f),V(i==0?0:120,-10),V(220,220)); Img(Fill("Face",m),S("ScorePopup/CoinFace"),Color.white); var icon=Img(Fill("Icon",m,90),null,Color.white); icon.preserveAspect=true; var rim=Img(Fill("Rim",m),S("ScorePopup/CoinRim"),i==0?H("D64545"):H("2E9E5B"));
   var e=ms.GetArrayElementAtIndex(i); e.FindPropertyRelative("root").objectReferenceValue=m; e.FindPropertyRelative("rim").objectReferenceValue=rim; e.FindPropertyRelative("icon").objectReferenceValue=icon; }
  var title=T(Top("Title",card,130,800,110),"Player 1 wins!",76,Ink,true);
  var rs=so.FindProperty("rows"); rs.arraySize=2;
  for(int i=0;i<2;i++){ var r=Top("Row"+(i+1),card,275+i*146,780,126); Img(r,rounded,H("EDE5D2"));
   var n=T(R("Name",r,V(0,0),V(1,1),V(.5f,.5f),V(-85,0),V(-240,-30)),"Player "+(i+1),46,Ink,false,TextAlignmentOptions.Left); var p=T(R("Score",r,V(1,.5f),V(1,.5f),V(1,.5f),V(-34,0),V(170,90)),"0",60,Ink,true,TextAlignmentOptions.Right);
   var e=rs.GetArrayElementAtIndex(i); e.FindPropertyRelative("playerName").objectReferenceValue=n; e.FindPropertyRelative("score").objectReferenceValue=p; }
  var again=Btn(Top("RestartButton",card,600,780,150),Ink,"Play again",58,Paper); var menu=Btn(Top("MenuButton",card,774,780,126),Light,"Menu",48,Ink);
  Set("panel",panel.gameObject); Set("panelGroup",pg); Set("card",card); Set("titleText",title); Set("restartButton",again); Set("menuButton",menu); Set("fireworks",fw); so.ApplyModifiedPropertiesWithoutUndo();
  panel.gameObject.SetActive(false); PrefabUtility.SaveAsPrefabAsset(g,PF); UnityEngine.Object.DestroyImmediate(g);
  var s=EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
  foreach(var o in s.GetRootGameObjects()){ if(o.name=="GameOverManager"||o.name=="GameOver") UnityEngine.Object.DestroyImmediate(o); else if(o.name=="Canvas"){ var old=o.transform.Find("GameOverPanel"); if(old) UnityEngine.Object.DestroyImmediate(old.gameObject); } }
  var inst=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PF)); var gm=UnityEngine.Object.FindFirstObjectByType<GameManager>(); var gs=new SerializedObject(gm); gs.FindProperty("gameOverUI").objectReferenceValue=inst.GetComponent<GameOverUI>(); gs.ApplyModifiedPropertiesWithoutUndo();
  EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s); return "ok"; }
}
