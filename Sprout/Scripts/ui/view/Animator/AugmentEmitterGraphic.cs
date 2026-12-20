using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.View
{
    // Produced by Tools/bake_augment.py. Keys are interleaved [time, channel0, ...].
    [global::System.Serializable]
    internal class AugmentTracks
    {
        public Tier[] tiers;
        [global::System.Serializable]
        public class Tier
        {
            public float tail;
            public Layer[] layers;
        }

        [global::System.Serializable]
        public class Layer
        {
            public string label;
            public int phase, kind, order;
            public bool additive, uniform, once;
            public float start, life, duration, rate, endRate, x, y, w, h, sx, sy, speed, drag;
            public float scrollX, scrollY, spin;
            public float[] lifespan, sizes, speeds, colors, scales;

            // Integral of the linear rate envelope and its inverse. Only visit
            // particles that can still be alive, even after minutes in a menu.
            public float Count(float t)
            {
                if (duration <= 0) return rate*t;
                t = Mathf.Min(t,duration);
                return t * (rate + .5f*(endRate-rate)*t/duration);
            }

            public float Birth(float count)
            {
                if (duration <= 0 || rate == endRate) return count/rate;
                float d = rate*rate + 2*(endRate-rate)*count/duration;
                return 2*count/(rate+Mathf.Sqrt(Mathf.Max(0,d)));
            }
        }
    }

    // All passes of one card share a canvas mesh. UV1 carries layer type,
    // normalized life, blend mode, and clock in seconds.
    internal sealed class AugmentEmitterGraphic : MaskableGraphic
    {
        AugmentTracks.Layer[] _layers;
        float _age, _hoverTime, _hover, _selection;
        int _seed;
        float _units;

        internal void Bind(AugmentTracks.Tier tier, int index)
        {
            _layers = tier.layers;
            _seed = (index+1)*7193;
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        }

        static float Channel(float[] keys, int stride, int channel, float t)
        {
            if (keys == null || keys.Length == 0) return 1;
            int end = keys.Length-stride;
            for (int i=0;i<end;i+=stride)
                if (t<=keys[i+stride])
                    return Mathf.Lerp(keys[i+channel],keys[i+stride+channel],
                        Mathf.InverseLerp(keys[i],keys[i+stride],t));
            return keys[end+channel];
        }

        static float Random01(int key)
        {
            unchecked
            {
                uint x=(uint)key;
                x = (x ^ (x>>16))*0x7feb352du;
                x = (x ^ (x>>15))*0x846ca68bu;
                return ((x ^ (x>>16)) & 65535u)/65536f;
            }
        }

        internal void Sample(float age, float hoverTime, float hover, float selection,
                             out float frame, out float background)
        {
            _age=age;
            _hoverTime=hoverTime;
            _hover=hover;
            _selection=selection;
            frame=background=0;
            foreach (var layer in _layers)
            {
                if (layer.kind < 16 || age < layer.start) continue;
                float t=layer.life>0 ? (age-layer.start)/layer.life : 0;
                if (t>1) continue;
                float alpha=Channel(layer.colors,5,4,t);
                if (layer.kind==16) frame=Mathf.Max(frame,alpha);
                else background=Mathf.Max(background,alpha);
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_layers==null) return;
            _units=rectTransform.rect.height/372f;
            for (int i=0;i<_layers.Length;i++)
            {
                var layer=_layers[i];
                if (layer.kind>=16) continue;
                if ((_selection>=0) != (layer.phase==3)) continue;
                float gain=1;
                float clock=_age;
                if (layer.phase==2)
                {
                    if (_hover<=0) continue;
                    clock=_hoverTime;
                    gain=_hover;
                }
                if (layer.phase==3) clock=_selection;
                clock-=layer.start;
                if (clock<0) continue;
                if (layer.once)
                {
                    if (layer.life<0 || clock<layer.life)
                        Draw(vh,layer,clock,gain,0);
                    continue;
                }
                if (layer.duration>0 && clock>layer.duration+layer.life) continue;
                // Pre-roll the long hover halos to avoid a dark first second.
                if (layer.kind==7 || layer.kind==8) clock+=layer.life*.5f;
                int first=Mathf.Max(0,Mathf.FloorToInt(layer.Count(clock-layer.life)));
                int last=Mathf.FloorToInt(layer.Count(clock));
                for (int j=first;j<last;j++)
                {
                    int key=_seed+i*1031+j*37;
                    Draw(vh,layer,clock-layer.Birth(j+1),gain,key);
                }
            }
        }

        void Draw(VertexHelper vh, AugmentTracks.Layer l, float age, float gain, int key)
        {
            float life=l.life*Channel(l.lifespan,2,1,Random01(key));
            float t=life<=0 ? 0 : age/life;
            if (t<0 || t>=1) return;
            float alpha=Channel(l.colors,5,4,t)*gain;
            if (alpha<.003f) return;
            float speed=l.speed*Channel(l.speeds,2,1,Random01(key+1));
            float rise=speed*(l.drag>0 ? (1-Mathf.Exp(-l.drag*age))/l.drag : age);
            float cx=(l.x+(2*Random01(key+2)-1)*l.sx)*_units;
            float cy=(l.y+(2*Random01(key+3)-1)*l.sy+rise)*_units;
            float w=l.w*Channel(l.sizes,2,1,Random01(key+4))*Channel(l.scales,3,1,t)*_units;
            float h=l.uniform ? w : l.h*Channel(l.scales,3,2,t)*_units;
            // Source sparkle scale includes a soft transparent margin. Keep the
            // visible rays within the card's column at the largest burst sizes.
            if (l.kind<=1 && l.phase!=1 && l.phase!=2)
            {
                float trim=Mathf.Lerp(.78f,.49f,Mathf.InverseLerp(100,300,l.w));
                w*=trim;
                h*=trim;
            }
            if (w<.01f || h<.01f) return;
            var v=UIVertex.simpleVert;
            v.color=new Color(Channel(l.colors,5,1,t),Channel(l.colors,5,2,t),Channel(l.colors,5,3,t),alpha);
            v.uv1=new Vector4(l.kind+32*l.phase,t,l.additive?1:0,age);
            float angle=age*l.spin*Mathf.Deg2Rad;
            float cosine=Mathf.Cos(angle), sine=Mathf.Sin(angle);
            float u=.5f+l.scrollX*age, b=.5f+l.scrollY*age;
            // Trim transparent padding on the 1024px frame/halo masks. Rotate
            // secondary UVs about the original image center, not the cropped edge.
            bool rim=l.kind>=2 && l.kind<=8;
            float dx=rim ? .24f : (l.kind>=9 && l.kind<=11 ? .32f : .5f);
            float dy=rim ? .34f : .5f;
            w*=dx*2;
            h*=dy*2;
            float ux=cosine*dx, uy=sine*dy, vx=sine*dx, vy=cosine*dy;
            int k=vh.currentVertCount;
            v.position=new Vector3(cx-w,cy-h); v.uv0=new Vector4(.5f-dx,.5f-dy,u-ux+uy,b-vx-vy); vh.AddVert(v);
            v.position=new Vector3(cx-w,cy+h); v.uv0=new Vector4(.5f-dx,.5f+dy,u-ux-uy,b-vx+vy); vh.AddVert(v);
            v.position=new Vector3(cx+w,cy+h); v.uv0=new Vector4(.5f+dx,.5f+dy,u+ux-uy,b+vx+vy); vh.AddVert(v);
            v.position=new Vector3(cx+w,cy-h); v.uv0=new Vector4(.5f+dx,.5f-dy,u+ux+uy,b+vx-vy); vh.AddVert(v);
            vh.AddTriangle(k,k+1,k+2);
            vh.AddTriangle(k,k+2,k+3);
        }
    }
}
