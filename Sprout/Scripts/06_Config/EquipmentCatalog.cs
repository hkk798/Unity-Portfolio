using UnityEngine;

namespace Game.Model
{
    [CreateAssetMenu(menuName="Sprout/Equipment catalog")]
    public sealed class EquipmentCatalog : ScriptableObject
    {
        [global::System.Serializable]
        public class Item
        {
            public string title, description;
            public Sprite icon;
            public bool survival;
            [Min(1)] public int price;
            public StatBonus bonus;
            public Game.System.Relic passive;
            public int Refund => price*7/10;
        }

        public Item[] items;
    }
}
