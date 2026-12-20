using UnityEngine;

namespace Game.Model
{
    [CreateAssetMenu(menuName="Sprout/Expeditions")]
    public sealed class ExpeditionBook : ScriptableObject
    {
        [global::System.Serializable]
        public class Stage
        {
            public string title;
            public string description;
            public Sprite emblem;
            public Color tint = Color.white;
            public WavePlan plan;
        }

        [global::System.Serializable]
        public class Difficulty
        {
            public string title;
            [Min(.1f)] public float health=1, damage=1, speed=1, gold=1;
        }

        public Stage[] stages;
        public Difficulty[] difficulties;
        [Min(0)] public int startingGold=40;
    }
}
