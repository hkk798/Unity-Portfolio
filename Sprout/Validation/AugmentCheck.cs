// Run in a disposable project copy as Assets/Editor/AugmentCheck.cs.
// Unity -batchmode -projectPath <copy> -executeMethod AugmentCheck.Run -logFile <log>
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Game.UI.View;
using System.IO;

public static class AugmentCheck
{
    static Camera cam;
    static RenderTexture rt;
    static Texture2D pixels;
    static AugmentCardsShowAnimator group;
    static AugmentCardView[] cards;
    static MediaEncoder encoder;
    static int frame, previous=-1, finished, step, round, errors;
    const int W=1280,H=720;

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool("AugmentCheck",true);
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]
    static void Init()
    {
        if (!SessionState.GetBool("AugmentCheck",false)) return;
        EditorApplication.playModeStateChanged += state => {
            if (state!=PlayModeStateChange.EnteredPlayMode) return;
            SessionState.SetBool("AugmentCheck",false);
            try { Start(); } catch(System.Exception e){Debug.LogException(e); EditorApplication.Exit(2);}
        };
    }
    static void Start()
    {
        Time.timeScale=0;
        Application.logMessageReceived += (message, stack, type) => {
            if (type == LogType.Exception || type == LogType.Error) errors++;
        };
        Application.targetFrameRate=30;
        frame=-20;
        cam=new GameObject("camera").AddComponent<Camera>();
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.09f,.16f,.23f);
        rt=new RenderTexture(W,H,24);
        cam.targetTexture=rt;
        pixels=new Texture2D(W,H,TextureFormat.RGBA32,false);
        var canvas=new GameObject("canvas").AddComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=cam;
        group=AugmentPreview.Spawn(canvas);
        cards=group.GetComponentsInChildren<AugmentCardView>(true);
        foreach (var card in cards)
        {
            var layer=card.transform.Find("Card emitters").GetComponent<Graphic>();
            var atlas=layer.material.GetTexture("_optics");
            if (!atlas || atlas.width!=1536 || atlas.height!=1024 || !layer.material.shader.isSupported)
                throw new System.Exception("Missing optics atlas or unsupported card shader");
        }
        var video = new VideoTrackAttributes {frameRate=new MediaRational(30),width=W,height=H,includeAlpha=false};
        encoder=new MediaEncoder(Path.GetFullPath("preview.mp4"),video);
        EditorApplication.update+=Tick;
    }

    static void Tick()
    {
        if(!Application.isPlaying || Time.frameCount==previous)return;
        previous=Time.frameCount;
        try
        {
            if(frame<0){frame++;return;}
            int cycle=frame/120, f=frame%120;
            if(f==0) {
                if(finished!=cycle) throw new System.Exception("Selection timeout");
                group.PlayShow();
            }
            if(f==28) cards[cycle].OnPointerEnter(null);
            if(f==65) {
                cards[cycle].OnPointerExit(null);
                group.PlaySelection(cycle,()=>finished++);
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=rt;
            pixels.ReadPixels(new Rect(0,0,W,H),0,0);
            pixels.Apply();
            RenderTexture.active=null;
            if(f==3||f==7||f==23||f==39||f==55||f==68||f==73||f==79||f==86||f==95)
                File.WriteAllBytes("Card"+frame+".png",pixels.EncodeToPNG());
            encoder.AddFrame(pixels);
            if (++frame==360) {
                EditorApplication.update-=Tick;
                encoder.Dispose();
                Debug.Log("RENDER PASS cycles="+finished);
                if(finished!=3)throw new System.Exception("Incomplete");
                UnityEngine.SceneManagement.SceneManager.LoadScene("SampleScene");
                EditorApplication.update+=VerifyFlow;
            }
        }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
    }

    static void VerifyFlow()
    {
        if(!Application.isPlaying || Time.frameCount==previous)return;
        previous=Time.frameCount;
        try{
            if(++step<6)return;
            if(step>450)throw new System.Exception("Timeout");
            if(step==6){
                Time.timeScale=1;
                Game.Core.EventBus.Publish(new Game.Core.PlayerLevelUp(2));
                Game.Core.EventBus.Publish(new Game.Core.PlayerLevelUp(3));
            }
            var panel=Object.FindObjectOfType<AugmentPanelView>();
            if (!panel){
                if(round!=2 || Time.timeScale!=1)throw new System.Exception("Bad resume, round "+round);
                if(errors!=0) throw new System.Exception("Runtime errors: "+errors);
                Debug.Log("FLOW PASS double click, queued selection and resume");
                EditorApplication.update-=VerifyFlow;
                EditorApplication.Exit(0);
                return;
            }
            if(Time.timeScale!=0)throw new System.Exception("Not paused");
            var g=panel.GetComponentInChildren<AugmentCardsShowAnimator>();
            if(g.AcceptingInput){
                var all=g.GetComponentsInChildren<AugmentCardView>();
                if(all.Length!=3 || round>1)throw new System.Exception("Cards or queue invalid");
                var btn=all[round].GetComponentInChildren<Button>();
                btn.onClick.Invoke();
                btn.onClick.Invoke();
                if(g.AcceptingInput)throw new System.Exception("Click not locked");
                round++;
            }
        }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(4);}
    }
}
