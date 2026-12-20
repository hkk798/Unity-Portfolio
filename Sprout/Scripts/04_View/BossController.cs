using UnityEngine;
using Game.Model;
using static Game.View.SproutArt;

namespace Game.View
{
    public enum BossKind { Grove, Forge, Dusk }
    public enum BossMove { Roots, Pulse, Charge, Fault, Spores, Beams }

    // The MonsterChase clock drives this state machine. The locked zones never follow the player.
    public sealed class BossController : MonoBehaviour
    {
        enum State { Approach, Warning, Rush, Recover }
        [SerializeField] BossKind _kind;
        [SerializeField] string _title;
        [SerializeField] BossWarning _warning;
        [SerializeField,Min(.3f)] float _windup=1.2f;
        [SerializeField,Min(.2f)] float _wait=1f;
        [SerializeField,Min(1)] float _power=20;
        readonly DangerZone[] _zones=new DangerZone[12];
        State _state;
        MonsterModel _model;
        PlayerMoveView _hero;
        float _left,_span,_unit,_speed;
        int _count,_turn;
        bool _hit,_enraged;
        Vector2 _aim;
        public string Title => _title;
        public bool Walking => _state==State.Approach || _state==State.Rush;
        public float Charge => _state==State.Warning?Mathf.Clamp01(1-_left/_span):0;
        public bool Warning => _state==State.Warning;
        public bool Enraged => _enraged;
        public BossMove Move { get; private set; }
        public int Casts => _turn;
        public string Hint => !Warning ? (_enraged?"狂怒阶段":"寻找破绽") : Move switch
        {
            BossMove.Roots=>"根刺丛生   ·   离开标记",
            BossMove.Pulse=>"年轮震荡   ·   躲进内圈或撤离",
            BossMove.Charge=>"熔岩冲撞   ·   横向闪避",
            BossMove.Fault=>"地脉断裂   ·   离开交点",
            BossMove.Spores=>"孢子齐射   ·   穿过间隙",
            _=>"暮光射线   ·   避开光带"
        };
        public Color Tint => _kind switch
        {
            BossKind.Grove=>new Color32(184,245,73,255),
            BossKind.Forge=>new Color32(255,116,42,255),
            _=>new Color32(225,111,255,255)
        };
        Vector2 Pos => transform.position;
        Vector2 Player => _hero.transform.position;
        CombatVfx Fx => _hero.Fx;

        public void Begin(PlayerMoveView hero,MonsterModel model,float speed)
        {
            _hero=hero; _model=model; _unit=hero.Unit;
            _speed=speed*.25f*_unit;
            _state=State.Approach;
            _left=.85f;
            _turn=0;
            _enraged=false;
            Fx.Play(Sound.Wave);
            Fx.Burst(Pos,_unit*1.7f,Tint,true);
        }

        void OnDisable() { if(_warning) _warning.Hide(); }

        public void Tick(float dt)
        {
            if(dt<=0 || _model.IsDead || _hero==null)return;
            _left-=dt;
            if(_state==State.Approach)
            {
                float stop=_kind==BossKind.Grove?2:4;
                if((Player-Pos).magnitude>stop*_unit)
                    transform.position=_hero.InsideArena(Vector2.MoveTowards(Pos,Player,_speed*dt));
                if(_left<=0) Lock();
            }
            else if(_state==State.Warning)
            {
                if(_left<=0) Strike();
                else _warning.Draw(_zones,_count,Tint,_unit,Charge,false,Move==BossMove.Spores);
            }
            else if(_state==State.Rush)
            {
                var z=_zones[0];
                var next=Vector2.Lerp(z.A,z.B,1-_left/.46f);
                if(!_hit && LineDistance(Player,Pos,next)<=z.Radius)
                {
                    _hit=true;
                    _hero.ReceiveHit(_power*1.1f);
                }
                Fx.Emit(17,Pos,Vector2.one*_unit*.83f,Tint,.23f,45,-.95f);
                transform.position=next;
                // Rebase the world-locked lane as the boss moves beneath its mesh.
                _warning.Draw(_zones,_count,Tint,_unit,1,true);
                if(_left<=0)
                {
                    Fx.Burst(Pos,_unit*1.4f,Tint,true);
                    Recover();
                }
            }
            else if(_left<=0)
            {
                _warning.Hide();
                _state=State.Approach;
                _left=_wait*(_enraged?.68f:1);
            }
        }

        void Lock()
        {
            if (!_enraged && _model.Hp<=_model.MaxHp*.5f)
            {
                _enraged=true;
                Fx.Burst(Pos,_unit*2,Tint,true);
            }
            _state=State.Warning;
            _left=_span=_windup*(_enraged?.9f:1);
            _aim=(Player-Pos).normalized;
            if(_aim==Vector2.zero)_aim=Vector2.right;
            _count=0;
            bool alt=(_turn++&1)!=0;
            switch(_kind)
            {
                case BossKind.Grove:
                    Move=alt?BossMove.Pulse:BossMove.Roots;
                    if(alt) _zones[_count++]=new DangerZone(Pos,Pos,5.25f*_unit,1.65f*_unit);
                    else
                    {
                        Circle(Player,1.14f);
                        var step=Vector2.Perpendicular(_aim)*2.68f*_unit;
                        Circle(Player+step,1.16f);Circle(Player-step,1.16f);
                        if(_enraged)Circle(Player+_aim*2.7f*_unit,1.12f);
                    }
                    break;
                case BossKind.Forge:
                    Move=alt?BossMove.Fault:BossMove.Charge;
                    if(alt)
                    {
                        int axes=_enraged?3:2;
                        for(int i=0;i<axes;i++)
                        {
                            Vector2 v=Rotate(Vector2.right,35+180f*i/axes)*8*_unit;
                            Lane(Player-v,Player+v,.54f);
                        }
                    }
                    else Lane(Pos,_hero.InsideArena(Pos+_aim*18*_unit),.96f);
                    break;
                default:
                    Move=alt?BossMove.Beams:BossMove.Spores;
                    int wings=_enraged?3:2;
                    for(int i=-wings;i<=wings;i++)
                    {
                        var dir=Rotate(_aim,i*(alt?29:23));
                        Lane(Pos,Pos+dir*(alt?24:27.6f)*_unit,alt?.47f:.53f);
                    }
                    break;
            }
            _warning.Draw(_zones,_count,Tint,_unit,0,false,Move==BossMove.Spores);
            Fx.Play(Sound.Rush);
        }
        static Vector2 Rotate(Vector2 v,float deg) => Quaternion.Euler(0,0,deg)*v;
        void Circle(Vector2 p,float radius) => _zones[_count++]=new DangerZone(p,p,radius*_unit);
        void Lane(Vector2 a,Vector2 b,float radius) => _zones[_count++]=new DangerZone(a,b,radius*_unit);

        void Strike()
        {
            _warning.Draw(_zones,_count,Tint,_unit,1,true,Move==BossMove.Spores);
            if(Move==BossMove.Charge)
            {
                _state=State.Rush;_hit=false;_left=.46f;
                Fx.Play(Sound.Ram);
                return;
            }
            bool inside=false;
            for(int i=0;i<_count;i++)
            {
                var z=_zones[i];
                if(Move==BossMove.Spores)
                {
                    Fx.Shot(true).Launch(Fx,Pos,_unit,_hero,(z.B-z.A).normalized,null,null,false,false,
                        hostilePower:_power*.72f);
                    continue;
                }
                inside|=z.Contains(Player);
                if(z.Round)
                {
                    int count=z.Inner>0?24:10;
                    for(int j=0;j<count;j++)
                    {
                        Vector2 dir=Rotate(Vector2.up,360f*j/count);
                        Fx.Emit(20,z.A+dir*z.Radius*.77f,new Vector2(.83f,.31f)*_unit,
                            j%2==0?Tint:Color.white,.44f,Angle(dir),-.6f,dir*_unit*2.4f);
                    }
                }
                else
                {
                    var mid=(z.A+z.B)*.5f;
                    Fx.Emit(17,mid,new Vector2((z.B-z.A).magnitude,z.Radius*1.5f),Tint,.34f,Angle(z.B-z.A));
                    Fx.Emit(17,mid,new Vector2((z.B-z.A).magnitude,.17f*_unit),Color.white,.21f,Angle(z.B-z.A));
                    for(int j=1;j<13;j++)
                        Fx.Emit(7,Vector2.Lerp(z.A,z.B,j/13f),Vector2.one*.54f*_unit,Tint,.31f,j*41,-.85f);
                }
            }
            Fx.Play(Move==BossMove.Spores?Sound.Spore:Move==BossMove.Beams?Sound.Laser:Sound.Nova);
            if(inside)_hero.ReceiveHit(_power);
            Recover();
        }

        void Recover() { _left=.28f; _state=State.Recover; }
    }
}
