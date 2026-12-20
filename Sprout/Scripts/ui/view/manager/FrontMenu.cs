using UnityEngine;
using UnityEngine.UI;
using Game.Model;
using Game.View;

namespace Game.UI.View
{
    public sealed class FrontMenu : MonoBehaviour
    {
        [SerializeField] ExpeditionBook _book;
        [SerializeField] GameObject _home, _select, _options;
        [SerializeField] Button _start, _settings, _back, _launch, _resume, _quitRun, _pause, _numbers;
        [SerializeField] Button[] _stages, _difficulty;
        [SerializeField] Text _stageInfo, _rule, _masterValue, _effectsValue, _numbersValue, _resumeLabel, _run;
        [SerializeField] Slider _master, _effects;
        [SerializeField] RectTransform _hero;
        [SerializeField] AudioSource _click;
        Vector2 _rest;
        CombatVfx _fx;
        int _stage, _level=1;
        bool _playing, _showNumbers;
        public bool InSettings => _options.activeSelf;
        public ExpeditionBook.Stage Stage => _book.stages[_stage];
        public ExpeditionBook.Difficulty Difficulty => _book.difficulties[_level];
        public int StartingGold => _book.startingGold;

        const string Master="sprout.master", Effects="sprout.effects", Numbers="sprout.numbers";

        public void Init(CombatVfx fx,global::System.Action launch,global::System.Action pause,global::System.Action returnHome)
        {
            _fx=fx;
            _rest=_hero.anchoredPosition;
            _start.onClick.AddListener(()=>{ Page(_select); Sound(); });
            _back.onClick.AddListener(()=>{ Page(_home); Sound(); });
            _settings.onClick.AddListener(Options);
            _pause.onClick.AddListener(()=>pause());
            _quitRun.onClick.AddListener(()=>{ Save(); returnHome(); });
            _resume.onClick.AddListener(CloseOptions);
            _launch.onClick.AddListener(()=>{ Sound(); launch(); });

            for(int i=0;i<_stages.Length;i++)
            {
                int index=i;
                var stage=_book.stages[i];
                var labels=_stages[i].GetComponentsInChildren<Text>(true);
                labels[0].text=$"{i+1:00}    /    {stage.plan.waves.Length} 波";
                labels[1].text=stage.title;
                _stages[i].GetComponentsInChildren<Image>(true)[1].sprite=stage.emblem;
                _stages[i].onClick.AddListener(()=>{ _stage=index; UpdateChoice(); Sound(); });
            }
            for(int i=0;i<_difficulty.Length;i++)
            {
                int index=i;
                _difficulty[i].GetComponentInChildren<Text>(true).text=_book.difficulties[i].title;
                _difficulty[i].onClick.AddListener(()=>{ _level=index; UpdateChoice(); Sound(); });
            }

            _master.SetValueWithoutNotify(PlayerPrefs.GetFloat(Master,.8f));
            _effects.SetValueWithoutNotify(PlayerPrefs.GetFloat(Effects,1));
            _showNumbers=PlayerPrefs.GetInt(Numbers,1)!=0;
            _master.onValueChanged.AddListener(_=>Apply());
            _effects.onValueChanged.AddListener(_=>Apply());
            _numbers.onClick.AddListener(()=>{ _showNumbers=!_showNumbers; Apply(); Sound(); });
            Apply();
            UpdateChoice();
            Page(_home);
        }

        void Sound() => _click.Play();

        void Apply()
        {
            AudioListener.volume=_master.value;
            _fx.EffectsVolume=_click.volume=_effects.value;
            _fx.ShowNumbers=_showNumbers;
            _masterValue.text=Mathf.RoundToInt(_master.value*100)+"%";
            _effectsValue.text=Mathf.RoundToInt(_effects.value*100)+"%";
            _numbersValue.text=_showNumbers?"开启":"关闭";
        }

        void Save()
        {
            PlayerPrefs.SetFloat(Master,_master.value);
            PlayerPrefs.SetFloat(Effects,_effects.value);
            PlayerPrefs.SetInt(Numbers,_showNumbers?1:0);
            PlayerPrefs.Save();
        }

        void LateUpdate()
        {
            if (_playing && !InSettings && _pause.gameObject.activeSelf!=(Time.timeScale>0))
                _pause.gameObject.SetActive(Time.timeScale>0);
            if (_home.activeSelf) _hero.anchoredPosition=_rest+Vector2.up*(Mathf.Sin(Time.unscaledTime*2.2f)*9);
        }

        void Page(GameObject page)
        {
            _home.SetActive(page==_home);
            _select.SetActive(page==_select);
            _options.SetActive(page==_options);
            _pause.gameObject.SetActive(_playing && !page);
        }

        void UpdateChoice()
        {
            for(int i=0;i<_stages.Length;i++) Highlight(_stages[i],i==_stage);
            for(int i=0;i<_difficulty.Length;i++) Highlight(_difficulty[i],i==_level);
            _stageInfo.text=Stage.description;
            var d=Difficulty;
            _rule.text=$"敌人生命 {d.health:P0}    伤害 {d.damage:P0}    移速 {d.speed:P0}    金币 {d.gold:P0}";
        }

        static void Highlight(Button button,bool on)
        {
            button.image.color=on?new Color32(34,99,90,255):new Color32(19,42,52,255);
            button.GetComponent<Outline>().effectColor=on?new Color32(122,244,188,255):new Color32(55,82,88,255);
        }

        public void Begin()
        {
            _playing=true;
            _run.text=Stage.title+"  /  "+Difficulty.title;
            Page(null);
        }

        public void Options()
        {
            Time.timeScale=0;
            _quitRun.gameObject.SetActive(_playing);
            _resumeLabel.text=_playing?"继续游戏":"保存并返回";
            Page(_options);
            Sound();
        }

        void CloseOptions()
        {
            Save();
            Page(_playing?null:_home);
            if(_playing) Time.timeScale=1;
            Sound();
        }

        public void Escape()
        {
            if (InSettings) CloseOptions();
            else if (_select.activeSelf) Page(_home);
            else Options();
        }
    }
}
