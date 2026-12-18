using System.Collections;
using Actors;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class ActorCapabilityPlayModeTests
{
    [UnityTest]
    public IEnumerator PhoneScannable_ForwardsScanToExplicitReceiver()
    {
        var root = new GameObject("PhoneScanTestRoot");
        var phoneObject = new GameObject("Phone");
        phoneObject.transform.SetParent(root.transform);

        try
        {
            PhoneReceiverProbe receiver = root.AddComponent<PhoneReceiverProbe>();
            ActorPhoneScannable phone = phoneObject.AddComponent<ActorPhoneScannable>();
            phone.Bind(receiver);

            phone.OnScanned();
            yield return null;

            Assert.IsTrue(receiver.HasPhoneBeenScanned);
            Assert.AreEqual(1, receiver.ScanCount);
        }
        finally
        {
            Object.Destroy(root);
        }
    }

    [UnityTest]
    public IEnumerator ActorLifetime_DespawnsActorObject()
    {
        var actor = new GameObject("ActorLifetimeTest");
        ActorLifetime lifetime = actor.AddComponent<ActorLifetime>();

        lifetime.Despawn();
        yield return null;

        Assert.IsTrue(actor == null);
    }

    private sealed class PhoneReceiverProbe : MonoBehaviour, IPhoneScanReceiver
    {
        public bool HasPhoneBeenScanned { get; private set; }
        public bool CanScanPhone => !HasPhoneBeenScanned;
        public int ScanCount { get; private set; }

        public void OnPhoneScanned()
        {
            HasPhoneBeenScanned = true;
            ScanCount++;
        }
    }
}
