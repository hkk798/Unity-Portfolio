using Game.Model;
using Game.System;
using UnityEngine;

namespace Game.View
{
    // 主攻击结束后再选目标，避免在原技能遍历 Active 时同步删除其他怪物。
    internal sealed class RelicAttacks
    {
        readonly CombatSystem _combat;
        readonly PlayerMoveView _player;
        readonly MonsterSpawnerView _spawner;
        readonly MonsterModel[] _visited=new MonsterModel[4]; // 起点 + 最多三跳
        CombatVfx Fx => _player.Fx;
        float Unit => _player.Unit;
        RelicSystem Gear => _combat.Relics;

        public RelicAttacks(CombatSystem combat,PlayerMoveView player,MonsterSpawnerView spawner)
        {
            _combat=combat;
            _player=player;
            _spawner=spawner;
        }

        MonsterView Nearest(Vector2 from,float range,int count)
        {
            float best=range*range;
            MonsterView chosen=null;
            var mobs=_spawner.Active;
            for(int i=0;i<mobs.Count;i++)
            {
                var candidate=mobs[i];
                if (!candidate || candidate.Model.IsDead) continue;
                bool seen=false;
                for(int j=0;j<count;j++)
                    if(_visited[j]==candidate.Model) {seen=true;break;}
                if(seen) continue;
                float distance=((Vector2)candidate.transform.position-from).sqrMagnitude;
                if(distance>best)continue;
                best=distance;
                chosen=candidate;
            }
            return chosen;
        }

        public void Shot(Vector2 at,MonsterModel victim,bool powered,bool critical)
        {
            if(critical && Gear.Has(Relic.Split)) Shards(at,2,victim);
            if(critical && Gear.Has(Relic.Ignite))
            {
                RelicBursts.Blast(Fx,at,1.55f*Unit,RelicBursts.Ember);
                Splash(at,1.55f,.58f);
            }
            if(powered) Chain(Relic.Coil,at,victim);
        }

        public void Chain(Relic source,Vector2 at,MonsterModel origin=null)
        {
            int hops=Gear.Jumps(source);
            if(hops==0) return;
            _visited[0]=origin;
            for(int hop=1;hop<=hops;hop++)
            {
                var next=Nearest(at,5.5f*Unit,hop);
                if(!next) break;
                var end=(Vector2)next.transform.position;
                _visited[hop]=next.Model;
                RelicBursts.Lightning(Fx,at,end,Unit,hop);
                _combat.Secondary(next.Model,.72f);
                at=end;
            }
            if(Gear.Overload)
            {
                RelicBursts.Blast(Fx,at,1.45f*Unit,RelicBursts.Arc);
                Splash(at,1.45f,.55f);
            }
        }

        public void Shards(Vector2 at,int count,MonsterModel origin=null)
        {
            _visited[0]=origin;
            for(int i=1;i<=count;i++)
            {
                var target=Nearest(at,7*Unit,i);
                if(!target) break;
                _visited[i]=target.Model;
                Vector2 dir=((Vector2)target.transform.position-at).normalized;
                Fx.Shot().Launch(Fx,at,Unit,_player,dir,target,_combat,false,false,.68f);
                Fx.Emit(20,at+dir*.4f*Unit,new Vector2(.95f,.18f)*Unit,SproutArt.Gold,.21f,
                    SproutArt.Angle(dir),-.6f,dir*Unit*3);
                Fx.Play(Sound.Pulse);
            }
        }

        public void Guard(Vector2 at)
        {
            Gear.GuardPulse();
            if(Gear.Has(Relic.Remedy)) RelicBursts.Heal(Fx,at,Unit);
            if(!Gear.Thorns)return;
            RelicBursts.Bloom(Fx,at,Unit*2.7f,false);
            Splash(at,2.7f,1.65f);
        }

        void Splash(Vector2 at,float radius,float power)
        {
            var mobs=_spawner.Active;
            float r=radius*Unit;
            for(int i=mobs.Count-1;i>=0;i--)
            {
                var target=mobs[i];
                if(((Vector2)target.transform.position-at).sqrMagnitude<=r*r)
                    _combat.Secondary(target.Model,power);
            }
        }
    }
}
