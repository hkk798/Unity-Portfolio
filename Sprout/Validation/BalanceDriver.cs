// Used only in BalanceLab. See prepare_balance.py. No scene or asset is saved.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using Game.Model;
using Game.System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Obj = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Game.View
{
    public static class BalanceDriver
    {
        public const float Dt = 1f/30;
        public static bool Active;
        public static int Seed;
        public static readonly List<Projectile> Live = new();
        static global::System.Random rolls;
        public static float Crit() => (float)rolls.NextDouble();

        static readonly string[] Names = { "storm","ember","grove","mix","bare" };
        static readonly int[][] Items = {
            new[]{0,1,4,2,3,5}, new[]{2,3,5,0,1,4}, new[]{6,7,8,0,1,4},
            new[]{0,1,2,3,6,7}, Array.Empty<int>() };
        static readonly string[] Order = {
            "prism atk_flat rift glass_cannon as_fast echo meteor lifesteal crit_up crit_dmg hp_big move_fast",
            "atk_flat meteor as_fast crit_dmg glass_cannon prism rift lifesteal echo crit_up hp_big move_fast",
            "echo atk_flat prism rift as_fast glass_cannon meteor crit_up crit_dmg lifesteal hp_big move_fast",
            "atk_flat prism echo as_fast glass_cannon rift meteor lifesteal crit_dmg crit_up hp_big move_fast",
            "atk_flat prism echo as_fast glass_cannon rift meteor lifesteal crit_dmg crit_up hp_big move_fast" };
        static ExpeditionBook book;
        static EquipmentCatalog catalog;
        static AugmentData[] cards;
        static MonsterSpawnerView original,spawn;
        static PlayerMoveView source;
        static PlayerModel player;
        static int frame,policy;
        static float nextMove, nextCommand;
        static MonsterView target;
        static Vector2 lastClick;
        static string challenge;
        public static string Omit;
        static int hits;
        static float loss;
        internal static void Lost(float damage) { hits++; loss+=damage; }
        static T Asset<T>(string name) where T:Obj =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/Battle/Configs/"+name+".asset");

        public static void Run()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Active=true;
            Time.timeScale=1;
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            Camera.main.aspect=16f/9;
            original=Obj.FindObjectOfType<MonsterSpawnerView>();
            source=Obj.FindObjectOfType<PlayerMoveView>();
            book=Asset<ExpeditionBook>("Expeditions");
            catalog=Asset<EquipmentCatalog>("Equipment");
            cards=Asset<BattleDeck>("HexDeck").Catalog();
            var args=File.ReadAllText("benchmark.txt").Trim().Split(' ');
            int count=int.Parse(args[0]),start=int.Parse(args[1]);
            challenge=args[2];
            using var csv=new StreamWriter("runs.csv");
            csv.WriteLine("seed,policy,stage,difficulty,build,win,wave,seconds,hp,minHp,loss,hits,peak,level,income,left,items,thirdWave,thirdSec,sixthWave,sixthSec,choices,bossSeconds,bossCasts,bossLife,bossTaken,shot,skill,gear,augment,healing,kills");
            foreach(int mode in new[]{0,1,2})
            for(int stage=0;stage<3;stage++)
            for(int diff=0;diff<3;diff++)
            {
                if(challenge!="normal")continue;
                for(int build=0;build<Names.Length;build++)
                for(int s=0;s<count;s++) Sim(csv,start+s,mode,stage,diff,build);
                csv.Flush();
                Debug.Log($"BENCH {mode} {stage} {diff}");
            }
            csv.Flush();
            using var audit=new StreamWriter("ablation.csv");
            audit.WriteLine("focus,disabled,seed,policy,stage,difficulty,build,win,wave,seconds,hp,minHp,loss,hits,peak,level,income,left,items,thirdWave,thirdSec,sixthWave,sixthSec,choices,bossSeconds,bossCasts,bossLife,bossTaken,shot,skill,gear,augment,healing,kills");
            if(args.Length>3 && args[3]=="boss") {Debug.Log("BENCH DONE");return;}
            foreach(var card in cards)
            {
                // Both arms put the same card first. A new level must actually offer it.
                challenge=card.Id;
                for(int off=0;off<2;off++)
                {
                    Omit=off==0?null:card.Id;
                    for(int mode=0;mode<=2;mode+=(args.Length>3 && args[3]=="all"?1:2))
                    for(int b=0;b<4;b++)
                    for(int j=0;j<Math.Min(count,6);j++)
                    {
                        audit.Write($"{card.Id},{off},");
                        Sim(audit,start+j,mode,2,2,b);
                    }
                }
                audit.Flush();
            }
            Omit=null;
            Debug.Log("BENCH DONE");
        }

        // Re-aim periodically. Walk short arcs rather than reading the attack state or enemy RNG.
        public static void Controls(PlayerMoveView hero,bool ready)
        {
            float t=frame*Dt;
            Vector2 pos=hero.transform.position;
            float u=hero.Unit;
            if(t>=nextCommand)
            {
                nextCommand=t+(policy==0?.75f:policy==1?.4f:.6f);
                target=null;
                float distance=float.PositiveInfinity;
                foreach(var m in spawn.Active)
                {
                    float d=Vector2.Distance(m.transform.position,pos)/u;
                    if(d>=distance)continue;
                    distance=d;target=m;
                }
                if(target)
                {
                    lastClick=target.transform.position;
                    if(player.Hp<player.MaxHp*.55f)hero.Cast(Skill.Heal,pos);
                    if(distance<1.8f)hero.Cast(Skill.Guard,pos);
                    else if(distance<9.7f)hero.Cast(Skill.Volley,lastClick);
                    if(spawn.AliveCount>=3 || target.Actor.Elite)hero.Cast(Skill.Nova,lastClick);
                    if(policy==1 && distance<2.2f && hero.Skills.GuardTime<=0)
                        hero.Cast(Skill.Dash,lastClick);
                }
            }
            if(policy!=0 && ready && t>=nextMove && spawn.AliveCount>0)
            {
                nextMove=t+(policy==1?2.4f:3.4f);
                float a=t*.78f+Seed;
                var to=(Vector2)Camera.main.transform.position+u*new Vector2(5*Mathf.Cos(a),3.5f*Mathf.Sin(a));
                hero.Walk(policy==1?to:Vector2.MoveTowards(pos,to,2.8f*u));
            }
            if(ready && target && spawn.AliveCount>0 && (policy==1 || frame%60<(policy==0?41:50)))
                hero.Shoot(lastClick);
        }

        static void Sim(StreamWriter csv,int seed,int mode,int stage,int diff,int build)
        {
            Seed=seed;
            Random.InitState(seed);
            rolls=new global::System.Random(seed+2000);
            policy=mode;
            var hero=Obj.Instantiate(source);
            spawn=Obj.Instantiate(original);
            spawn.CopyOpening();
            var profile=book.difficulties[diff];
            player=new PlayerModel(new PlayerStats());
            var gear=new EquipmentSystem(player,catalog.items);
            var combat=new CombatSystem(player,new LevelSystem(player),gear.Relics);
            var aug=new AugmentSystem(player,cards);
            hero.Init(player,combat,spawn);
            hero.SetStage(Color.white,profile.damage);
            spawn.SetChaseTarget(hero.transform);
            spawn.Init(book.stages[stage].plan,profile);
            spawn.SetAutoSpawn(true);
            player.AddGold(book.startingGold);
            nextCommand=mode==0?.65f:.35f;
            nextMove=1.3f;
            target=null;
            bool won=false;
            int started=-1;
            float priorLoss=0;
            spawn.Cleared+=()=>won=true;
            int peak=0,spent=0,purchased=0,w3=0,w6=0,level=1;
            float t3=0,t6=0,low=1;
            hits=0;loss=0;
            player.OnHpChanged+=()=>{
                low=Mathf.Min(low,player.Hp/player.MaxHp);
            };
            var choices=new List<string>();
            var priority=new List<string>(Order[build].Split(' '));
            if(challenge!="normal") {priority.Remove(challenge);priority.Insert(0,challenge);}
            for(frame=0;frame<30*300&&!won&&!player.IsDead;frame++)
            {
                if(frame%30==0)
                    while(purchased<Items[build].Length && gear.Buy(Items[build][purchased]))
                    {
                        spent+=catalog.items[Items[build][purchased++]].price;
                        if(purchased==3){w3=spawn.WaveNumber;t3=frame*Dt;}
                        if(purchased==6){w6=spawn.WaveNumber;t6=frame*Dt;}
                    }
                spawn.RunStep();
                if(started<0 && spawn.Boss) {started=frame;priorLoss=loss;}
                if(won)break;
                peak=Math.Max(peak,spawn.AliveCount);
                hero.RunStep();
                for(int i=0;i<spawn.Active.Count&&!player.IsDead;i++)spawn.Active[i].Actor.RunStep();
                for(int i=Live.Count-1;i>=0&&!player.IsDead;i--)
                {
                    var shot=Live[i];
                    shot.RunStep();
                    if(!shot.gameObject.activeSelf)Live.RemoveAt(i);
                }
                while(level<player.Level)
                {
                    level++;
                    var offer=new AugmentOffer(aug,3);
                    if(offer.Count==0)continue;
                    int best=0;
                    for(int i=1;i<offer.Count;i++)if(priority.IndexOf(offer[i].Id)<priority.IndexOf(offer[best].Id))best=i;
                    for(int i=0;i<offer.Count;i++)
                    {
                        if(i==best||offer[best].Id==priority[0])continue;
                        if(offer.Refresh(i)&&priority.IndexOf(offer[i].Id)<priority.IndexOf(offer[best].Id))best=i;
                    }
                    choices.Add(offer[best].Id);
                    if(!offer.Pick(best))throw new Exception("offer failed");
                }
            }
            if(!won&&!player.IsDead)throw new Exception("fight timed out");
            var log=player.Battle;
            if(Mathf.Abs(log.Taken-loss)>.1f || log.Loot!=spent+player.Gold-book.startingGold || (won && !spawn.BossDefeated))
                throw new Exception("combat totals or boss gate");
            float bossTime=started<0?0:(frame-started)*Dt;
            int casts=spawn.Boss?spawn.Boss.Actor.Boss.Casts:0;
            float life=spawn.Boss?100*spawn.Boss.Model.Hp/spawn.Boss.Model.MaxHp:-1;
            csv.WriteLine($"{seed},{mode},{stage+1},{diff},{Names[build]},{(won?1:0)},{spawn.WaveNumber},{frame*Dt:F2},{100*player.Hp/player.MaxHp:F1},{100*low:F1},{loss:F1},{hits},{peak},{player.Level},{spent+player.Gold},{player.Gold},{purchased},{w3},{t3:F1},{w6},{t6:F1},{string.Join("|",choices)},{bossTime:F2},{casts},{life:F1},{(started<0?0:loss-priorLoss):F1},{log.Damage(DamageSource.Shot):F1},{log.Damage(DamageSource.Skill):F1},{log.Damage(DamageSource.Equipment):F1},{log.Damage(DamageSource.Augment):F1},{log.Healing:F1},{log.Kills}");
            foreach(var shot in Live)shot.ReturnToPool();
            Live.Clear();
            Obj.DestroyImmediate(spawn.gameObject);
            Obj.DestroyImmediate(hero.gameObject);
        }
    }
}
#endif
