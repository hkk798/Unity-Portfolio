using UnityEngine;
using UnityEngine.UI;
using Game.System;
using Game.UI.Framework;

namespace Game.UI.View
{
    public sealed class ShopView : UIBase
    {
        [global::System.Serializable]
        public class Slot
        {
            public Button button;
            public Image icon;
            public Text title, price, family;
        }

        [SerializeField] Slot[] _stock, _bag;
        [SerializeField] Button[] _tabs;
        [SerializeField] Image _preview;
        [SerializeField] Text _name, _description, _gold, _actionLabel, _notice;
        [SerializeField] Button _close, _action;
        [SerializeField] Text _family, _passive, _two, _three, _link;
        EquipmentSystem _gear;
        int _selected;
        public override bool PauseWhenOpen => true;
        public override UILayer Layer => UILayer.Popup;

        public void Init(EquipmentSystem gear)
        {
            _gear=gear;
            for(int i=0;i<_tabs.Length;i++)
            {
                int index=i;
                _tabs[i].onClick.AddListener(()=>Filter(index));
            }
            for (int i=0;i<_stock.Length;i++)
            {
                int id=i;
                var row=_stock[i];
                row.button.gameObject.SetActive(i<gear.Count);
                if (i>=gear.Count) continue;
                row.title.text=gear.GetItem(i).title;
                row.icon.sprite=gear.GetItem(i).icon;
                var set=RelicSystem.SetOf(gear.GetItem(i).passive);
                row.family.text=RelicText.Name(set);
                row.family.color=RelicText.Tint(set);
                row.button.onClick.AddListener(()=>Select(id));
            }
            for (int i=0;i<_bag.Length;i++)
            {
                int slot=i;
                _bag[i].button.onClick.AddListener(()=>Select(_gear[slot]));
            }
            _close.onClick.AddListener(()=>UIManager.Instance.Close(this));
            _action.onClick.AddListener(Trade);
        }

        protected override void OnShow() => Filter(0);

        void Filter(int tab)
        {
            int first=-1;
            for(int i=0;i<_tabs.Length;i++)
                _tabs[i].image.color=i==tab?new Color32(43,104,101,255):new Color32(20,44,55,255);
            for(int i=0;i<_stock.Length && i<_gear.Count;i++)
            {
                bool show=tab==0 || _gear.GetItem(i).survival==(tab==2);
                _stock[i].button.gameObject.SetActive(show);
                if(show && first<0) first=i;
            }
            Select(first);
        }

        public void Select(int id)
        {
            if (id<0 || id>=_gear.Count) return;
            _selected=id;
            _notice.text="每种限购一件   /   售出返还 70%";
            Paint();
        }

        void Trade()
        {
            if (!IsOpen) return;
            var slot=_gear.Find(_selected);
            bool owned=slot>=0;
            if (!(owned?_gear.Sell(slot):_gear.Buy(_selected))) return;
            _notice.text=(owned?"已售出  ":"已装备  ")+_gear.GetItem(_selected).title;
            Paint();
            // 避免双击同一位置立即反向交易。
            _action.interactable=false;
            _actionLabel.text=owned?"已售出":"已装备";
        }

        void Paint()
        {
            var selected=_gear.GetItem(_selected);
            _gold.text=$"{_gear.Gold}  金币";
            _preview.sprite=selected.icon;
            _name.text=selected.title;
            _description.text=selected.description;
            var set=RelicSystem.SetOf(selected.passive);
            var gear=_gear.Relics;
            int pieces=gear.Pieces(set);
            var tint=RelicText.Tint(set);
            _family.text=$"{RelicText.Name(set)}套装    {pieces} / 3";
            _family.color=tint;
            _passive.text=RelicText.Passive(selected.passive);
            _link.text=RelicText.Synergy(gear,set);
            _two.text="2 件    "+RelicText.Bonus(set,2);
            _three.text="3 件    "+RelicText.Bonus(set,3);
            Color locked=new Color32(148,167,181,255);
            _two.color=pieces>=2?tint:locked;
            _three.color=pieces>=3?tint:locked;
            bool owned=_gear.Find(_selected)>=0;
            string reason=_gear.BlockReason(_selected);
            _actionLabel.fontSize=reason!=null && !owned?23:27;
            _action.interactable=owned || reason==null;
            _actionLabel.text=owned?$"出售   +{selected.Refund}":reason??$"购买   {selected.price}";
            for (int i=0;i<_stock.Length && i<_gear.Count;i++)
            {
                var row=_stock[i];
                row.price.text=_gear.Find(i)>=0?"已装备":_gear.GetItem(i).price+" G";
                row.button.image.color=i==_selected?new Color32(43,104,101,255):new Color32(20,44,55,255);
            }
            for (int i=0;i<_bag.Length;i++)
            {
                int id=_gear[i];
                _bag[i].button.interactable=id>=0;
                _bag[i].icon.enabled=id>=0;
                _bag[i].icon.sprite=id<0?null:_gear.GetItem(id).icon;
            }
        }
    }
}
