using UnityEngine;
using Game.Model;
using Game.System;
using static Game.View.SproutArt;

namespace Game.View
{
    // 追踪弹记录发射时的 Model。池中同一 Transform 再次出生后，旧弹不能命中新怪。
    public sealed class Projectile : MonoBehaviour
    {
        SpriteRenderer _sprite;
        CombatVfx _fx;
        MonsterView _enemy;
        MonsterModel _locked;
        PlayerMoveView _player;
        CombatSystem _combat;
        Vector2 _dir;
        float _speed, _life, _trail, _unit;
        bool _powered, _critical;
        float _shard,_hostilePower;

        internal void Launch(CombatVfx fx, Vector2 from, float unit, PlayerMoveView player,
                             Vector2 direction, MonsterView enemy, CombatSystem combat,
                             bool powered, bool critical, float shard=0,float hostilePower=9)
        {
            _fx=fx;
            _unit=unit;
            _enemy=enemy;
            _locked=enemy ? enemy.Model:null;
            _player=player;
            _combat=combat;
            _dir=direction;
            _powered=powered;
            _critical=critical;
            _shard=shard;
            _hostilePower=hostilePower;
            _speed=unit*(enemy?17:4.6f);
            _life=enemy?3:6;
            _trail=0;
            if (!_sprite) _sprite=GetComponent<SpriteRenderer>();
            _sprite.color=shard>0?RelicBursts.Ember:powered?Gold:Color.white;
            if(shard>0) _speed=unit*12;
            float size=unit*(shard>0?.48f:powered?.87f:.57f);
            Place(_sprite,from,size,size,Angle(_dir));
            gameObject.SetActive(true);
        }

        void Update()
        {
            if (Time.timeScale<=0) return;
            float dt=Time.deltaTime;
            bool friendly=_locked!=null;
            if ((_life-=dt)<=0 || !_player ||
                (friendly && (!_enemy || _enemy.Model!=_locked || _locked.IsDead || !_enemy.isActiveAndEnabled)))
            {
                _fx.Recycle(this,!friendly);
                return;
            }
            Vector2 start=transform.position;
            Vector2 target=friendly?_enemy.transform.position:_player.transform.position;
            if (friendly) _dir=(target-start).normalized;
            Vector2 end=start+_dir*(_speed*dt);
            transform.SetPositionAndRotation(end,Quaternion.Euler(0,0,Angle(_dir)));
            if ((_trail-=dt)<=0)
            {
                _trail=.035f;
                if (_shard>0)
                    _fx.Emit(20,start,new Vector2(.94f,.2f)*_unit,SproutArt.Gold,.17f,Angle(_dir),-.85f);
                else _fx.Emit(17,start,Vector2.one*_unit*.15f,friendly?(_powered?Gold:Mint):Danger,.14f,45,-.9f);
            }
            if (LineDistance(target,start,end)>_unit*(friendly?.4f:.53f)) return;
            if (_shard>0)
            {
                _fx.Burst(target,_unit,RelicBursts.Ember);
                _combat.Secondary(_locked,_shard);
            }
            else if (friendly)
            {
                if (!_critical && _powered) _fx.Burst(target,_unit,Gold,true);
                _combat.Hit(_locked,_powered?2f:1f,_critical);
                _player.ShotEffects(target,_locked,_powered,_critical);
            }
            else _player.ReceiveHit(_hostilePower);
            _fx.Recycle(this,!friendly);
        }
    }
}
