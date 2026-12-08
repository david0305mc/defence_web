using UnityEngine;
using UnityEngine.Rendering;

namespace DefenceWeb.Game.Rendering
{
    public enum FxBlend { Alpha, Additive, Opaque, OverlayAlpha }

    /// <summary>
    /// DefenceWeb/InstancedColor 셰이더로 만든 무조명 재질. 웹의 MeshBasicMaterial에 해당한다.
    /// 셰이더가 Resources에 있어 빌드에서도 투명·가산 혼합이 빠지지 않는다.
    /// </summary>
    public static class FxMaterials
    {
        private static Shader _shader;
        private static readonly Material[] Shared = new Material[4];

        public static Shader Shader
        {
            get
            {
                if (_shader != null) return _shader;
                _shader = Resources.Load<Shader>("DefenceWeb/InstancedColor");
                if (_shader == null) _shader = Shader.Find("DefenceWeb/InstancedColor");
                return _shader;
            }
        }

        /// <summary>새 재질. 색을 따로 바꿔야 하는 개별 오브젝트용.</summary>
        public static Material Create(FxBlend blend, Color color)
        {
            var m = new Material(Shader) { name = $"Fx_{blend}", enableInstancing = true };
            Apply(m, blend);
            m.SetColor("_Color", color);
            return m;
        }

        /// <summary>인스턴스마다 색을 주는 묶음 그리기용 공유 재질.</summary>
        public static Material Get(FxBlend blend)
        {
            int i = (int)blend;
            if (Shared[i] == null) Shared[i] = Create(blend, Color.white);
            return Shared[i];
        }

        private static void Apply(Material m, FxBlend blend)
        {
            switch (blend)
            {
                case FxBlend.Additive:
                    m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)BlendMode.One);
                    m.SetFloat("_ZWrite", 0);
                    m.renderQueue = (int)RenderQueue.Transparent + 10;
                    break;
                case FxBlend.Opaque:
                    m.SetFloat("_SrcBlend", (float)BlendMode.One);
                    m.SetFloat("_DstBlend", (float)BlendMode.Zero);
                    m.SetFloat("_ZWrite", 1);
                    m.renderQueue = (int)RenderQueue.Geometry + 10;
                    break;
                case FxBlend.OverlayAlpha:
                    m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0);
                    m.SetFloat("_ZTest", (float)CompareFunction.Always);
                    m.renderQueue = (int)RenderQueue.Transparent + 20;
                    break;
                default:
                    m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0);
                    m.renderQueue = (int)RenderQueue.Transparent;
                    break;
            }
        }
    }

    /// <summary>
    /// 같은 메시를 인스턴스마다 위치·색을 달리해 한 번에 그린다(고정 크기 버퍼, 프레임마다 할당 없음).
    /// </summary>
    public sealed class InstanceBatch
    {
        private const int Chunk = 1023;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly Mesh _mesh;
        private readonly Matrix4x4[] _matrices;
        private readonly Vector4[] _colors;
        private readonly Vector4[] _chunkColors = new Vector4[Chunk];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private RenderParams _params;
        public int Count;

        public int Capacity => _matrices.Length;

        public InstanceBatch(Mesh mesh, Material material, int capacity, bool shadows = false)
        {
            _mesh = mesh;
            _matrices = new Matrix4x4[capacity];
            _colors = new Vector4[capacity];
            _params = new RenderParams(material)
            {
                worldBounds = new Bounds(Vector3.zero, new Vector3(160, 60, 160)),
                shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = false,
                matProps = _block,
            };
        }

        public bool Add(Matrix4x4 matrix, Color color)
        {
            if (Count >= _matrices.Length) return false;
            _matrices[Count] = matrix;
            _colors[Count] = color;
            Count++;
            return true;
        }

        public void Draw()
        {
            for (int start = 0; start < Count; start += Chunk)
            {
                int n = Mathf.Min(Chunk, Count - start);
                System.Array.Copy(_colors, start, _chunkColors, 0, n);
                _block.SetVectorArray(ColorId, _chunkColors);
                Graphics.RenderMeshInstanced(_params, _mesh, 0, _matrices, n, start);
            }
            Count = 0;
        }
    }
}
