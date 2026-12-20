using Game.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.View
{
    // A small vector fallback for catalog entries without an assigned icon.
    public sealed class AugmentEmblem : MaskableGraphic
    {
        AugmentData _data;
        public void Bind(AugmentData data)
        {
            _data = data;
            raycastTarget = false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_data == null) return;
            Rect rect = rectTransform.rect;
            float unit = Mathf.Min(rect.width, rect.height) / 100f;
            Color low = _data.Rarity == AugmentRarity.Gold ? new Color(.95f,.49f,.08f) :
                _data.Rarity == AugmentRarity.Silver ? new Color(.38f,.62f,.86f) : new Color(.77f,.35f,1);
            Color top = _data.Rarity == AugmentRarity.Prismatic ? new Color(.31f,1,1) : Color.white;

            void Vertex(Vector2 p, float light)
            {
                float t = Mathf.Clamp01((p.y + .3f*p.x + 38)/76);
                Color c = Color.Lerp(low, top, t);
                c = Color.Lerp(c,Color.white,light);
                vh.AddVert(rect.center+p*unit,c,Vector2.zero);
            }
            void Line(float x,float y,float xx,float yy,float w)
            {
                Vector2 a = new Vector2(x,y), b = new Vector2(xx,yy);
                Vector2 n = Vector2.Perpendicular(b-a).normalized * w*.5f;
                int k = vh.currentVertCount;
                Vertex(a-n,0); Vertex(a+n,.46f); Vertex(b+n,.46f); Vertex(b-n,0);
                vh.AddTriangle(k,k+1,k+2);
                vh.AddTriangle(k,k+2,k+3);
            }
            void Ring(float r, float w, int sides)
            {
                for(int i=0; i<sides; ++i)
                {
                    float step = Mathf.PI*2/sides;
                    Line(r*Mathf.Sin(i*step),r*Mathf.Cos(i*step),
                        r*Mathf.Sin((i+1)*step),r*Mathf.Cos((i+1)*step),w);
                }
            }
            void Star(float x,float y,float r)
            {
                int k = vh.currentVertCount;
                Vertex(new Vector2(x,y),.85f);
                for(int i=0;i<8;i++)
                {
                    float a=i*Mathf.PI*.25f;
                    Vertex(new Vector2(x,y)+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r*(i%2==0?1:.32f),0);
                }
                for(int i=0;i<8;i++) vh.AddTriangle(k,k+1+i,k+1+(i+1)%8);
            }

            Ring(46,1.1f,6);
            Ring(41,.65f,6);
            Star(-40,0,6); Star(40,0,6);
            switch (_data.Id)
            {
                case "hp_big":
                    Line(0,-24,0,24,14); Line(-24,0,24,0,14); break;
                case "atk_flat":
                    Line(-10,-10,19,19,11); Line(-22,1,1,-22,5);
                    Line(-13,-13,-22,-22,6); Star(20,20,10); break;
                case "move_fast":
                    for (int i=0;i<3;i++) Line(-26+i*4,14-i*13,26-i*7,20-i*13,6);
                    break;
                case "as_fast":
                    Line(12,26,-9,-3,10); Line(-12,0,12,0,8); Line(9,3,-12,-26,10); break;
                case "crit_up":
                    Ring(19,3.5f,32); Star(0,0,15);
                    for(int i=-1;i<=1;i+=2) { Line(0,i*15,0,i*29,3); Line(i*15,0,i*29,0,3); }
                    break;
                case "crit_dmg":
                    Star(0,0,28); Star(18,16,9); Star(-19,-14,6); break;
                case "lifesteal":
                    Line(0,26,-17,-6,5); Line(0,26,17,-6,5);
                    Line(-17,-5,0,-24,5); Line(17,-5,0,-24,5); Star(0,-5,12); break;
                default:
                    Ring(27,4,4); Ring(17,2,4); Star(0,0,14); Star(18,18,7); Star(-18,-18,7); break;
            }
        }
    }
}