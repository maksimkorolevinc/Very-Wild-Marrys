using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class OrganizeNewImports
{
    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        Folder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
        AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'), System.IO.Path.GetFileName(path));
    }
    private static long[] Ids(string path) => AssetDatabase.LoadAllAssetsAtPath(path).Select(asset =>
    {
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id); return id;
    }).OrderBy(x => x).ToArray();
    private static int MeshReferences(string guid) => Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include)
        .Count(x => x.sharedMesh != null && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(x.sharedMesh)) == guid);
    public static object Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Wait for Play Mode to finish before moving imports.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Game/Scenes/Game/Store.unity" || scene.isDirty) throw new InvalidOperationException("Expected saved Store.");
        var moves = new[] {
            (oldPath: "Assets/Carpet.fbx", newPath: "Assets/Game/World/Content/Props/Art/Carpet.fbx", guid: "c00a246976186a849a36f832b5fc190d"),
            (oldPath: "Assets/Ventialtion_1.fbx", newPath: "Assets/Game/World/Content/Props/Art/Ventilation.fbx", guid: "1aaae85b0e0ae2a4cbafeb582f52f603"),
            (oldPath: "Assets/BlenderFbx_CommonPallet.preset", newPath: "Assets/Game/Editor/ImportSettings/CommonPaletteFbxImport.preset", guid: "e193b5d2be372624e82ffd9a8ca558f3")
        };
        var results = new List<object>();
        foreach (var move in moves)
        {
            string source = AssetDatabase.LoadMainAssetAtPath(move.oldPath) != null ? move.oldPath : move.newPath;
            if (AssetDatabase.AssetPathToGUID(source) != move.guid) throw new InvalidOperationException("Unexpected import GUID: " + source);
            var idsBefore = Ids(source); int referencesBefore = MeshReferences(move.guid);
            if (source != move.newPath)
            {
                Folder(System.IO.Path.GetDirectoryName(move.newPath).Replace('\\', '/'));
                string error = AssetDatabase.MoveAsset(source, move.newPath);
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            }
            var idsAfter = Ids(move.newPath); int referencesAfter = MeshReferences(move.guid);
            if (AssetDatabase.AssetPathToGUID(move.newPath) != move.guid || !idsBefore.SequenceEqual(idsAfter) || referencesBefore != referencesAfter)
                throw new InvalidOperationException("Imported subasset references changed: " + move.newPath);
            results.Add(new { before = move.oldPath, after = move.newPath, guid = move.guid,
                subassetIdsPreserved = true, sceneMeshReferences = referencesAfter });
        }
        AssetDatabase.SaveAssets();
        if (scene.isDirty) EditorSceneManager.SaveScene(scene);
        return new { success = true, moves = results.ToArray(), scene = scene.path, sceneDirty = scene.isDirty };
    }
}
