using UnityEngine;
using Game.Model;
using Game.System;

namespace Game.UI.View
{
    internal static class RelicText
    {
        public static string Name(RelicSet set) => set switch
        {
            RelicSet.Storm=>"雷霆",
            RelicSet.Ember=>"星火",
            RelicSet.Grove=>"森灵",
            _=>""
        };

        public static Color Tint(RelicSet set) => set switch
        {
            RelicSet.Storm=>new Color32(105,223,255,255),
            RelicSet.Ember=>new Color32(255,166,88,255),
            RelicSet.Grove=>new Color32(142,240,162,255),
            _=>Color.white
        };

        public static string Passive(Relic p) => p switch
        {
            Relic.Coil=>"第三发普攻命中时\n向附近敌人传导闪电",
            Relic.Prism=>"Q 命中时释放一次闪电\n棱镜裂变可多跳一次",
            Relic.Conductor=>"E 落地时放电\n双生裂隙让起点也放电",
            Relic.Windup=>"施放 E 后 4 秒内\n下一发普攻必定暴击",
            Relic.Split=>"普攻暴击时分裂追踪弹\n最多追击两个其他目标",
            Relic.Ignite=>"暴击点燃目标区域\n造成额外范围伤害",
            Relic.LastStand=>"抵挡致命伤并免伤 1.6 秒\n冷却 45 秒",
            Relic.Remedy=>"W 震击恢复 6% 最大生命\n余震护盾可再次治疗",
            Relic.Drain=>"技能本体按实扣伤害\n回复 5% 生命",
            _=>""
        };

        public static string Bonus(RelicSet set,int pieces) => set switch
        {
            RelicSet.Storm=>pieces==2?"闪电多跳一次":"末端追加雷爆",
            RelicSet.Ember=>pieces==2?"第三发必暴":"R 追射三枚星火弹",
            RelicSet.Grove=>pieces==2?"W 追加荆棘环":"W 让救命冷却减 8 秒",
            _=>""
        };

        public static string Synergy(RelicSystem gear, RelicSet set)
        {
            string Link(SkillMorph morph,string text) => (gear.Linked(morph)?"已解锁  ":"联动  ")+text;
            switch(set)
            {
                case RelicSet.Storm:
                    return (gear.Linked(SkillMorph.Prism)?"◆ ":"◇ ")+"棱镜裂变   "+(gear.Linked(SkillMorph.Rift)?"◆ ":"◇ ")+"双生裂隙";
                case RelicSet.Ember: return Link(SkillMorph.Meteor,"流星群每颗加射 1 弹");
                case RelicSet.Grove: return Link(SkillMorph.Echo,"余震护盾重复触发");
                default: return "";
            }
        }
    }
}
