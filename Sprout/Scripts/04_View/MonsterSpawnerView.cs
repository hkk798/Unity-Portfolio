using System.Collections.Generic;
using Game.Core;
using Game.Model;
using Game.System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.View
{
    public sealed class MonsterSpawnerView : MonoBehaviour
    {
        [Header("关卡")]
        [SerializeField] WavePlan _plan;
        [SerializeField] MonsterView[] _opening;
        [SerializeField] Transform _poolParent;
        [SerializeField,Min(0)] int _prewarm=2;
        [SerializeField,Min(1)] int _maxAlive=30;
        [Header("视口与出生距离")]
        [SerializeField] Camera _camera;
        [SerializeField,Range(0,.4f)] float _margin=.08f;
        [SerializeField] Transform _keepAwayFrom;
        [SerializeField] float _keepAwayRadius=2;
        [Header("波次 HUD")]
        [SerializeField] Text _waveLabel;
        [SerializeField] Image _progress;
        readonly Dictionary<MonsterView,ObjectPool<MonsterView>> _pools=new();
        readonly Dictionary<MonsterView,ObjectPool<MonsterView>> _owners=new();
        readonly List<MonsterView> _active=new();
        internal IReadOnlyList<MonsterView> Active => _active;
        public int AliveCount => _active.Count;
        public int WaveNumber => _wave+1;
        public MonsterView Boss { get; private set; }
        public bool BossPending { get; private set; }
        public bool BossDefeated => Boss && Boss.Model.IsDead;
        BossMeter _bossMeter;
        public bool Resting { get; private set; }
        public event global::System.Action Cleared;
        int _wave,_next,_lastCount=-1,_lastClock=-1;
        bool _autoSpawn,_complete,_began;
        float _timer;
        PlayerMoveView _player;
        WavePlan.Wave Current => _plan.waves[_wave];

        ExpeditionBook.Difficulty _difficulty;

        public void Init(WavePlan plan, ExpeditionBook.Difficulty difficulty)
        {
            _plan=plan;
            _difficulty=difficulty;
            foreach (var wave in _plan.waves)
                foreach(var prefab in wave.sequence)
                    if (prefab && !_pools.ContainsKey(prefab))
                        _pools.Add(prefab,new ObjectPool<MonsterView>(prefab,_poolParent?_poolParent:transform,_prewarm));
        }
        public void SetAutoSpawn(bool on) => _autoSpawn=on;
        public void SetChaseTarget(Transform target)
        {
            _keepAwayFrom=target;
            _player=target.GetComponent<PlayerMoveView>();
        }
        void BeginWave()
        {
            _began=true;
            Resting=false;
            _next=0;
            _lastCount=-1;
            _timer=Current.interval;
            _player.Fx.Play(Sound.Wave);
            if (_wave==0)
                foreach(var enemy in _opening)
                    if (enemy) Prepare(enemy,Current.health,Current.xp,Current.gold);
            Paint();
        }
        void Update()
        {
            if (!_autoSpawn || !_player || _complete || Time.timeScale<=0) return;
            if (!_began) BeginWave();
            _timer-=Time.deltaTime;
            if (BossPending)
            {
                if(_timer<=0) StartBoss();
                return;
            }
            if(Boss)
            {
                if(BossDefeated) Complete();
                else if(_bossMeter) _bossMeter.Refresh(Boss);
                return;
            }
            if (Resting)
            {
                if (_timer<=0) { _wave++; BeginWave(); }
                else Paint();
                return;
            }
            if (_next<Current.sequence.Length && AliveCount<_maxAlive && _timer<=0)
            {
                var prefab=Current.sequence[_next++];
                if (prefab) SpawnFrom(prefab,RandomPositionInView(),Current.health,Current.xp,Current.gold);
                _timer=Mathf.Max(.1f,Current.interval);
            }
            Paint();
            if (_next<Current.sequence.Length || AliveCount>0) return;
            if (WaveNumber>=_plan.waves.Length)
            {
                if(!_plan.boss) Complete();
                else
                {
                    BossPending=true;
                    _timer=_plan.bossDelay;
                    _waveLabel.text="首领来袭";
                    _progress.fillAmount=1;
                    _player.Fx.Play(Sound.Wave);
                }
                return;
            }
            Resting=true;
            _timer=_plan.intermission;
            Paint();
        }
        void Complete()
        {
            _complete=true;
            if(_bossMeter) _bossMeter.gameObject.SetActive(false);
            Cleared?.Invoke();
        }

        void StartBoss()
        {
            BossPending=false;
            Vector2 center=_camera.transform.position;
            float side=_player.transform.position.x>center.x?-1:1;
            var at=_player.InsideArena(center+new Vector2(5.2f*side,1.35f)*_player.Unit);
            Boss=Instantiate(_plan.boss,at,Quaternion.identity,transform);
            Prepare(Boss,_plan.bossHealth,0,0);
            _bossMeter=_waveLabel.GetComponentInParent<BossMeter>();
            if(_bossMeter) _bossMeter.Refresh(Boss);
        }

        void Paint()
        {
            int left=AliveCount+Current.sequence.Length-_next;
            int clock=Resting?Mathf.CeilToInt(_timer):0;
            if(left==_lastCount && clock==_lastClock) return;
            _lastCount=left;
            _lastClock=clock;
            _waveLabel.text=Resting?$"NEXT WAVE    {clock}s":$"WAVE   {WaveNumber:00} / {_plan.waves.Length:00}      •      {left:00} LEFT";
            int total=Current.sequence.Length+(_wave==0?_opening.Length:0);
            _progress.fillAmount=1-left/(float)Mathf.Max(1,total);
        }

        public Vector3 RandomPositionInView()
        {
            var cam = _camera != null ? _camera : Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[MonsterSpawnerView] 找不到相机，退化为原点生成", this);
                return Vector3.zero;
            }

            // 正交相机下 viewport 的 z 不影响 x/y，这里传相机到 z=0 平面的距离，更直观
            float depth = Mathf.Max(Mathf.Abs(cam.transform.position.z), 1f);

            Vector3 world = Vector3.zero;

            // 多试几次，避免正好生成在玩家身上
            for (int i = 0; i < 8; i++)
            {
                float vx = Random.Range(_margin, 1f - _margin);
                float vy = Random.Range(Mathf.Max(.17f, _margin), 1f - _margin);

                world = cam.ViewportToWorldPoint(new Vector3(vx, vy, depth));
                world.z = 0f;

                if (_keepAwayFrom == null) break;
                float min = _player ? Mathf.Max(_keepAwayRadius, 3.4f*_player.Unit) : _keepAwayRadius;
                if (Vector2.Distance(world, _keepAwayFrom.position) >= min) break;
                if (i==7 && _player)
                {
                    Vector2 center=cam.transform.position;
                    float side=_keepAwayFrom.position.x>center.x ? -1 : 1;
                    float vertical=_keepAwayFrom.position.y>center.y ? -1 : 1;
                    world=_player.InsideArena(center+new Vector2(side,vertical)*min);
                }
            }

            return world;
        }


        public MonsterView Spawn(Vector3 position,float maxHp,int expReward,int goldReward=0)
        {
            if(Current.sequence.Length==0) return null;
            return SpawnFrom(Current.sequence[0],position,maxHp,expReward,goldReward);
        }
        MonsterView SpawnFrom(MonsterView prefab,Vector3 at,float hp,int xp,int gold)
        {
            var pool=_pools[prefab];
            var enemy=pool.Get(at);
            _owners[enemy]=pool;
            Prepare(enemy,hp,xp,gold);
            return enemy;
        }
        void Prepare(MonsterView enemy,float hp,int xp,int gold)
        {
            hp*=_difficulty.health;
            gold=Mathf.RoundToInt(gold*_difficulty.gold);
            if(enemy.Actor.Elite)
            {
                hp*=_plan.eliteHealth;
                xp*=_plan.eliteRewards;
                gold*=_plan.eliteRewards;
            }
            _active.Add(enemy);
            enemy.Init(new MonsterModel(hp,xp,gold),Release);
            enemy.Actor.Init(_player,Current.speed*_difficulty.speed);
        }
        void Release(MonsterView enemy)
        {
            _active.Remove(enemy);
            if (_owners.TryGetValue(enemy,out var pool)) pool.Release(enemy);
            else enemy.gameObject.SetActive(false);
        }
    }
}
