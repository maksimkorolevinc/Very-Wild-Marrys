using System;
using System.Collections.Generic;
using Infrastructure.Unity.GameEvents;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static class CreateLavaPoolMesh
{
    const string Root="Assets/Game/GameEvents/Content/Volcano";
    private const float RimHeight = -0.024f;
    private static readonly Vector2[] Section =
    {
        new(0.24f, 0.042f), new(0.51f, 0.039f), new(0.71f, 0.033f),
        new(0.84f, 0.022f), new(0.94f, 0.004f), new(1f, RimHeight)
    };

    public static object Run()
    {
        const int segments = 64;
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        var contour = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            float radius = 0.96f + 0.118f * Mathf.Sin(3f * angle + 0.5f)
                + 0.085f * Mathf.Cos(5f * angle - 1.2f) + 0.048f * Mathf.Sin(7f * angle + 0.7f);
            contour[i] = new Vector2(1.04f * Mathf.Cos(angle), 0.96f * Mathf.Sin(angle)) * radius;
        }

        void Vertex(Vector2 point, float height, float radius)
        {
            vertices.Add(new Vector3(point.x, height, point.y));
            uv.Add(new Vector2(radius, 0));
        }

        Vertex(Vector2.zero, Section[0].y, 0);
        foreach (var ring in Section)
            foreach (var point in contour)
                Vertex(point * ring.x, ring.y, ring.x);

        int bottom = vertices.Count;
        Vertex(Vector2.zero, RimHeight, 1);
        foreach (var point in contour)
            Vertex(point, RimHeight, 1);

        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            triangles.AddRange(new[] { 0, next + 1, i + 1, bottom, bottom + i + 1, bottom + next + 1 });
            for (int ring = 1; ring < Section.Length; ring++)
            {
                int inner = 1 + (ring - 1) * segments;
                int outer = inner + segments;
                triangles.AddRange(new[] { inner + i, inner + next, outer + next, inner + i, outer + next, outer + i });
            }
        }

        string path = Root + "/Art/LavaPoolMesh.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool created = mesh == null;
        if (created) mesh = new Mesh { name = "LavaPoolMesh" };
        else mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();

        // The shader rotates each footprint and swells the rim slightly.
        float diameter = 2.06f * Mathf.Max(System.Array.ConvertAll(contour, point => point.magnitude));
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(diameter, 0.12f, diameter));
        if (created) AssetDatabase.CreateAsset(mesh, path);
        else { EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh); }
        var material=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Art/ToonLava.mat");if(material==null)throw new Exception("Toon lava material missing.");
        var prefab=PrefabUtility.LoadPrefabContents(Root+"/LavaPool.prefab");
        try{Apply(prefab,mesh,material);PrefabUtility.SaveAsPrefabAsset(prefab,Root+"/LavaPool.prefab");}
        finally{PrefabUtility.UnloadPrefabContents(prefab);}
        var live=Object.FindObjectsByType<LavaPoolView>(FindObjectsInactive.Include);
        foreach(var pool in live)Apply(pool.gameObject,mesh,material);
        return new{success=true,path,guid=AssetDatabase.AssetPathToGUID(path),vertices=mesh.vertexCount,triangles=triangles.Count/3,
            bounds=mesh.bounds.ToString(),runtimeUpdated=live.Length,playModeUnchanged=Application.isPlaying};
    }
    static void Apply(GameObject owner,Mesh mesh,Material material)
    {
        var old=owner.transform.Find("LavaSurface");if(old!=null)old.gameObject.SetActive(false);
        var surface=owner.transform.Find("Lava Mesh");
        if(surface==null){surface=new GameObject("Lava Mesh",typeof(MeshFilter),typeof(MeshRenderer)).transform;surface.SetParent(owner.transform,false);}
        surface.localScale=Vector3.one;surface.localPosition=Vector3.zero;surface.localRotation=Quaternion.identity;
        surface.GetComponent<MeshFilter>().sharedMesh=mesh;var renderer=surface.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
        var view=owner.GetComponent<LavaPoolView>();var serialized=new SerializedObject(view);var property=serialized.FindProperty("surface");
        if(property!=null){property.objectReferenceValue=renderer;serialized.ApplyModifiedPropertiesWithoutUndo();}
    }
}
