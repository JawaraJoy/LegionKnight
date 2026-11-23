using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public class WaveIndicatorView : SliderView
    {
        [SerializeField]
        private Image m_WaveIcon;

        [SerializeField] private TMPro.TMP_Text m_WaveNumber;
        [SerializeField] private Image m_Progress;
        private int m_LastNumber = -1;
        private int m_LiveWave = 1;
        private int m_TransitionWave;
        private bool m_ShowClearedProgress;
        public bool UsesBattleHud => m_WaveNumber != null;
        private void LateUpdate()
        {
            if (!UsesBattleHud) return;
            var game = RushGameManager.Instance;
            if (game == null || game.StageManager == null) return;
            int number = game.StageManager.BattleWaveNumber;
            if (number == m_LiveWave && m_LastNumber >= 0) return;
            m_LiveWave = number;
            RefreshHudInternal();
        }

        public void SetTransitionWave(int number, bool cleared) => SetTransitionWaveInternal(number, cleared);
        public void ClearTransitionWave() => SetTransitionWaveInternal(0, false);

        private void SetTransitionWaveInternal(int number, bool cleared)
        {
            m_TransitionWave = number;
            m_ShowClearedProgress = cleared;
            RefreshHudInternal();
        }

        private void RefreshHudInternal()
        {
            if (!UsesBattleHud) return;
            int number = m_TransitionWave > 0 ? m_TransitionWave : m_LiveWave;
            if (number != m_LastNumber)
            {
                m_LastNumber = number;
                m_WaveNumber.text = $"Wave {number:00}";
            }
            m_Progress.fillAmount = m_ShowClearedProgress ? 1f : number == m_LiveWave ? m_Rate : 0f;
        }
        protected override void SetSliderInternal(int current, int max)
        {
            if (!UsesBattleHud) { base.SetSliderInternal(current,max); return; }
            m_Rate = max > 0 ? Mathf.Clamp01((float)current/max) : 0f;
            RefreshHudInternal();
        }
        public void SetWaveIcon(Sprite icon)
        {
            if (m_WaveIcon == null) return;
            m_WaveIcon.sprite = icon;
            if (UsesBattleHud) m_WaveIcon.enabled = icon != null;
        }
    }
}
