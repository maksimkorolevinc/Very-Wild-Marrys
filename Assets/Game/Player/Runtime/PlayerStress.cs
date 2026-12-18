using Core;
using GameFlow;
using UnityEngine;

public sealed class PlayerStress : MonoBehaviour, IGameSessionFeature, ISessionResettable, IStressController
{
    [SerializeField] private float maxStress = 100f;
    [SerializeField] private float passiveStressPerSecond = 1f;
    private StressModel model;
    private StressModel Model => model ??= new StressModel(maxStress);
    public float CurrentStress => Model.Current;
    public float MaxStress => Model.MaxStress;
    public bool IsStressActive { get; private set; }
    public bool DebugFrozen => Model.Frozen;
    private void Update() { if (IsStressActive) Model.Tick(Time.deltaTime, passiveStressPerSecond); }
    public void ResetStress() => Model.Set(0f, true);
    public void ResetSessionState() => Model.Reset();
    public void StartSession() => IsStressActive = true;
    public void PauseSession() => IsStressActive = false;
    public void ResumeSession() => IsStressActive = true;
    public void StopSession() => IsStressActive = false;
    public void SwitchStress(bool isTutorial) => IsStressActive = !isTutorial;
    public void PauseStress() => IsStressActive = false;
    public void ResumeStress() => IsStressActive = true;
    public void SetStress(float value) => Model.Set(value);
    public void AddStress(float delta) => Model.Add(delta);
    public void SetRecoveryRate(object owner, float rate) => Model.SetRecoveryRate(owner, rate);
    public void RemoveRecoveryRate(object owner) => Model.RemoveRecoveryRate(owner);
    public void DebugSetStress(float value) => Model.Set(value, true);
    public void SetDebugFrozen(bool frozen) => Model.SetFrozen(frozen);
}
