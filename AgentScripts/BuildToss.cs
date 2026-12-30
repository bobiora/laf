using System; using UnityEngine; using UnityEngine.UI; using UnityEditor; using UnityEditor.SceneManagement; using TMPro;
// Builds Assets/Prefabs/FirstPlayerToss.prefab and puts it into Game.unity.
public static class BuildToss {
 const string PF="Assets/Prefabs/FirstPlayerToss.prefab";
 static Color H(string h){ ColorUtility.TryParseHtmlString("#"+h,out var c); return c; }
 static readonly Color Ink=H("3A4252"),Paper=H("F6F1E4"),Muted=H("6B6F78"),Light=H("E2D9C4"),Edge=H("CFC5AE");
 static TMP_FontAsset font; static Sprite S(string p)=>AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/"+p+".png");
 static Vector2 V(float x,float y)=>new Vector2(x,y);
 static RectTransform R(string n,Transform p,Vector2 aMin,Vector2 aMax,Vector2 piv,Vector2 pos,Vector2 size){ var g=new GameObject(n,typeof(RectTransform)); g.layer=5; var r=(RectTransform)g.transform; r.SetParent(p,false); r.anchorMin=aMin;r.anchorMax=aMax;r.pivot=piv;r.anchoredPosition=pos;r.sizeDelta=size; return r; }
 static RectTransform Top(string n,Transform p,float y,float w,float h)=>R(n,p,V(.5f,1),V(.5f,1),V(.5f,1),V(0,-y),V(w,h));
 static RectTransform Fill(string n,Transform p,float inset=0)=>R(n,p,V(0,0),V(1,1),V(.5f,.5f),V(0,0),V(-inset,-inset));
 static Image Img(RectTransform r,Sprite s,Color c,bool ray=false){ var i=r.gameObject.AddComponent<Image>(); i.sprite=s;i.color=c;i.raycastTarget=ray; if(s!=null&&s.border!=Vector4.zero) i.type=Image.Type.Sliced; return i; }
 static TMP_Text T(RectTransform r,string s,float z,Color c,bool bold,TextAlignmentOptions al=TextAlignmentOptions.Center){ var t=r.gameObject.AddComponent<TextMeshProUGUI>(); t.font=font;t.text=s;t.fontSize=z;t.color=c;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;t.alignment=al;t.raycastTarget=false; t.textWrappingMode=TextWrappingModes.NoWrap; t.enableAutoSizing=true; t.fontSizeMax=z; t.fontSizeMin=Mathf.Floor(z*.4f); return t; }
 public static string All(){
  if(EditorSceneManager.GetActiveScene().isDirty) throw new Exception("dirty scene");
  font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Orbitron/Orbitron SDF.asset"); var rounded=S("BottomHud/Rounded"); var mid=V(.5f,.5f);
  var g=new GameObject("FirstPlayerToss",typeof(RectTransform)); g.layer=5; var c=g.AddComponent<Canvas>(); c.renderMode=RenderMode.ScreenSpaceOverlay; c.sortingOrder=10; var sc=g.AddComponent<CanvasScaler>(); sc.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution=V(1080,1920); sc.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand; g.AddComponent<GraphicRaycaster>();
  var ui=g.AddComponent<FirstPlayerToss>();
  var back=Fill("Backdrop",g.transform); var bi=Img(back,null,H("1B2029E6"),true); var skip=back.gameObject.AddComponent<Button>(); skip.transition=Selectable.Transition.None; skip.targetGraphic=bi;
  var safe=Fill("SafeArea",g.transform); safe.gameObject.AddComponent<SafeAreaFitter>();
  var card=R("Card",safe,mid,mid,mid,V(0,-120),V(900,860)); Img(card,rounded,Edge); Img(Fill("Fill",card,6),rounded,Paper); var cg=card.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts=false; cg.interactable=false;
  T(Top("Title",card,56,800,100),"Who goes first?",70,Ink,true);
  var vs=Top("Versus",card,700,800,100); var vg=vs.gameObject.AddComponent<CanvasGroup>();
  var n1=T(R("Name1",vs,V(0,0),V(0,1),V(0,.5f),V(0,0),V(330,0)),"Player 1",46,Ink,true,TextAlignmentOptions.Right); T(R("Vs",vs,V(.5f,0),V(.5f,1),mid,V(0,0),V(110,0)),"vs",40,Muted,false); var n2=T(R("Name2",vs,V(1,0),V(1,1),V(1,.5f),V(0,0),V(330,0)),"Player 2",46,Ink,true,TextAlignmentOptions.Left);
  var res=T(Top("Result",card,695,800,110),"Player 1 goes first!",62,Ink,true); res.rectTransform.pivot=mid; res.rectTransform.anchoredPosition=V(0,-750);
  var sh=Img(R("CoinShadow",safe,mid,mid,mid,V(0,-130),V(400,400)),S("ScorePopup/CoinShadow"),H("2126304D"));
  var coin=R("Coin",safe,mid,mid,mid,V(0,-110),V(380,380)); var edge=Img(R("Edge",coin,V(0,.5f),V(1,.5f),mid,V(0,0),V(-12,20)),rounded,Ink); edge.pixelsPerUnitMultiplier=3;
  var sides=Fill("Sides",coin); Img(Fill("Face",sides),S("ScorePopup/CoinFace"),Color.white); var icon=Img(Fill("Icon",sides,150),null,Color.white); icon.preserveAspect=true; var rim=Img(Fill("Rim",sides),S("ScorePopup/CoinRim"),Ink);
  var fr=Fill("Sparks",safe); fr.SetSiblingIndex(coin.GetSiblingIndex()); fr.gameObject.AddComponent<CanvasRenderer>(); var fw=fr.gameObject.AddComponent<FireworksUI>(); fw.raycastTarget=false; var fs=new SerializedObject(fw); fs.FindProperty("sparkTexture").objectReferenceValue=S("MainMenu/Circle").texture; fs.ApplyModifiedPropertiesWithoutUndo();
  var so=new SerializedObject(ui); foreach(var (k,o) in new (string,UnityEngine.Object)[]{("backdrop",bi),("skipArea",skip),("cardGroup",cg),("card",card),("name1",n1),("name2",n2),("versusGroup",vg),("resultText",res),("sparks",fw),("coin",coin),("coinSides",sides),("coinRim",rim),("coinIcon",icon),("coinEdge",edge),("coinShadow",sh)}) so.FindProperty(k).objectReferenceValue=o; so.ApplyModifiedPropertiesWithoutUndo();
  PrefabUtility.SaveAsPrefabAsset(g,PF); UnityEngine.Object.DestroyImmediate(g);
  var s=EditorSceneManager.OpenScene("Assets/Scenes/Game.unity"); foreach(var o in s.GetRootGameObjects()) if(o.name=="FirstPlayerToss") UnityEngine.Object.DestroyImmediate(o);
  PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PF)); EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s); return "ok"; }
}
