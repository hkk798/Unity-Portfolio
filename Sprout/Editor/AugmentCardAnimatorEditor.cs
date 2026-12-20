#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Game.UI.View;

/// <summary>
/// AugmentCardAnimator 的编辑模式预览：拖动时间条即可查看卡片淡入和材质层动画。
/// 预览使用播放器自己的 PreviewAt，不启动 DOTween，无需进入 Play Mode。
/// </summary>
[CustomEditor(typeof(AugmentCardAnimator))]
public class AugmentCardAnimatorEditor : Editor
{
    float _t;
    bool _playing;
    double _lastTime;

    void OnEnable()
    {
        _lastTime = EditorApplication.timeSinceStartup;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        StopPreview();
    }

    void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode ||
            state == PlayModeStateChange.EnteredPlayMode)
            StopPreview();
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var anim = (AugmentCardAnimator)target;

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("卡片本体预览（编辑模式）", EditorStyles.boldLabel);

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("当前处于运行模式，请使用 PlayShow() 或测试按键。", MessageType.Info);
            return;
        }

        EditorGUI.BeginChangeCheck();
        _t = EditorGUILayout.Slider("时间（秒）", _t, 0f, anim.PreviewDuration);
        if (EditorGUI.EndChangeCheck())
            Apply(anim);

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("|◀ 归零"))
        {
            StopPreview();
            _t = 0f;
            Apply(anim);
        }

        if (GUILayout.Button(_playing ? "❚❚ 暂停" : "▶ 播放"))
        {
            if (_playing)
            {
                StopPreview();
            }
            else
            {
                if (_t >= anim.PreviewDuration) _t = 0f;
                StartPreview();
            }
        }

        if (GUILayout.Button("结尾 ▶|"))
        {
            StopPreview();
            _t = anim.PreviewDuration;
            Apply(anim);
        }

        EditorGUILayout.EndHorizontal();
    }

    void StartPreview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        StopPreview();
        _playing = true;
        _lastTime = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    void StopPreview()
    {
        _playing = false;
        EditorApplication.update -= Tick;
    }

    void Tick()
    {
        if (!_playing) return;

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            StopPreview();
            return;
        }

        var anim = (AugmentCardAnimator)target;
        if (anim == null)
        {
            StopPreview();
            return;
        }

        double now = EditorApplication.timeSinceStartup;
        _t += (float)(now - _lastTime);
        _lastTime = now;

        if (_t >= anim.PreviewDuration)
        {
            _t = anim.PreviewDuration;
            StopPreview();
        }

        Apply(anim);
        Repaint();
    }

    void Apply(AugmentCardAnimator anim)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        anim.PreviewAt(_t);
        EditorApplication.QueuePlayerLoopUpdate();
        SceneView.RepaintAll();
    }
}
#endif
