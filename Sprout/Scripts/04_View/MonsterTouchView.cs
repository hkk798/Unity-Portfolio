using UnityEngine;

namespace Game.View
{
    // 只有扑咬、冲锋的有效帧能打中玩家。一次攻击只结算一次。
    public sealed class MonsterTouchView : MonoBehaviour
    {
        [SerializeField] float _attack=10f;
        bool _spent;
        public void Arm() => _spent=false;
        public void Sweep(PlayerMoveView player, Vector2 from, Vector2 to, bool heavy)
        {
            if (_spent || SproutArt.LineDistance(player.transform.position,from,to)>
                player.Unit*(heavy?.85f:.76f)) return;
            _spent=true;
            player.ReceiveHit(_attack*(heavy?1.5f:1));
        }
    }
}
