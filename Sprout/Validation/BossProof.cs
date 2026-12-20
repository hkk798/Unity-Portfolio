// 仅放在独立验证副本 Assets/Editor 下，批处理进入 Play、录制并退出。
// 跳过小怪，固定装备和变形，验证预警、暂停、转阶段和胜负面板。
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

public static class BossProof
{
    static Camera cam;
    static RenderTexture rt;
    static Texture2D pixels;
    static MediaEncoder video;
    static int tick=-8,last=-1,checks,errors;
    static PlayerMoveView hero;
    static GameBootstrap boot;
    static MonsterSpawnerView spawn;
    static EquipmentSystem gear;
    static int stage,cast,elapsed,hold,freeze;
    static float locked;
    static bool phase,ended;


    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("BossProof",true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Register()
    {
        if(!SessionState.GetBool("BossProof",false))return;
        EditorApplication.playModeStateChanged+=s=>{
            if(s!=PlayModeStateChange.EnteredPlayMode)return;
            SessionState.SetBool("BossProof",false);
            Time.captureDeltaTime=1f/30;
            Application.logMessageReceived+=(message,stack,type)=>{
                if(type==LogType.Exception||type==LogType.Error)errors++;
            };
            EditorApplication.update+=Update;
        };
    }
    static void Check(bool valid,string label)
    {
        Debug.Log("BOSS "+valid+" "+label);
        checks++;
        if(!valid) errors++;
    }
    static void Update()
    {
        if(!Application.isPlaying||Time.frameCount==last)return;
        last=Time.frameCount;
        try {Step(tick++);}
        catch(System.Exception e){Debug.LogException(e);video?.Dispose();EditorApplication.Exit(2);}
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
        video.AddFrame(pixels);
    }
    static void Set(object owner,string name,object value)
    {
        owner.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(owner,value);
    }
    static void Setup()
    {
        if(stage==0)
        {
            rt=new RenderTexture(1280,720,24);
            pixels=new Texture2D(1280,720,TextureFormat.RGBA32,false);
            video=new MediaEncoder(Path.GetFullPath("BossShowcase.mp4"),new VideoTrackAttributes{
                frameRate=new MediaRational(30),width=1280,height=720,includeAlpha=false});
        }
        cam=Camera.main;cam.targetTexture=rt;
        foreach(var canvas in Obj.FindObjectsOfType<Canvas>(true))
            if(canvas.isRootCanvas&&canvas.renderMode==RenderMode.ScreenSpaceOverlay)
            {
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=cam;canvas.planeDistance=1;
                if(canvas.sortingOrder<100)canvas.sortingOrder=150;
            }
        boot=Obj.FindObjectOfType<GameBootstrap>();
        spawn=Obj.FindObjectOfType<MonsterSpawnerView>();
        hero=Obj.FindObjectOfType<PlayerMoveView>();
        gear=(EquipmentSystem)typeof(GameBootstrap).GetField("_gear",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(boot);
        var front=Obj.FindObjectOfType<FrontMenu>();
        Set(front,"_stage",stage);
        var waves=front.Stage.plan.waves;
        Check(boot.Player.Battle.Total==0 && !spawn.Boss,"fresh scene");
        boot.SendMessage("StartGame");
        foreach(var mob in Obj.FindObjectsOfType<MonsterView>())mob.gameObject.SetActive(false);
        Set(spawn,"_wave",waves.Length-1);
        Set(spawn,"_began",true); Set(spawn,"_next",waves.Last().sequence.Length);
        boot.Player.AddGold(500);
        foreach(int id in new[]{0,1,4,2,3,5})gear.Buy(id);
        var data=AssetDatabase.LoadAssetAtPath<BattleDeck>("Assets/Battle/Configs/HexDeck.asset").Catalog();
        var aug=new AugmentSystem(boot.Player,data);
        foreach(var card in data.Where(x=>x.Morph!=SkillMorph.None||x.Id=="atk_flat"))aug.Apply(card);
        cast=elapsed=hold=freeze=0;phase=ended=false;
        Random.InitState(107+stage);
    }
    static void Step(int n)
    {
        if(n<0)return;
        if(n==0)Setup();
        if(n>2100)throw new System.Exception("Boss proof timeout");
        if(n==4)Check(spawn.BossPending && !spawn.Boss && Time.timeScale>0,"delayed boss");
        if(!spawn.Boss)return;
        var view=spawn.Boss;
        var boss=view.Actor.Boss;
        string shot=null;
        if(freeze>0)
        {
            if(--freeze==0)
            {
                Check(boss.Charge==locked,"pause during warning");
                Time.timeScale=1;
            }
            return;
        }
        if(Time.timeScale<=0)
        {
            if(!ended)
            {
                ended=true;
                Check(phase && cast>=3,"both skills and enrage");
                Check(stage==1?boot.Player.IsDead:spawn.BossDefeated,"result state");
                var stats=boot.Player.Battle;
                Check(stats.Taken>0 && stats.Healing>0 && stats.Total>0,"damage taken and healing");
                Check(Mathf.Abs(stats.Total-view.Model.MaxHp+view.Model.Hp)<.2f,"damage totals");
                Check(Obj.FindObjectOfType<BattleReportView>()!=null,"visible report");
            }
            if(hold==4)shot="BossResult"+stage;
            if(hold++>=55)
            {
                if(++stage==3)
                {
                    video.Dispose();
                    Debug.Log("BOSS COMPLETE "+checks+" checks, errors="+errors);
                    EditorApplication.Exit(errors==0?0:1);return;
                }
                tick=-10;
                Time.timeScale=1;
                UnityEngine.SceneManagement.SceneManager.LoadScene("SampleScene");return;
            }
            Capture(shot);return;
        }
        elapsed++;
        if(elapsed==1)
        {
            Check(view.Model.MaxHp>2000 && spawn.AliveCount==1,"boss spawn");
            Check(Obj.FindObjectOfType<BossMeter>()!=null,"boss meter");
        }
        if(boss.Warning && boss.Charge>.56f && boss.Casts>cast)
        {
            cast=boss.Casts;
            shot="Boss"+boss.Move+(cast>2?"Phase":"");
            if(cast==1)
            {
                locked=boss.Charge;freeze=6;
                Time.timeScale=0;
            }
            var mesh=boss.GetComponentInChildren<MeshFilter>().sharedMesh;
            Check(mesh && mesh.vertexCount>0,"warning geometry "+boss.Move);
            if(cast>=3)phase=boss.Enraged;
        }
        if(elapsed==12)hero.Cast(Skill.Volley,view.transform.position);
        if(elapsed>68 && elapsed<126)hero.SendMessage("Shoot",(Vector2)view.transform.position);
        if(elapsed==92)hero.Cast(Skill.Heal,hero.transform.position);
        if(elapsed==121)hero.Cast(Skill.Nova,view.transform.position);
        if(cast==2 && !boss.Warning && view.Model.Hp>view.Model.MaxHp*.49f)
        {
            var combat=(CombatSystem)typeof(GameBootstrap).GetField("_combat",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(boot);
            combat.Hit(view.Model,(view.Model.Hp-view.Model.MaxHp*.46f)/boot.Player.Stats.Get(StatType.Attack));
        }
        if(elapsed>165 && elapsed<230)hero.SendMessage("Shoot",(Vector2)view.transform.position);
        if(phase && !boss.Warning && cast>=3)
        {
            if(stage==1)hero.ReceiveHit(9999);
            else
            {
                var combat=(CombatSystem)typeof(GameBootstrap).GetField("_combat",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(boot);
                combat.Hit(view.Model,999);
            }
        }
        Capture(shot);
    }
}