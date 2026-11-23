using LegionKnight;
using UnityEngine;

namespace Rush
{
    public abstract partial class EnemyUnitConfig : UnitConfig
    {
        [SerializeField]
        private LootChestDefinition m_Loot;
        [SerializeField]
        [Tooltip("Minions grant account EXP. Bosses grant roguelike EXP.")]
        private int m_ExpReward;
        [SerializeField]
        private int m_ScoreReward; // used for score system
        public LootChestDefinition Loot => m_Loot;
        public int ExpReward => m_ExpReward;
        public int ScoreReward => m_ScoreReward;
    }
}
