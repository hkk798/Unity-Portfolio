// 仅限隔离副本，正常收入、技能、选卡和通关流程，脚本代替玩家输入。
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Game.Bootstrap;
using Game.Model;
using Game.System;
using Game.View;
using Game.UI.View;
using Game.UI.Framework;
using Obj=UnityEngine.Object;

public static class FullRunProof
{
    static Camera cam;
    static RenderTexture rt;
    static Texture2D pixels;

    static int tick=-8,last=-1,checks,errors;
    static PlayerMoveView hero;
    static GameBootstrap boot;
    static MonsterSpawnerView spawn;
    static EquipmentSystem gear;
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("FullRunProof",true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Register()
    {
        if(!SessionState.GetBool("FullRunProof",false))return;
        EditorApplication.playModeStateChanged+=s=>{
            if(s!=PlayModeStateChange.EnteredPlayMode)return;
            SessionState.SetBool("FullRunProof",false);
            Time.captureDeltaTime=1f/20;
            Application.logMessageReceived+=(message,stack,type)=>{
                if(type==LogType.Exception||type==LogType.Error)errors++;
            };
            EditorApplication.update+=Update;
        };
    }
    static void Check(bool valid,string label)
    {
        Debug.Log("FULL "+valid+" "+label);
        checks++;
        if(!valid) errors++;
    }
    static void Update()
    {
        if(!Application.isPlaying||Time.frameCount==last)return;
        last=Time.frameCount;
        try {Step(tick++);}
        catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
    }
    static void Capture(string name)
    {
        Canvas.ForceUpdateCanvases();
        cam.Render();
        var old=RenderTexture.active;
        RenderTexture.active=rt;
        pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        pixels.Apply();
        RenderTexture.active=old;
        if(name!=null) File.WriteAllBytes(name+".png",pixels.EncodeToPNG());
        
    }
    static int[] order={0,1,4,2,3,5};
    static int slot,steps;
    static float move;
    static void Step(int n)
    {
        if(n<0)return;
        if(n>60000)throw new System.Exception("full run timeout");
        if(n==0)
        {
            cam=Camera.main;
            rt=new RenderTexture(1280,720,24);
            pixels=new Texture2D(1280,720,TextureFormat.RGBA32,false);
            cam.targetTexture=rt;
            foreach(var canvas in Obj.FindObjectsOfType<Canvas>(true))
                if(canvas.isRootCanvas && canvas.renderMode==RenderMode.ScreenSpaceOverlay)
                {
                    canvas.renderMode=RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera=cam;
                    canvas.planeDistance=1;
                    if(canvas.sortingOrder<100)canvas.sortingOrder=150;
                }
            boot=Obj.FindObjectOfType<GameBootstrap>();
            spawn=Obj.FindObjectOfType<MonsterSpawnerView>();
            hero=Obj.FindObjectOfType<PlayerMoveView>();
            gear=(EquipmentSystem)typeof(GameBootstrap).GetField("_gear",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(boot);
            Random.InitState(318);
            boot.SendMessage("StartGame");
            Check(boot.Player.Gold==40,"standard opening");
        }
        if(Time.timeScale==0)
        {
            if(Obj.FindObjectOfType<BattleReportView>())
            {
                if(++steps<4)return;
                var s=boot.Player.Battle;
                Check(spawn.BossDefeated && !boot.Player.IsDead,"boss defeated");
                Check(s.Kills==56 && s.Loot==469,"all waves and loot");
                Check(slot==6 && boot.Player.Gold==144,"spend and balance");
                Check(s.Total>4100 && s.Seconds>40 && s.Seconds<180,"run totals");
                Debug.Log($"PLAY damage={s.Total} taken={s.Taken} healed={s.Healing} seconds={s.Seconds}");
                Capture("FullResult");
                Debug.Log("FULL COMPLETE "+checks+" checks, errors="+errors);
                EditorApplication.Exit(errors==0?0:1);
                return;
            }
            var panel=UIManager.Instance.Get<AugmentPanelView>();
            if(!panel||!panel.IsOpen)return;
            var anim=panel.GetComponentInChildren<AugmentCardsShowAnimator>(true);
            if(!anim.AcceptingInput)return;
            var ranking=new[]{"atk_flat","meteor","prism","rift","echo","as_fast","glass_cannon","lifesteal","crit_dmg","crit_up","hp_big","move_fast"};
            var offer=(AugmentOffer)typeof(AugmentPanelView).GetField("_offer",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(panel);
            var pick=Enumerable.Range(0,offer.Count).Select(i=>offer[i]).OrderBy(c=>System.Array.IndexOf(ranking,c.Id)).First();
            Debug.Log("TRACE pick "+pick.Id);
            panel.SendMessage("OnPicked",pick);
            return;
        }
        if(n%15==0)while(slot<6 && gear.Buy(order[slot]))slot++;
        var mobs=Obj.FindObjectsOfType<MonsterView>().Where(m=>m.Model!=null&&!m.Model.IsDead).OrderBy(m=>(m.transform.position-hero.transform.position).sqrMagnitude).ToArray();
        if(mobs.Length==0)return;
        Vector2 pos=hero.transform.position;
        Vector2 at=mobs[0].transform.position;
        float dist=Vector2.Distance(pos,at)/hero.Unit;
        float t=boot.Player.Battle.Seconds;
        if(t>=move)
        {
            move=t+2.4f;
            var dest=(Vector2)cam.transform.position+new Vector2(Mathf.Cos(t*.78f)*5,Mathf.Sin(t*.78f)*3)*hero.Unit;
            typeof(PlayerMoveView).GetField("_destination",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(hero,dest);
            typeof(PlayerMoveView).GetField("_moving",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(hero,true);
        }
        if(n%6==0)
        {
            if(boot.Player.Hp<boot.Player.MaxHp*.75f)hero.Cast(Skill.Heal,pos);
            if(dist<2)hero.Cast(Skill.Guard,pos);
            if(dist<9.5f)hero.Cast(Skill.Volley,at);
            if(mobs.Length>=3 || spawn.Boss || mobs[0].Actor.Elite)hero.Cast(Skill.Nova,at);
        }
        hero.SendMessage("Shoot",at);
    }
}