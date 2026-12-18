#if UNITY_EDITOR
using System.Collections;
using System;
using Actors;
using DialogueSystem;
using GamePresentation;
using Infrastructure.Unity;
using Infrastructure.Unity.GameFlow;
using NUnit.Framework;
using Orders;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Unity.Cinemachine;
using VContainer;
using Object = UnityEngine.Object;

public sealed class CustomerPresentationPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator CompletingACustomerDialogueDoesNotFadeTheGame()
    {
        var presentation = Object.FindAnyObjectByType<GameSessionPresenter>();
        var visibility = Reference<VisibilityView>(presentation, "visibility");
        visibility.SetVisible(false, true);
        var curtain = Reference<CanvasGroup>(visibility, "canvasGroup");
        var customer = SpawnCustomer(851, 1);
        var participant = customer.GetComponent<DialogueParticipant>();
        var trigger = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DialogueTriggerDefinition>(
            "Assets/Game/Dialogue/Content/Customer/PickupRemarkTrigger.asset"));
        var authoring = new SerializedObject(trigger);
        authoring.FindProperty("chance").floatValue = 1f;
        authoring.ApplyModifiedPropertiesWithoutUndo();
        var participantAuthoring = new SerializedObject(participant);
        participantAuthoring.FindProperty("triggers").GetArrayElementAtIndex(0).objectReferenceValue = trigger;
        participantAuthoring.ApplyModifiedPropertiesWithoutUndo();
        try
        {
            var brain = customer.GetComponent<OrderCustomerBrain>();
            float deadline = Time.realtimeSinceStartup + 12f;
            while (!brain.CanScanPhone && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(brain.CanScanPhone);
            var dialogue = Object.FindAnyObjectByType<DialoguePresenter>();
            Assert.IsTrue(dialogue.IsBusy, "The real arrival cue must start the customer dialogue.");
            FinishDialogue(dialogue);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(0f, curtain.alpha, 0.001f,
                "Completing an ordinary customer dialogue must not run the intro's screen fade.");
            Assert.IsTrue(brain.CanScanPhone, "Dialogue completion must preserve the current customer visit.");
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(customer.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("PhoneKeep"),
                "Standing at the desk must keep the phone pose rather than override it with locomotion Idle.");
            yield return CaptureCustomer(customer, "After-Customer-Dialogue");
        }
        finally { Object.Destroy(trigger); }
    }

    [UnityTest]
    public IEnumerator CompletingTheIntroStartsTheGameOnce()
    {
        // The authored Store starts its normal fade on Awake. Let that unrelated
        // startup finish before deliberately beginning a new tutorial from the menu.
        yield return new WaitForSecondsRealtime(2.2f);
        session.ReturnToMainMenu();
        var presentation = Object.FindAnyObjectByType<GameSessionPresenter>();
        var authoring = new SerializedObject(presentation);
        authoring.FindProperty("isTutorial").boolValue = true;
        authoring.ApplyModifiedPropertiesWithoutUndo();
        presentation.StartLevel();
        var dialogue = Reference<DialoguePresenter>(presentation, "tutorialPresenter");
        Assert.IsTrue(dialogue.IsBusy);
        FinishDialogue(dialogue);
        yield return new WaitForSecondsRealtime(2.2f);
        Assert.AreEqual(GameFlow.GameSessionState.Playing, session.State);
        var curtain = Reference<CanvasGroup>(Reference<VisibilityView>(presentation, "visibility"), "canvasGroup");
        Assert.AreEqual(0f, curtain.alpha, 0.001f);
        presentation.OnIntroDialogueEnd();
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.AreEqual(0f, curtain.alpha, 0.001f, "The consumed intro completion must not restart the fade.");
    }

    [UnityTest]
    public IEnumerator DisablingTheIntroDoesNotStartTheGameThroughItsCancelCallback()
    {
        yield return new WaitForSecondsRealtime(2.2f);
        var presentation = Object.FindAnyObjectByType<GameSessionPresenter>();
        var curtain = Reference<CanvasGroup>(Reference<VisibilityView>(presentation, "visibility"), "canvasGroup");
        yield return Until(() => curtain.alpha <= 0.001f, 3f, "The authored initial screen fade did not finish.");
        session.ReturnToMainMenu();
        var authoring = new SerializedObject(presentation);
        authoring.FindProperty("isTutorial").boolValue = true;
        authoring.ApplyModifiedPropertiesWithoutUndo();
        presentation.StartLevel();
        var dialogue = Reference<DialoguePresenter>(presentation, "tutorialPresenter");
        Assert.IsTrue(dialogue.IsBusy);
        float beforeDisable = curtain.alpha;
        presentation.enabled = false;
        yield return new WaitForSecondsRealtime(2.2f);
        Assert.IsFalse(dialogue.IsBusy);
        Assert.AreEqual(GameFlow.GameSessionState.MainMenu, session.State);
        Assert.AreEqual(0f, curtain.alpha, 0.001f, "Curtain before disabling intro: " + beforeDisable);
        presentation.enabled = true;
    }

    [UnityTest]
    public IEnumerator AWaitingCustomerWalksWhenTheQueueAdvances()
    {
        var first = SpawnCustomer(852, 1);
        var firstBrain = first.GetComponent<OrderCustomerBrain>();
        var authoring = new SerializedObject(firstBrain);
        authoring.FindProperty("postServiceChance").floatValue = 0f;
        authoring.ApplyModifiedPropertiesWithoutUndo();
        yield return Until(() => firstBrain.CanScanPhone, 12f, "First customer did not reach the desk.");
        FinishDialogue(Object.FindAnyObjectByType<DialoguePresenter>());
        var second = SpawnCustomer(853, 4);
        var secondBrain = second.GetComponent<OrderCustomerBrain>();
        var secondAnimator = second.GetComponent<Animator>();
        yield return Until(() => scope.Container.Resolve<DeskService>().Count == 2 &&
            secondBrain.HasReachedQueueTarget && secondAnimator.GetCurrentAnimatorStateInfo(0).IsName("Idle"),
            15f, "The second customer did not stand idle in its occupied queue place.");
        yield return CaptureCustomer(second, "Queue-Waiting");
        Assert.IsTrue(first.GetComponentInChildren<ActorPhoneScannable>(true).TryScan());
        var result = scope.Container.Resolve<ServeOrderUseCase>().Execute(firstBrain.Session.SessionId, 852);
        Assert.IsTrue(result.HasCustomer);
        yield return Until(() => secondAnimator.GetCurrentAnimatorStateInfo(0).IsName("Walk"),
            6f, "The second customer did not start walking when its queue target advanced.");
        yield return Until(() => secondBrain.CanScanPhone, 12f, "The next customer did not reach the freed desk.");
        FinishDialogue(Object.FindAnyObjectByType<DialoguePresenter>());
        yield return new WaitForSeconds(1.1f);
        Assert.IsTrue(secondAnimator.GetCurrentAnimatorStateInfo(0).IsName("PhoneKeep"));
    }

    [UnityTest]
    public IEnumerator AQueuedCustomerWaitingForThePathIsIdle()
    {
        var customer = SpawnCustomer(850, 5);
        var motor = customer.GetComponent<NavigationMotor>();
        var agent = customer.GetComponent<NavMeshAgent>();
        var animator = customer.GetComponent<Animator>();
        float deadline = Time.realtimeSinceStartup + 5f;
        while (agent.velocity.sqrMagnitude < 0.01f && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.Greater(agent.velocity.sqrMagnitude, 0.01f, "The real customer must first be moving toward its queue target.");
        motor.Stop();
        yield return new WaitForSeconds(0.6f);
        Assert.IsFalse(motor.HasReachedDestination, "The destination is still ahead while waiting for a clear path.");
        Assert.Less(agent.velocity.sqrMagnitude, 0.001f);
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"),
            "A stopped queue customer is still playing Walk before reaching its destination.");
        yield return CaptureCustomer(customer, "Queue-Blocked");
        motor.Resume();
        yield return Until(() => agent.velocity.sqrMagnitude > 0.01f && animator.GetCurrentAnimatorStateInfo(0).IsName("Walk"),
            4f, "Walking did not resume after the path was released.");
        yield return CaptureCustomer(customer, "Queue-Moving");
    }

    private ActorRoot SpawnCustomer(int orderId, int queueIndex)
    {
        var orders = scope.Container.Resolve<OrderRepository>();
        orders.AddCreated(orderId); orders.Register(orderId);
        return scope.Container.Resolve<UnityEncounterSpawner>().DebugSpawnActorAt(
            AssetDatabase.LoadAssetAtPath<ActorDefinition>("Assets/Game/Actors/Content/DefaultCustomer.asset"),
            Object.FindAnyObjectByType<DeskQueueLayout>().GetPositionForQueueIndex(queueIndex), Quaternion.identity);
    }

    private static void FinishDialogue(DialoguePresenter dialogue)
    {
        for (int i = 0; dialogue.IsBusy && i < 64; i++) dialogue.Advance();
        Assert.IsFalse(dialogue.IsBusy);
    }

    private static IEnumerator Until(Func<bool> condition, float timeout, string failure)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(condition(), failure);
    }

    private static IEnumerator CaptureCustomer(ActorRoot customer, string name)
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VWM_VERIFICATION_DIRECTORY"))) yield break;
        var camera = Camera.main;
        var brain = camera.GetComponent<CinemachineBrain>();
        var renderData = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        bool brainEnabled = brain != null && brain.enabled;
        bool postProcessing = renderData != null && renderData.renderPostProcessing;
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        try
        {
            if (brain != null) brain.enabled = false;
            // Teleporting the inspection camera creates artificial motion blur.
            // Inspect the actual animated pose without that capture-only artifact.
            if (renderData != null) renderData.renderPostProcessing = false;
            var target = customer.transform.position + Vector3.up * 1.05f;
            var facing = Vector3.ProjectOnPlane(Object.FindAnyObjectByType<DeskQueueLayout>().PlayerTarget.position - target, Vector3.up).normalized;
            var eye = target + facing * 3f + Vector3.up * 0.35f;
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
            yield return GameplayVerificationImage.Capture(name);
        }
        finally
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            if (brain != null) brain.enabled = brainEnabled;
            if (renderData != null) renderData.renderPostProcessing = postProcessing;
        }
    }
}
#endif
