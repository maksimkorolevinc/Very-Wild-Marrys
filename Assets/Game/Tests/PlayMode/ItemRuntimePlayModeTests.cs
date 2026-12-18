#if UNITY_EDITOR
using System.Collections;
using Actors;
using Debugging;
using GameFlow;
using Infrastructure.Unity.Input;
using Infrastructure.Unity.Player;
using Interaction;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
public sealed class ItemRuntimePlayModeTests
{
    private GameLifetimeScope scope;
    private GameSessionController session;
    private PlayerItemController items;
    private ResourceInventory resources;
    private ResourceDefinition cigarettes;
    private ItemDefinition cigarette, beer, scanner, jumpBoost;
    private RuntimeDebugActions debug;
    [UnitySetUp] public IEnumerator Prepare()
    {
        Time.timeScale = 1f;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Game/Scenes/Game/Store.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        scope = Object.FindAnyObjectByType<GameLifetimeScope>(); Assert.NotNull(scope); Assert.NotNull(scope.Container);
        session = scope.Container.Resolve<GameSessionController>(); resources = scope.Container.Resolve<ResourceInventory>();
        items = Object.FindAnyObjectByType<PlayerItemController>(); debug = scope.Container.Resolve<RuntimeDebugActions>();
        session.StartGame(); debug.SetEncounterAutomatic(false); debug.SetEventAutomatic(false); debug.SetTruckAutomatic(false); debug.FreezeReputation(true);
        cigarettes = AssetDatabase.LoadAssetAtPath<ResourceDefinition>("Assets/Game/Items/Content/Resources/Cigarettes.asset");
        cigarette = Item("Cigarette"); beer = Item("Beer"); scanner = Item("Scanner");
        jumpBoost = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Tests/Fixtures/JumpBoost.asset");
        resources.Add(cigarettes, 0, true);
    }
    private ItemDefinition Item(string name) => AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Items/Content/" + name + "/" + name + ".asset");
    [UnityTearDown] public IEnumerator Cleanup() { session?.ReturnToMainMenu(); Time.timeScale = 1f; yield return null; }
    [UnityTest] public IEnumerator IndependentEffectsSurviveHandReplacement()
    {
        Assert.IsTrue(items.TryAcquire(cigarette)); Assert.IsTrue(items.TryAcquire(jumpBoost)); Assert.IsTrue(items.TryAcquire(scanner));
        Assert.AreEqual(3, items.ActiveItemCount);
        Assert.IsTrue(items.TryAcquire(beer)); Assert.AreEqual(3, items.ActiveItemCount);
        items.UnequipCurrent(); Assert.AreEqual(2, items.ActiveItemCount); Assert.IsFalse(items.HasEquippedItem);
        yield return null;
    }
    [UnityTest] public IEnumerator PauseKeepsTimersAndDoesNotSpendAgain()
    {
        Assert.IsTrue(items.TryAcquire(cigarette)); Assert.IsTrue(items.TryAcquire(beer)); Assert.IsTrue(items.TryAcquire(jumpBoost));
        var timed = Object.FindObjectsByType<TimedItemStrategy>(); Assert.AreEqual(3, timed.Length);
        var remaining = new float[timed.Length]; for (int i = 0; i < timed.Length; i++) remaining[i] = timed[i].Remaining;
        int stock = resources.Count(cigarettes); session.PauseGame();
        // Physical Editor input must not resume an automated timed check.
        var router = Object.FindAnyObjectByType<PlayerInputRouter>(); router.UI.Cancel.Disable();
        var timer = scope.Container.Resolve<GameTimerService>(); float pausedAt = timer.CurrentTime;
        yield return new WaitForSecondsRealtime(9f);
        Assert.AreEqual(GameSessionState.Paused, session.State); Assert.AreEqual(pausedAt, timer.CurrentTime);
        for (int i = 0; i < timed.Length; i++) Assert.AreEqual(remaining[i], timed[i].Remaining, 0.001f);
        Assert.AreEqual(3, items.ActiveItemCount); session.ResumeGame(); router.UI.Cancel.Enable(); yield return new WaitForSeconds(0.1f);
        Assert.Greater(timer.CurrentTime, pausedAt);
        Assert.AreEqual(stock, resources.Count(cigarettes)); Assert.Less(timed[0].Remaining, remaining[0]);
    }
    [UnityTest] public IEnumerator RejectedItemDoesNotDropHandsOrSpend()
    {
        Assert.IsTrue(items.TryAcquire(scanner)); resources.ResetSessionState();
        Assert.IsFalse(items.TryAcquire(cigarette)); Assert.AreEqual(1, items.ActiveItemCount); Assert.IsTrue(items.HasEquippedItem); Assert.AreEqual(0, resources.Count(cigarettes));
        yield return null;
    }
    [UnityTest] public IEnumerator CancellationDoesNotRefundResource()
    {
        Assert.IsTrue(items.TryAcquire(cigarette)); int stock = resources.Count(cigarettes);
        items.ResetSessionState(); Assert.AreEqual(stock, resources.Count(cigarettes)); Assert.AreEqual(0, items.ActiveItemCount);
        yield return null;
    }
    [UnityTest] public IEnumerator ScannerDropAndPickupUseTheSameWorldInstance()
    {
        var pickups = Object.FindObjectsByType<EquipmentPickup>();
        var pickup = System.Array.Find(pickups, candidate => candidate.Definition == scanner); Assert.NotNull(pickup);
        int before = pickups.Length;
        Assert.IsTrue(items.TryEquip(pickup)); Assert.IsFalse(pickup.CanEquip); items.UnequipCurrent();
        Assert.IsTrue(pickup.CanEquip); Assert.AreEqual(before, Object.FindObjectsByType<EquipmentPickup>(FindObjectsInactive.Include).Length);
        Assert.IsTrue(items.TryEquip(pickup)); yield return null;
    }
    [UnityTest] public IEnumerator PhoneBlocksHandsWhileIndependentEffectContinues()
    {
        Assert.IsTrue(items.TryAcquire(cigarette));
        var timed = Object.FindAnyObjectByType<StressRecoveryStrategy>(); float remaining = timed.Remaining;
        var phone = Object.FindAnyObjectByType<PhoneController>(); var router = Object.FindAnyObjectByType<PlayerInputRouter>();
        var hud = Object.FindAnyObjectByType<UIManager>().transform.Find("In game/General Gameplay/Aiming HUD")
            .GetComponent<CanvasGroup>();
        phone.Toggle();
        Assert.IsTrue(phone.IsUsingPhone); Assert.IsTrue(router.HandsBlocked);
        Assert.AreEqual(0f, hud.alpha);
        yield return new WaitForSeconds(0.1f); Assert.Less(timed.Remaining, remaining); Assert.AreEqual(1, items.ActiveItemCount);
        phone.CancelPhone(); Assert.IsFalse(router.HandsBlocked);
        Assert.AreEqual(1f, hud.alpha);
    }
    [UnityTest] public IEnumerator BeerSupplyDecrementsOnlyAfterAcceptedStart()
    {
        var supply = Object.FindAnyObjectByType<ItemSupply>(); int initial = supply.Quantity;
        session.PauseGame(); Assert.IsFalse(supply.TryInteract()); Assert.AreEqual(initial, supply.Quantity);
        session.ResumeGame(); Assert.IsTrue(supply.TryInteract()); Assert.AreEqual(initial - 1, supply.Quantity);
        Assert.IsTrue(items.HasEquippedItem); yield return null;
    }
    [UnityTest] public IEnumerator MeleeHitsMultiColliderReceiverOnce()
    {
        var target = new GameObject("Hit Target"); target.transform.position = new Vector3(500f, 0f, 500f); var receiver = target.AddComponent<TestHitReceiver>();
        target.AddComponent<BoxCollider>(); var child = new GameObject("Second Collider"); child.transform.SetParent(target.transform, false); child.AddComponent<SphereCollider>();
        var weapon = new GameObject("Test Melee"); weapon.transform.position = target.transform.position; var melee = weapon.AddComponent<MeleeUseStrategy>();
        Physics.SyncTransforms(); melee.UsePressed(); Assert.AreEqual(1, receiver.Hits);
        Object.Destroy(target); Object.Destroy(weapon); yield return null;
    }
    [UnityTest] public IEnumerator OldAudioHandleCannotStopReusedEmitter()
    {
        var service = scope.Container.Resolve<AudioService>(); var clip = AudioClip.Create("Test Sound", 44100, 1, 22050, false);
        var data = new SoundData { clip = clip, loop = true };
        var first = service.CreateSound().WithSoundData(data).With2D().Play(); Assert.IsTrue(first.IsPlaying); first.Stop();
        var second = service.CreateSound().WithSoundData(data).With2D().Play(); first.Stop(); first.SetPaused(true);
        Assert.IsTrue(second.IsPlaying); second.SetPaused(true); yield return new WaitForSecondsRealtime(0.1f); Assert.IsTrue(second.IsPlaying);
        second.SetPaused(false); second.Stop(); Object.Destroy(clip);
    }
    [UnityTest] public IEnumerator AllActorPrefabsCanSpawnWithTheirCapabilities()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:ActorDefinition", new[] { "Assets/Game/Actors/Content" }))
        {
            var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            var root = debug.SpawnActorNearPlayer(definition, true); Assert.NotNull(root, definition.name);
            Assert.NotNull(root.GetComponent<ActorDeparture>()); Assert.NotNull(root.GetComponent<ActorAnimationView>());
            yield return null;
        }
        yield return new WaitForSeconds(0.2f);
        debug.DestroyAllActors();
    }
    [UnityTest] public IEnumerator ActorPoseBindingsMatchTheirRealControllers()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:ActorDefinition", new[] { "Assets/Game/Actors/Content" }))
        {
            var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            var actor = debug.SpawnActorNearPlayer(definition, true);
            var view = actor.GetComponent<ActorAnimationView>();
            var serialized = new SerializedObject(view);
            var animator = serialized.FindProperty("animator").objectReferenceValue as Animator;
            var bindings = serialized.FindProperty("bindings");
            for (int i = 0; i < bindings.arraySize; i++)
            {
                var animation = bindings.GetArrayElementAtIndex(i).FindPropertyRelative("animation").objectReferenceValue as ActorAnimationDefinition;
                Assert.IsTrue(animator.HasState(0, Animator.StringToHash(animation.StateName)), definition.name + ": " + animation.StateName);
            }
            foreach (ActorPose pose in System.Enum.GetValues(typeof(ActorPose)))
            {
                view.Play(pose);
                yield return null;
            }
        }
        // Exercise the presentation path as well as checking authored references.
        debug.DestroyAllActors();
    }
    [UnityTest] public IEnumerator DoorInteractionBlocksTransitionButExplicitIntentCanReverseIt()
    {
        var door = Object.FindAnyObjectByType<Door>(); Assert.NotNull(door);
        var view = door.GetComponent<DoorView>(); Assert.NotNull(view);
        Assert.NotNull(door.GetComponent<DoorMotion>());
        bool initial = door.IsOpen;
        Assert.IsTrue(door.TryInteract()); Assert.IsTrue(view.IsMoving); Assert.IsFalse(door.TryInteract());
        Assert.IsTrue(door.SetOpen(initial));
        yield return new WaitForSeconds(0.6f);
        Assert.AreEqual(initial, door.IsOpen); Assert.IsFalse(view.IsMoving);
        Assert.IsTrue(door.CanInteract);
    }
}
public sealed class TestHitReceiver : MonoBehaviour, IHitReceiver
{
    public int Hits { get; private set; }
    public void ReceiveHit(Hit hit) => Hits++;
}
#endif
