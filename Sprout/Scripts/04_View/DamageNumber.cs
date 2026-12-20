using UnityEngine;

namespace Game.View
{
    // 固定位数和像素字形，无字体依赖。根节点在池中复用。
    public sealed class DamageNumber : MonoBehaviour
    {
        [SerializeField] SpriteRenderer[] _places;
        [SerializeField] Sprite[] _glyphs;
        [SerializeField] SpriteRenderer _critical;
        [SerializeField,Min(.1f)] float _duration=.68f;
        Vector2 _origin;
        float _left,_scale,_drift;
        Color _tint;
        Vector2 _impact;
        int _lane;

        // 同一位置短时间内的暴击、爆燃和雷爆分列显示。
        internal int Occupied(Vector2 at,float unit)
        {
            if (_left<=0 || _duration-_left>.26f || (at-_impact).sqrMagnitude>unit*unit*.36f) return 0;
            return 1<<_lane;
        }

        public void Show(Vector2 at,float unit,float amount,bool critical,bool received,int index,int lane=0)
        {
            _left=_duration;
            _impact=at;
            _lane=lane;
            _scale=unit*(critical?.72f:.49f);
            _drift=((index%3)-1)*unit*.39f;
            _origin=at+Vector2.up*unit*(.72f+index%2*.17f);
            if(lane>0)
            {
                float side=lane==1?1:lane==2?-1:0;
                _origin+=new Vector2(side*1.12f,side==0?.95f:-.2f)*unit;
                _drift=side*.35f*unit;
            }
            _tint=received?new Color32(255,102,90,255):critical?new Color32(255,223,75,255):Color.white;
            int value=Mathf.Clamp(Mathf.RoundToInt(amount),1,99999);
            int digits=value<10?1:value<100?2:value<1000?3:value<10000?4:5;
            int count=digits+(critical||received?1:0);
            _critical.enabled=critical;
            _critical.transform.localScale=new Vector3(.64f*count+1.05f,1.62f,1);
            for(int i=_places.Length-1;i>=0;i--)
            {
                var r=_places[i];
                r.enabled=i<count;
                if (!r.enabled) continue;
                int glyph;
                if(critical && i==count-1) glyph=10;
                else if(received && i==0) glyph=11;
                else { glyph=value%10; value/=10; }
                r.sprite=_glyphs[glyph];
                r.color=_tint;
                r.transform.localPosition=Vector3.right*((i-(count-1)*.5f)*.43f);
            }
            transform.position=_origin;
            transform.localScale=Vector3.one*_scale;
            gameObject.SetActive(true);
        }

        void Update()
        {
            if(Time.timeScale<=0) return;
            _left-=Time.deltaTime;
            if(_left<=0) { gameObject.SetActive(false);return; }
            float t=1-_left/_duration;
            float pop=1+Mathf.Sin(Mathf.Min(1,t*3.7f)*Mathf.PI)*.38f;
            transform.localScale=Vector3.one*(_scale*pop);
            transform.position=_origin+new Vector2(_drift*t,_scale*(3*t-1.5f*t*t));
            _tint.a=Mathf.Clamp01((1-t)*4);
            foreach(var r in _places) r.color=_tint;
            _critical.color=new Color(1,1,1,Mathf.Clamp01(1.6f-3*t));
        }
    }
}
