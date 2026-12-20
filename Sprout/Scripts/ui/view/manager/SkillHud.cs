using Game.Model;
using Game.System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Game.View
{
    // Skill.prefab 也承载生命条，复用已存在的七个槽和按键标签。
    public sealed class SkillHud : MonoBehaviour
    {
        static readonly string[] Slots={"Slot_Passive","Slot_Q","Slot_W","Slot_E","Slot_R","SlotD","Slot_F"};
        static readonly string[] Tips={
            "蓄能弹    每第三次普攻造成双倍伤害",
            "Q   棱镜齐射    朝指针发射三道贯穿光束",
            "W   折光盾    震击周围敌人，抵挡伤害 1.4 秒",
            "E   星跃    向前突进，伤害沿途敌人",
            "R   天坠    标记落点，短暂延迟后引爆",
            "D   萌芽    回复 32% 最大生命，满血时保留",
            "F   闪移    瞬移到指针方向并短暂无敌"
        };
        static readonly string[] Enhanced={"","Q   棱镜裂变    五束金色贯穿激光",
            "W   余震护盾    护盾结束后再向外震击","E   双生裂隙    起点和落点同时爆炸",
            "R   流星群    主爆炸后追加三次陨星打击"};
        [SerializeField] Image[] _dark, _badges;
        [SerializeField] Text[] _seconds;
        [SerializeField] Text _hint;
        readonly int[] _shown=new int[7];
        PlayerMoveView _player;
        bool EnhancedAt(int i) => i>=1 && i<=4 && _player.Skills.Has((SkillMorph)(1<<(i-1)));

        public void Bind(PlayerMoveView player)
        {
            _player=player;
            var bar=transform.Find("SkillBar");
            for(int i=0;i<Slots.Length;i++)
            {
                _shown[i]=-1;
                int id=i;
                var trigger=bar.Find(Slots[i]).GetComponent<EventTrigger>();
                trigger.triggers.Clear();
                Add(EventTriggerType.PointerEnter,()=>{
                    _hint.text=EnhancedAt(id)?Enhanced[id]:Tips[id];
                    _hint.transform.parent.gameObject.SetActive(true);
                });
                Add(EventTriggerType.PointerExit,()=>_hint.transform.parent.gameObject.SetActive(false));
                if(id>0) Add(EventTriggerType.PointerClick,()=>_player.CastFromBar((Skill)id));
                void Add(EventTriggerType type,UnityEngine.Events.UnityAction action)
                {
                    var e=new EventTrigger.Entry{eventID=type};
                    e.callback.AddListener(data=>{
                        if(type!=EventTriggerType.PointerClick || ((PointerEventData)data).button==PointerEventData.InputButton.Left)
                            action();
                    });
                    trigger.triggers.Add(e);
                }
            }
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!_player) return;
            var state=_player.Skills;
            for(int i=0;i<Slots.Length;i++)
            {
                if(i>=1 && i<=4) _badges[i-1].enabled=EnhancedAt(i);
                var skill=(Skill)i;
                int n=i==0?state.Charge:Mathf.CeilToInt(state.Remaining(skill));
                _dark[i].fillAmount=i==0?(2-n)*.34f:state.Fraction(skill);
                if (_shown[i]==n) continue;
                _shown[i]=n;
                _seconds[i].text=i==0?n+"/2":n==0?"":n.ToString();
            }
        }
    }
}
