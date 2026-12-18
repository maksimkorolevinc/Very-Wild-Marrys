using System;
using System.Linq;
using Actors;
using DialogueSystem;
using Infrastructure.Unity.Actors;
using Infrastructure.Unity.Dialogue;
using Orders;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BuildCustomerServiceContent
{
    private const string Store = "Assets/Game/Scenes/Game/Store.unity";
    private const string Customer = "Assets/Game/Actors/Content/Customer/Customer.prefab";
    private const string Feedback = "Assets/Game/UI/Content/Feedback/ActionFeedback.prefab";
    private const string Actions = "Assets/Game/Dialogue/Content/UI/DialogueActions.prefab";
    private const string Settings = "Assets/Game/Orders/Content/Customer/CustomerDismissal.asset";
    private static readonly Color Green = new(0.31f, 1f, 0.59f);
    private static readonly Color Red = new(1f, 0.28f, 0.32f);

    public static object Run()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != Store || scene.isDirty)
            throw new InvalidOperationException("Requires the saved Store scene in Edit Mode.");
        Folder("Assets/Game/Orders/Content/Customer"); Folder("Assets/Game/Dialogue/Content/UI");
        Move("Assets/Game/Dialogue/Content/Phase05_CustomerArrivalDialogue.asset", "Assets/Game/Dialogue/Content/Customer/PickupRemarkDialogue.asset");
        Move("Assets/Game/Dialogue/Content/Phase05_CustomerArrivalTrigger.asset", "Assets/Game/Dialogue/Content/Customer/PickupRemarkTrigger.asset");
        var settings = Asset<CustomerDismissalSettings>(Settings);
        Number(settings, "reputationPenalty", 5f);
        var arrived = AssetDatabase.LoadAssetAtPath<GameplayCue>("Assets/Game/Dialogue/Content/Cues/ArrivedAtDesk.asset");
        var returning = AssetDatabase.LoadAssetAtPath<GameplayCue>("Assets/Game/Dialogue/Content/Cues/ReturnRequested.asset");
        var dismissed = Asset<GameplayCue>("Assets/Game/Dialogue/Content/Cues/Dismissed.asset");
        var pickup = Asset<DialogueDefinition>("Assets/Game/Dialogue/Content/Customer/PickupDialogue.asset");
        pickup.EditorConfigure("customer.pickup", new[] {new DialogueLine("Покупатель", "Здравствуйте! Я за своим заказом. Вот телефон с кодом.")});
        var pickupTrigger = Asset<DialogueTriggerDefinition>("Assets/Game/Dialogue/Content/Customer/PickupTrigger.asset");
        pickupTrigger.EditorConfigure("customer.pickup.trigger", arrived, pickup, 1f, false, 0f);
        var dismissedDialogue = Asset<DialogueDefinition>("Assets/Game/Dialogue/Content/Customer/DismissedDialogue.asset");
        dismissedDialogue.EditorConfigure("customer.dismissed", new[] {new DialogueLine("Покупатель", "Ну и отношение... Ладно, ухожу!")});
        var dismissedTrigger = Asset<DialogueTriggerDefinition>("Assets/Game/Dialogue/Content/Customer/DismissedTrigger.asset");
        dismissedTrigger.EditorConfigure("customer.dismissed.trigger", dismissed, dismissedDialogue, 1f, false, 0f);
        foreach (var asset in new Object[] {settings, pickup, pickupTrigger, dismissedDialogue, dismissedTrigger}) EditorUtility.SetDirty(asset);

        var customer = PrefabUtility.LoadPrefabContents(Customer);
        try
        {
            var brain = customer.GetComponent<OrderCustomerBrain>();
            var participant = customer.GetComponent<DialogueParticipant>();
            var actions = Add<CustomerDialogueActions>(customer);
            Ref(actions, "customer", brain); Refs(actions, "serviceCues", arrived, returning);
            Ref(brain, "dismissedCue", dismissed);
            Refs(participant, "actionSources", actions);
            Refs(participant, "triggers",
                AssetDatabase.LoadAssetAtPath<DialogueTriggerDefinition>("Assets/Game/Dialogue/Content/Customer/PickupRemarkTrigger.asset"),
                pickupTrigger,
                AssetDatabase.LoadAssetAtPath<DialogueTriggerDefinition>("Assets/Game/Dialogue/Content/Customer/ReturnRequestTrigger.asset"),
                dismissedTrigger);
            PrefabUtility.SaveAsPrefabAsset(customer, Customer);
        }
        finally { PrefabUtility.UnloadPrefabContents(customer); }
        var feedback = PrefabUtility.LoadPrefabContents(Feedback);
        try
        {
            var view = feedback.GetComponentInChildren<ActionFeedbackView>(true);
            ConfigureFeedback(view);
            PrefabUtility.SaveAsPrefabAsset(feedback, Feedback);
        }
        finally { PrefabUtility.UnloadPrefabContents(feedback); }
        BuildActions(); AssetDatabase.SaveAssets();

        scene = EditorSceneManager.OpenScene(Store, OpenSceneMode.Single);
        settings = AssetDatabase.LoadAssetAtPath<CustomerDismissalSettings>(Settings);
        if (settings == null) throw new InvalidOperationException("Saved dismissal settings did not reload.");
        var scope = Object.FindAnyObjectByType<GameLifetimeScope>();
        var presenter = Object.FindAnyObjectByType<DialoguePresenter>(FindObjectsInactive.Include);
        var oldSkip = presenter.transform.Find("Outline/Skip Dialogue Button");
        if (oldSkip != null) Object.DestroyImmediate(oldSkip.gameObject);
        var existing = presenter.GetComponentInChildren<DialogueActionsView>(true);
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        var panel = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Actions), presenter.transform);
        panel.name = "Actions"; var actionsView = panel.GetComponent<DialogueActionsView>();
        Ref(actionsView, "presenter", presenter);
        var actionFeedback = Object.FindAnyObjectByType<ActionFeedbackView>(FindObjectsInactive.Include);
        ConfigureFeedback(actionFeedback);
        Ref(scope, "actionFeedback", actionFeedback); Ref(scope, "dialogueActions", actionsView); Ref(scope, "customerDismissal", settings);
        if (new SerializedObject(scope).FindProperty("customerDismissal").objectReferenceValue == null)
            throw new InvalidOperationException("Dismissal settings reference was not assigned.");
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Store save failed.");
        AssetDatabase.SaveAssets();
        return new { success = true, scene = scene.path, dirty = scene.isDirty,
            customer = Customer, feedback = Feedback, actions = Actions, settings = Settings,
            penalty = settings.ReputationPenalty, dialogueActions = actionsView.name,
            preservedScriptGuids = new[] {AssetDatabase.AssetPathToGUID("Assets/Game/UI/Runtime/Feedback/ActionFeedbackView.cs"),
                AssetDatabase.AssetPathToGUID("Assets/Game/UI/Runtime/Feedback/ActionResultGraphic.cs")} };
    }
    private static void ConfigureFeedback(ActionFeedbackView view)
    {
        if (view == null) throw new InvalidOperationException("Action feedback missing after script rename.");
        var symbol = view.GetComponentInChildren<ActionResultGraphic>(true);
        symbol.gameObject.name = "ResultSymbol"; view.gameObject.name = "ActionPopup";
        Ref(view, "symbol", symbol); Ref(view, "popup", view.GetComponent<RectTransform>()); Ref(view, "group", view.GetComponent<CanvasGroup>());
        Ref(view, "border", view.GetComponentInChildren<ProgressRingGraphic>(true));
        Ref(view, "backdrop", view.transform.Find("Backdrop").GetComponent<Image>());
        var label = view.GetComponentInChildren<TMP_Text>(true); label.gameObject.name = "ResultLabel"; Ref(view, "label", label);
        var serialized = new SerializedObject(view);
        serialized.FindProperty("successColor").colorValue = Green; serialized.FindProperty("failureColor").colorValue = Red;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void BuildActions()
    {
        var root = Rect(null, "DialogueActions", Vector2.zero, Vector2.zero);
        try
        {
            root.anchorMin = new Vector2(0f,1f); root.anchorMax = Vector2.one; root.pivot = new Vector2(0.5f,0f);
            root.sizeDelta = new Vector2(-32f, 50f); root.anchoredPosition = new Vector2(0f, 16f);
            var group = root.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>(); layout.spacing = 12f;
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = layout.childForceExpandHeight = true;
            var view = root.gameObject.AddComponent<DialogueActionsView>();
            Ref(view, "root", group); Ref(view, "choices", root);
            var template = Button(root, "ActionTemplate", "Действие", new Color(0.21f,0.045f,0.06f,0.98f), Red);
            template.gameObject.SetActive(false); Ref(view, "actionTemplate", template);
            Ref(view, "continueButton", Button(root, "Continue", "Продолжить", new Color(0.035f,0.1f,0.09f,0.98f), Green));
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, Actions);
        }
        finally { Object.DestroyImmediate(root.gameObject); }
    }
    private static Button Button(Transform parent, string name, string text, Color background, Color foreground)
    {
        var rect = Rect(parent, name, new Vector2(420,50), Vector2.zero);
        var image = rect.gameObject.AddComponent<Image>(); image.color = background;
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
        var colors = button.colors; colors.highlightedColor = new Color(1.25f,1.25f,1.25f); colors.pressedColor = new Color(0.75f,0.75f,0.75f);
        button.colors = colors;
        var size = rect.gameObject.AddComponent<LayoutElement>(); size.minWidth = 240; size.preferredWidth = 420;
        var labelRect = Rect(rect, "Label", Vector2.zero, Vector2.zero); labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
        labelRect.sizeDelta = new Vector2(-24,-8);
        var label = labelRect.gameObject.AddComponent<TextMeshProUGUI>(); label.text = text; label.color = foreground;
        label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/ThirdParty/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset");
        label.fontSize = 22; label.enableAutoSizing = true; label.fontSizeMin = 16; label.fontSizeMax = 22;
        label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        return button;
    }
    private static RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 position)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f,0.5f); rect.sizeDelta = size; rect.anchoredPosition = position;
        return rect;
    }
    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int split = path.LastIndexOf('/'); Folder(path.Substring(0,split));
        AssetDatabase.CreateFolder(path.Substring(0,split),path.Substring(split+1));
    }
    private static T Asset<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset,path); return asset;
    }
    private static T Add<T>(GameObject owner) where T : Component
    { var value = owner.GetComponent<T>(); return value != null ? value : owner.AddComponent<T>(); }
    private static void Ref(Object owner, string field, Object value)
    { var serialized = new SerializedObject(owner); serialized.FindProperty(field).objectReferenceValue = value; serialized.ApplyModifiedPropertiesWithoutUndo(); }
    private static void Refs(Object owner, string field, params Object[] values)
    {
        var serialized = new SerializedObject(owner); var property = serialized.FindProperty(field); property.arraySize = values.Length;
        for (int i=0;i<values.Length;i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void Number(Object owner, string field, float value)
    { var serialized = new SerializedObject(owner); serialized.FindProperty(field).floatValue = value; serialized.ApplyModifiedPropertiesWithoutUndo(); }
    private static void Move(string from, string to)
    {
        if (AssetDatabase.LoadMainAssetAtPath(from) == null) return;
        string guid = AssetDatabase.AssetPathToGUID(from), error = AssetDatabase.MoveAsset(from,to);
        if (!string.IsNullOrEmpty(error) || guid != AssetDatabase.AssetPathToGUID(to)) throw new InvalidOperationException(error + " GUID: " + to);
    }
}
