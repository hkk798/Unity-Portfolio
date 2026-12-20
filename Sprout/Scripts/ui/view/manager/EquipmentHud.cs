using UnityEngine;
using UnityEngine.UI;
using Game.System;

namespace Game.UI.View
{
    public sealed class EquipmentHud : MonoBehaviour
    {
        [SerializeField] Button _open;
        [SerializeField] Button[] _slots;
        [SerializeField] Image[] _icons;
        [SerializeField] Text[] _sets;
        [SerializeField] Text _status;
        EquipmentSystem _gear;
        int _lastState=-1;

        public void Init(EquipmentSystem gear,global::System.Action<int> open)
        {
            _gear=gear;
            gear.Changed+=Refresh;
            _open.onClick.AddListener(()=>open(-1));
            for(int i=0;i<_slots.Length;i++)
            {
                int slot=i;
                _slots[i].onClick.AddListener(()=>open(_gear[slot]));
            }
            Refresh();
        }

        void OnDestroy()
        {
            if (_gear!=null) _gear.Changed-=Refresh;
        }

        void LateUpdate()
        {
            if (_gear==null) return;
            var state=_gear.Relics;
            int value=state.Protection>0?100:state.ForcedCritTime>0?200:
                state.Has(Relic.LastStand)?Mathf.CeilToInt(state.RescueCooldown):-2;
            if (_lastState==value) return;
            _lastState=value;
            _status.transform.parent.gameObject.SetActive(value!=-2);
            _status.text=value==100?"森灵守护":value==200?"下一发必暴":
                value>0?$"护符  {value}s":"护符就绪";
        }

        void Refresh()
        {
            bool any=false;
            for(int i=0;i<_sets.Length;i++)
            {
                var set=(RelicSet)(i+1);
                int pieces=_gear.Relics.Pieces(set);
                any|=pieces>0;
                _sets[i].text=RelicText.Name(set)+" "+pieces;
                _sets[i].color=pieces>=2?RelicText.Tint(set):
                    pieces==1?Color.white:new Color32(100,126,139,255);
            }
            _sets[0].transform.parent.gameObject.SetActive(any);
            for(int i=0;i<_icons.Length;i++)
            {
                var id=_gear[i];
                _icons[i].enabled=id>=0;
                _icons[i].sprite=id<0?null:_gear.GetItem(id).icon;
            }
        }
    }
}
