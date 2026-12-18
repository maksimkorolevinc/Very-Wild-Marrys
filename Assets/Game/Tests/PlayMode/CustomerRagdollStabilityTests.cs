#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Actors;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class CustomerRagdollStabilityTests
{
    private Scene physicsScene;

    [UnityTest]
    public IEnumerator FallingAgainstStepsKeepsLimbLengths()
    {
        foreach (string name in new[] { "Customer", "RiggedCustomer" })
        {
            physicsScene = SceneManager.CreateScene("Customer ragdoll steps",
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var physics = physicsScene.GetPhysicsScene();
            Box("Floor", new Vector3(0, -.25f, 0), new Vector3(12, .5f, 12));
            Box("First step", new Vector3(0, .13f, .66f), new Vector3(6, .26f, .56f));
            Box("Second step", new Vector3(0, .26f, 1.22f), new Vector3(6, .52f, .56f));
            Box("Landing", new Vector3(0, .39f, 3.8f), new Vector3(6, .78f, 4.62f));

            var inactive = new GameObject("Inactive test spawn");
            SceneManager.MoveGameObjectToScene(inactive, physicsScene);
            inactive.SetActive(false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/Actors/Content/Customer/" + name + ".prefab");
            var actor = Object.Instantiate(prefab, inactive.transform);
            actor.SetActive(false);
            actor.transform.SetParent(null, false);
            actor.transform.rotation = Quaternion.Euler(0, 144, 0);
            actor.GetComponent<OrderCustomerBrain>().enabled = false;
            actor.GetComponent<NavMeshAgent>().enabled = false;
            actor.GetComponent<ActorAppearanceRandomizer>().enabled = false;
            foreach (var look in actor.GetComponentsInChildren<LookAt>(true))
                look.gameObject.SetActive(false);
            actor.SetActive(true);

            var animator = actor.GetComponentInChildren<Animator>();
            var clip = animator.runtimeAnimatorController.animationClips
                .First(c => c.name == "HidePhone" || c.name.EndsWith("|HidePhone"));
            for (int frame = 0; frame < 8; frame++)
            {
                clip.SampleAnimation(animator.gameObject, clip.length * .32f + frame * .012f);
                Physics.SyncTransforms();
                physics.Simulate(.02f);
            }

            var rig = animator.GetComponentsInChildren<Transform>();
            var pelvis = rig.First(t => t.name == "rooot" || t.name == "Hips");
            var start = pelvis.position;
            var bones = rig.Where(t => !t.name.EndsWith("_end") &&
                (t.name.StartsWith("arml_2") || t.name.StartsWith("arm_3_") || t.name.StartsWith("leg_2_") ||
                t.name.StartsWith("LowerArm.") || t.name.StartsWith("Hand.") || t.name.StartsWith("LowerLeg."))).ToArray();
            Assert.AreEqual(6, bones.Length);
            var lengths = bones.Select(Length).ToArray();
            var ragdoll = actor.GetComponent<ActorRagdoll>();
            ragdoll.Activate(new Vector3(1.3f, 0, .45f), new Vector3(.297f, 0, 1f).normalized * 7.5f);
            Assert.IsTrue(ragdoll.IsActive);

            for (int frame = 0; frame < 80; frame++)
            {
                physics.Simulate(.02f);
                yield return null;
                for (int i = 0; i < bones.Length; i++)
                    Assert.AreEqual(lengths[i], Length(bones[i]), .015f,
                        name + " stretched " + bones[i].name + " at physics step " + (frame + 1));
            }
            Assert.Greater(Vector3.Distance(start, pelvis.position), .3f, name + " did not move after impact");
            yield return SceneManager.UnloadSceneAsync(physicsScene);
        }
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (physicsScene.IsValid() && physicsScene.isLoaded)
            yield return SceneManager.UnloadSceneAsync(physicsScene);
    }

    private void Box(string name, Vector3 position, Vector3 size)
    {
        var obj = new GameObject(name);
        SceneManager.MoveGameObjectToScene(obj, physicsScene);
        obj.transform.position = position;
        obj.AddComponent<BoxCollider>().size = size;
    }

    private static float Length(Transform bone) => Vector3.Distance(bone.position, bone.parent.position);
}
#endif
