using System;

namespace Rush
{
    // Each ScriptableObject ticket owns a bus, so unrelated tickets never share listeners.
    public sealed class RushEventBus<TPayload>
    {
        private event Action<TPayload> m_Listeners;
        public void Register(Action<TPayload> listener) => m_Listeners += listener;
        public void Unregister(Action<TPayload> listener) => m_Listeners -= listener;
        public void Raise(TPayload payload) => m_Listeners?.Invoke(payload);
    }
}
