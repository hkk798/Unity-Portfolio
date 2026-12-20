using Game.Model;

namespace Game.System
{
    // 目录下标是本局物品 ID。每种装备限一件，空槽为 -1。
    public sealed class EquipmentSystem
    {
        public const int Capacity=6;
        readonly int[] _slots = new int[Capacity];
        readonly EquipmentCatalog.Item[] _items;
        readonly PlayerModel _player;
        bool _processing;

        public RelicSystem Relics { get; }
        public int Gold => _player.Gold;
        public int Count => _items.Length;
        public int this[int slot] => _slots[slot];
        public EquipmentCatalog.Item GetItem(int id) => _items[id];
        public int Find(int id) => global::System.Array.IndexOf(_slots,id);
        public event global::System.Action Changed;

        public EquipmentSystem(PlayerModel player, EquipmentCatalog.Item[] items)
        {
            _player=player;
            Relics=new RelicSystem(player);
            _items=items;
            for (int i=0;i<Capacity;i++) _slots[i]=-1;
        }

        public string BlockReason(int id)
        {
            if (_processing || _player.IsDead) return "暂时无法购买";
            if (id<0 || id>=Count || _items[id]==null || _items[id].price<=0) return "商品无效";
            if (Find(id)>=0) return "已装备";
            if (Find(-1)<0) return "装备栏已满";
            if (_items[id].price>Gold) return $"还差 {_items[id].price-Gold} 金币";
            return null;
        }

        public bool Buy(int id)
        {
            if (BlockReason(id)!=null) return false;
            return Trade(Find(-1),id,true);
        }

        public bool Sell(int slot)
        {
            if (_processing || _player.IsDead || slot<0 || slot>=Capacity || _slots[slot]<0) return false;
            return Trade(slot,_slots[slot],false);
        }

        bool Trade(int slot,int id,bool buying)
        {
            _processing=true;
            try
            {
                var item=_items[id];
                _slots[slot]=buying?id:-1;
                Relics.Rebuild(this);
                var bonus=item.bonus.ToModifier();
                if (buying) _player.Stats.AddModifier(bonus);
                else _player.Stats.RemoveModifier(bonus);
                _player.AddGold(buying?-item.price:item.Refund);
            }
            finally { _processing=false; }
            Changed?.Invoke();
            return true;
        }
    }
}
