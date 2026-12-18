#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DG.Tweening;
using Infrastructure.Unity.Input;
using Infrastructure.Unity.Interaction;
using Infrastructure.Unity.Player;
using NUnit.Framework;
using Rendering.HoverOutline;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class MovementInteractionPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator CrouchLowersTheEyeAndKeepsItStable()
    {
        var motor = FindInStore<PlayerMotor>();
        var feel = FindInStore<FPCameraFeel>();
        var capsule = motor.GetComponent<CapsuleCollider>();
        feel.allEffectsEnabled = false;
        yield return new WaitForSeconds(0.4f);
        float standingEye = feel.transform.localPosition.y;
        float standingHeight = capsule.height;
        yield return GameplayVerificationImage.Capture("Standing");
        var keyboard = InputSystem.AddDevice<Keyboard>();
        UseInputDevice(keyboard);
        try
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl)); InputSystem.Update();
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(motor.IsCrouching);
            Assert.Less(capsule.height, standingHeight);
            Assert.Less(feel.transform.localPosition.y, standingEye - 0.7f, "Ctrl must lower the eye, including when camera effects are disabled.");
            yield return GameplayVerificationImage.Capture("Crouching");
            float min = float.MaxValue, max = float.MinValue;
            for (int frame = 0; frame < 20; frame++)
            {
                yield return null;
                float height = feel.transform.position.y - motor.transform.position.y;
                min = Mathf.Min(min, height); max = Mathf.Max(max, height);
            }
            Assert.Less(max - min, 0.025f, "A held crouch must not alternate between standing and crouching camera poses.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(motor.IsCrouching);
            Assert.AreEqual(standingEye, feel.transform.localPosition.y, 0.025f);
        }
        finally { InputSystem.RemoveDevice(keyboard); }
    }

    [UnityTest]
    public IEnumerator EquipmentAimedReleaseKeepsTheVisibleModelsDepth()
    {
        var items = FindInStore<PlayerItemController>();
        var feel = FindInStore<FPCameraFeel>();
        var aimCamera = AimThrowFromOpenSpace(Quaternion.Euler(-15f, 110f, 0f));
        aimCamera.transform.rotation *= Quaternion.Euler(3f, 8f, 0f);
        yield return null;
        var scanner = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Items/Content/Scanner/Scanner.asset");
        var pickup = Object.FindObjectsByType<EquipmentPickup>().First(p => p.Definition == scanner);
        Assert.IsTrue(items.TryEquip(pickup));
        var mount = Reference<Transform>(items, "equipmentMount");
        Vector3 origin = HeldScannerModel().position;
        Assert.Greater(Vector3.Distance(origin, mount.position), .2f, "The visible model must be offset from the camera mount.");
        Vector3 direction = feel.transform.forward;
        items.UnequipCurrent();
        Assert.Less(Vector3.Distance(origin, pickup.transform.position), .03f, "The drop starts at the visible scanner.");
        var body = pickup.GetComponent<Rigidbody>();
        Vector3 planar = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).normalized;
        Assert.Greater(Vector3.Dot(planar, Vector3.ProjectOnPlane(direction, Vector3.up).normalized), 0.99f);

        Assert.IsTrue(items.TryEquip(pickup));
        items.GrabPressed();
        items.TickThrowCharge(.05f);
        origin = HeldScannerModel().position;
        items.ReleaseThrow();
        Assert.IsFalse(items.HasEquippedItem);
        Assert.AreEqual(Vector3.zero, body.linearVelocity, "An uncharged release must not lift equipped items.");
        AssertCenteredRelease(aimCamera, origin, body.position);

        Assert.IsTrue(items.TryEquip(pickup));
        items.GrabPressed();
        items.TickThrowCharge(.45f);
        Assert.AreEqual(1f, items.ThrowCharge);
        var model = HeldScannerModel();
        Vector3 previousPosition = model.position;
        Vector3 movement = aimCamera.transform.forward * .2f + Vector3.right * 2f;
        MoveThrowRig(aimCamera, movement);
        origin = model.position;
        Assert.Greater(Vector3.Distance(previousPosition, origin), 1f);
        items.ReleaseThrow();
        AssertCenteredRelease(aimCamera, origin, body.position);
        Assert.Less(Vector3.Distance(aimCamera.transform.forward * 14f, body.linearVelocity), .01f);

        Transform HeldScannerModel() => Reference<GameObject>(mount.GetComponentInChildren<ScannerItemView>(), "scannerModel").transform;
    }

    [UnityTest]
    public IEnumerator PhysicalThrowUsesTheAimedDepthAndRestoresCollisionPairs()
    {
        var aimCamera = AimThrowFromOpenSpace(Quaternion.Euler(-20f, -75f, 0f));
        yield return new WaitForSeconds(0.1f);
        var box = new GameObject("Held throw regression");
        var collider = box.AddComponent<BoxCollider>(); collider.size = Vector3.one * 0.15f;
        var body = box.AddComponent<Rigidbody>(); body.useGravity = false;
        var holder = FindInStore<HeldItemMotor>();
        var items = FindInStore<PlayerItemController>();
        var player = FindInStore<PlayerMotor>().GetComponent<Collider>();
        try
        {
            Assert.IsTrue(holder.TryPickUp(box));
            yield return new WaitForSeconds(.3f);
            items.GrabPressed();
            items.TickThrowCharge(.45f);
            Vector3 previousPosition = box.transform.position;
            MoveThrowRig(aimCamera, Vector3.right * 2f);
            Vector3 origin = box.transform.position, direction = aimCamera.transform.forward;
            Assert.Greater(Vector3.Distance(previousPosition, origin), 1f);
            items.ReleaseThrow();
            Assert.IsFalse(holder.IsHoldingObject);
            AssertCenteredRelease(aimCamera, origin, body.position);
            Assert.Greater(Vector3.Dot(body.linearVelocity.normalized, direction), 0.99f);
            Assert.IsTrue(Physics.GetIgnoreCollision(collider, player), "The outgoing item needs temporary protection from its thrower.");
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(Physics.GetIgnoreCollision(collider, player), "Protection ends when the item clears the player.");
        }
        finally { holder.Release(false); Object.Destroy(box); }
    }

    [UnityTest]
    public IEnumerator AimedThrowFitsTheHeldColliderBeforeAnObstacle()
    {
        var aimCamera = AimThrowFromOpenSpace(Quaternion.identity);
        Ray aim = aimCamera.ViewportPointToRay(new Vector3(.5f, .5f));
        var items = FindInStore<PlayerItemController>();
        var holder = FindInStore<HeldItemMotor>();
        var box = new GameObject("Held box near an obstacle");
        var shape = box.AddComponent<BoxCollider>();
        shape.size = Vector3.one * .3f;
        var body = box.AddComponent<Rigidbody>();
        body.useGravity = false;
        var wall = new GameObject("Wall beside the crosshair").AddComponent<BoxCollider>();
        wall.size = new Vector3(.12f, .7f, .08f);
        try
        {
            Assert.IsTrue(holder.TryPickUp(box));
            yield return new WaitForSeconds(.3f);
            var held = aimCamera.WorldToViewportPoint(box.transform.position);
            Vector3 intended = aimCamera.ViewportToWorldPoint(new Vector3(.5f, .5f, held.z));
            wall.transform.position = intended + aimCamera.transform.right * .14f;
            Physics.SyncTransforms();
            Assert.IsFalse(wall.Raycast(aim, out _, held.z + .2f), "The size of the box matters even when the reticle ray misses the wall.");

            items.GrabPressed();
            items.TickThrowCharge(.45f);
            items.ReleaseThrow();
            var released = aimCamera.WorldToViewportPoint(body.position);
            Assert.AreEqual(.5f, released.x, .001f);
            Assert.AreEqual(.5f, released.y, .001f);
            Assert.That(released.z, Is.InRange(.05f, held.z - .05f));
            Assert.IsFalse(Physics.ComputePenetration(shape, body.position, body.rotation,
                wall, wall.transform.position, wall.transform.rotation, out _, out _));
        }
        finally
        {
            holder.Release(false);
            Object.Destroy(box);
            Object.Destroy(wall.gameObject);
        }
    }


    [UnityTest]
    public IEnumerator EChargesThrowMouseDoesNotAndBlockedInputCancelsIt()
    {
        var items = FindInStore<PlayerItemController>();
        var router = FindInStore<PlayerInputRouter>();
        var holder = FindInStore<HeldItemMotor>();
        var feel = FindInStore<FPCameraFeel>();
        var aim = FindInStore<CrosshairUI>();
        var meter = Reference<RectTransform>(aim, "throwMeter");
        var strength = Reference<Image>(aim, "strength");
        Assert.AreEqual(Image.FillMethod.Vertical, strength.fillMethod);
        Assert.AreEqual((int)Image.OriginVertical.Bottom, strength.fillOrigin);
        Assert.IsNull(meter.GetComponentInChildren<TMP_Text>(true));
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        router.Input.asset.devices = new InputDevice[] { keyboard, mouse };
        var aimCamera = FindInStore<PlayerLookDetector>().GetComponent<Camera>();
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = "Charge test box";
        box.transform.position = feel.transform.position + feel.transform.forward * 2f;
        box.transform.localScale = Vector3.one * .15f;
        var body = box.AddComponent<Rigidbody>();
        body.useGravity = false;
        object blocker = new object();
        try
        {
            Assert.IsTrue(holder.TryPickUp(box));
            yield return null;
            Assert.IsFalse(meter.gameObject.activeSelf, "Holding an object alone must not show the charge bar.");
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            InputSystem.Update();
            yield return null;
            Assert.IsTrue(holder.IsHoldingObject, "Primary attack must leave the physical object held.");
            Assert.IsFalse(meter.gameObject.activeSelf);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.Update();

            SetE(true);
            Assert.IsTrue(items.IsChargingThrow);
            yield return new WaitForSeconds(.25f);
            Assert.IsTrue(meter.gameObject.activeInHierarchy);
            Assert.Greater(items.ThrowCharge, .4f);
            Assert.That(strength.fillAmount, Is.GreaterThan(0f).And.LessThanOrEqualTo(items.ThrowCharge));
            router.SetGameplayBlocked(blocker, true);
            SetE(false);
            yield return null;
            Assert.IsFalse(items.IsChargingThrow);
            Assert.IsTrue(holder.IsHoldingObject);
            Assert.IsFalse(meter.gameObject.activeSelf);
            router.SetGameplayBlocked(blocker, false);

            SetE(true);
            items.TickThrowCharge(.05f);
            Assert.AreEqual(0f, items.ThrowCharge);
            Vector3 origin = box.transform.position;
            SetE(false);
            Assert.IsFalse(holder.IsHoldingObject);
            Assert.AreEqual(Vector3.zero, body.linearVelocity);
            AssertCenteredRelease(aimCamera, origin, body.position);
            yield return GameplayVerificationImage.Capture("Throw-At-Crosshair");

            Assert.IsTrue(holder.TryPickUp(box));
            SetE(true);
            yield return new WaitForSeconds(.52f);
            Assert.IsTrue(holder.IsHoldingObject, "An object leaves on the release of E.");
            Assert.AreEqual(1f, items.ThrowCharge);
            Assert.AreEqual(1f, strength.fillAmount);
            origin = box.transform.position;
            SetE(false);
            Assert.IsFalse(holder.IsHoldingObject);
            Assert.AreEqual(14f, body.linearVelocity.magnitude, .01f);
            AssertCenteredRelease(aimCamera, origin, body.position);
            yield return null;
            Assert.IsFalse(meter.gameObject.activeSelf, "Releasing E must hide the charge bar.");
        }
        finally
        {
            router.SetGameplayBlocked(blocker, false);
            holder.Release(false);
            Object.Destroy(box);
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
        }

        void SetE(bool pressed)
        {
            InputSystem.QueueStateEvent(keyboard, pressed ? new KeyboardState(Key.E) : new KeyboardState());
            InputSystem.Update();
        }
    }

    [UnityTest]
    public IEnumerator FTargetStillHighlightsWhileHoldingAPhysicalObject()
    {
        var detector = AimCameraFrom(new Vector3(600f, 4f, 600f));
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.name = "F hover target"; target.transform.position = detector.transform.position + Vector3.forward * 2f;
        var motion = target.AddComponent<RotationDoorMotion>();
        var view = target.AddComponent<DoorView>(); Assign(view, "motion", motion);
        var door = target.AddComponent<Door>(); Assign(door, "view", view);
        var held = new GameObject("Carried object"); held.AddComponent<BoxCollider>(); held.AddComponent<Rigidbody>();
        var holder = FindInStore<HeldItemMotor>();
        var items = FindInStore<PlayerItemController>();
        Assert.IsTrue(holder.TryPickUp(held));
        try
        {
            Physics.SyncTransforms(); yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(detector.IsLookingAtInteractable);
            Assert.IsTrue(HoverOutlineRegistry.HasTarget, "Holding an object must not hide the F interaction outline.");
            var aim = FindInStore<CrosshairUI>();
            var prompt = Reference<CanvasGroup>(aim, "interactionHint");
            var row = (RectTransform)prompt.transform;
            var icon = row.Find("Action Icon").GetComponent<Image>();
            var meter = Reference<RectTransform>(aim, "throwMeter");
            var reticle = Reference<RectTransform>(aim, "reticle");
            Assert.Greater(prompt.alpha, .9f);
            Assert.AreEqual("OpenDoor", icon.sprite.name);
            Assert.IsTrue(door.SetOpen(true, true));
            yield return null;
            Assert.AreEqual("CloseDoor", icon.sprite.name);
            Assert.AreEqual(Vector3.one, aim.transform.localScale);
            Assert.AreEqual(Quaternion.identity, row.localRotation);
            Assert.AreEqual(0f, row.anchoredPosition.x);
            items.GrabPressed();
            yield return null;
            Assert.IsTrue(meter.gameObject.activeInHierarchy);
            Assert.Greater(meter.anchoredPosition.x - meter.rect.width * .5f, reticle.rect.width * reticle.localScale.x * .5f);
            Assert.Greater(meter.anchoredPosition.y - meter.rect.height * .5f,
                row.anchoredPosition.y + row.rect.height * .5f, "The charge bar sits beside the reticle and above the action.");
        }
        finally { items.CancelThrowCharge(); holder.Release(false); Object.Destroy(target); Object.Destroy(held); }
    }

    [UnityTest]
    public IEnumerator LookRaySkipsDenseTriggersAndStillStopsAtASolidCollider()
    {
        Vector3 origin = new(600f, 4f, 600f);
        var detector = AimCameraFrom(origin);
        var setup = new GameObject("Dense look ray regression");
        BoxCollider AddCollider(float distance, bool isTrigger)
        {
            var volume = new GameObject(isTrigger ? "Helper trigger" : "Solid collider");
            volume.transform.SetParent(setup.transform);
            volume.transform.position = origin + Vector3.forward * distance;
            var collider = volume.AddComponent<BoxCollider>();
            collider.size = new Vector3(1f, 1f, 0.04f);
            collider.isTrigger = isTrigger;
            return collider;
        }

        try
        {
            for (int i = 0; i < 24; i++) AddCollider(0.3f + 0.1f * i, true);
            var target = AddCollider(3.2f, false);
            var occluder = AddCollider(1f, false);
            occluder.enabled = false;
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.AreEqual(target, detector.CurrentHit?.collider);

            occluder.enabled = true;
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.AreEqual(occluder, detector.CurrentHit?.collider);

            target.enabled = false;
            occluder.enabled = false;
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.IsFalse(detector.CurrentHit.HasValue);
        }
        finally { Object.Destroy(setup); }
    }

    private T FindInStore<T>() where T : Component =>
        Object.FindObjectsByType<T>().Single(component => component.gameObject.scene == scope.gameObject.scene);

    private Camera AimThrowFromOpenSpace(Quaternion rotation)
    {
        var motor = FindInStore<PlayerMotor>();
        motor.enabled = false;
        var body = motor.GetComponent<Rigidbody>();
        body.useGravity = false;
        body.linearVelocity = Vector3.zero;
        motor.transform.position = new Vector3(600f, 5f, 600f);
        var view = FindInStore<FPCameraFeel>().transform;
        view.SetPositionAndRotation(motor.transform.position + Vector3.up * 1.7f, rotation);
        var detector = AimCameraFrom(view.position);
        detector.transform.rotation = rotation;
        return detector.GetComponent<Camera>();
    }

    private void MoveThrowRig(Camera camera, Vector3 delta)
    {
        var view = FindInStore<FPCameraFeel>().transform;
        Vector3 viewPosition = view.position + delta;
        Vector3 cameraPosition = camera.transform.position + delta;
        FindInStore<PlayerMotor>().transform.position += delta;
        view.position = viewPosition;
        camera.transform.position = cameraPosition;
    }

    private static void AssertCenteredRelease(Camera camera, Vector3 heldPosition, Vector3 releasePosition)
    {
        var held = camera.WorldToViewportPoint(heldPosition);
        var released = camera.WorldToViewportPoint(releasePosition);
        Assert.Greater(held.z, 0f);
        Assert.AreEqual(.5f, released.x, .001f, "The release starts at the crosshair's horizontal center.");
        Assert.AreEqual(.5f, released.y, .001f, "The release starts at the crosshair's vertical center.");
        Assert.AreEqual(held.z, released.z, .01f, "The throw keeps the live depth of the held object.");
    }

    private PlayerLookDetector AimCameraFrom(Vector3 origin)
    {
        var detector = FindInStore<PlayerLookDetector>();
        detector.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = false;
        FindInStore<PlayerLookController>().enabled = false;
        FindInStore<FPCameraFeel>().enabled = false;
        foreach (var move in Object.FindObjectsByType<MoveCamera>().Where(move => move.gameObject.scene == scope.gameObject.scene))
            move.enabled = false;

        detector.transform.SetPositionAndRotation(origin, Quaternion.identity);
        return detector;
    }

    private static void Assign(Object owner, string field, Object value)
    {
        var data = new SerializedObject(owner); data.FindProperty(field).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    [UnityTest]
    public IEnumerator DisablingTheCrosshairStopsItsAnimationAndReenableReadsTheTarget()
    {
        var detector = AimCameraFrom(new Vector3(600f, 4f, 600f));
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.position = detector.transform.position + Vector3.forward * 2f;
        var motion = target.AddComponent<RotationDoorMotion>();
        var doorView = target.AddComponent<DoorView>(); Assign(doorView, "motion", motion);
        Assign(target.AddComponent<Door>(), "view", doorView);
        var owner = new GameObject("Crosshair lifetime regression", typeof(RectTransform));
        var rect = owner.GetComponent<RectTransform>();
        Assign(owner.AddComponent<CrosshairUI>(), "lookDetector", detector);
        try
        {
            Physics.SyncTransforms(); yield return null; yield return null;
            Assert.IsTrue(DOTween.IsTweening(rect), "The hovered target must start a real crosshair animation.");
            owner.SetActive(false);
            Assert.IsFalse(DOTween.IsTweening(rect), "A disabled view must release its owned animation.");
            Assert.AreEqual(new Vector2(6f, 6f), rect.sizeDelta);
            owner.SetActive(true); yield return null;
            Assert.IsTrue(DOTween.IsTweening(rect), "Reenable must reconcile the currently hovered target.");
            Object.Destroy(owner); yield return null;
            Assert.IsFalse(DOTween.IsTweening(rect), "Destroy must leave no animation referencing the removed RectTransform.");
        }
        finally { if (owner != null) Object.Destroy(owner); Object.Destroy(target); }
    }

    [UnityTest]
    public IEnumerator FullScannerPickupHasAnFOutline()
    {
        var scanner = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Items/Content/Scanner/Scanner.asset");
        var pickup = Object.FindObjectsByType<EquipmentPickup>().First(p => p.Definition == scanner);
        var target = pickup.GetComponent<Collider>().bounds.center;
        var detector = AimCameraFrom(target + Vector3.back * 2f);
        Physics.SyncTransforms(); yield return new WaitForSeconds(0.3f);
        Assert.IsTrue(pickup.CanEquip);
        Assert.AreEqual(pickup, detector.CurrentHit?.collider.GetComponentInParent<EquipmentPickup>());
        Assert.IsTrue(HoverOutlineRegistry.HasTarget, "Full equipment uses F and needs an outline even though it cannot be carried with E.");
        var prompt = Reference<CanvasGroup>(FindInStore<CrosshairUI>(), "interactionHint");
        Assert.AreEqual("Equip", prompt.transform.Find("Action Icon").GetComponent<Image>().sprite.name);
    }
}
#endif
