using System;
using UnityEngine;
using Game.Model;

namespace Game.View
{
    /// <summary>
    /// 怪物表现：持有自己的 MonsterModel；死了把"我死了"报给外部，由外部决定回收方式。
    /// 【View 层】不决定"掉多少血"，也不管"尸体怎么回收"。
    ///
    /// ★ 对象池关键：同一个物体被复用时，必须把上一只怪的事件全部解绑再绑新的。
    /// </summary>
    public class MonsterView : MonoBehaviour
    {
        public MonsterModel Model { get; private set; }

        Action<MonsterView> _onDead;
        [SerializeField] SpriteRenderer _hpTrack, _hpFill;
        [SerializeField] MonsterChase _actor;
        public MonsterChase Actor => _actor;

        public void Init(MonsterModel model, Action<MonsterView> onDead)
        {
            // 先解绑上一只怪（复用同一个物体时最容易漏的一步）
            if (Model != null)
            {
                Model.OnDamaged -= HandleHpChanged;
                Model.OnDied -= HandleDied;
            }

            Model = model;
            _onDead = onDead;
            if (_hpTrack) _hpTrack.enabled = _hpFill.enabled = false;

            model.OnDamaged += HandleHpChanged;
            model.OnDied += HandleDied;
        }

        void OnDestroy()
        {
            if (Model == null) return;              // 订阅 / 取消必须配对
            Model.OnDamaged -= HandleHpChanged;
            Model.OnDied -= HandleDied;
        }

        void HandleHpChanged(float damage, bool critical)
        {
            _actor.Hurt(Model.IsDead, damage, critical);
            if (Model.IsDead || _actor.Boss) return;
            _hpTrack.enabled = _hpFill.enabled = true;
            float width = .8f * Model.Hp / Model.MaxHp;
            _hpFill.transform.localScale = new Vector3(width,.065f,1);
            _hpFill.transform.localPosition = new Vector3((width-.8f)/2,_hpTrack.transform.localPosition.y,0);
        }

        void HandleDied()
        {
            // 先解绑：这个物体马上要回池子，旧 Model 不该再打到它
            Model.OnDamaged -= HandleHpChanged;
            Model.OnDied -= HandleDied;

            if (_onDead != null) _onDead(this);     // 交回池子（View 不需要知道池子的存在）
            else Destroy(gameObject);               // 没接线就退回旧行为，至少不会卡在半死状态
        }
    }
}
