using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.VFX;
using Object=UnityEngine.Object;

public static class BuildVolcanoVfx
{
    const string Root="Assets/Game/GameEvents/Content/Volcano";
    const BindingFlags All=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static Type Type(string name)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name)).First(t=>t!=null);
    static object Get(object o,string name)
    {
        for(var t=o.GetType();t!=null;t=t.BaseType)
        {
            var p=t.GetProperties(All|BindingFlags.DeclaredOnly).FirstOrDefault(v=>v.Name==name);if(p!=null)return p.GetValue(o);
            var f=t.GetField(name,All|BindingFlags.DeclaredOnly);if(f!=null)return f.GetValue(o);
        }
        throw new Exception("Missing property "+o.GetType()+"."+name);
    }
    static MethodInfo Method(object o,string name,int count)=>o.GetType().GetMethods(All).First(m=>m.Name==name && !m.IsGenericMethod && m.GetParameters().Length==count);
    static object Call(object o,string name,params object[] args)=>Method(o,name,args.Length).Invoke(o,args);
    static void Set(object o,string name,object value)
    {
        var setting=Call(o,"GetSetting",name);var current=Get(setting,"value");
        if(current!=null && current.GetType().IsEnum && value is string text)value=Enum.Parse(current.GetType(),text);
        Call(o,"SetSettingValue",name,value);
    }
    static ScriptableObject Node(object parent,string type)
    {
        var node=ScriptableObject.CreateInstance(Type(type)); Call(parent,"AddChild",node,-1,true);return node;
    }
    static object Slot(object node,string name)=>((IEnumerable)Get(node,"inputSlots")).Cast<object>().First(s=>Get(s,"name").ToString().Equals(name,StringComparison.OrdinalIgnoreCase));
    static void Value(object node,string slotName,object value)
    {
        var slot=Slot(node,slotName); var current=Get(slot,"value");
        if(current!=null && current.GetType()!=value.GetType() && value is Vector3 vector && current.GetType()!=typeof(Color))
        {
            var field=current.GetType().GetFields(All).FirstOrDefault(f=>f.FieldType==typeof(Vector3));
            if(field!=null){field.SetValue(current,vector);value=current;}
        }
        for(var t=slot.GetType();t!=null;t=t.BaseType)
        {
            var property=t.GetProperties(All|BindingFlags.DeclaredOnly).FirstOrDefault(p=>p.Name=="value");
            if(property!=null){property.SetValue(slot,value);return;}
        }
        throw new Exception("Cannot assign slot "+slotName);
    }
    static void Attribute(object context,string attribute,object a,object b=null)
    {
        var block=Node(context,"UnityEditor.VFX.Block.SetAttribute");Set(block,"attribute",attribute);
        Set(block,"Random",b==null?"Off":a is Vector3?"PerComponent":"Uniform");
        var slots=((IEnumerable)Get(block,"inputSlots")).Cast<object>().ToArray();
        Value(block,Get(slots[0],"name").ToString(),a);
        if(b!=null)Value(block,Get(slots[1],"name").ToString(),b);
    }
    public static object Run()
    {
        Folder(Root+"/VFX");
        var smoke=Texture("SoftSmoke",false);var glow=Texture("LavaGlow",true);
        Build("VolcanoSmoke",smoke,22f,7f,11f,3f,7f,new Vector3(-1f,4f,-1f),new Vector3(1f,8f,1f),new Vector3(0.17f,0.14f,0.13f),false,false);
        Build("VolcanoAsh",smoke,35f,5f,9f,0.12f,0.4f,new Vector3(-6f,7f,-6f),new Vector3(6f,12f,6f),new Vector3(0.45f,0.3f,0.23f),false,false);
        Build("VolcanoLavaChunks",glow,9f,3f,5f,0.3f,0.9f,new Vector3(-8f,14f,-8f),new Vector3(8f,22f,8f),new Vector3(5f,1.15f,0.08f),false,true);
        Build("VolcanoSparks",glow,65f,1.2f,2.8f,0.1f,0.25f,new Vector3(-10f,8f,-10f),new Vector3(10f,18f,10f),new Vector3(6f,2f,0.12f),false,true);
        Build("LavaSurface",glow,1f,120f,120f,2f,2f,Vector3.zero,Vector3.zero,new Vector3(2.3f,0.7f,0.025f),true,false);
        Build("LavaSteam",smoke,9f,0.8f,1.8f,0.15f,0.5f,new Vector3(-0.2f,0.5f,-0.2f),new Vector3(0.2f,1.2f,0.2f),new Vector3(0.7f,0.3f,0.12f),false,false);
        AssetDatabase.SaveAssets();return new {success=true,graphs=new[]{"VolcanoSmoke","VolcanoAsh","VolcanoLavaChunks","VolcanoSparks","LavaSurface","LavaSteam"}};
    }
    public static object AddSparks()
    {
        Build("VolcanoSparks",Texture("LavaGlow",true),65f,1.2f,2.8f,0.1f,0.25f,new Vector3(-10f,8f,-10f),new Vector3(10f,18f,10f),new Vector3(6f,2f,0.12f),false,true);
        var prefab=PrefabUtility.LoadPrefabContents(Root+"/Volcano.prefab");
        try
        {
            var node=new GameObject("VolcanoSparks");node.transform.SetParent(prefab.transform.Find("Visuals"),false);node.transform.localPosition=new Vector3(0,28.1f,0);
            node.AddComponent<VisualEffect>().visualEffectAsset=AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(Root+"/VFX/VolcanoSparks.vfx");
            var view=prefab.GetComponent<Infrastructure.Unity.GameEvents.VolcanoEventView>();var serialized=new SerializedObject(view);var property=serialized.FindProperty("eruptionEffects");
            var effects=prefab.transform.Find("Visuals").GetComponentsInChildren<VisualEffect>(true);property.arraySize=effects.Length;
            for(int i=0;i<effects.Length;i++)property.GetArrayElementAtIndex(i).objectReferenceValue=effects[i];serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(prefab,Root+"/Volcano.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(prefab);}
        return new{success=true};
    }
    public static object AddLavaSparks()
    {
        Build("LavaSparks",Texture("LavaGlow",true),4f,0.25f,0.65f,0.025f,0.07f,new Vector3(-0.3f,1f,-0.3f),new Vector3(0.3f,2.2f,0.3f),new Vector3(5f,0.7f,0.02f),false,true);
        return new{success=true};
    }
    static void Build(string name,Texture2D texture,float rate,float minLife,float maxLife,float minSize,float maxSize,Vector3 minVelocity,Vector3 maxVelocity,Vector3 color,bool surface,bool gravity)
    {
        string path=Root+"/VFX/"+name+".vfx";
        if(AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(path)!=null)throw new Exception("VFX already exists: "+path);
        var utility=Type("UnityEditor.VisualEffectAssetEditorUtility");utility.GetMethod("CreateNewAsset",All).Invoke(null,new object[]{path});
        var resource=Type("UnityEditor.VFX.VisualEffectResource").GetMethod("GetResourceAtPath",All,null,new[]{typeof(string)},null).Invoke(null,new object[]{path});
        var extensions=Type("UnityEditor.VFX.VisualEffectResourceExtensions");var graph=extensions.GetMethod("GetGraph",All).Invoke(null,new[]{resource});
        var spawn=Node(graph,"UnityEditor.VFX.VFXBasicSpawner");
        var init=Node(graph,"UnityEditor.VFX.VFXBasicInitialize");
        var update=Node(graph,"UnityEditor.VFX.VFXBasicUpdate");
        var output=Node(graph,"UnityEditor.VFX.VFXPlanarPrimitiveOutput");
        Call(spawn,"LinkTo",init,0,0);Call(init,"LinkTo",update,0,0);Call(update,"LinkTo",output,0,0);
        Set(init,"capacity",(uint)(surface?16:1024));
        var bounds=Get(Slot(init,"bounds"),"value");bounds.GetType().GetField("center").SetValue(bounds,new Vector3(0,15,0));bounds.GetType().GetField("size").SetValue(bounds,new Vector3(120,150,120));Value(init,"bounds",bounds);
        if(surface)
        {
            var burst=Node(spawn,"UnityEditor.VFX.VFXSpawnerBurst");Value(burst,"Count",1f);Value(burst,"Delay",0f);
        }
        else { var rateNode=Node(spawn,"UnityEditor.VFX.VFXSpawnerConstantRate");Value(rateNode,"Rate",rate); }
        Attribute(init,"lifetime",minLife,maxLife);Attribute(init,"size",minSize,maxSize);Attribute(init,"color",color);
        Attribute(init,"position",surface?Vector3.zero:new Vector3(-0.6f,0f,-0.6f),surface?null:(object)new Vector3(0.6f,0.1f,0.6f));
        Attribute(init,"velocity",minVelocity,maxVelocity);
        if(gravity){var force=Node(update,"UnityEditor.VFX.Block.Gravity");Value(force,"Force",new Vector3(0,-9.81f,0));}
        var alpha=Node(update,"UnityEditor.VFX.Block.AttributeFromCurve");Set(alpha,"attribute","alpha");
        var alphaSlot=((IEnumerable)Get(alpha,"inputSlots")).Cast<object>().First();
        Value(alpha,Get(alphaSlot,"name").ToString(),surface?AnimationCurve.Linear(0,1,1,1):new AnimationCurve(new Keyframe(0,0),new Keyframe(0.12f,0.7f),new Keyframe(0.7f,0.45f),new Keyframe(1,0)));
        if(!surface){var size=Node(update,"UnityEditor.VFX.Block.AttributeFromCurve");Set(size,"attribute","size");Value(size,"Size",AnimationCurve.Linear(0,minSize,1,maxSize));}
        Set(output,"blendMode",gravity?"Additive":"Alpha");Value(output,"mainTexture",texture);
        var orient=Node(output,"UnityEditor.VFX.Block.Orient");
        if(surface){Set(orient,"mode","Advanced");Set(orient,"axes","XY");Value(orient,"AxisX",Vector3.right);Value(orient,"AxisY",Vector3.back);}
        else Set(orient,"mode","FaceCameraPlane");
        extensions.GetMethod("WriteAssetWithSubAssets",All).Invoke(null,new[]{resource});
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
    }
    static Texture2D Texture(string name,bool lava)
    {
        string path=Root+"/Art/"+name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(existing!=null)return existing;
        const int size=128;var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name=name,wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float u=x/(size-1f)*2-1,v=y/(size-1f)*2-1,r=Mathf.Sqrt(u*u+v*v);
            float noise=Mathf.PerlinNoise(x*0.08f,y*0.08f);float edge=Mathf.Clamp01((1f-r+(noise-0.5f)*0.12f)*8f);
            float cracks=Mathf.Abs(Mathf.Sin(u*19f+noise*7f)*Mathf.Sin(v*15f+noise*5f));
            float bright=lava?Mathf.Lerp(0.08f,1f,Mathf.SmoothStep(0.05f,0.4f,cracks)):0.6f+noise*0.4f;
            pixels[y*size+x]=new Color(bright,bright,bright,lava?edge:edge*Mathf.Pow(Mathf.Max(0,1-r),0.7f)*0.65f);
        }
        texture.SetPixels(pixels);texture.Apply();AssetDatabase.CreateAsset(texture,path);return texture;
    }
    public static object Tune()
    {
        var names=new[]{"VolcanoSmoke","VolcanoAsh","VolcanoLavaChunks","LavaSteam","LavaSurface"};
        var ranges=new[]{new Vector2(3,9),new Vector2(0.12f,0.4f),new Vector2(0.3f,0.6f),new Vector2(0.15f,0.6f),Vector2.one};
        var extensions=Type("UnityEditor.VFX.VisualEffectResourceExtensions");
        for(int i=0;i<names.Length;i++)
        {
            string path=Root+"/VFX/"+names[i]+".vfx";
            var resource=Type("UnityEditor.VFX.VisualEffectResource").GetMethod("GetResourceAtPath",All,null,new[]{typeof(string)},null).Invoke(null,new object[]{path});
            var graph=extensions.GetMethod("GetGraph",All).Invoke(null,new[]{resource});
            foreach(var context in ((IEnumerable)Get(graph,"children")).Cast<object>())
                foreach(var block in ((IEnumerable)Get(context,"children")).Cast<object>())
                {
                    if(block.GetType().Name=="AttributeFromCurve" && Get(Call(block,"GetSetting","attribute"),"value").ToString()=="size")
                    { Set(block,"Composition","Overwrite");Value(block,"Size",AnimationCurve.Linear(0,ranges[i].x,1,ranges[i].y)); }
                    if(names[i]=="LavaSurface" && block.GetType().Name=="Orient")Value(block,"AxisY",Vector3.back);
                }
            extensions.GetMethod("WriteAssetWithSubAssets",All).Invoke(null,new[]{resource});AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
        }
        return new{success=true};
    }
    static void Folder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;int slash=path.LastIndexOf('/');Folder(path.Substring(0,slash));AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1));
    }
}
