using LegionKnight.Prototype;
using UnityEngine;

namespace Rush
{ 
    public partial class PatchNoteManager : MonoBehaviour
    {
        [SerializeField, Tooltip("Published Welcome releases, newest first. Keep earlier entries here when adding a release.")]
        private MailDefinition[] m_PublishedPatchNotes = System.Array.Empty<MailDefinition>();

        [SerializeField, HideInInspector] private MailDefinition m_CurrentPatchNote;
        internal System.Collections.Generic.IReadOnlyList<MailDefinition> PublishedNotes => m_PublishedPatchNotes;
        public MailDefinition CurrentPatchNote
        {
            get
            {
                foreach (var note in m_PublishedPatchNotes)
                    if (note != null) return note;
                return m_CurrentPatchNote;
            }
        }
    }
}

namespace LegionKnight
{
    using Rush;
    public partial class GameManager
    {
        [SerializeField]
        private PatchNoteManager m_PatchNoteManager;
        public PatchNoteManager PatchNoteManager => m_PatchNoteManager;
    }
}