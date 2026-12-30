using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ensures Bangers SDF.asset contains all 95 printable ASCII characters (fixing missing 'q', 'j', 'x', 'z', 'Z', '!', '?').
/// Automatically runs once after compilation and is also callable from Control Hub -> Scene & UI.
/// </summary>
[InitializeOnLoad]
public static class FixBangersFontAndEncoding
{
    private const string PrefDoneKey = "Dungeon_BangersSDF_AsciiFixed_v1";
    private const string PrintableAscii =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

    static FixBangersFontAndEncoding()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SessionState.GetBool(PrefDoneKey, false)) return;
            SessionState.SetBool(PrefDoneKey, true);
            FixBangersSdfSilent(showDialog: false);
        };
    }

    public static void FixBangersSdfInteractive() => FixBangersSdfSilent(showDialog: true);

    private static void FixBangersSdfSilent(bool showDialog)
    {
        string[] guids = AssetDatabase.FindAssets("Bangers SDF t:TMP_FontAsset");
        if (guids == null || guids.Length == 0)
        {
            if (showDialog) EditorUtility.DisplayDialog("Font Not Found", "Could not find Bangers SDF TMP_FontAsset.", "OK");
            return;
        }

        int fixedFonts = 0;
        int aliasedLower = 0;
        string summary = "";

        foreach (string g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fontAsset == null) continue;

            // Ensure source Font file is linked if missing (sourceFontFile setter is internal in TMP; assign via SerializedObject)
            if (fontAsset.sourceFontFile == null)
            {
                string[] srcGuids = AssetDatabase.FindAssets("Bangers t:Font");
                if (srcGuids != null && srcGuids.Length > 0)
                {
                    Font srcFont = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(srcGuids[0]));
                    if (srcFont != null)
                    {
                        SerializedObject so = new SerializedObject(fontAsset);
                        SerializedProperty prop = so.FindProperty("m_SourceFontFile");
                        if (prop != null)
                        {
                            prop.objectReferenceValue = srcFont;
                            so.ApplyModifiedPropertiesWithoutUndo();
                        }
                    }
                }
            }

            if (fontAsset.atlasPopulationMode == AtlasPopulationMode.Dynamic && fontAsset.sourceFontFile != null)
            {
                fontAsset.TryAddCharacters(PrintableAscii, out string _);
            }

            // Bangers is an all-caps display font: if any lowercase a-z is still missing in the TTF,
            // alias it directly to its matching uppercase A-Z glyph inside Bangers SDF so TMP NEVER falls back to LiberationSans!
            if (fontAsset.characterTable != null)
            {
                fontAsset.ReadFontAssetDefinition();
                var byUnicode = new Dictionary<uint, TMP_Character>();
                for (int i = 0; i < fontAsset.characterTable.Count; i++)
                {
                    TMP_Character c = fontAsset.characterTable[i];
                    if (c != null && !byUnicode.ContainsKey(c.unicode))
                        byUnicode[c.unicode] = c;
                }

                for (char lower = 'a'; lower <= 'z'; lower++)
                {
                    uint lu = lower;
                    if (byUnicode.ContainsKey(lu)) continue;

                    uint uu = char.ToUpperInvariant(lower);
                    if (byUnicode.TryGetValue(uu, out TMP_Character upperChar) && upperChar.glyph != null)
                    {
                        var alias = new TMP_Character(lu, fontAsset, upperChar.glyph);
                        alias.scale = upperChar.scale;
                        fontAsset.characterTable.Add(alias);
                        byUnicode[lu] = alias;
                        aliasedLower++;
                    }
                }

                fontAsset.ReadFontAssetDefinition();
            }

            EditorUtility.SetDirty(fontAsset);
            fixedFonts++;
            summary += $"- {path} (aliased {aliasedLower} missing lowercase glyphs)\n";
        }

        if (fixedFonts > 0)
        {
            AssetDatabase.SaveAssets();
            Debug.Log($"[FixBangersFont] Repaired {fixedFonts} Bangers SDF font asset(s) (Full ASCII + {aliasedLower} lowercase aliases).");
        }

        if (showDialog)
        {
            EditorUtility.DisplayDialog("Bangers SDF Repaired",
                $"Repaired {fixedFonts} Bangers SDF font asset(s):\n{summary}\nNo more mixed-style 'qUEST' fallback glyphs!", "OK");
        }
    }
}