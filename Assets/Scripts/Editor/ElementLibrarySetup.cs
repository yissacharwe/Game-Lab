using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates Assets/Resources/ElementLibrary.asset if it's missing and fills each element's
/// animation frames from the matching tag in Assets/Sprites/elements.aseprite.
/// Menu: Tools → Orpheus → Refill Element Sprites (after editing elements.aseprite).
/// </summary>
[InitializeOnLoad]
public static class ElementLibrarySetup
{
    private const string LibraryPath = "Assets/Resources/ElementLibrary.asset";
    private const string AsepritePath = "Assets/Sprites/elements.aseprite";

    static ElementLibrarySetup()
    {
        EditorApplication.delayCall += () => EnsureLibrary(false);
    }

    [MenuItem("Tools/Orpheus/Refill Element Sprites")]
    private static void RefillMenu()
    {
        var lib = EnsureLibrary(true);
        if (lib != null) Selection.activeObject = lib;
    }

    private static ElementLibrary EnsureLibrary(bool forceRefill)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return null;

        var lib = AssetDatabase.LoadAssetAtPath<ElementLibrary>(LibraryPath);
        if (lib == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            lib = ScriptableObject.CreateInstance<ElementLibrary>();
            lib.elements = ElementLibrary.CreateDefaults();
            AssetDatabase.CreateAsset(lib, LibraryPath);
            Debug.Log($"Created {LibraryPath} with default element stats.");
            forceRefill = true;
        }
        FillSprites(lib, forceRefill);
        return lib;
    }

    private static void FillSprites(ElementLibrary lib, bool force)
    {
        if (lib.elements == null) return;
        bool needsAny = force || lib.elements.Any(e => e != null && (e.frames == null || e.frames.Length == 0));
        if (!needsAny) return;

        var assets = AssetDatabase.LoadAllAssetsAtPath(AsepritePath);
        if (assets == null || assets.Length == 0)
        {
            Debug.LogWarning($"ElementLibrary: couldn't load {AsepritePath}.");
            return;
        }
        var clips = assets.OfType<AnimationClip>().ToArray();
        bool changed = false;

        foreach (var e in lib.elements)
        {
            if (e == null || (!force && e.frames != null && e.frames.Length > 0)) continue;
            var clip = clips.FirstOrDefault(c => string.Equals(c.name, e.aseTag, StringComparison.OrdinalIgnoreCase));
            if (clip == null)
            {
                Debug.LogWarning($"ElementLibrary: no '{e.aseTag}' animation found in {AsepritePath} for {e.type}.");
                continue;
            }
            foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                if (binding.propertyName != "m_Sprite") continue;
                var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                var sprites = keys.Select(k => k.value as Sprite).Where(s => s != null).ToList();
                // the importer repeats the last frame as a closing key; drop it
                if (sprites.Count > 1 && sprites[sprites.Count - 1] == sprites[sprites.Count - 2]) sprites.RemoveAt(sprites.Count - 1);
                if (sprites.Count == 0) continue;
                e.frames = sprites.ToArray();
                if (keys.Length > 1 && keys[1].time > keys[0].time) e.frameRate = 1f / (keys[1].time - keys[0].time);
                changed = true;
                break;
            }
        }

        if (changed)
        {
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("ElementLibrary: element sprites filled from elements.aseprite.");
        }
    }
}
