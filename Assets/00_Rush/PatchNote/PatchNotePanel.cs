using System;
using System.Collections.Generic;
using LegionKnight;
using LegionKnight.Prototype;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public partial class PatchNotePanel : PanelView
    {
        [SerializeField] private TextMeshProUGUI m_TitlePatchText;
        [SerializeField] private TextMeshProUGUI m_DescriptionPatchText;

        [Serializable]
        private sealed class WelcomeField
        {
            public RectTransform Board;
            public ScrollRect Scroll;
            public PatchNoteRow Template;
            public Button Continue;
            public WelcomePanel Welcome;
            public ScrollRect Versions;
            public Button VersionTemplate;
        }

        [SerializeField] private WelcomeField m_Welcome;
        private readonly List<PatchNoteRow> m_Rows = new();

        private readonly List<MailDefinition> m_Notes = new();
        private readonly List<Button> m_Tabs = new();
        private static readonly Regex s_Version = new(@"\b\d+\.\d+(?:\.\d+)+\b");
        private static readonly Color32 s_TabInk = new(43, 46, 80, 255);
        private static readonly Color32 s_TabIvory = new(255, 245, 220, 255);

        protected override void ShowInternal()
        {
            base.ShowInternal();
            if (IsShown) RefreshInternal();
        }

        public void Refresh() => RefreshInternal();

        private void RefreshInternal()
        {
            var manager = GameManager.Instance?.PatchNoteManager;
            m_Notes.Clear();
            if (manager != null)
            {
                foreach (var entry in manager.PublishedNotes)
                    if (entry != null && !m_Notes.Contains(entry)) m_Notes.Add(entry);
                if (m_Notes.Count == 0 && manager.CurrentPatchNote != null) m_Notes.Add(manager.CurrentPatchNote);
            }

            FitInternal();
            if (m_Welcome?.Continue != null) m_Welcome.Continue.interactable = true;
            BindVersionsInternal();
            SelectVersionInternal(m_Notes.Count == 0 ? -1 : 0);
        }

        private void BindVersionsInternal()
        {
            if (m_Welcome?.Versions == null || m_Welcome.VersionTemplate == null) return;
            var strip = m_Welcome.Versions;
            strip.gameObject.SetActive(m_Notes.Count != 0);
            for (int i = 0; i < m_Notes.Count; i++)
            {
                if (i == m_Tabs.Count)
                {
                    int index = i;
                    var clone = Instantiate(m_Welcome.VersionTemplate, strip.content, false);
                    clone.onClick.AddListener(() => SelectVersionInternal(index));
                    m_Tabs.Add(clone);
                }
                var tab = m_Tabs[i];
                tab.gameObject.SetActive(true);
                var label = tab.GetComponentInChildren<TMP_Text>(true);
                string title = m_Notes[i].Label ?? string.Empty;
                var version = s_Version.Match(title);
                label.text = version.Success ? version.Value : title;
            }
            for (int i = m_Notes.Count; i < m_Tabs.Count; i++) m_Tabs[i].gameObject.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(strip.content);
            strip.StopMovement();
            strip.horizontalNormalizedPosition = 0f;
            strip.content.anchoredPosition = Vector2.zero;
        }

        private void SelectVersionInternal(int index)
        {
            if (index >= m_Notes.Count || index < -1) return;
            for (int i = 0; i < m_Notes.Count && i < m_Tabs.Count; i++)
            {
                bool selected = i == index;
                var tab = m_Tabs[i];
                tab.interactable = !selected;
                tab.GetComponentInChildren<TMP_Text>(true).color = selected ? s_TabIvory : s_TabInk;
            }
            var note = index >= 0 ? m_Notes[index] : null;
            string title = note != null ? note.Label ?? string.Empty : string.Empty;
            string body = note != null ? note.Description : string.Empty;
            m_TitlePatchText.text = title;
            if (m_Welcome?.Template == null)
            {
                if (m_DescriptionPatchText != null) m_DescriptionPatchText.text = body;
                return;
            }

            var scroll = m_Welcome.Scroll;
            Canvas.ForceUpdateCanvases();
            float width = scroll.content.rect.width;
            int count = 0;
            foreach (var block in PatchNoteText.Read(title, body))
                DisplayRowInternal(count++, block, width);
            if (count == 0)
                DisplayRowInternal(count++, new PatchNoteBlock(PatchNoteKind.Paragraph, string.Empty, "No patch notes available."), width);
            for (int i = count; i < m_Rows.Count; i++) m_Rows[i].gameObject.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
            // The open tween starts at zero scale. Reset in the viewport's local space, too.
            scroll.content.anchoredPosition = Vector2.zero;
        }

        private void DisplayRowInternal(int index, PatchNoteBlock block, float width)
        {
            if (index == m_Rows.Count)
                m_Rows.Add(Instantiate(m_Welcome.Template, m_Welcome.Scroll.content, false));
            var row = m_Rows[index];
            row.gameObject.SetActive(true);
            row.Display(block, width);
        }

        private void OnRectTransformDimensionsChange() => FitInternal();

        private void FitInternal()
        {
            if (m_Welcome?.Board == null) return;
            var board = m_Welcome.Board;
            var area = ((RectTransform)board.parent).rect.size;
            float scale = Mathf.Min(area.x / board.rect.width, area.y / board.rect.height);
            if (scale > 0) board.localScale = Vector3.one * scale;
        }

        // The tween may send completion more than once. Advance the welcome flow only once.
        public void FinishClose()
        {
            if (m_Welcome.Welcome.IsShown && !m_Welcome.Continue.interactable)
                m_Welcome.Welcome.Hide();
        }
    }
}
