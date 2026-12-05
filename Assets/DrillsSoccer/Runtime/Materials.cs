using System.Collections.Generic;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>The only place that creates materials for 3D shapes.
    /// A build leaves out every shader that nothing references, and a missing shader draws pink.
    /// So all materials use the shaders listed in <see cref="RequiredShaders"/>, and the build script
    /// adds exactly those to the project's "Always Included Shaders". Tests check both sides.</summary>
    public static class Materials
    {
        public const string LitShader = "Legacy Shaders/Diffuse";
        public const string TransparentShader = "Sprites/Default";

        public static readonly string[] RequiredShaders = { LitShader, TransparentShader };

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        static Shader Find(string name)
        {
            Shader shader = Shader.Find(name);
            if (shader == null) Debug.LogError($"Shader '{name}' is missing from the build. Check BuildScript.EnsureShadersIncluded.");
            return shader;
        }

        /// <summary>A shared, lit, opaque material. Do not change its colour: it is shared.</summary>
        public static Material Lit(Color color)
        {
            string key = "lit" + ColorUtility.ToHtmlStringRGBA(color);
            if (Cache.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(Find(LitShader)) { color = color, name = "Lit " + key };
            Cache[key] = m;
            return m;
        }

        /// <summary>A new lit material with a texture (not shared).</summary>
        public static Material LitTextured(Texture texture)
        {
            return new Material(Find(LitShader)) { mainTexture = texture, color = Color.white, name = "Lit textured" };
        }

        /// <summary>A shared, lit material with a texture tinted by a colour (white keeps the texture as it is).</summary>
        public static Material LitTextured(Texture texture, Color tint)
        {
            string key = "litt" + (texture != null ? texture.GetInstanceID().ToString() : "-") + ColorUtility.ToHtmlStringRGBA(tint);
            if (Cache.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(Find(LitShader)) { mainTexture = texture, color = tint, name = "Lit textured " + key };
            Cache[key] = m;
            return m;
        }

        /// <summary>A shared, unlit, see-through material (colour alpha is the opacity).</summary>
        public static Material Transparent(Color color)
        {
            string key = "tr" + ColorUtility.ToHtmlStringRGBA(color);
            if (Cache.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(Find(TransparentShader)) { color = color, name = "Transparent " + key };
            Cache[key] = m;
            return m;
        }

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }
    }
}
