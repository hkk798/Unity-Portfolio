using UnityEngine;
using static Game.View.SproutArt;

namespace Game.View
{
    // 全部图层复用 CombatVfx 的短寿命槽。下方方法只画表现，不参与判定。
    internal static class RelicBursts
    {
        public static readonly Color Arc=new Color32(67,208,255,255);
        public static readonly Color Ember=new Color32(255,108,41,255);
        public static readonly Color Leaf=new Color32(139,251,92,255);

        static Vector2 Radial(int i,int count,float offset)
        {
            float a=i*(Mathf.PI*2/count)+offset;
            return new Vector2(Mathf.Cos(a),Mathf.Sin(a));
        }

        static void Stroke(CombatVfx fx, Vector2 a,Vector2 b,float width,Color color,float duration)
        {
            var d=b-a;
            fx.Emit(17,(a+b)*.5f,new Vector2(d.magnitude+width*.45f,width),color,duration,Angle(d),0,default,15);
        }

        public static void Lightning(CombatVfx fx,Vector2 a,Vector2 b,float u,int hop)
        {
            var diff=b-a;
            var normal=Vector2.Perpendicular(diff).normalized;
            float bend=Mathf.Min(u*.23f,diff.magnitude*.14f);
            Vector2 last=a;
            for(int i=1;i<=7;i++)
            {
                float swing=(i%2==0?-1:1)*(.58f+.18f*((i+hop)%3));
                var point=a+diff*(i/7f)+normal*(i==7?0:swing*bend);
                Stroke(fx,last,point,.13f*u,Arc,.29f);
                fx.Emit(17,(last+point)*.5f,new Vector2((point-last).magnitude+.025f*u,.048f*u),
                    Color.white,.22f,Angle(point-last),0,default,16);
                if(i==3) Stroke(fx,point,point+diff*.06f+normal*swing*bend*2.1f,.052f*u,Arc,.17f);
                last=point;
            }
            fx.Emit(7,b,Vector2.one*u*.96f,Color.white,.2f,25,-.63f,default,17);
            fx.Emit(16,b,Vector2.one*u*.55f,Arc,.34f,0,1.4f);
            fx.Play(Sound.Laser);
        }

        public static void Blast(CombatVfx fx,Vector2 at,float radius,Color color)
        {
            fx.Emit(15,at,Vector2.one*radius*1.95f,new Color(color.r,color.g,color.b,.24f),.22f,0,0,default,3);
            fx.Emit(24,at,Vector2.one*radius*1.05f,color,.35f,0,.92f);
            fx.Emit(16,at,Vector2.one*radius*1.4f,Color.white,.2f,0,.41f);
            for(int i=0;i<10;i++)
            {
                var dir=Radial(i,10,.19f);
                fx.Emit(20,at+dir*radius*.54f,new Vector2(.46f,.14f)*radius,
                    i%2==0?color:Color.white,.27f,Angle(dir),-.65f,dir*radius*1.45f);
            }
            fx.Play(Sound.Nova);
        }

        public static void Heal(CombatVfx fx,Vector2 at,float u)
        {
            for(int i=-1;i<=1;i++)
                fx.Emit(21,at+new Vector2(i*.68f,.62f-.25f*Mathf.Abs(i))*u,
                    Vector2.one*u*.42f,Leaf,.55f,0,-.1f,Vector2.up*u*1.6f,18);
        }

        public static void Bloom(CombatVfx fx,Vector2 at,float radius,bool shield)
        {
            fx.Emit(24,at,Vector2.one*radius*1.75f,Mint,.5f,0,.16f);
            fx.Emit(16,at,Vector2.one*radius*1.6f,Leaf,.4f,0,.25f);
            for(int i=0;i<12;i++)
            {
                var d=Radial(i,12,0);
                fx.Emit(20,at+d*radius*.78f,new Vector2(.45f,.23f)*radius,
                    i%2==0?Leaf:Mint,.47f,Angle(d)+30,-.4f,d*radius*.47f);
            }
            if(shield)
            {
                fx.Emit(15,at,Vector2.one*radius*1.75f,new Color(.2f,1,.64f,.33f),.55f);
                fx.Emit(7,at+Vector2.up*radius,Vector2.one*radius*.72f,Color.white,.58f,0,-.65f,default,19);
            }
            fx.Play(Sound.Barrier);
        }
    }
}
