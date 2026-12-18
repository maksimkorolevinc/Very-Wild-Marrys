using GameFlow;
using Infrastructure.Unity.Input;

namespace Composition
{
    /// <summary>
    /// Connects macro session state to the input boundary without teaching the
    /// input component about GameSessionController.
    /// </summary>
    public sealed class PlayerInputSessionFeature : IOrderedGameSessionFeature
    {
        private readonly PlayerInputRouter _input;

        public int Order => -8000;

        public PlayerInputSessionFeature(PlayerInputRouter input)
        {
            _input = input;
        }

        public void StartSession() => _input.SetSessionGameplayEnabled(true);
        public void PauseSession() => _input.SetSessionGameplayEnabled(false);
        public void ResumeSession() => _input.SetSessionGameplayEnabled(true);
        public void StopSession() => _input.SetSessionGameplayEnabled(false);
    }
}
