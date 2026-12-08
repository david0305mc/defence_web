using System.Collections.Generic;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>
    /// 웹(Three.js)의 저폴리 도형을 Unity 메시로 만든다. 면마다 정점을 나눠 평면 음영으로 보인다.
    /// 모든 도형은 볼록하므로 삼각형 방향을 중심 기준으로 자동으로 바깥을 향하게 맞춘다.
    /// 만든 메시는 크기별로 캐시해 공유한다.
    /// </summary>
    public static class MeshFactory
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        private sealed class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();
            public Vector3 Center;
            public bool FlatUp;

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                var n = Vector3.Cross(b - a, c - a);
                bool flip = FlatUp ? n.y < 0 : Vector3.Dot(n, (a + b + c) / 3f - Center) < 0;
                int i = Vertices.Count;
                Vertices.Add(a);
                Vertices.Add(flip ? c : b);
                Vertices.Add(flip ? b : c);
                Triangles.Add(i);
                Triangles.Add(i + 1);
                Triangles.Add(i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Tri(a, b, c);
                Tri(a, c, d);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(Vertices);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static Mesh Cached(string key, System.Func<Mesh> create)
        {
            if (Cache.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            mesh = create();
            Cache[key] = mesh;
            return mesh;
        }

        /// <summary>가운데가 원점인 상자.</summary>
        public static Mesh Box(float w, float h, float d) => Cached($"box{w}:{h}:{d}", () =>
        {
            var b = new Builder();
            float x = w / 2, y = h / 2, z = d / 2;
            var p = new[]
            {
                new Vector3(-x, -y, -z), new Vector3(x, -y, -z), new Vector3(x, y, -z), new Vector3(-x, y, -z),
                new Vector3(-x, -y, z), new Vector3(x, -y, z), new Vector3(x, y, z), new Vector3(-x, y, z),
            };
            b.Quad(p[0], p[1], p[2], p[3]);
            b.Quad(p[5], p[4], p[7], p[6]);
            b.Quad(p[4], p[0], p[3], p[7]);
            b.Quad(p[1], p[5], p[6], p[2]);
            b.Quad(p[3], p[2], p[6], p[7]);
            b.Quad(p[4], p[5], p[1], p[0]);
            return b.Build("Box");
        });

        /// <summary>Web heroBodyGeometry: four subdivisions and an .08 rounded edge.</summary>
        public static Mesh HeroBody() => Cached("hero-body", () =>
        {
            var b = new Builder();
            Vector3 Rounded(Vector3 p)
            {
                var inner = new Vector3(Mathf.Clamp(p.x,-.42f,.42f),Mathf.Clamp(p.y,-.42f,.42f),Mathf.Clamp(p.z,-.42f,.42f));
                return inner + (p-inner).normalized*.08f;
            }
            var axes = new[]{Vector3.right,Vector3.up,Vector3.forward};
            for(int face=0;face<3;face++) for(int sign=-1;sign<=1;sign+=2)
            {
                var n=axes[face]*sign*.5f;var u=axes[(face+1)%3];var v=axes[(face+2)%3];
                for(int x=0;x<4;x++) for(int y=0;y<4;y++)
                {
                    float a=x*.25f-.5f,c=y*.25f-.5f;
                    b.Quad(Rounded(n+u*a+v*c),Rounded(n+u*(a+.25f)+v*c),Rounded(n+u*(a+.25f)+v*(c+.25f)),Rounded(n+u*a+v*(c+.25f)));
                }
            }
            return b.Build("Rounded hero body");
        });

        /// <summary>Three.js CylinderGeometry(위 반지름, 아래 반지름, 높이, 분할). 가운데가 원점.</summary>
        public static Mesh Cylinder(float top, float bottom, float height, int segments) => Cached($"cyl{top}:{bottom}:{height}:{segments}", () =>
        {
            var b = new Builder();
            float y = height / 2;
            var up = new Vector3(0, y, 0);
            var down = new Vector3(0, -y, 0);
            for (int i = 0; i < segments; i++)
            {
                // Three.js와 같은 시작 각(+Z 방향에서 시작)을 써서 4각뿔 지붕이 같은 방향을 향하게 한다.
                float a0 = i * Mathf.PI * 2 / segments, a1 = (i + 1) * Mathf.PI * 2 / segments;
                var t0 = new Vector3(Mathf.Sin(a0) * top, y, Mathf.Cos(a0) * top);
                var t1 = new Vector3(Mathf.Sin(a1) * top, y, Mathf.Cos(a1) * top);
                var b0 = new Vector3(Mathf.Sin(a0) * bottom, -y, Mathf.Cos(a0) * bottom);
                var b1 = new Vector3(Mathf.Sin(a1) * bottom, -y, Mathf.Cos(a1) * bottom);
                if (top > 0)
                {
                    b.Quad(b0, b1, t1, t0);
                    b.Tri(up, t0, t1);
                }
                else b.Tri(b0, b1, up);
                if (bottom > 0) b.Tri(down, b1, b0);
            }
            return b.Build("Cylinder");
        });

        /// <summary>Three.js ConeGeometry(반지름, 높이, 분할).</summary>
        public static Mesh Cone(float radius, float height, int segments) => Cylinder(0, radius, height, segments);

        /// <summary>정팔면체.</summary>
        public static Mesh Octahedron(float r) => Cached($"oct{r}", () =>
        {
            var b = new Builder();
            var px = new Vector3(r, 0, 0);
            var nx = new Vector3(-r, 0, 0);
            var py = new Vector3(0, r, 0);
            var ny = new Vector3(0, -r, 0);
            var pz = new Vector3(0, 0, r);
            var nz = new Vector3(0, 0, -r);
            foreach (var y in new[] { py, ny })
            {
                b.Tri(y, px, pz);
                b.Tri(y, pz, nx);
                b.Tri(y, nx, nz);
                b.Tri(y, nz, px);
            }
            return b.Build("Octahedron");
        });

        /// <summary>정이십면체(Three.js IcosahedronGeometry detail 0).</summary>
        public static Mesh Icosahedron(float r) => Cached($"ico{r}", () =>
        {
            var b = new Builder();
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized * r;
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int i = 0; i < f.Length; i += 3) b.Tri(v[f[i]], v[f[i + 1]], v[f[i + 2]]);
            return b.Build("Icosahedron");
        });

        /// <summary>바닥에 눕힌 고리(XZ 평면, 위를 향함).</summary>
        public static Mesh Ring(float inner, float outer, int segments) => Cached($"ring{inner}:{outer}:{segments}", () =>
        {
            var b = new Builder { FlatUp = true };
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2 / segments, a1 = (i + 1) * Mathf.PI * 2 / segments;
                var i0 = new Vector3(Mathf.Cos(a0) * inner, 0, Mathf.Sin(a0) * inner);
                var i1 = new Vector3(Mathf.Cos(a1) * inner, 0, Mathf.Sin(a1) * inner);
                var o0 = new Vector3(Mathf.Cos(a0) * outer, 0, Mathf.Sin(a0) * outer);
                var o1 = new Vector3(Mathf.Cos(a1) * outer, 0, Mathf.Sin(a1) * outer);
                b.Quad(i0, o0, o1, i1);
            }
            return b.Build("Ring");
        });

        /// <summary>바닥에 눕힌 사각형(XZ 평면, 위를 향함). 가운데가 원점.</summary>
        public static Mesh Plane(float w, float d) => Cached($"plane{w}:{d}", () =>
        {
            var b = new Builder { FlatUp = true };
            float x = w / 2, z = d / 2;
            b.Quad(new Vector3(-x, 0, -z), new Vector3(x, 0, -z), new Vector3(x, 0, z), new Vector3(-x, 0, z));
            return b.Build("Plane");
        });

        /// <summary>바닥 원판(XZ 평면).</summary>
        public static Mesh Disc(float radius, int segments) => Ring(0.0001f, radius, segments);
    }
}
