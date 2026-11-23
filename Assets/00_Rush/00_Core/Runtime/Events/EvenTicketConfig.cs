using System;
using UnityEngine;

namespace Rush
{
    public abstract class EvenTicketConfig<TPayload> : ScriptableObject
    {
        private readonly RushEventBus<TPayload> m_Bus = new();
        public void Register(Action<TPayload> listener) => m_Bus.Register(listener);
        public void Unregister(Action<TPayload> listener) => m_Bus.Unregister(listener);
        protected void RaiseInternal(TPayload payload) => m_Bus.Raise(payload);
    }
}
