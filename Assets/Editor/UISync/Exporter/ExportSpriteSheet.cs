using System.IO;
using UnityEditor;
using UnityEngine;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Exporter
{
    /// <summary>
    /// NGUI atlas sprite 抠图工具。把 atlas 里指定 sprite 抠出为 PNG，
    /// 供 FigmaAdapter.createImage 上传为 image fill。
    /// 坐标处理：NGUI atlas 用 OpenGL 风格（y 朝上，原点左下），PNG 用屏幕风格（y 朝下，原点左上）。
    /// 抠图时 y 必须翻转：pngY = texHeight - spriteY - spriteHeight。
    /// </summary>
    public static class ExportSpriteSheet
    {
        private const string OUTPUT_ROOT = "Assets/Editor/UISync/Exports/Sprites";

        public static string ExportSprite(string atlasGuid, string spriteName)
        {
            if (string.IsNullOrEmpty(atlasGuid) || string.IsNullOrEmpty(spriteName))
            {
                Debug.LogWarning("[UISync] ExportSprite: atlasGuid/spriteName empty");
                return null;
            }

            string atlasPath = AssetDatabase.GUIDToAssetPath(atlasGuid);
            if (string.IsNullOrEmpty(atlasPath))
            {
                Debug.LogWarning("[UISync] ExportSprite: atlas GUID not found: " + atlasGuid);
                return null;
            }

            UIAtlas atlas = AssetDatabase.LoadAssetAtPath<UIAtlas>(atlasPath);
            if (atlas == null)
            {
                Debug.LogWarning("[UISync] ExportSprite: not a UIAtlas: " + atlasPath);
                return null;
            }

            return ExportSprite(atlas, spriteName, atlasGuid);
        }

        public static string ExportSprite(UIAtlas atlas, string spriteName, string atlasGuid)
        {
            if (atlas == null || string.IsNullOrEmpty(spriteName)) return null;

            string outDir = Path.Combine(OUTPUT_ROOT, atlasGuid);
            string outPath = Path.Combine(outDir, spriteName + ".png").Replace('\\', '/');

            // 首选：直接复制图集源文件夹里的原始独立切图（与 UIAtlas prefab 同目录，命名 {spriteName}.png）。
            // 从打包图集纹理回读像素会产生黑底 / 相邻精灵溢出等瑕疵，还会丢失 NGUI 打包时 trim 掉的透明边；
            // 源切图是作者原始像素，无损、无瑕疵，且尺寸即逻辑显示尺寸，是双向同步下最稳妥的做法。
            string copied = TryCopySourceSprite(atlasGuid, spriteName, outDir, outPath);
            if (copied != null) return copied;

            // 兜底：源切图不存在时才从打包图集抠图。
            UISpriteData sd = atlas.GetSprite(spriteName);
            if (sd == null)
            {
                Debug.LogWarning("[UISync] ExportSprite: sprite not found: " + spriteName);
                return null;
            }

            Texture2D src = atlas.spriteMaterial != null
                ? atlas.spriteMaterial.mainTexture as Texture2D
                : null;
            if (src == null)
            {
                Debug.LogWarning("[UISync] ExportSprite: atlas has no mainTexture: " + atlas.name);
                return null;
            }

            Directory.CreateDirectory(outDir);

            string atlasAssetPath = AssetDatabase.GUIDToAssetPath(atlasGuid);
            string atlasAbsPath = ToAbsolutePath(atlasAssetPath);
            if (File.Exists(outPath) && !string.IsNullOrEmpty(atlasAbsPath) && File.Exists(atlasAbsPath))
            {
                if (File.GetLastWriteTime(outPath) >= File.GetLastWriteTime(atlasAbsPath))
                {
                    return outPath;
                }
            }

            int sx = sd.x;
            int sy = sd.y;
            int sw = sd.width;
            int sh = sd.height;
            int texW = src.width;
            int texH = src.height;

            if (sx < 0) { sw += sx; sx = 0; }
            if (sy < 0) { sh += sy; sy = 0; }
            if (sx + sw > texW) sw = texW - sx;
            if (sy + sh > texH) sh = texH - sy;
            if (sw <= 0 || sh <= 0)
            {
                Debug.LogWarning("[UISync] ExportSprite: invalid sprite region: " + spriteName);
                return null;
            }

            Texture2D readable = EnsureReadable(src);
            try
            {
                int pngY = texH - sy - sh;
                Color[] pixels = readable.GetPixels(sx, pngY, sw, sh);

                var png = new Texture2D(sw, sh, TextureFormat.RGBA32, false);
                png.SetPixels(pixels);
                png.Apply();

                byte[] bytes = png.EncodeToPNG();
                if (bytes == null || bytes.Length == 0)
                {
                    Debug.LogWarning("[UISync] ExportSprite: EncodeToPNG failed: " + spriteName);
                    return null;
                }

                File.WriteAllBytes(outPath, bytes);
                Object.DestroyImmediate(png);

                AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
                return outPath;
            }
            finally
            {
                if (readable != src) Object.DestroyImmediate(readable);
            }
        }

        /// <summary>
        /// 9-slice 合成显示尺寸 PNG。用 Unity Sprite.Create + SpriteRenderer.Sliced
        /// + RenderTexture 渲染。border 无效时按比例 clamp 到合法范围，避免中间块翻转。
        /// 输出尺寸 = displayW x displayH，文件名 spriteName_sliced.png。
        /// </summary>
        public static string ExportSpriteSliced(
            UIAtlas atlas, string spriteName, string atlasGuid,
            int displayW, int displayH, SchemaEdges border)
        {
            if (atlas == null || string.IsNullOrEmpty(spriteName)) return null;
            if (displayW <= 0 || displayH <= 0) return null;

            UISpriteData sd = atlas.GetSprite(spriteName);
            if (sd == null)
            {
                Debug.LogWarning("[UISync] ExportSpriteSliced: sprite not found: " + spriteName);
                return null;
            }

            Texture2D src = atlas.spriteMaterial != null
                ? atlas.spriteMaterial.mainTexture as Texture2D
                : null;
            if (src == null)
            {
                Debug.LogWarning("[UISync] ExportSpriteSliced: atlas has no mainTexture: " + atlas.name);
                return null;
            }

            string outDir = Path.Combine(OUTPUT_ROOT, atlasGuid);
            Directory.CreateDirectory(outDir);
            string outPath = Path.Combine(outDir, spriteName + "_sliced.png").Replace('\\', '/');

            string atlasAssetPath = AssetDatabase.GUIDToAssetPath(atlasGuid);
            string atlasAbsPath = ToAbsolutePath(atlasAssetPath);
            if (File.Exists(outPath) && !string.IsNullOrEmpty(atlasAbsPath) && File.Exists(atlasAbsPath))
            {
                if (File.GetLastWriteTime(outPath) >= File.GetLastWriteTime(atlasAbsPath))
                {
                    return outPath;
                }
            }

            int sx = sd.x;
            int sy = sd.y;
            int sw = sd.width;
            int sh = sd.height;
            int texW = src.width;
            int texH = src.height;

            if (sx < 0) { sw += sx; sx = 0; }
            if (sy < 0) { sh += sy; sy = 0; }
            if (sx + sw > texW) sw = texW - sx;
            if (sy + sh > texH) sh = texH - sy;
            if (sw <= 0 || sh <= 0)
            {
                Debug.LogWarning("[UISync] ExportSpriteSliced: invalid sprite region: " + spriteName);
                return null;
            }

            int bl = Mathf.Clamp((int)border.L, 0, sw);
            int br = Mathf.Clamp((int)border.R, 0, sw);
            int bt = Mathf.Clamp((int)border.T, 0, sh);
            int bb = Mathf.Clamp((int)border.B, 0, sh);
            if (bl + br > sw - 1)
            {
                float ratio = (sw - 1f) / (bl + br);
                bl = Mathf.FloorToInt(bl * ratio);
                br = sw - 1 - bl;
            }
            if (bt + bb > sh - 1)
            {
                float ratio = (sh - 1f) / (bt + bb);
                bt = Mathf.FloorToInt(bt * ratio);
                bb = sh - 1 - bt;
            }

            Rect spriteRect = new Rect(sx, sy, sw, sh);
            Vector4 spriteBorders = new Vector4(bl, bb, br, bt);

            Sprite sprite = null;
            var rootGO = new GameObject("UISync_TempSpriteRender");
            try
            {
                sprite = Sprite.Create(src, spriteRect, new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, spriteBorders);
                if (sprite == null)
                {
                    Debug.LogWarning("[UISync] ExportSpriteSliced: Sprite.Create failed: " + spriteName);
                    return null;
                }

                var sr = rootGO.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = new Vector2(displayW, displayH);
                sr.transform.position = new Vector3(displayW / 2f, displayH / 2f, 0);

                var camGO = new GameObject("TempCam");
                camGO.transform.SetParent(rootGO.transform, false);
                var cam = camGO.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = displayH / 2f;
                cam.aspect = (float)displayW / displayH;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.cullingMask = -1;
                cam.nearClipPlane = -10f;
                cam.farClipPlane = 10f;
                cam.transform.position = new Vector3(displayW / 2f, displayH / 2f, -1f);

                var rt = RenderTexture.GetTemporary(displayW, displayH, 0, RenderTextureFormat.ARGB32);
                var prevActive = RenderTexture.active;
                try
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(displayW, displayH, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0, 0, displayW, displayH), 0, 0);
                    tex.Apply();
                    byte[] bytes = tex.EncodeToPNG();
                    Object.DestroyImmediate(tex);
                    if (bytes == null || bytes.Length == 0)
                    {
                        Debug.LogWarning("[UISync] ExportSpriteSliced: EncodeToPNG failed: " + spriteName);
                        return null;
                    }
                    File.WriteAllBytes(outPath, bytes);
                    AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
                    return outPath;
                }
                finally
                {
                    cam.targetTexture = null;
                    RenderTexture.active = prevActive;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }
            finally
            {
                Object.DestroyImmediate(rootGO);
                if (sprite != null) Object.DestroyImmediate(sprite);
            }
        }

        /// <summary>
        /// 尝试直接复制图集源文件夹里的原始独立切图（与 UIAtlas prefab 同目录，命名 {spriteName}.png）。
        /// 找不到源切图返回 null（调用方降级为打包图集抠图）。幂等：目标已存在且不旧于源则跳过。
        /// </summary>
        private static string TryCopySourceSprite(string atlasGuid, string spriteName, string outDir, string outPath)
        {
            string atlasAssetPath = AssetDatabase.GUIDToAssetPath(atlasGuid);
            if (string.IsNullOrEmpty(atlasAssetPath)) return null;

            string atlasDir = Path.GetDirectoryName(atlasAssetPath);
            if (string.IsNullOrEmpty(atlasDir)) return null;

            string srcAssetPath = (atlasDir + "/" + spriteName + ".png").Replace('\\', '/');
            string srcAbs = ToAbsolutePath(srcAssetPath);
            if (string.IsNullOrEmpty(srcAbs) || !File.Exists(srcAbs)) return null;

            Directory.CreateDirectory(outDir);
            var srcInfo = new FileInfo(srcAbs);
            if (File.Exists(outPath))
            {
                // 幂等只在"目标与源字节数一致且不旧于源"时才跳过。
                // 仅比 mtime 无法区分目标是"源复制的好图"还是"旧抠图坏图"——
                // 旧坏图 mtime 往往比图集资源新,会挡住源复制。加字节数比对保证源切图始终权威。
                var dstInfo = new FileInfo(outPath);
                if (dstInfo.Length == srcInfo.Length && dstInfo.LastWriteTime >= srcInfo.LastWriteTime)
                {
                    return outPath;
                }
            }

            File.Copy(srcAbs, outPath, true);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
            return outPath;
        }

        private static Texture2D EnsureReadable(Texture2D src)
        {
            if (src.isReadable) return src;

            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
            var prevActive = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
                copy.Apply();
                return copy;
            }
            finally
            {
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        public static string ToAbsolutePath(string assetsPath)
        {
            if (string.IsNullOrEmpty(assetsPath)) return null;
            if (!assetsPath.StartsWith("Assets/")) return null;
            string projRoot = System.Environment.CurrentDirectory.Replace('\\', '/');
            return projRoot + "/" + assetsPath;
        }
    }
}
