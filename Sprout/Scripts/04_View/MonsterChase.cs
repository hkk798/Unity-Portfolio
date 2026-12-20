using UnityEngine;
using static Game.View.SproutArt;

namespace Game.View
{
    public enum MonsterKind { Chomper=1, Ram, Spore }

    public sealed class MonsterChase : MonoBehaviour
    {
        enum Phase { Follow, Windup, Attack, Recover }
        Phase _phase;
        // 场景里的首波实例在 StartGame 后才进入追击状态。
        PlayerMoveView _player;
        [SerializeField] MonsterTouchView _touch;
        [SerializeField] PixelActor _actor;
        [SerializeField] SpriteRenderer _lane, _edge;
        [SerializeField] MonsterKind _kind=MonsterKind.Chomper;
        [SerializeField] bool _elite;
        [SerializeField] SpriteRenderer[] _fanWarnings=global::System.Array.Empty<SpriteRenderer>();
        const float FanSpacing=18;
        [SerializeField] BossController _boss;
        public BossController Boss => _boss;
        public bool Elite => _elite;
        public MonsterKind Kind => _kind;
        Vector2 _start, _end, _aim;
        float _timer, _speed, _windup, _unit;
        bool Ranged => _kind==MonsterKind.Spore;
        bool Heavy => _kind==MonsterKind.Ram;
        Vector2 Pos => transform.position;

        public void Init(PlayerMoveView player, float speed)
        {
            _actor.Reset((int)_kind);
            _player=player;
            _phase=Phase.Follow;
            _timer=.46f;
            if (!_player) return;
            _unit=_player.Unit;
            if(_boss) _boss.Begin(player,GetComponent<MonsterView>().Model,speed);
            if (_elite) speed*=.88f;
            _speed=speed*_unit*(Heavy?.23f:Ranged?.26f:.34f);
            _windup=Heavy?.77f:Ranged?.65f:.39f;
            _lane.enabled=_edge.enabled=false;
            foreach(var ray in _fanWarnings) ray.enabled=false;
            _player.Fx.Emit(22,Pos,Vector2.one*_unit*1.6f,Danger,.43f,0,-.5f,default,-2);
        }

        internal void Hurt(bool fatal,float damage,bool critical)
        {
            if (!_player) return;
            _actor.Hit();
            _player.Fx.Damage(Pos,_unit,damage,critical);
            _player.Fx.Burst(Pos,_unit,fatal?Danger:Gold,fatal);
        }

        void Warn(Vector2 delta)
        {
            _phase=Phase.Windup;
            _timer=_windup;
            _start=Pos;
            _aim=delta.sqrMagnitude>.0001f?delta.normalized:Vector2.right;
            float length=Heavy?4.8f:Ranged?9:1.25f;
            _end=Ranged?Pos+_aim*length*_unit:_player.InsideArena(Pos+_aim*length*_unit);
            _lane.enabled=_edge.enabled=true;
            _lane.color=new Color(1,.22f,.1f,.16f);
            var scale=transform.lossyScale;
            _lane.transform.position=(_start+_end)*.5f;
            _lane.transform.rotation=Quaternion.Euler(0,0,Angle(_aim));
            _lane.transform.localScale=new Vector3(Vector2.Distance(_start,_end)/scale.x,
                _unit*(Ranged?.18f:Heavy?1.65f:1.48f)/scale.y,1);
            for(int i=0;i<_fanWarnings.Length;i++)
            {
                var ray=_fanWarnings[i];
                float angle=(i<2?i-2:i-1)*FanSpacing;
                var rotation=Quaternion.Euler(0,0,angle);
                ray.transform.position=(Vector3)_start+rotation*(Vector3)((_end-_start)*.5f);
                ray.transform.rotation=rotation*_lane.transform.rotation;
                ray.transform.localScale=_lane.transform.localScale;
                ray.color=_lane.color;
                ray.enabled=true;
            }
            _edge.transform.position=Ranged?_start+delta:_end;
            _edge.transform.localScale=Vector3.one*_unit*(Ranged?1.12f:Heavy?1.7f:1.52f)/scale.x;
            _edge.color=Danger;
            _touch.Arm();
        }

        void Update()
        {
            if (!_player || Time.timeScale<=0) return;
            float dt=Time.deltaTime;
            if (_boss)
            {
                _boss.Tick(dt);
                _actor.Animate(dt,_player.transform.position.x-transform.position.x,_boss.Walking,_boss.Charge);
                return;
            }
            _timer-=dt;
            Vector2 delta=(Vector2)_player.transform.position-Pos;
            float distance=delta.magnitude/_unit;
            bool walking=false;
            float charge=0;
            switch (_phase)
            {
                case Phase.Follow:
                    float range=Heavy?3.9f:Ranged?7:1.42f;
                    if (distance<=range && _timer<=0) Warn(delta);
                    else if (distance>range || (Ranged && distance<3))
                    {
                        float step=_speed*dt*(distance<3?-1:1);
                        if (!Ranged) step=Mathf.Abs(step);
                        transform.position=_player.InsideArena(Pos+delta.normalized*step);
                        walking=true;
                    }
                    break;
                case Phase.Windup:
                    charge=Mathf.Clamp01(1-_timer/_windup);
                    _lane.color=new Color(1,.22f,.1f,.16f+.28f*charge);
                    foreach(var ray in _fanWarnings) ray.color=_lane.color;
                    if (_timer>0) break;
                    _lane.enabled=_edge.enabled=false;
                    foreach(var ray in _fanWarnings) ray.enabled=false;
                    if (Ranged)
                    {
                        _player.Fx.Burst(Pos,_unit*.7f,Danger);
                        _player.Fx.Play(Sound.Spore);
                        int rays=_elite?2:0;
                        for(int i=-rays;i<=rays;i++)
                        {
                            Vector2 direction=Quaternion.Euler(0,0,FanSpacing*i)*_aim;
                            _player.Fx.Shot(true).Launch(_player.Fx,Pos,_unit,_player,direction,null,null,false,false);
                        }
                        Recover();
                    }
                    else
                    {
                        _player.Fx.Play(Sound.Ram);
                        _phase=Phase.Attack;
                        _timer=Heavy?.36f:.16f;
                        _player.Fx.Emit(19,Pos+_aim*_unit*.64f,Vector2.one*_unit*1.4f,
                            Heavy?Gold:Danger,.21f,Angle(_aim)-45);
                    }
                    break;
                case Phase.Attack:
                    Vector2 next=Vector2.Lerp(_start,_end,1-_timer/(Heavy?.36f:.16f));
                    _touch.Sweep(_player,Pos,next,Heavy);
                    if (Heavy) _player.Fx.Emit(17,Pos,Vector2.one*_unit*.36f,Gold,.18f,45,-.9f);
                    transform.position=next;
                    if (_timer<=0) Recover();
                    break;
                case Phase.Recover:
                    if (_timer<=0) _phase=Phase.Follow;
                    break;
            }
            _actor.Animate(dt,_phase==Phase.Follow?delta.x:_aim.x,walking,charge);
        }
        void Recover()
        {
            _timer=_elite?1.12f:Heavy?1.14f:Ranged?1.65f:.7f;
            _phase=Phase.Recover;
        }
    }
}
