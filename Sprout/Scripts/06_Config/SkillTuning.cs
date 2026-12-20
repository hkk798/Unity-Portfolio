using Game.System;
using UnityEngine;

namespace Game.Model
{
    [CreateAssetMenu(menuName="Sprout/Skills")]
    public sealed class SkillTuning : ScriptableObject
    {
        [Header("基础冷却（秒）")]
        [Min(.1f)] public float q=3, w=8, e=5, r=14, d=24, f=16;
        [Header("伤害倍率")]
        [Min(0)] public float volley=1.8f, guard=.85f, dash=1.45f, nova=4.2f;
        [Header("射程与范围（角色身高）")]
        [Min(.1f)] public float beamRange=10, dashRange=3.6f, novaRadius=3.3f;
        [Header("变形强化")]
        [Range(8,35)] public float beamAngle=13;
        [Min(.1f)] public float echoRadius=3, riftRadius=1.6f, meteorRadius=1.8f;
        public void Apply(SkillSystem state)
        {
            state.SetCooldown(Skill.Volley,q);
            state.SetCooldown(Skill.Guard,w);
            state.SetCooldown(Skill.Dash,e);
            state.SetCooldown(Skill.Nova,r);
            state.SetCooldown(Skill.Heal,d);
            state.SetCooldown(Skill.Blink,f);
        }
    }
}
