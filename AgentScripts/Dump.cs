using UnityEngine; using UnityEngine.UI; using UnityEditor; using UnityEditor.SceneManagement; using System.Text; using TMPro;
public static class Dump {
 static void W(Transform t,int d,StringBuilder s){ s.Append(' ',d*2).Append(t.name).Append(t.gameObject.activeSelf?"":" [off]");
  if(t is RectTransform r) s.Append($" a{r.anchorMin}-{r.anchorMax} p{r.anchoredPosition} s{r.sizeDelta}");
  foreach(var c in t.GetComponents<Component>()){ if(c==null||c is Transform||c is CanvasRenderer)continue; s.Append(" <"+c.GetType().Name);
   if(c is Image i) s.Append($" {(i.sprite?i.sprite.name:"-")} #{ColorUtility.ToHtmlStringRGBA(i.color)} {i.type} ppu{i.pixelsPerUnitMultiplier}");
   if(c is TMP_Text x) s.Append($" '{x.text}' {x.fontSize} #{ColorUtility.ToHtmlStringRGBA(x.color)} {x.font.name} {x.fontStyle}");
   if(c is Canvas v) s.Append($" {v.renderMode} so{v.sortingOrder}"); if(c is CanvasScaler z) s.Append($" {z.uiScaleMode} {z.referenceResolution} m{z.matchWidthOrHeight} {z.screenMatchMode}"); s.Append(">");}
  s.Append('\n'); foreach(Transform k in t) W(k,d+1,s);}
 public static string All(){ var s=new StringBuilder(); s.AppendLine("active "+EditorSceneManager.GetActiveScene().path+" dirty "+EditorSceneManager.GetActiveScene().isDirty+" playing "+EditorApplication.isPlaying);
  foreach(var p in new[]{"MainMenu","Game"}){ var path="Assets/Scenes/"+p+".unity"; var sc=EditorSceneManager.GetSceneByPath(path); bool o=!sc.isLoaded; if(o) sc=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive); s.AppendLine("=== "+p); foreach(var g in sc.GetRootGameObjects()) W(g.transform,0,s); if(o) EditorSceneManager.CloseScene(sc,true);} 
  System.IO.File.WriteAllText("AgentScripts/dump.txt",s.ToString()); return "ok"; } }
