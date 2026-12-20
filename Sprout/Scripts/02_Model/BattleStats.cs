namespace Game.Model
{
    // One primary source per hit. Only separately identifiable damage is attributed to procs.
    public enum DamageSource { Shot, Skill, Equipment, Augment }

    public sealed class BattleStats
    {
        readonly float[] _damage = new float[4];
        public float Total => _damage[0]+_damage[1]+_damage[2]+_damage[3];
        public float Damage(DamageSource source) => _damage[(int)source];
        public float Taken { get; private set; }
        public float Healing { get; private set; }
        public int Kills { get; private set; }
        public int Crits { get; private set; }
        public int Loot { get; private set; }
        public int Saves { get; private set; }
        public float Seconds { get; private set; }
        public void Tick(float dt) { if (dt>0) Seconds+=dt; }
        internal void Hurt(float value) => Taken+=value;
        internal void Restore(float value) => Healing+=value;
        internal void Rescue() => Saves++;

        internal void Record(DamageSource source,float actual,bool critical,MonsterModel target)
        {
            if (actual<=0) return;
            _damage[(int)source]+=actual;
            if(critical) Crits++;
            if(!target.IsDead) return;
            Kills++;
            Loot+=target.GoldReward;
        }
    }
}
