using Game.Core;
using Game.Model;

namespace Game.System
{
    /// <summary>
    /// 升级规则：拿经验 → 够了就升级 → 属性成长 → 广播升级事件。
    /// 【System 层】纯 C#。
    /// 这是 EventBus 第一次真正派上用场的地方：
    /// "玩家升级了" 没有归属（全世界都该知道），所以用 EventBus 广播。
    /// </summary>
    public class LevelSystem
    {
        readonly PlayerModel _player;

        // 每级成长（以后从 Config 表读）
        const float HpPerLevel = 10f;
        const float AttackPerLevel = 2f;

        public LevelSystem(PlayerModel player)
        {
            _player = player;
        }

        /// <summary>击杀怪物 / 吃经验球时调用。经验够会连续升级</summary>
        public void GainExp(int amount)
        {
            if (amount <= 0) return;

            _player.AddExp(amount);

            // while：一次给很多经验时可能连升多级
            while (_player.Exp >= ExpToNext(_player.Level))
            {
                int cost = ExpToNext(_player.Level);
                if (!_player.TrySpendExp(cost)) break;

                _player.LevelUp();                              // → OnLevelChanged → 徽章刷新
                ApplyLevelUpBonus();                            // 属性成长

                EventBus.Publish(new PlayerLevelUp(_player.Level));   // ★ 全局广播
            }
        }

        /// <summary>升到下一级需要多少经验（以后从 Config 曲线表读）</summary>
        public static int ExpToNext(int level)
            => 5 + (level - 1) * 5;   // Lv1→2:5  Lv2→3:10  Lv3→4:15  Lv4→5:20 …

        void ApplyLevelUpBonus()
        {
            var stats = _player.Stats;

            // 升级成长 = 提升"基础值"（不是加成，加成是装备/卡牌的活）
            stats.SetBase(StatType.MaxHp, stats.GetBase(StatType.MaxHp) + HpPerLevel);
            stats.SetBase(StatType.Attack, stats.GetBase(StatType.Attack) + AttackPerLevel);

            _player.Heal(_player.MaxHp * .06f);   // 上限增加的差值由 PlayerModel 补齐，此处只结算额外治疗。
        }
    }
}