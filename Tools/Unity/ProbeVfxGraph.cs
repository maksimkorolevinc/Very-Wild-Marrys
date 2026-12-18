using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

public static class ProbeVfxGraph
{
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static Type Find(string name)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name)).FirstOrDefault(t=>t!=null);
    static object Get(object o,string name)
    {
        for(var type=o.GetType();type!=null;type=type.BaseType)
        {
            var property=type.GetProperties(All|BindingFlags.DeclaredOnly).FirstOrDefault(p=>p.Name==name);
            if(property!=null)return property.GetValue(o);
            var field=type.GetField(name,All|BindingFlags.DeclaredOnly);if(field!=null)return field.GetValue(o);
        }
        return null;
    }
    public static object Run()
    {
        var resourceType=Find("UnityEditor.VFX.VisualEffectResource");
        if(resourceType==null)return new{types=AppDomain.CurrentDomain.GetAssemblies().Where(a=>a.GetName().Name.Contains("VFX")).Select(a=>a.FullName).ToArray()};
        var resource=resourceType.GetMethod("GetResourceAtPath",All,null,new[]{typeof(string)},null).Invoke(null,new object[]{"Assets/Game/Shared/Content/Effects/Smoke.vfx"});
        var graph=Get(resource,"graph");
        var children=(IEnumerable)Get(graph,"children");
        return new{resource=resourceType.FullName,graph=graph.GetType().FullName,
            nodes=children.Cast<object>().Select(c=>new{type=c.GetType().FullName,settings=Settings(c),slots=Slots(c),children=(Get(c,"children") as IEnumerable)?.Cast<object>().Select(b=>new{type=b.GetType().FullName,settings=Settings(b),slots=Slots(b)}).ToArray()}).ToArray()};
    }
    static object Settings(object o)
    {
        var method=o.GetType().GetMethods(All).FirstOrDefault(m=>m.Name=="GetSettings" && m.GetParameters().Length==1);
        if(method==null)return null;
        var flags=Enum.ToObject(method.GetParameters()[0].ParameterType,3);
        return ((IEnumerable)method.Invoke(o,new[]{flags})).Cast<object>().Select(s=>new{name=Get(s,"name")?.ToString(),value=Get(s,"value")?.ToString()}).ToArray();
    }
    static object Slots(object o)=>(Get(o,"inputSlots") as IEnumerable)?.Cast<object>().Select(s=>new{name=Get(s,"name")?.ToString(),value=Get(s,"value")?.ToString()}).ToArray();
}
