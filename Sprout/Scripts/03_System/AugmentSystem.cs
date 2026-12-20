using System;
using System.Collections.Generic;
using Game.Model;

namespace Game.System
{
    /// <summary>
    /// 海克斯规则：抽 3 个不重复的、应用一个。
    /// 【System 层】纯 C#，唯一有权改 PlayerStats 的地方。
    /// </summary>
    public class AugmentSystem
    {
        readonly PlayerModel _player;
        readonly AugmentData[] _catalog;
        readonly List<string> _takenIds = new();   // 已经拿过的（防止重复出现）
        readonly Random _rng = new();

        public AugmentSystem(PlayerModel player, AugmentData[] catalog)
        {
            _player = player;
            _catalog = catalog ?? AugmentCatalog.CreateDefault();
        }

        /// <summary>已经拿了几个海克斯</summary>
        public int TakenCount => _takenIds.Count;

        /// <summary>池子里还剩几个能抽的</summary>
        public int RemainingCount
        {
            get
            {
                var remaining=new HashSet<string>();
                foreach (var card in _catalog)
                    if (!_takenIds.Contains(card.Id)) remaining.Add(card.Id);
                return remaining.Count;
            }
        }

        /// <summary>这个海克斯在池子里的序号（UI 用它去 Sprite[] 里取图标）</summary>
        public int IndexOf(AugmentData data)
        {
            if (data == null) return -1;
            for (int i = 0; i < _catalog.Length; i++)
                if (ReferenceEquals(_catalog[i], data)) return i;
            return -1;
        }

        /// <summary>随机抽 count 个「还没拿过」的。池子不够就少给几个。</summary>
        public List<AugmentData> Roll(int count)
        {
            var pool = new List<AugmentData>();
            var ids = new HashSet<string>();
            for (int i = 0; i < _catalog.Length; i++)
                if (!_takenIds.Contains(_catalog[i].Id) && ids.Add(_catalog[i].Id))
                    pool.Add(_catalog[i]);

            var result = new List<AugmentData>(count);
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                // 只要还有技能强化，每轮至少提供一项，另外两个位置仍随机。
                int idx = _rng.Next(pool.Count);
                if (i==0)
                {
                    var skills=pool.FindAll(card=>card.Morph!=SkillMorph.None);
                    if (skills.Count>0) idx=pool.IndexOf(skills[_rng.Next(skills.Count)]);
                }
                result.Add(pool[idx]);
                pool.RemoveAt(idx);          // 同一批里不重复
            }
            return result;
        }

        internal AugmentData DrawUnseen(HashSet<string> seen)
        {
            var candidates=new List<AugmentData>();
            var excluded=new HashSet<string>(seen);
            foreach (var card in _catalog)
                if (!_takenIds.Contains(card.Id) && excluded.Add(card.Id)) candidates.Add(card);
            return candidates.Count==0?null:candidates[_rng.Next(candidates.Count)];
        }

        /// <summary>应用一个海克斯：加属性 + 记下来。重复选返回 false。</summary>
        public bool Apply(AugmentData data)
        {
            if (data == null) return false;
            if (_takenIds.Contains(data.Id)) return false;

            for (int i = 0; i < data.Bonuses.Length; i++)
                _player.Stats.AddModifier(data.Bonuses[i].ToModifier());

            _player.Unlock(data.Morph);
            _takenIds.Add(data.Id);
            return true;
        }
    }
}
