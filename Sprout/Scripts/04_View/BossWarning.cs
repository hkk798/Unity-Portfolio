using UnityEngine;
using System.Collections.Generic;

namespace Game.View
{
    // Coordinates and widths are in world space. Rendering uses the same snapshot as collision.
    public readonly struct DangerZone
    {
        public readonly Vector2 A,B;
        public readonly float Radius,Inner;
        public bool Round => A==B;
        public DangerZone(Vector2 a,Vector2 b,float radius,float inner=0)
        { A=a;B=b;Radius=radius;Inner=inner; }

        public bool Contains(Vector2 point)
        {
            float distance=SproutArt.LineDistance(point,A,B);
            return distance<=Radius && distance>=Inner;
        }
    }

    [RequireComponent(typeof(MeshRenderer),typeof(MeshFilter))]
    public sealed class BossWarning : MonoBehaviour
    {
        readonly List<Vector3> _points=new(4096);
        readonly List<Color32> _colors=new(4096);
        readonly List<int> _triangles=new(6144);
        Mesh _mesh;
        Matrix4x4 _local;
        float _unit;
        Color _edge,_fill,_hot;

        void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }

        public void Hide()
        {
            if (_mesh) _mesh.Clear();
        }

        static Color Fade(Color c,float a) { c.a=a; return c; }

        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color color)
        {
            int n=_points.Count;
            _points.Add(_local.MultiplyPoint3x4(a));
            _points.Add(_local.MultiplyPoint3x4(b));
            _points.Add(_local.MultiplyPoint3x4(c));
            _points.Add(_local.MultiplyPoint3x4(d));
            for(int i=0;i<4;i++)_colors.Add(color);
            _triangles.Add(n);_triangles.Add(n+1);_triangles.Add(n+2);
            _triangles.Add(n);_triangles.Add(n+2);_triangles.Add(n+3);
        }

        void Line(Vector2 a,Vector2 b,float width,Color tint)
        {
            Vector2 normal=Vector2.Perpendicular(b-a).normalized*(width*.5f);
            Quad(a-normal,b-normal,b+normal,a+normal,tint);
        }

        void Arc(Vector2 p,float inner,float outer,float start,float span,Color c,int steps)
        {
            Vector2 prev=new Vector2(Mathf.Cos(start),Mathf.Sin(start));
            for(int i=1;i<=steps;i++)
            {
                float a=start+span*i/steps;
                Vector2 now=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                Quad(p+prev*inner,p+prev*outer,p+now*outer,p+now*inner,c);
                prev=now;
            }
        }

        void Circle(DangerZone z,float t)
        {
            const float full=2*Mathf.PI;
            float r=z.Radius,w=.065f*_unit,inside=z.Inner;
            Arc(z.A,inside,r,0,full,_fill,48);
            Arc(z.A,r-w,r,0,full,_edge,48);
            if(inside>0)Arc(z.A,inside,inside+w,0,full,_edge,48);
            float progress=Mathf.Lerp(inside+w,r,t);
            Arc(z.A,progress-w,progress,0,full,_hot,48);
            for(int j=0;j<8;j++)
            {
                float angle=j*full/8;
                Vector2 dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Line(z.A+dir*(r-.22f*_unit),z.A+dir*(r+.08f*_unit),w,_hot);
            }
            if(inside>0)return;
            Vector2 x=Vector2.right*.27f*_unit,y=Vector2.up*.27f*_unit;
            Line(z.A-x,z.A+x,w,_hot);
            Line(z.A-y,z.A+y,w,_hot);
        }

        void Lane(DangerZone z,float t)
        {
            Vector2 dir=(z.B-z.A).normalized,n=Vector2.Perpendicular(dir);
            float r=z.Radius,w=.052f*_unit;
            float angle=Mathf.Atan2(n.y,n.x);
            Line(z.A,z.B,2*r,_fill);
            for(int i=0;i<2;i++)
            {
                Vector2 at=i==0?z.A:z.B;
                Arc(at,0,r,angle+i*Mathf.PI,Mathf.PI,_fill,12);
                Arc(at,Mathf.Max(0,r-w),r,angle+i*Mathf.PI,Mathf.PI,_edge,12);
                Vector2 offset=n*(r-w*.5f)*(i==0?1:-1);
                Line(z.A+offset,z.B+offset,w,_edge);
                Line(z.A+offset,Vector2.Lerp(z.A,z.B,t)+offset,w*1.4f,_hot);
            }
            float size=Mathf.Min(.3f*_unit,r*.65f);
            for(int i=0;i<5;i++)
            {
                Vector2 at=Vector2.Lerp(z.A,z.B,(i+t)/5);
                Line(at-dir*size+n*size,at,w,_hot);
                Line(at-dir*size-n*size,at,w,_hot);
            }
        }

        public void Draw(DangerZone[] zones,int count,Color color,float unit,float t,bool impact,bool spores=false)
        {
            if(!_mesh)
            {
                _mesh=new Mesh {name="Boss telegraph"};
                _mesh.MarkDynamic();
                GetComponent<MeshFilter>().sharedMesh=_mesh;
            }
            _unit=unit;
            _local=transform.worldToLocalMatrix;
            _edge=Color.Lerp(color,Color.white,t*.48f);
            _fill=Fade(color,impact?.52f:.13f+t*.19f);
            _hot=Fade(new Color(1,.96f,.78f),impact?1:.58f+.42f*t);
            _points.Clear();_colors.Clear();_triangles.Clear();
            for(int i=0;i<count;i++)
                if(zones[i].Round) Circle(zones[i],t);
                else if(spores)
                {
                    var z=zones[i];
                    Vector2 dir=(z.B-z.A).normalized,normal=Vector2.Perpendicular(dir);
                    for(int j=0;j<18;j++)
                    {
                        Vector2 p=z.A+dir*((j+t)*1.5f*_unit);
                        Line(p,p+dir*_unit*.7f,.06f*_unit,_edge);
                        for(int side=-1;side<=1;side+=2)
                        {
                            Vector2 edge=p+side*normal*z.Radius;
                            Line(edge,edge+dir*_unit*.44f,.034f*_unit,_edge);
                        }
                        if(j<6)Arc(p,.11f*_unit,.19f*_unit,0,Mathf.PI*2,_hot,8);
                    }
                }
                else Lane(zones[i],t);
            _mesh.Clear();
            _mesh.SetVertices(_points);_mesh.SetColors(_colors);_mesh.SetTriangles(_triangles,0);
        }
    }
}
