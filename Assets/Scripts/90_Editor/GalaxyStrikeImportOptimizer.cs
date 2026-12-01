// [UNITY-SKILL:SPRITEATLAS]
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;

/// <summary>One-shot Android import pass: ASTC textures, streamed BGM, ADPCM SFX, sprite atlases. Safe to re-run.</summary>
public static class GalaxyStrikeImportOptimizer
{
    private const string Android = "Android";
    private const int MaxSize = 2048;
    private const int AtlasableMax = 1024; // bigger panel art would hog a whole atlas page, so it stays standalone
    private const string AtlasDir = "Assets/Sprites/Atlases";
    private static readonly string[] TextureRoots = { "Assets/Sprites", "Assets/Art", "Assets/Resources" };
    private static readonly string[] BgmPaths = { "Assets/Sounds/bgm_music.mp3", "Assets/Resources/Audio/Intercept_Course.mp3" };

    [MenuItem("GalaxyStrike/Optimize Imports")]
    public static void OptimizeImports()
    {
        int texChanged = 0, texTotal = 0, bgm = 0, sfx = 0;
        var atlases = AtlasGroups();
        var atlased = new HashSet<string>(atlases.Values.SelectMany(v => v));
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", TextureRoots))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                texTotal++;
                if (OptimizeTexture(ti, atlased.Contains(path))) { ti.SaveAndReimport(); texChanged++; }
            }

            foreach (var path in BgmPaths)
                if (AssetImporter.GetAtPath(path) is AudioImporter ai && SetAudio(ai, AudioClipLoadType.Streaming, AudioCompressionFormat.Vorbis, 0.5f, true)) bgm++;

            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Sounds" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (BgmPaths.Contains(path)) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null || clip.length >= 5f) continue;
                if (AssetImporter.GetAtPath(path) is AudioImporter ai && SetAudio(ai, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 1f, false)) sfx++;
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }

        int written = atlases.Count(kv => WriteAtlas(kv.Key, kv.Value));
        Debug.Log($"[ImportOptimizer] Textures changed {texChanged}/{texTotal} ({atlased.Count} atlas sources), BGM changed {bgm}, SFX changed {sfx}, atlases written {written}.");
    }

    // Atlas sources stay uncompressed: only the packed atlas ships, so compressing them just double-compresses.
    private static bool OptimizeTexture(TextureImporter ti, bool atlasSource)
    {
        bool changed = false;
        if (ti.maxTextureSize > MaxSize) { ti.maxTextureSize = MaxSize; changed = true; }
        if (ti.textureType == TextureImporterType.Sprite && ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }

        var format = atlasSource ? TextureImporterFormat.RGBA32
            : ti.filterMode == FilterMode.Point ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
        var s = ti.GetPlatformTextureSettings(Android);
        int size = Mathf.Min(ti.maxTextureSize, MaxSize);
        if (!s.overridden || s.format != format || s.maxTextureSize != size)
        {
            s.overridden = true;
            s.format = format;
            s.maxTextureSize = size;
            ti.SetPlatformTextureSettings(s);
            changed = true;
        }
        return changed;
    }

    private static bool SetAudio(AudioImporter ai, AudioClipLoadType load, AudioCompressionFormat fmt, float quality, bool background)
    {
        var s = ai.defaultSampleSettings;
        if (s.loadType == load && s.compressionFormat == fmt && Mathf.Approximately(s.quality, quality) && ai.loadInBackground == background) return false;
        s.loadType = load;
        s.compressionFormat = fmt;
        s.quality = quality;
        ai.defaultSampleSettings = s;
        ai.loadInBackground = background;
        ai.SaveAndReimport();
        return true;
    }

    private static Dictionary<string, List<string>> AtlasGroups()
    {
        Directory.CreateDirectory(AtlasDir);
        var groups = new Dictionary<string, List<string>>();
        foreach (var dir in Directory.GetDirectories("Assets/Sprites/UI"))
        {
            var folder = dir.Replace(Path.DirectorySeparatorChar, '/');
            groups[$"{AtlasDir}/UI_{Path.GetFileName(folder)}.spriteatlasv2"] = SmallTextures(folder).ToList();
        }
        groups[$"{AtlasDir}/Gameplay.spriteatlasv2"] =
            SmallTextures("Assets/Sprites/Bullets/Prepared").Append("Assets/Sprites/listEnemy_removebg.png").ToList();
        foreach (var key in groups.Where(kv => kv.Value.Count < 2).Select(kv => kv.Key).ToList())
            groups.Remove(key); // one texture gains nothing from an atlas
        return groups;
    }

    private static IEnumerable<string> SmallTextures(string folder) =>
        AssetDatabase.FindAssets("t:Texture2D", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p) is { } t && Mathf.Max(t.width, t.height) <= AtlasableMax);

    private static bool WriteAtlas(string path, List<string> texturePaths)
    {
        var list = texturePaths.SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<Sprite>().Cast<Object>().ToArray();
        if (list.Length == 0) return false;

        var asset = new SpriteAtlasAsset();
        asset.Add(list);
        SpriteAtlasAsset.Save(asset, path);
        AssetDatabase.ImportAsset(path);

        if (AssetImporter.GetAtPath(path) is not SpriteAtlasImporter imp) return false;
        imp.includeInBuild = true;
        var packing = imp.packingSettings;
        packing.enableRotation = false; // UI Images do not support rotated packing
        packing.enableTightPacking = false; // tight packing breaks UI Image fill/slice
        packing.padding = 4;
        imp.packingSettings = packing;
        var tex = imp.textureSettings;
        tex.generateMipMaps = false;
        imp.textureSettings = tex;
        imp.SetPlatformSettings(new TextureImporterPlatformSettings
        {
            name = Android, overridden = true, maxTextureSize = MaxSize, format = TextureImporterFormat.ASTC_6x6,
        });
        imp.SaveAndReimport();
        return true;
    }
}
#endif
