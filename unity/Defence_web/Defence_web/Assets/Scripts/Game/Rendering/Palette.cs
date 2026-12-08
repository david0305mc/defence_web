using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>색(0xRRGGBB)별 공유 재질. URP Lit을 쓰고, 없으면 Standard로 대체한다.</summary>
    public static class Palette
    {
        private static readonly Dictionary<long, Material> Cache = new Dictionary<long, Material>();
        private static Shader _lit;

        private static Shader Lit
        {
            get
            {
                if (_lit != null) return _lit;
                _lit = Shader.Find("Universal Render Pipeline/Lit");
                if (_lit == null) _lit = Shader.Find("Standard");
                return _lit;
            }
        }

        public static Color ToColor(int hex, float alpha = 1) =>
            new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, alpha);

        /// <summary>불투명 재질. GPU 인스턴싱이 켜져 있다.</summary>
        public static Material Solid(int hex, float smoothness = .12f)
        {
            long key = hex;
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            var template = Resources.Load<Material>("DefenceWeb/Surface");
            m = template != null ? new Material(template) : new Material(Lit);
            m.name = $"Solid_{hex:X6}"; m.enableInstancing = true;
            SetColor(m, ToColor(hex));
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            Cache[key] = m;
            return m;
        }

        /// <summary>빛나는 재질(빙결 수정 등).</summary>
        public static Material Emissive(int hex, int emission, float intensity)
        {
            long key = ((long)hex << 24) ^ emission ^ ((long)(intensity * 100) << 50);
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            var template = Resources.Load<Material>("DefenceWeb/Glow");
            m = new Material(template != null ? template : Solid(hex)) { name = $"Glow_{hex:X6}" };
            SetColor(m, ToColor(hex));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", ToColor(emission) * intensity);
            Cache[key] = m;
            return m;
        }

        /// <summary>반투명 재질(설치 미리보기·범위 표시). 새 인스턴스를 돌려주므로 색을 바꿔도 된다.</summary>
        public static Material Transparent(int hex, float alpha)
        {
            return FxMaterials.Create(FxBlend.Alpha, ToColor(hex, alpha));
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
    }
}
