using UnityEngine;

namespace Game.View
{
    internal static class SproutArt
    {
        public static readonly Color Mint = new Color32(84,255,227,255);
        public static readonly Color Danger = new Color32(255,80,54,255);
        public static readonly Color Gold = new Color32(255,205,72,255);
        public static readonly Color Violet = new Color32(157,164,255,255);
        public static float Angle(Vector2 dir) => Mathf.Atan2(dir.y, dir.x)*Mathf.Rad2Deg;

        public static void Place(SpriteRenderer sr, Vector2 center, float w, float h, float angle=0)
        {
            sr.transform.SetPositionAndRotation(center, Quaternion.Euler(0,0,angle));
            sr.transform.localScale = new Vector3(w,h,1);
        }

        public static float LineDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b-a;
            float t = Mathf.Clamp01(Vector2.Dot(p-a,ab)/Mathf.Max(.0001f,ab.sqrMagnitude));
            return Vector2.Distance(p,a+ab*t);
        }
    }

    // 视觉子节点独立于物理根，弹跳、受击和蓄力均不改变碰撞范围。
    [global::System.Serializable]
    internal sealed class PixelActor
    {
        [SerializeField] SpriteRenderer _body;
        Vector3 _baseSize;
        Color _baseTint;
        float _hurt, _stride;
        int _kind;
        public void Reset(int kind)
        {
            _kind = kind;
            _hurt = _stride = 0;
            if (_baseSize==Vector3.zero)
            {
                _baseSize=_body.transform.localScale;
                _baseTint=_body.color;
            }
            Animate(0,1,false,0);
        }
        public void Hit() => _hurt = .16f;
        public void Animate(float dt, float face, bool walking, float charge)
        {
            _hurt = Mathf.Max(0,_hurt-dt);
            if (Mathf.Abs(face)>.01f) _body.flipX = face<0;
            _stride += dt*(walking? 14 : 4);
            float step = Mathf.Sin(_stride);
            float bounce = Mathf.Abs(step)*(walking?.10f:.018f);
            if (_kind==3) bounce = .12f+step*.055f;
            float squash = charge*.23f - bounce*.24f + (_hurt>0?.11f:0);
            float size = _baseSize.x;
            _body.transform.localScale = new Vector3(size+squash,_baseSize.y-squash,1);
            _body.transform.localPosition = new Vector3(_hurt>0?Mathf.Sin(_hurt*96)*.07f:0,bounce-squash*.38f,0);
            _body.transform.localRotation = Quaternion.Euler(0,0,walking?step*6:0);
            _body.color = _hurt>0 ? new Color(1,.42f,.53f) : Color.Lerp(_baseTint,new Color(1,.52f,.24f),charge);
        }
    }

    public enum Sound { Pulse, Contact, Critical, Hurt, Laser, Barrier, Rush, Nova, Spore, Ram, Wave }

    public sealed class CombatVfx : MonoBehaviour
    {
        struct Particle
        {
            public SpriteRenderer sprite;
            public Vector2 origin, velocity, size;
            public Color color;
            public float duration, left, growth;
        }
        // 环形池只回收装饰碎屑。预警、投射物和判定各自独立，不能被挤掉。
        readonly Particle[] _pool = new Particle[224];
        int _next;
        [Header("战斗预制体")]
        [SerializeField] Projectile _bolt, _spore;
        [SerializeField] SpriteRenderer _spark;
        [SerializeField] DamageNumber _number;
        [SerializeField] Sprite[] _art;
        [SerializeField, Range(8,80)] int _numberLimit=36;
        [Header("声音")]
        [SerializeField] AudioSource _source;
        [SerializeField] AudioClip[] _sounds;
        [SerializeField,Range(0,1)] float _volume=.42f;
        readonly float[] _lastSound=new float[11];
        readonly global::System.Collections.Generic.Stack<Projectile> _friendly=new(), _enemy=new();
        DamageNumber[] _numbers;
        int _serial;

        public float EffectsVolume { get; set; }=1;
        public bool ShowNumbers { get; set; }=true;
        void Awake() => _numbers=new DamageNumber[_numberLimit];

        public void Play(Sound sound)
        {
            int ix=(int)sound;
            if(!_source || ix>=_sounds.Length || !_sounds[ix] || _lastSound[ix]>Time.time) return;
            _lastSound[ix]=Time.time+.045f;
            _source.PlayOneShot(_sounds[ix],_volume*EffectsVolume);
        }

        public void Damage(Vector2 at,float unit,float damage,bool critical,bool received=false)
        {
            if (ShowNumbers)
            {
                int index=_serial++%_numbers.Length;
                if(!_numbers[index]) _numbers[index]=Instantiate(_number,transform);
                int used=0;
                for(int i=0;i<_numbers.Length;i++)
                    if(i!=index && _numbers[i]) used|=_numbers[i].Occupied(at,unit);
                int lane=0;
                while(lane<4 && (used & (1<<lane))!=0) lane++;
                _numbers[index].Show(at,unit,damage,critical,received,index,lane%4);
            }
            Play(received?Sound.Hurt:critical?Sound.Critical:Sound.Contact);
            if(!critical) return;
            Burst(at,unit,SproutArt.Gold,true);
            Emit(19,at,Vector2.one*unit*1.9f,SproutArt.Gold,.19f,-7,.55f);
            Emit(20,at,new Vector2(unit*2.7f,unit*.54f),Color.white,.12f,28,.7f);
        }

        internal Projectile Shot(bool hostile=false)
        {
            var pool=hostile?_enemy:_friendly;
            return pool.Count>0?pool.Pop():Instantiate(hostile?_spore:_bolt,transform);
        }

        internal void Recycle(Projectile shot,bool hostile)
        {
            shot.gameObject.SetActive(false);
            (hostile?_enemy:_friendly).Push(shot);
        }
        public void Emit(int tile, Vector2 at, Vector2 size, Color tint, float life,
                         float angle=0, float growth=0, Vector2 velocity=default, int order=12)
        {
            ref var p = ref _pool[_next];
            _next = (_next+1)%_pool.Length;
            if (!p.sprite) p.sprite = Instantiate(_spark,transform);
            p.sprite.enabled = true;
            p.sprite.sprite = _art[tile];
            p.sprite.sortingOrder = order;
            p.sprite.color = p.color = tint;
            p.size=size;
            p.origin=at;
            p.velocity=velocity;
            p.growth=growth;
            p.left=p.duration=life;
            SproutArt.Place(p.sprite,at,size.x,size.y,angle);
        }

        public void Burst(Vector2 at, float unit, Color color, bool heavy=false)
        {
            int n = heavy? 12:6;
            Emit(7,at,Vector2.one*unit*(heavy?1.55f:.93f),Color.white,.14f,22,-.85f);
            Emit(16,at,Vector2.one*unit*.62f,color,.24f,0,heavy?2:.8f);
            for(int i=0;i<n;i++)
            {
                float theta = i*2.4f;
                Vector2 dir = new Vector2(Mathf.Cos(theta),Mathf.Sin(theta));
                Emit(17,at,Vector2.one*unit*(.08f+.04f*(i%3)),i%3==0?Color.white:color,
                     .19f+i%4*.042f,theta*57,-.85f,dir*unit*(heavy?4:2.3f));
            }
        }

        void LateUpdate()
        {
            if (Time.timeScale<=0) return;
            for(int i=0;i<_pool.Length;i++)
            {
                ref var p=ref _pool[i];
                if (p.left<=0) continue;
                p.left-=Time.deltaTime;
                if (p.left<=0) { p.sprite.enabled=false; continue; }
                float t=1-p.left/p.duration;
                p.sprite.transform.position=p.origin+p.velocity*(t*p.duration);
                Vector2 size=p.size*(1+p.growth*t);
                p.sprite.transform.localScale=new Vector3(size.x,size.y,1);
                Color color=p.color;
                color.a*=1-t*t;
                p.sprite.color=color;
            }
        }
    }
}
