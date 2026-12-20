using System.Collections.Generic;
using Game.Model;

namespace Game.System
{
    // 每次升级新建一轮。所有出现过的 ID 留在本轮排除集合，下一轮可再遇到。
    public sealed class AugmentOffer
    {
        readonly AugmentSystem _system;
        readonly List<AugmentData> _cards;
        readonly HashSet<string> _seen=new();
        readonly bool[] _used;
        AugmentData _next;
        bool _finished;

        public int Count => _cards.Count;
        public AugmentData this[int index] => _cards[index];
        public bool Used(int index) => _used[index];

        public AugmentOffer(AugmentSystem system,int size)
        {
            _system=system;
            _cards=system.Roll(size);
            _used=new bool[Count];
            foreach (var card in _cards) _seen.Add(card.Id);
            _next=system.DrawUnseen(_seen);
        }

        public bool CanRefresh(int index) =>
            !_finished && index>=0 && index<Count && !_used[index] && _next!=null;

        public bool Refresh(int index)
        {
            if (!CanRefresh(index)) return false;
            _cards[index]=_next;
            _seen.Add(_next.Id);
            _used[index]=true;
            _next=_system.DrawUnseen(_seen);
            return true;
        }

        public bool Pick(int index)
        {
            if (_finished || index<0 || index>=Count) return false;
            _finished=true;
            if (_system.Apply(_cards[index])) return true;
            _finished=false;
            return false;
        }
    }
}
