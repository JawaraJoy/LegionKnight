using System.Collections;
using System.Collections.Generic;
using MoreMountains.Feedbacks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public sealed class WaveTransitionNotice : MonoBehaviour
    {
        [System.Serializable]
        private sealed class PhaseField
        {
            [SerializeField] private GameObject m_Icon;
            [SerializeField] private Color m_TextColor;
            [SerializeField] private AudioClip m_Sound;
            public Color TextColor => m_TextColor;
            public AudioClip Sound => m_Sound;
            public void SetVisible(bool visible) => m_Icon.SetActive(visible);
        }

        [SerializeField] private CanvasGroup m_Ribbon;
        [SerializeField] private TMP_Text m_Label;
        [SerializeField] private PhaseField m_Cleared;
        [SerializeField] private PhaseField m_PoweringUp;
        [SerializeField] private MMF_Player m_Pulse;
        [SerializeField] private AudioSource m_PhaseAudio;
        private const float c_FeedbackTimeoutMargin = 0.25f;
        private readonly Queue<int> m_Pending = new();
        private BossEncounterNotice m_PrecedingNotice;
        private WaveIndicatorView m_Indicator;
        private Coroutine m_Sequence;
        private int m_LastQueued;

        public void Present(int clearedWave, WaveIndicatorView indicator, BossEncounterNotice precedingNotice)
        {
            if (!isActiveAndEnabled || clearedWave <= m_LastQueued) return;
            m_Indicator = indicator;
            m_LastQueued = clearedWave;
            m_PrecedingNotice = precedingNotice;
            m_Pending.Enqueue(clearedWave);
            if (m_Sequence == null) m_Sequence = StartCoroutine(PlaySequenceInternal());
        }

        private IEnumerator PlaySequenceInternal()
        {
            while (m_Pending.Count > 0)
            {
                int clearedWave = m_Pending.Dequeue();
                m_Indicator.SetTransitionWave(clearedWave, true);
                while (m_PrecedingNotice != null && m_PrecedingNotice.isActiveAndEnabled)
                    yield return null;

                yield return PlayPhaseInternal(true, $"Wave {clearedWave:00} Cleared");
                m_Indicator.SetTransitionWave(clearedWave + 1, false);
                yield return PlayPhaseInternal(false, "Enemies are powering up");
            }
            m_Indicator.ClearTransitionWave();
            m_Sequence = null;
        }

        private IEnumerator PlayPhaseInternal(bool cleared, string label)
        {
            m_Cleared.SetVisible(cleared);
            m_PoweringUp.SetVisible(!cleared);
            var phase = cleared ? m_Cleared : m_PoweringUp;
            m_Label.color = phase.TextColor;
            m_Label.text = label;
            m_Ribbon.alpha = 0f;
            if (!m_Pulse.gameObject.activeInHierarchy) yield break;
            m_Pulse.PlayFeedbacks();
            if (m_PhaseAudio != null && phase.Sound != null)
            {
                m_PhaseAudio.clip = phase.Sound;
                m_PhaseAudio.Play();
            }
            float deadline = Time.unscaledTime + m_Pulse.TotalDuration + c_FeedbackTimeoutMargin;
            while (m_Pulse.IsPlaying && Time.unscaledTime < deadline) yield return null;
            if (m_Pulse.IsPlaying)
            {
                m_Pulse.StopFeedbacks();
                Debug.LogWarning("Wave notification fade exceeded its duration.", this);
            }
            m_Ribbon.alpha = 0f;
        }

        public void Clear() => ClearInternal();
        private void OnDisable() => ClearInternal();

        private void ClearInternal()
        {
            if (m_Sequence != null) StopCoroutine(m_Sequence);
            m_Sequence = null;
            m_Pending.Clear();
            m_LastQueued = 0;
            m_PrecedingNotice = null;
            if (m_Indicator != null) m_Indicator.ClearTransitionWave();
            m_Indicator = null;
            if (m_Pulse != null && m_Pulse.IsPlaying) m_Pulse.StopFeedbacks();
            if (m_PhaseAudio != null) m_PhaseAudio.Stop();
            if (m_Ribbon != null) m_Ribbon.alpha = 0f;
        }
    }
}
