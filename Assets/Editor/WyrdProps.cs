using UnityEngine;
using UnityEditor;
using System.Text;
using System.IO;
public static class WyrdProps {
 public static void Run(){
  var sb=new StringBuilder();
  string[] mats={"Assets/Lowpoly_forest_ruins/Materials/Summer/Tree_pref_1.mat","Assets/Lowpoly_forest_ruins/Materials/Summer/Tree_pref_2.mat","Assets/Lowpoly_forest_ruins/Materials/Summer/Tree_1_4.mat","Assets/Lowpoly_forest_ruins/Materials/Summer/Tree_1_4_2.mat","Assets/Lowpoly_forest_ruins/Materials/Summer/Tree_2_3_1.mat","Assets/Lowpoly_forest_ruins/Materials/Summer/Tree_2_3_2.mat","Assets/Lowpoly_forest_ruins/Materials/Summer/Crystals.mat","Assets/Lowpoly_forest_ruins/Materials/Summer/Log_stump_mushrooms.mat","Assets/Stylized Nature Pack/Nature/Trees/Materials/tree_leaves_1.mat","Assets/Stylized Nature Pack/Nature/Trees/Materials/spruce_branch.mat"};
  foreach(var p in mats){ var m=AssetDatabase.LoadAssetAtPath<Material>(p); if(m==null){sb.AppendLine("NULL "+p);continue;} sb.AppendLine("MAT "+p+" shader="+m.shader.name+" color="+m.color+" tex="+(m.HasProperty("_MainTex")&&m.mainTexture!=null?m.mainTexture.name+" "+m.mainTexture.width+"x"+m.mainTexture.height:"-"));
   var s=m.shader; int n=s.GetPropertyCount(); for(int i=0;i<n;i++){string nm=s.GetPropertyName(i); string val=""; try{ if(s.GetPropertyType(i)==UnityEngine.Rendering.ShaderPropertyType.Color){val=m.GetColor(nm).ToString();} else if(s.GetPropertyType(i)==UnityEngine.Rendering.ShaderPropertyType.Float||s.GetPropertyType(i)==UnityEngine.Rendering.ShaderPropertyType.Range){val=m.GetFloat(nm).ToString();} else if(s.GetPropertyType(i)==UnityEngine.Rendering.ShaderPropertyType.Texture){var t=m.GetTexture(nm);val=(t!=null?t.name:"null");} }catch{} sb.AppendLine("   "+nm+" = "+val);}
  }
  File.WriteAllText("Logs/wyrd_props.txt",sb.ToString());
 }
}
