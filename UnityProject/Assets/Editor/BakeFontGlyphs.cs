using System;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Stores every glyph the game text uses inside the LiberationSans SDF asset, so Turkish letters and symbols
/// do not depend on atlas pages that only exist in memory and vanish on a script reload.
/// </summary>
public static class BakeFontGlyphs
{
    private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    [MenuItem("SaaSGame/Bake Font Glyphs")]
    public static void Run()
    {
        AssetDatabase.ImportAsset(FontPath, ImportAssetOptions.ForceUpdate);
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null) throw new InvalidOperationException("Font asset not found: " + FontPath);

        var text = new StringBuilder();
        foreach (var file in Directory.EnumerateFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)
                     .Concat(Directory.EnumerateFiles("Assets/Data", "*.json")))
            foreach (var line in File.ReadLines(file))
                if (!line.TrimStart().StartsWith("//", StringComparison.Ordinal)) text.Append(line);
        var needed = new string(text.ToString().Where(c => c > 31 && !font.HasCharacter(c)).Distinct().OrderBy(c => c).ToArray());

        var missing = "";
        if (needed.Length > 0) font.TryAddCharacters(needed, out missing);
        foreach (var atlas in font.atlasTextures)
        {
            if (atlas == null) continue;
            if (!AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, font);
            EditorUtility.SetDirty(atlas);
        }
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssetIfDirty(font);
        Debug.Log($"[FONT_BAKE] added='{needed}' missing='{missing}' atlases={font.atlasTextures.Count(t => t != null)} chars={font.characterTable.Count}");
    }
}
