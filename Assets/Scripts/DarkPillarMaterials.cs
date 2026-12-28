using UnityEngine;
using UnityEngine.Rendering;

namespace Dreamwalker
{
    /// <summary>
    /// 沒有指定材質時，臨時做一個能顯示的材質。
    /// URP（Universal 3D 範本）和內建渲染管線都能用，不會變成粉紅色。
    /// </summary>
    public static class DarkPillarMaterials
    {
        private static bool UsesScriptableRenderPipeline => GraphicsSettings.currentRenderPipeline != null;

        /// <summary>會受光影響的材質（給闇柱本體）。</summary>
        public static Material MakeLit(Color color)
        {
            Shader shader = UsesScriptableRenderPipeline
                ? Shader.Find("Universal Render Pipeline/Lit")
                : Shader.Find("Standard");
            return Make(shader, color, "DarkPillar_Lit");
        }

        /// <summary>不受光影響、一定看得到的材質（給錨點標記和預覽線）。</summary>
        public static Material MakeUnlit(Color color)
        {
            Shader shader = UsesScriptableRenderPipeline
                ? Shader.Find("Universal Render Pipeline/Unlit")
                : Shader.Find("Unlit/Color");
            return Make(shader, color, "DarkPillar_Unlit");
        }

        public static void SetColor(Material material, Color color)
        {
            if (material == null) return;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        private static Material Make(Shader shader, Color color, string name)
        {
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogWarning("沉夢行者：找不到可用的 Shader，闇柱可能會顯示成粉紅色。可以在 Dark Pillar Caster 的材質欄位自己指定材質。");
                return null;
            }

            Material material = new Material(shader) { name = name };
            SetColor(material, color);
            return material;
        }
    }
}
