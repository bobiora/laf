using System; using System.Threading.Tasks; using UnityEngine; using UnityEngine.UI; using UnityEditor; using TMPro; using UnityEngine.SceneManagement;
public static class Fix {
 public static string Apply(){ var f=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Orbitron/Orbitron SDF.asset"); var so=new SerializedObject(f); var t=so.FindProperty("m_CharacterTable"); int o=-1,z=-1; for(int i=0;i<t.arraySize;i++){ var u=t.GetArrayElementAtIndex(i).FindPropertyRelative("m_Unicode").intValue; if(u=='O')o=i; if(u=='0')z=i; } t.GetArrayElementAtIndex(z).FindPropertyRelative("m_GlyphIndex").intValue=t.GetArrayElementAtIndex(o).FindPropertyRelative("m_GlyphIndex").intValue; so.ApplyModifiedProperties(); f.ReadFontAssetDefinition(); EditorUtility.SetDirty(f);
  using(var s=new PrefabUtility.EditPrefabContentsScope("Assets/Prefabs/RulesDialog.prefab")){ var c=(RectTransform)s.prefabContentsRoot.transform.Find("Panel/SafeArea/Card"); c.sizeDelta=new Vector2(960,1420); c.Find("Rules").GetComponent<TMP_Text>().text="Connect neighboring dots in turns.\nClose a shape to score and go again.\nNo moves left? Most points wins!"; int i=0; foreach(Transform r in c) if(r.name.StartsWith("Row")) ((RectTransform)r).anchoredPosition=new Vector2(0,-(430+184*i++)); ((RectTransform)c.Find("Rules")).sizeDelta=new Vector2(840,240); }
  AssetDatabase.SaveAssets(); return "ok"; }
 static string o1,o2;
 static async Task Shot(string n){ await Task.Delay(150); ScreenCapture.CaptureScreenshot(Environment.GetEnvironmentVariable("TEMP")+"/shots/"+n+".png"); await Task.Delay(200); }
 static async Task Go(string scene){ SceneManager.LoadScene(scene); double t=EditorApplication.timeSinceStartup; await Task.Delay(500); }
 public static async Task<string> Views(){ o1=PlayerNames.GetCustom(1); o2=PlayerNames.GetCustom(2); try{ PlayerNames.Set(1,"Александра Ж"); PlayerNames.Set(2,"WWWWWWWWWWWW");
  await Go("MainMenu"); await Shot("b1menu"); GameObject.Find("RulesDialog").GetComponent<RulesDialog>().Open(); await Shot("b2rules"); GameSettings.IsTutorial=true; await Go("Game"); await Shot("b3tut");
  PlayModeWindow.SetCustomRenderingResolution(1334,750,"Tmp landscape"); await Task.Delay(300); await Shot("b4land"); }finally{ PlayerNames.Set(1,o1); PlayerNames.Set(2,o2); GameSettings.IsTutorial=false; } return "names restored '"+o1+"' '"+o2+"'"; }
}
