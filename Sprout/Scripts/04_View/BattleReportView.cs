using UnityEngine;
using UnityEngine.UI;
using Game.Model;

namespace Game.View
{
    public sealed class BattleReportView : MonoBehaviour
    {
        [SerializeField] Text _total,_encounter,_elapsed;
        [SerializeField] Text[] _damage,_summary;
        [SerializeField] Image[] _bars;

        public void Show(BattleStats record, MonsterView boss, bool won)
        {
            int seconds=Mathf.FloorToInt(record.Seconds);
            _elapsed.text=$"{seconds/60:00}:{seconds%60:00}";
            _total.text=$"{record.Total:N0}";
            _encounter.text=!boss?"未抵达首领":boss.Actor.Boss.Title+
                (won?"   已击败":$"   剩余 {Mathf.CeilToInt(100*boss.Model.Hp/boss.Model.MaxHp)}%");
            for(int i=0;i<_bars.Length;i++)
            {
                float damage=record.Damage((DamageSource)i);
                float pct=record.Total>0?damage/record.Total:0;
                _bars[i].fillAmount=pct;
                _damage[i].text=$"{damage:N0}    {pct*100:0.0}%";
            }
            _summary[0].text=record.Kills.ToString();
            _summary[1].text=record.Crits.ToString();
            _summary[2].text=record.Taken.ToString("N0");
            _summary[3].text=record.Healing.ToString("N0");
            _summary[4].text=record.Loot.ToString();
            _summary[5].text=record.Saves.ToString();
        }
    }
}
