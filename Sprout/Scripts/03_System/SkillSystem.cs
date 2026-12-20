using System;
using Game.Model;

namespace Game.System
{
    public enum Skill { Passive, Volley, Guard, Dash, Nova, Heal, Blink }

    // 所有时钟由战斗传入的缩放时间推进。HUD 和键盘共用这份状态。
    public sealed class SkillSystem
    {
        static readonly float[] BaseSeconds = {0, 3, 8, 5, 14, 24, 16};
        readonly float[] _duration = new float[BaseSeconds.Length];
        readonly float[] _left = new float[BaseSeconds.Length];
        readonly PlayerModel _owner;
        float _shotDelay;
        public int Charge { get; private set; }
        public float GuardTime { get; private set; }
        public float Remaining(Skill skill) => _left[(int)skill];
        public float Fraction(Skill skill) => Remaining(skill) / Math.Max(.001f, _duration[(int)skill]);

        public SkillSystem(PlayerModel owner) => _owner = owner;

        readonly float[] _cooldowns=(float[])BaseSeconds.Clone();
        public bool Has(SkillMorph morph) => _owner.Has(morph);
        public void SetCooldown(Skill skill,float seconds) => _cooldowns[(int)skill]=Math.Max(.1f,seconds);

        public void Tick(float dt)
        {
            if (dt <= 0 || _owner.IsDead) return;
            _shotDelay = Math.Max(0, _shotDelay - dt);
            GuardTime = Math.Max(0, GuardTime - dt);
            for (int i = 1; i < _left.Length; i++)
                _left[i] = Math.Max(0, _left[i] - dt);
        }

        public bool TryFire(out bool powered)
        {
            powered = false;
            if (_owner.IsDead || _shotDelay > 0) return false;
            _shotDelay = .44f / Math.Max(.1f, _owner.Stats.Get(StatType.AttackSpeed));
            Charge = (Charge + 1) % 3;
            powered = Charge == 0;
            return true;
        }

        public bool TryCast(Skill skill)
        {
            if (_owner.IsDead || skill == Skill.Passive || Remaining(skill) > 0) return false;
            if (skill == Skill.Heal && _owner.Hp >= _owner.MaxHp) return false;
            float haste = Math.Max(0, _owner.Stats.Get(StatType.AbilityHaste));
            int i = (int)skill;
            _duration[i] = _left[i] = _cooldowns[i] * 100 / (100 + haste);
            if (skill == Skill.Guard) GuardTime = 1.4f;
            return true;
        }
    }
}
