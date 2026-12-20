using UnityEngine;
using UnityEngine.UI;

namespace Game.View
{
    public sealed class BossMeter : MonoBehaviour
    {
        [SerializeField] GameObject _normal,_panel;
        [SerializeField] Text _title,_hint,_life;
        [SerializeField] Image _fill,_cast;
        int _lastHp=-1;
        string _message;

        public void Refresh(MonsterView view)
        {
            if(!_panel.activeSelf) { _normal.SetActive(false); _panel.SetActive(true); }
            var boss=view.Actor.Boss;
            var hp=view.Model.Hp;
            int rounded=Mathf.CeilToInt(hp);
            if(_lastHp!=rounded)
            {
                _lastHp=rounded;
                _life.text=$"{rounded} / {Mathf.CeilToInt(view.Model.MaxHp)}";
                _fill.fillAmount=hp/view.Model.MaxHp;
            }
            if(_message!=boss.Hint)
            {
                _title.text=(boss.Enraged?"II   ":"I   ")+boss.Title;
                _hint.text=_message=boss.Hint;
                _hint.color=boss.Warning?new Color32(255,218,117,255):Color.white;
                _fill.color=boss.Tint;
            }
            _cast.fillAmount=boss.Charge;
        }
    }
}
