using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Game.Core;
using Game.Model;
using Game.System;
using Game.View;
using Game.UI.View;
using Game.UI.Framework;

namespace Game.Bootstrap
{
    /// <summary>
    /// 唯一组装点：创建对象 → 注入依赖 → 注册订阅 → 驱动游戏流程（开始/进行中/结束/重开）。
    /// 【Bootstrap 层】只接线，不写任何玩法规则。
    ///
    /// 本类同时承担最简的“游戏流程状态机”：
    ///   Menu（开始界面）→ Playing（刷怪/战斗）→ GameOver（死亡）→ 重开（重新加载场景）
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] PlayerMoveView _playerMoveView;
        [SerializeField] MonsterSpawnerView _spawner;

        public PlayerModel Player { get; private set; }

        CombatSystem _combat;
        bool _gameOver;

        [SerializeField] BattleDeck _deck;
        [SerializeField] FrontMenu _front;
        [SerializeField] EquipmentCatalog _equipment;
        [SerializeField] GameObject _gameOverOverlay;
        EquipmentSystem _gear;
        bool _playing;
        [SerializeField] Text _gameOverInfo, _resultTitle;
        [SerializeField] Button _restart;

        void Awake()
        {
            EventBus.Clear();

            // ---------- 1. 数据（Model）----------
            var stats = new PlayerStats();
            Player = new PlayerModel(stats);
            _gear = new EquipmentSystem(Player,_equipment.items);

            // ---------- 2. 规则（System，纯 C#）----------
            var level   = new LevelSystem(Player);
            _combat     = new CombatSystem(Player, level, _gear.Relics);
            var augment = new AugmentSystem(Player, _deck.Catalog());

            // ---------- 3. 接线（View）----------
            HpBarView hpBar = null;
            if (UIManager.Instance != null)
            {
                hpBar = UIManager.Instance.Open<HpBarView>();
                if (hpBar != null) hpBar.Init(Player);

                var statsPanel = UIManager.Instance.Open<PlayerStatsPanelView>();
                if (statsPanel != null) statsPanel.Init(Player);

                var avatarHud = UIManager.Instance.Open<AvatarHudView>();
                if (avatarHud != null) avatarHud.Init(Player);

                var gold = UIManager.Instance.Open<GoldView>();
                if (gold != null)
                {
                    gold.Init(Player);
                    gold.GetComponent<EquipmentHud>().Init(_gear,OpenShop);
                }
                UIManager.Instance.Preload<ShopView>().Init(_gear);

                var augmentPanel = UIManager.Instance.Preload<AugmentPanelView>();
                if (augmentPanel != null) augmentPanel.Init(augment,_deck);
            }
            else Debug.LogError("[Bootstrap] 场景里没有 UIManager（或层容器没配）");

            // 兜底：Inspector 没拖也能自动从场景里找
            if (_playerMoveView == null) _playerMoveView = FindObjectOfType<PlayerMoveView>();
            if (_spawner == null) _spawner = FindObjectOfType<MonsterSpawnerView>();

            if (_playerMoveView != null)
            {
                _playerMoveView.Init(Player, _combat, _spawner);
                if (hpBar) hpBar.GetComponent<SkillHud>().Bind(_playerMoveView);
            }
            else Debug.LogError("[Bootstrap] 忘了在 Inspector 里拖 PlayerMoveView");

            if (_spawner != null)
            {
                if (_playerMoveView != null) _spawner.SetChaseTarget(_playerMoveView.transform);
            }
            else Debug.LogError("[Bootstrap] 忘了在 Inspector 里拖 MonsterSpawnerView");

            // ---------- 4. 游戏流程 ----------
            Player.OnDied += OnPlayerDied;

            _front.Init(_playerMoveView.Fx,StartGame,Pause,Restart);
            _restart.onClick.AddListener(Restart);
            _spawner.Cleared += OnVictory;
            EnterMenu();
        }

        void OnDestroy()
        {
            if (Player != null) Player.OnDied -= OnPlayerDied;
            if (_spawner) _spawner.Cleared -= OnVictory;
        }

        // ==================== 流程状态 ====================

        void EnterMenu()
        {
            _gameOver = false;
            Time.timeScale = 0f;                       // 菜单阶段暂停游戏逻辑
            if (_spawner != null) _spawner.SetAutoSpawn(false);
            _front.gameObject.SetActive(true);
            _gameOverOverlay.SetActive(false);
        }

        void StartGame()
        {
            if (_playing || _gameOver || _front.InSettings) return;
            _playing=true;
            _front.Begin();
            _spawner.Init(_front.Stage.plan,_front.Difficulty);
            _playerMoveView.SetStage(_front.Stage.tint,_front.Difficulty.damage);
            Player.AddGold(_front.StartingGold);
            Time.timeScale = 1f;
            if (_spawner != null) _spawner.SetAutoSpawn(true);
        }

        void Update()
        {
            if (_gameOver || UIManager.Instance.IsOpen<AugmentPanelView>()) return;
            bool esc=Input.GetKeyDown(KeyCode.Escape);
            bool shop=Input.GetKeyDown(KeyCode.B);
            if (UIManager.Instance.IsOpen<ShopView>())
            {
                if (esc || shop) UIManager.Instance.Close<ShopView>();
                return;
            }
            if (esc) _front.Escape();
            else if (shop) OpenShop(-1);
        }

        void Pause()
        {
            if (_playing && !_gameOver && Time.timeScale>0) _front.Options();
        }

        void OpenShop(int item)
        {
            if (!_playing || _gameOver || Time.timeScale<=0) return;
            var shop=UIManager.Instance.Open<ShopView>();
            if (item>=0) shop.Select(item);
        }

        void OnPlayerDied() => Finish(false);
        void OnVictory() => Finish(true);
        void Finish(bool won)
        {
            if (_gameOver) return;
            _gameOver = true;
            _front.gameObject.SetActive(false);
            _resultTitle.text = won ? "远征胜利" : "游戏结束";

            if (_spawner != null) _spawner.SetAutoSpawn(false);
            Time.timeScale = 0f;

            if (_gameOverInfo != null)
                _gameOverInfo.text = $"{_front.Stage.title}   /   {_front.Difficulty.title}     ·     第 {_spawner.WaveNumber} 波     ·     等级 {Player.Level}     ·     余款 {Player.Gold}";

            var report=_gameOverOverlay.GetComponent<BattleReportView>();
            if(report) report.Show(Player.Battle,_spawner.Boss,won);
            _gameOverOverlay.SetActive(true);
        }

        void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
