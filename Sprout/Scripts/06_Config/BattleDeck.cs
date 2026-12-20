using UnityEngine;

namespace Game.Model
{
    [CreateAssetMenu(menuName="Sprout/Augment deck")]
    public sealed class BattleDeck : ScriptableObject
    {
        [global::System.Serializable]
        public class Card
        {
            public string id, title;
            [TextArea] public string description;
            public AugmentRarity rarity;
            public Sprite icon;
            public SkillMorph morph;
            public StatBonus[] bonuses;
        }
        public Card[] cards;
        public Sprite Icon(string id)
        {
            foreach (var card in cards) if (card.id == id) return card.icon;
            return null;
        }
        public AugmentData[] Catalog()
        {
            var entries=new AugmentData[cards.Length];
            for (int i=0;i<cards.Length;i++)
            {
                var c=cards[i];
                entries[i]=new AugmentData(c.id,c.title,c.description,c.rarity,c.morph,c.bonuses);
            }
            return entries;
        }
    }
}
