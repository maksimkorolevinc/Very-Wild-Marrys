using System;
using System.Linq;
using Actors;
using DialogueSystem;
using Infrastructure.Unity;
using Infrastructure.Unity.Input;
using Infrastructure.Unity.Interaction;
using Rendering.HoverOutline;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BuildCustomerReturnsAndComputer
{
    private const string ScreenPath = "Assets/Game/Orders/Content/Computer/OrderComputerScreen.prefab";
    private static void Ref(Object owner, string field, Object value)
    { var data = new SerializedObject(owner); data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
    private static T Asset<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        Folder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
        asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); return asset;
    }
    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
    private static RectTransform Rect(Transform root, string name) => root.GetComponentsInChildren<RectTransform>(true).Single(x => x.name == name);
    private static RectTransform Group(Transform parent, string name, Vector2 min, Vector2 max)
    {
        var child = parent.Find(name) as RectTransform;
        if (child == null) child = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        Place(child, parent, min, max); return child;
    }
    private static void Place(RectTransform rect, Transform parent, Vector2 min, Vector2 max)
    {
        rect.SetParent(parent, false); rect.localRotation = Quaternion.identity; rect.localScale = Vector3.one;
        rect.anchorMin = min; rect.anchorMax = max; rect.pivot = Vector2.one * 0.5f;
        rect.anchoredPosition3D = Vector3.zero; rect.sizeDelta = Vector2.zero;
    }
    private static void Place(Transform root, string name, Transform parent, float x0, float y0, float x1, float y1) =>
        Place(Rect(root, name), parent, new(x0,y0), new(x1,y1));

    public static object Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring.");
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        var returns = Asset<CustomerReturnSettings>("Assets/Game/Actors/Content/Customer/CustomerReturns.asset");
        var cue = Asset<GameplayCue>("Assets/Game/Dialogue/Content/Cues/ReturnRequested.asset");
        var dialogue = Asset<DialogueDefinition>("Assets/Game/Dialogue/Content/Customer/ReturnRequestDialogue.asset");
        dialogue.EditorConfigure("customer-return-request", new[] { new DialogueLine("Покупатель", "Здравствуйте! Хочу вернуть товар. Вот коробка и телефон с кодом заказа.", 40f) });
        EditorUtility.SetDirty(dialogue);
        var trigger = Asset<DialogueTriggerDefinition>("Assets/Game/Dialogue/Content/Customer/ReturnRequestTrigger.asset");
        trigger.EditorConfigure("customer-return-request", cue, dialogue, 1f, false, 0f); EditorUtility.SetDirty(trigger);
        var customer = PrefabUtility.LoadPrefabContents("Assets/Game/Actors/Content/Customer/Customer.prefab");
        try
        {
            var brain = customer.GetComponent<OrderCustomerBrain>();
            var presence = customer.GetComponent<ActorPresenceView>() ?? customer.AddComponent<ActorPresenceView>();
            var parcel = customer.GetComponent<CustomerReturnParcelView>() ?? customer.AddComponent<CustomerReturnParcelView>();
            var origin = customer.transform.Find("Return Parcel Origin");
            if (origin == null) { origin = new GameObject("Return Parcel Origin").transform; origin.SetParent(customer.transform, false); }
            var capsule = customer.GetComponent<CapsuleCollider>();
            origin.localPosition = capsule.center + new Vector3(0f, capsule.height * 0.15f, capsule.radius + 0.4f);
            Ref(parcel,"throwOrigin",origin); Ref(parcel,"thrower",capsule);
            Ref(brain,"returnSettings",returns); Ref(brain,"returnRequestedCue",cue);
            Ref(brain,"presenceView",presence); Ref(brain,"returnPresentationSource",parcel);
            var participant = customer.GetComponent<DialogueParticipant>();
            var data = new SerializedObject(participant); var list = data.FindProperty("triggers");
            if (!Enumerable.Range(0,list.arraySize).Any(i=>list.GetArrayElementAtIndex(i).objectReferenceValue == trigger))
            { int index = list.arraySize++; list.GetArrayElementAtIndex(index).objectReferenceValue = trigger; }
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(customer,"Assets/Game/Actors/Content/Customer/Customer.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(customer); }
        BuildScreen();
        var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Game/Store.unity");
        var screenView = Object.FindAnyObjectByType<OrderComputerView>();
        var focus = Object.FindAnyObjectByType<WorldFocusView>();
        Ref(screenView,"focusView",focus);
        Ref(focus,"focusedControls",Rect(screenView.transform,"Terminal Actions").gameObject);
        Rect(screenView.transform,"Back Button").gameObject.SetActive(true);
        var camera = Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include).Single(x=>x.name=="Order Computer Camera");
        var cameraView = camera.GetComponent<WorldInterfaceCameraView>() ?? camera.gameObject.AddComponent<WorldInterfaceCameraView>();
        Ref(cameraView,"screen",Rect(screenView.transform,"Screen Background")); Ref(cameraView,"cameraView",camera);
        Ref(cameraView,"renderCamera",Object.FindAnyObjectByType<PlayerLookDetector>().GetComponent<Camera>());
        Ref(cameraView,"focus",focus); Ref(cameraView,"input",Object.FindAnyObjectByType<PlayerInputRouter>());
        foreach(var target in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include).Where(x=>x is Interaction.IInteractionTarget))
        {
            var models = target.GetComponentsInChildren<Renderer>(true).Where(r=>r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
            if (target is Door door)
            {
                var motion = door.GetComponent<DoorMotion>();
                if (motion != null)
                {
                    var hinge = new SerializedObject(motion).FindProperty("hinge").objectReferenceValue as Transform;
                    if (hinge != null) models = models.Concat(hinge.GetComponentsInChildren<Renderer>(true)).Distinct().ToArray();
                }
            }
            if (models.Length == 0) continue;
            var highlight = target.GetComponent<HoverHighlightTarget>() ?? target.gameObject.AddComponent<HoverHighlightTarget>();
            var data = new SerializedObject(highlight); var list = data.FindProperty("renderers"); list.arraySize = models.Length;
            for(int i=0;i<models.Length;i++) list.GetArrayElementAtIndex(i).objectReferenceValue = models[i];
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        return new {scene=scene.path,returns=AssetDatabase.GetAssetPath(returns),screen=((RectTransform)screenView.transform).sizeDelta.ToString()};
    }
    private static void BuildScreen()
    {
        var root = PrefabUtility.LoadPrefabContents(ScreenPath);
        try
        {
            var background = Rect(root.transform,"Screen Background");
            // Preserve the authored background and root dimensions; only content is re-anchored.
            var content = Group(background,"Screen Content",Vector2.zero,Vector2.one);
            var header = Group(content,"Terminal Header",new(.035f,.835f),new(.965f,.965f));
            Place(root.transform,"Logo Tile",header,0,.15f,.075f,.85f);
            Place(root.transform,"Logo",Rect(root.transform,"Logo Tile"),0,0,1,1);
            Place(root.transform,"Brand",header,.10f,.48f,1,1); Place(root.transform,"Terminal Title",header,.10f,0,1,.48f);
            Place(root.transform,"Top Accent",background,0,.994f,1,1);
            Place(root.transform,"Header Divider",content,.035f,.808f,.965f,.81f);
            var status = Rect(root.transform,"Order Status Panel"); Place(status,content,new(.035f,.72f),new(.965f,.79f));
            Place(root.transform,"Status Light",status,.02f,.35f,.045f,.65f); Place(root.transform,"Order Status",status,.07f,.05f,.97f,.95f);
            var card = Rect(root.transform,"Order Card"); Place(card,content,new(.035f,.40f),new(.965f,.685f));
            Place(root.transform,"Card Accent",card,0,0,.006f,1); Place(root.transform,"Order Label",card,.035f,.80f,.75f,.94f);
            Place(root.transform,"Order Number",card,.025f,.17f,.79f,.81f); Place(root.transform,"Order Caption",card,.035f,.025f,.75f,.14f);
            Place(root.transform,"Arrow Tile",card,.825f,.25f,.965f,.73f); Place(root.transform,"Pickup Arrow",Rect(root.transform,"Arrow Tile"),0,0,1,1);
            var sweepArea = Rect(root.transform,"Screen Sweep Area"); Place(sweepArea,card,Vector2.zero,Vector2.one);
            var sweep = Rect(root.transform,"Screen Sweep"); Place(sweep,sweepArea,new(0,.5f),new(1,.5f)); sweep.sizeDelta = new(0,2f);
            var instructions = Group(content,"Terminal Instructions",new(.035f,.23f),new(.965f,.37f));
            Place(root.transform,"Instruction Label",instructions,0,.8f,1,1); Place(root.transform,"Order Instruction",instructions,0,0,1,.75f);
            var footer = Group(content,"Terminal Footer",new(.035f,.04f),new(.965f,.20f));
            Place(root.transform,"Footer Divider",footer,0,.99f,1,1); Place(root.transform,"Control Hint",footer,0,.65f,1,.93f);
            var actions = Group(footer,"Terminal Actions",new(0,.04f),new(1,.53f));
            Place(root.transform,"Back Button",actions,.755f,0,1,1); Place(root.transform,"Back Label",Rect(root.transform,"Back Button"),0,0,1,1);
            Rect(root.transform,"Back Button").gameObject.SetActive(true);
            var returnRect = Group(actions,"Return Button",new(0,0),new(.71f,1));
            var image = returnRect.GetComponent<Image>() ?? returnRect.gameObject.AddComponent<Image>(); image.color = new(.10f,.33f,.27f,1f);
            var button = returnRect.GetComponent<Button>() ?? returnRect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var labelRect = Group(returnRect,"Return Label",new(.025f,0),new(.975f,1));
            var label = labelRect.GetComponent<TextMeshProUGUI>() ?? labelRect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Rect(root.transform,"Order Number").GetComponent<TMP_Text>().font; label.text = "ОФОРМИТЬ ВОЗВРАТ"; label.fontSize = 23;
            label.alignment = TextAlignmentOptions.Center; label.color = new(.72f,1f,.88f,1f); label.raycastTarget = false;
            var screen = root.GetComponent<OrderComputerView>(); Ref(screen,"returnButton",button);
            var effect = root.GetComponent<TerminalScreenEffect>() ?? root.AddComponent<TerminalScreenEffect>(); Ref(effect,"sweep",sweep);
            var overlayRect = Group(background,"VHS Overlay",Vector2.zero,Vector2.one); overlayRect.SetAsLastSibling();
            var overlay = overlayRect.GetComponent<RawImage>() ?? overlayRect.gameObject.AddComponent<RawImage>(); overlay.raycastTarget = false;
            const string materialPath = "Assets/Game/Orders/Content/Computer/TerminalVHS.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(material==null) { material = new Material(Shader.Find("UI/TerminalVHS")); AssetDatabase.CreateAsset(material,materialPath); }
            overlay.material = material;
            foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))
            { float maximum = text.enableAutoSizing ? text.fontSizeMax : text.fontSize;
              text.enableAutoSizing = true; text.fontSizeMax = maximum; text.fontSizeMin = Mathf.Max(9f,maximum*.35f); }
            PrefabUtility.SaveAsPrefabAsset(root,ScreenPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
