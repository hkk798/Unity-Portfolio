using UnityEngine;
using UnityEngine.EventSystems;
using Game.Model;
using Game.System;
using static Game.View.SproutArt;

namespace Game.View
{
    public class PlayerMoveView : MonoBehaviour
    {
        [SerializeField] float _worldScale=1f;
        [SerializeField] Camera _camera;
        static readonly KeyCode[] Keys = { KeyCode.Q,KeyCode.W,KeyCode.E,KeyCode.R,KeyCode.D,KeyCode.F };
        PlayerModel _player;
        CombatSystem _combat;
        RelicAttacks _relics;
        internal void ShotEffects(Vector2 at,MonsterModel victim,bool powered,bool critical)
            => _relics.Shot(at,victim,powered,critical);
        MonsterSpawnerView _spawner;
        [Header("角色与场景资源")]
        [SerializeField] PixelActor _actor;
        [SerializeField] SpriteRenderer _gun, _guard, _ground, _marker;
        [SerializeField] CombatVfx _effects;
        [SerializeField] SkillTuning _tuning;
        bool _echoPending, _riftPending;
        int _meteorCount;
        float _meteorTimer;
        Vector2 _aim=Vector2.right, _destination, _dashStart, _dashEnd, _nova;
        float _recoil, _lastHp, _dashLeft, _novaLeft, _invulnerable;
        bool _moving;
        public float Unit { get; private set; }
        public CombatVfx Fx => _effects;
        public SkillSystem Skills => _combat.Skills;
        Vector2 Position => transform.position;

        public void Init(PlayerModel player, CombatSystem combat, MonsterSpawnerView spawner)
        {
            _player=player;
            _combat=combat;
            _relics=new RelicAttacks(combat,this,spawner);
            _spawner=spawner;
            if (!_camera) _camera=Camera.main;
            Unit=Mathf.Abs(transform.lossyScale.x);
            _tuning.Apply(Skills);
            _actor.Reset(0);
            _guard.enabled=_marker.enabled=false;
            FitArena();
            Pose(0,false);
            _player.OnHpChanged+=OnHpChanged;
            _lastHp=_player.Hp;
        }

        float _incomingDamage=1;
        public void SetStage(Color tint,float damage)
        {
            _incomingDamage=damage;
            _ground.color=tint;
        }

        void FitArena()
        {
            float h=_camera.orthographicSize*2;
            _ground.transform.position=(Vector2)_camera.transform.position;
            _ground.transform.localScale=new Vector3(h*_camera.aspect/512,h/288,1);
        }

        internal Vector2 InsideArena(Vector2 pos)
        {
            Vector2 center=_camera.transform.position;
            float half=_camera.orthographicSize;
            float x=Mathf.Max(0,half*_camera.aspect-Unit*.8f);
            return center+new Vector2(Mathf.Clamp(pos.x-center.x,-x,x),
                Mathf.Clamp(pos.y-center.y,-half*.7f,half-Unit*.85f));
        }

        void OnDestroy()
        {
            if (_player!=null) _player.OnHpChanged-=OnHpChanged;
        }

        void Update()
        {
            if (_player==null || _player.IsDead || Time.timeScale<=0) return;
            float dt=Time.deltaTime;
            _player.Battle.Tick(dt);
            Skills.Tick(dt);
            _combat.Relics.Tick(dt);
            if(_echoPending && Skills.GuardTime<=0)
            {
                _echoPending=false;
                Wave(Position,_tuning.echoRadius,_tuning.guard*1.5f,Mint,true);
                _relics.Guard(Position);
                Fx.Play(Sound.Barrier);
            }
            if (_meteorCount>0 && (_meteorTimer-=dt)<=0)
            {
                _meteorTimer=.19f;
                _meteorCount--;
                Vector2 at=_nova+(Vector2)(Quaternion.Euler(0,0,90+120*_meteorCount)*Vector2.right)*Unit*2.4f;
                Wave(at,_tuning.meteorRadius,_tuning.nova*.43f,Gold,true);
                _relics.Shards(at,_combat.Relics.MeteorShards(true));
                Fx.Play(Sound.Nova);
            }
            _invulnerable-=dt;
            _recoil=Mathf.Max(0,_recoil-dt);
            FitArena();
            Vector2 cursor=_camera.ScreenToWorldPoint(Input.mousePosition);
            bool overUi=EventSystem.current && EventSystem.current.IsPointerOverGameObject();
            if (!overUi && _recoil<=0 && (cursor-Position).sqrMagnitude>.01f) _aim=(cursor-Position).normalized;
            if (!overUi && Input.GetMouseButtonDown(1))
            {
                _destination=InsideArena(cursor);
                _moving=true;
                Fx.Emit(22,_destination,Vector2.one*Unit*.9f,Mint,.32f,0,-.65f);
            }
            for(int i=0;i<Keys.Length;i++)
                if (Input.GetKeyDown(Keys[i])) Cast((Skill)(i+1),cursor);

            if (!overUi && Input.GetMouseButton(0) && _dashLeft<=0) Shoot(cursor);
            if (_dashLeft>0)
            {
                _dashLeft=Mathf.Max(0,_dashLeft-dt);
                transform.position=Vector2.Lerp(_dashStart,_dashEnd,1-_dashLeft/.15f);
                if(_dashLeft<=0)
                {
                    if(_riftPending) _relics.Chain(Relic.Conductor,_dashStart);
                    _relics.Chain(Relic.Conductor,_dashEnd);
                }
                if(_dashLeft<=0 && _riftPending)
                {
                    _riftPending=false;
                    Wave(_dashStart,_tuning.riftRadius,_tuning.dash*.7f,Violet,true);
                    Wave(_dashEnd,_tuning.riftRadius,_tuning.dash*.7f,Violet,true);
                    Fx.Play(Sound.Laser);
                }
                Fx.Emit(0,Position,Vector2.one*Unit,Violet*.72f,.15f,0,-.25f,default,2);
            }
            else if (_moving)
            {
                float speed=_player.Stats.Get(StatType.MoveSpeed)*_worldScale;
                transform.position=Vector2.MoveTowards(Position,_destination,speed*dt);
                if (Vector2.Distance(Position,_destination)<.01f) _moving=false;
            }
            transform.position=InsideArena(Position);
            Pose(dt,_moving);
            if (_novaLeft>0)
            {
                _novaLeft-=dt;
                _marker.transform.Rotate(0,0,dt*180);
                if (_novaLeft<=0)
                {
                    _marker.enabled=false;
                    Wave(_nova,_tuning.novaRadius,_tuning.nova,Gold);
                    _relics.Shards(_nova,_combat.Relics.MeteorShards(false));
                    Fx.Play(Sound.Nova);
                    if(Skills.Has(SkillMorph.Meteor)) { _meteorCount=3; _meteorTimer=.19f; }
                    Fx.Emit(20,_nova+Vector2.up*Unit*3,new Vector2(7,1.6f)*Unit,Color.white,.25f,90,-.8f);
                }
            }
        }

        void Pose(float dt,bool walking)
        {
            _actor.Animate(dt,_aim.x,walking,0);
            _gun.flipY=_aim.x<0;
            _gun.transform.localScale=Vector3.one*.71f;
            _gun.transform.localPosition=_aim*(.59f-_recoil)+Vector2.down*.13f;
            _gun.transform.localRotation=Quaternion.Euler(0,0,Angle(_aim));
            bool rescue=_combat.Relics.Protection>0;
            _guard.enabled=Skills.GuardTime>0 || rescue;
            _guard.transform.localScale=Vector3.one*(1.52f+.08f*Mathf.Sin(Time.time*18));
            _guard.color=rescue?RelicBursts.Leaf:Mint;
        }

        internal void Shoot(Vector2 cursor)
        {
            if (!_spawner) return;
            MonsterView target=null;
            float best=float.PositiveInfinity;
            foreach(var mob in _spawner.Active)
            {
                float d=((Vector2)mob.transform.position-cursor).sqrMagnitude;
                if (d<best) { best=d; target=mob; }
            }
            if (!target || !Skills.TryFire(out bool powered)) return;
            _aim=((Vector2)target.transform.position-Position).normalized;
            if (_aim==Vector2.zero) _aim=Vector2.right;
            _recoil=.13f;
            Vector2 muzzle=Position+_aim*Unit*.76f+Vector2.down*Unit*.13f;
            Fx.Emit(18,muzzle,Vector2.one*Unit*.8f,powered?Gold:Mint,.12f,Angle(_aim),-.85f);
            Fx.Play(Sound.Pulse);
            Fx.Shot().Launch(Fx,muzzle,Unit,this,_aim,target,_combat,powered,
                _combat.Relics.ResolveCrit(powered,Random.value<_player.Stats.Get(StatType.CritChance)));
        }

        public void ReceiveHit(float raw)
        {
            if ((_spawner && _spawner.BossDefeated) || _player.IsDead || Time.timeScale<=0 || _invulnerable>0 || _dashLeft>0) return;
            if (Skills.GuardTime>0) Fx.Burst(Position,Unit,Mint);
            if (_combat.DamagePlayer(raw*_incomingDamage))
                RelicBursts.Bloom(Fx,Position,1.46f*Unit,true);
        }

        void OnHpChanged()
        {
            if (_player.Hp<_lastHp && Time.timeScale>0)
            {
                _invulnerable=.32f;
                _actor.Hit();
                Fx.Damage(Position,Unit,_lastHp-_player.Hp,false,true);
                Fx.Burst(Position,Unit,Danger);
            }
            _lastHp=_player.Hp;
        }

        internal void CastFromBar(Skill skill)
        {
            Vector2 target=Position+_aim*Unit*4;
            if (skill==Skill.Nova && _spawner && _spawner.AliveCount>0)
            {
                float best=float.PositiveInfinity;
                foreach (var mob in _spawner.Active)
                {
                    float d=Vector2.Distance(Position,mob.transform.position);
                    if (d<best) { best=d; target=mob.transform.position; }
                }
            }
            Cast(skill,target);
        }

        public bool Cast(Skill skill,Vector2 cursor)
        {
            if (Time.timeScale<=0 || _dashLeft>0 || !Skills.TryCast(skill)) return false;
            Vector2 dir=(cursor-Position).normalized;
            if (dir==Vector2.zero) dir=_aim;
            switch(skill)
            {
                case Skill.Volley:
                    _aim=dir;
                    _recoil=.15f;
                    Fx.Play(Sound.Laser);
                    FireFan(dir,Skills.Has(SkillMorph.Prism)?2:1);
                    break;
                case Skill.Guard:
                    _echoPending=Skills.Has(SkillMorph.Echo);
                    Fx.Play(Sound.Barrier);
                    Wave(Position,1.8f,_tuning.guard,Mint);
                    _relics.Guard(Position);
                    break;
                case Skill.Dash:
                    _moving=false;
                    Fx.Play(Sound.Rush);
                    _riftPending=Skills.Has(SkillMorph.Rift);
                    _dashStart=Position;
                    _dashEnd=InsideArena(Position+dir*Unit*_tuning.dashRange);
                    _dashLeft=.15f;
                    _combat.Relics.Dash();
                    if (_combat.Relics.ForcedCritTime>0)
                        Fx.Emit(7,_dashEnd,Vector2.one*Unit*1.65f,Gold,.48f,45,-.7f);
                    Beam(_dashStart,_dashEnd,Violet);
                    Strike(_dashStart,_dashEnd,.82f,_tuning.dash);
                    break;
                case Skill.Nova:
                    _nova=InsideArena(cursor);
                    _novaLeft=.58f;
                    _marker.enabled=true;
                    _marker.color=Gold;
                    Place(_marker,_nova,Unit*_tuning.novaRadius*2,Unit*_tuning.novaRadius*2);
                    Fx.Emit(24,_nova,Vector2.one*Unit*_tuning.novaRadius*2,Gold,.58f,0,-.95f,default,-1);
                    break;
                case Skill.Heal:
                    Fx.Play(Sound.Barrier);
                    _combat.HealPlayer(_player.MaxHp*.32f);
                    for(int j=-1;j<2;j++)
                        Fx.Emit(21,Position+new Vector2(j*.42f,.25f)*Unit,Vector2.one*Unit*.38f,
                            new Color(.47f,1,.35f),.62f,0,-.36f,Vector2.up*Unit*(j==0?2:1.3f));
                    break;
                case Skill.Blink:
                    Fx.Play(Sound.Rush);
                    _moving=false;
                    Fx.Burst(Position,Unit,Gold);
                    transform.position=InsideArena(Position+Vector2.ClampMagnitude(cursor-Position,Unit*4.6f));
                    _invulnerable=.28f;
                    Fx.Burst(Position,Unit,Gold);
                    break;
            }
            return true;
        }

        readonly Vector2[] _rays=new Vector2[5];
        void FireFan(Vector2 direction,int spread)
        {
            int count=2*spread+1;
            for(int i=0;i<count;i++)
            {
                Vector2 ray=Quaternion.Euler(0,0,(i-spread)*_tuning.beamAngle)*direction;
                _rays[i]=Position+ray*Unit*_tuning.beamRange;
                Beam(Position,_rays[i],spread==2?Gold:Mint);
            }
            Strike(Position,_rays[0],.56f,_tuning.volley,count);
        }

        void Beam(Vector2 from,Vector2 to,Color color)
        {
            float length=Vector2.Distance(from,to);
            float angle=Angle(to-from);
            Fx.Emit(17,(from+to)*.5f,new Vector2(length,Unit*.16f),color,.19f,angle);
            Fx.Emit(17,(from+to)*.5f,new Vector2(length,Unit*.06f),Color.white,.14f,angle);
            Fx.Emit(7,to,Vector2.one*Unit*.51f,color,.19f,angle,-.85f);
        }

        void Wave(Vector2 at,float radius,float power,Color color,bool augment=false)
        {
            Fx.Burst(at,Unit,color,true);
            Fx.Emit(24,at,Vector2.one*Unit*radius,color,.32f,0,1);
            Fx.Emit(15,at,Vector2.one*Unit*radius*2,new Color(color.r,color.g,color.b,.28f),.24f);
            Strike(at,at,radius,power,augment:augment);
        }

        // 死亡会立即移出列表，倒序遍历。多条射线相交处只结算一次。
        void Strike(Vector2 from,Vector2 to,float width,float power,int rays=1,bool augment=false)
        {
            if (!_spawner) return;
            var mobs=_spawner.Active;
            MonsterModel primary=null;
            Vector2 impact=default;
            for(int i=mobs.Count-1;i>=0;i--)
            {
                var target=mobs[i];
                Vector2 p=target.transform.position;
                float d=LineDistance(p,from,to);
                for(int j=1;j<rays;j++) d=Mathf.Min(d,LineDistance(p,from,_rays[j]));
                if (d>width*Unit) continue;
                if(primary==null) {primary=target.Model; impact=p;}
                // The middle three rays are the base Q. Only additional coverage belongs to Prism.
                bool extra=augment;
                if (rays==5)
                {
                    extra=true;
                    for(int j=1;j<=3;j++)
                        if(LineDistance(p,from,_rays[j])<=width*Unit) { extra=false; break; }
                }
                if(extra) _combat.AugmentHit(target.Model,power);
                else _combat.Hit(target.Model,power,ability:true);
            }
            if (rays>1 && primary!=null) _relics.Chain(Relic.Prism,impact,primary);
            if (primary!=null && _combat.Relics.Has(Relic.Drain))
                RelicBursts.Heal(Fx,Position,Unit*.55f);
        }
    }
}
