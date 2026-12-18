using System.Linq;
using Actors;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class InspectCleaningContent
{
    public static object Run()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var decals = Object.FindObjectsByType<DecalProjector>();
        var broom = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Items/Content/Broom/BroomEquipped.prefab");
        return new
        {
            scene.path, scene.isDirty,
            decals = decals.Select(d => new { d.name, position = d.transform.position.ToString("R"), rotation = d.transform.eulerAngles.ToString("R"),
                size = d.size.ToString("R"), pivot = d.pivot.ToString("R"), d.fadeFactor, material = d.material != null ? AssetDatabase.GetAssetPath(d.material) : null,
                shader = d.material != null ? d.material.shader.name : null }).ToArray(),
            floorCandidates = Object.FindObjectsByType<Collider>().Where(c => !c.isTrigger &&
                c.bounds.size.x > 8f && c.bounds.size.z > 8f).Select(c => new {
                    c.name, position = c.bounds.center.ToString("R"), size = c.bounds.size.ToString("R"),
                    path = Path(c.transform), layer = LayerMask.LayerToName(c.gameObject.layer)
                }).ToArray(),
            broom = broom.GetComponentsInChildren<Transform>(true).Select(t => new {
                path = Path(t), localPosition = t.localPosition.ToString("R"), localRotation = t.localEulerAngles.ToString("R"),
                animator = t.GetComponent<Animator>() != null
            }).ToArray(),
            queue = Object.FindAnyObjectByType<DeskQueueLayout>().GetPositionForQueueIndex(0).ToString("R"),
            imports = new[] { "Assets/MudSplatter.png", "Assets/New Material.mat", "Assets/MudSplatter_decal.prefab" }
                .Select(path => new { path, guid = AssetDatabase.AssetPathToGUID(path) }).ToArray()
        };
    }
    private static string Path(Transform transform) => transform.parent == null ? transform.name : Path(transform.parent) + "/" + transform.name;
}
