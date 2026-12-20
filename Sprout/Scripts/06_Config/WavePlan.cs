using UnityEngine;
using Game.View;

namespace Game.Model
{
    [CreateAssetMenu(menuName="Sprout/Wave plan")]
    public sealed class WavePlan : ScriptableObject
    {
        [global::System.Serializable]
        public class Wave
        {
            public string name;
            [Min(.1f)] public float interval=1;
            [Min(1)] public float health=20;
            [Min(.1f)] public float speed=3;
            [Min(0)] public int xp=2, gold=10;
            [Tooltip("本波刷怪顺序，每个元素引用一个可编辑的怪物预制体。")]
            public MonsterView[] sequence;
        }
        public Wave[] waves;
        [Header("末波后首领")]
        public MonsterView boss;
        [Min(1)] public float bossHealth=3500;
        [Min(0)] public float bossDelay=2.5f;
        [Min(.1f)] public float intermission=3;
        [Min(1)] public float eliteHealth=4;
        [Min(1)] public int eliteRewards=3;
    }
}
