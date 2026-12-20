using System;
using Game.Model;

namespace Game.System
{
    public enum RelicSet { None, Storm, Ember, Grove }
    // 显式编号写入 Equipment.asset。配置排序与效果身份无关。
    public enum Relic
    {
        None=0, Coil=1, Prism=2, Conductor=3,
        Windup=4, Split=5, Ignite=6,
        LastStand=7, Remedy=8, Drain=9
    }

    // 一局一份。套装由装备派生，时间和蓄力始终只属于本局。
    public sealed class RelicSystem
    {
        readonly PlayerModel _owner;
        readonly int[] _counts=new int[4];
        int _flags;
        public float RescueCooldown { get; private set; }
        public float Protection { get; private set; }
        public float ForcedCritTime { get; private set; }

        public RelicSystem(PlayerModel owner) => _owner=owner;
        public static RelicSet SetOf(Relic relic)
        {
            switch (relic)
            {
                case Relic.Coil: case Relic.Prism: case Relic.Conductor: return RelicSet.Storm;
                case Relic.Windup: case Relic.Split: case Relic.Ignite: return RelicSet.Ember;
                case Relic.LastStand: case Relic.Remedy: case Relic.Drain: return RelicSet.Grove;
                default: return RelicSet.None;
            }
        }

        public bool Has(Relic effect) => effect!=Relic.None && (_flags & (1<<(int)effect))!=0;
        public int Pieces(RelicSet set) => _counts[(int)set];
        public bool Linked(SkillMorph morph) => _owner.Has(morph);

        internal void Rebuild(EquipmentSystem gear)
        {
            _flags=0;
            Array.Clear(_counts,0,_counts.Length);
            for(int slot=0;slot<EquipmentSystem.Capacity;slot++)
            {
                if(gear[slot]<0) continue;
                var effect=gear.GetItem(gear[slot]).passive;
                var set=SetOf(effect);
                if(set==RelicSet.None || Has(effect)) continue;
                _flags|=1<<(int)effect;
                _counts[(int)set]++;
            }
            if(!Has(Relic.Windup)) ForcedCritTime=0;
            if(!Has(Relic.LastStand)) Protection=0;
            // 卖掉护符再买回，不能跳过救命冷却。
        }

        public void Tick(float seconds)
        {
            if (seconds<=0 || _owner.IsDead) return;
            Protection=Math.Max(0,Protection-seconds);
            RescueCooldown=Math.Max(0,RescueCooldown-seconds);
            ForcedCritTime=Math.Max(0,ForcedCritTime-seconds);
        }

        public int Jumps(Relic source)
        {
            if (SetOf(source)!=RelicSet.Storm || !Has(source)) return 0;
            int jumps=Pieces(RelicSet.Storm)>=2?2:1;
            if(source==Relic.Prism && Linked(SkillMorph.Prism)) jumps++;
            return jumps;
        }

        public bool Overload => Pieces(RelicSet.Storm)>=3;
        public bool Thorns => Pieces(RelicSet.Grove)>=2;
        public int MeteorShards(bool satellite) => Pieces(RelicSet.Ember)<3?0:(satellite?1:3);

        public void Dash()
        {
            if(Has(Relic.Windup)) ForcedCritTime=4;
        }

        // 只在 TryFire 成功后消费一次。与第三发必暴重叠时保留下次蓄力。
        public bool ResolveCrit(bool powered,bool rolled)
        {
            if (powered && Pieces(RelicSet.Ember)>=2) return true;
            if (ForcedCritTime<=0) return rolled;
            ForcedCritTime=0;
            return true;
        }

        public bool PreventLethal(float damage)
        {
            if (!Has(Relic.LastStand) || RescueCooldown>0 || damage<_owner.Hp || _owner.IsDead) return false;
            RescueCooldown=45;
            Protection=1.6f;
            return true;
        }

        // W 初震和余震护盾的第二次震击共用同一入口。
        public void GuardPulse()
        {
            if (_owner.IsDead) return;
            if (Has(Relic.Remedy)) _owner.Heal(_owner.MaxHp*.06f);
            if (Pieces(RelicSet.Grove)>=3) RescueCooldown=Math.Max(0,RescueCooldown-8);
        }
    }
}
