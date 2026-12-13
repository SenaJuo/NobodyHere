using UnityEngine;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// URP 환경에서 핑크 머티리얼이 나지 않도록 안전하게 색상 머티리얼을 생성하는 유틸리티.
    /// </summary>
    public static class VisualFactory
    {
        private static Shader _cachedShader;

        private static Shader GetDefaultShader()
        {
            if (_cachedShader != null) return _cachedShader;

            _cachedShader = Shader.Find("Universal Render Pipeline/Lit");
            if (_cachedShader == null) _cachedShader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (_cachedShader == null) _cachedShader = Shader.Find("Standard");
            if (_cachedShader == null) _cachedShader = Shader.Find("Sprites/Default");
            return _cachedShader;
        }

        public static Material CreateColorMaterial(Color color, float emissionIntensity = 0f)
        {
            var mat = new Material(GetDefaultShader());
            mat.color = color;
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }

            if (emissionIntensity > 0.001f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emissionIntensity);
            }

            return mat;
        }
    }
}
