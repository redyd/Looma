// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Looma.Domain.Core;
using Looma.Domain.Localization;

namespace Looma.Domain.Designer;

/// <summary>Augmentation (N mailles dans la même maille) ou diminution (N mailles écoulées ensemble) au crochet.</summary>
public sealed record IncDec(bool IsIncrease, int N, string Base);

/// <summary>
/// Un point : <see cref="Consumes"/> mailles prises dans le rang précédent, <see cref="Produces"/> mailles obtenues,
/// <see cref="H"/> hauteur relative du symbole (1 = maille serrée, 0 = non dessiné en hauteur).
/// </summary>
public sealed record StitchDef(string Abbr, string NameKey, int Consumes, int Produces, double H = 0, IncDec? IncDec = null)
{
    public string Name => IncDec is null ? Localizer.Get(NameKey) : Localizer.Format(NameKey, IncDec.N, IncDec.Base);
}

public static partial class Stitches
{
    public static readonly IReadOnlyList<StitchDef> Crochet =
    [
        new("ml", "Designer_Stitch_Ml", 0, 1, 0.8),
        new("mc", "Designer_Stitch_Mc", 1, 1, 0.5),
        new("ms", "Designer_Stitch_Ms", 1, 1, 1),
        new("db", "Designer_Stitch_Db", 1, 1, 1.5),
        new("br", "Designer_Stitch_Br", 1, 1, 2),
        new("msar", "Designer_Stitch_Msar", 1, 1, 1),
        new("msav", "Designer_Stitch_Msav", 1, 1, 1),
        new("brrav", "Designer_Stitch_Brrav", 1, 1, 2),
        new("brrar", "Designer_Stitch_Brrar", 1, 1, 2),
        new("écr", "Designer_Stitch_Ecr", 1, 1, 1),
        new("pop", "Designer_Stitch_Pop", 1, 1, 2),
        new("picot", "Designer_Stitch_Picot", 0, 0, 0.6),
        new("saut", "Designer_Stitch_Saut", 1, 0)
    ];

    public static readonly IReadOnlyList<StitchDef> Tricot =
    [
        new("end", "Designer_Stitch_End", 1, 1),
        new("env", "Designer_Stitch_Env", 1, 1),
        new("aug", "Designer_Stitch_KnitInc", 0, 1),
        new("jeté", "Designer_Stitch_Jete", 0, 1),
        new("2ens", "Designer_Stitch_K2tog", 2, 1),
        new("surjet", "Designer_Stitch_Ssk", 2, 1),
        new("3ens", "Designer_Stitch_K3tog", 3, 1),
        new("glis", "Designer_Stitch_Slip", 1, 1),
        new("torse", "Designer_Stitch_Twisted", 1, 1),
        new("rab", "Designer_Stitch_BindOff", 1, 0)
    ];

    /// <summary>Mailles de base possibles d'une augmentation / diminution au crochet.</summary>
    public static readonly IReadOnlyList<string> IncDecBases = ["mc", "ms", "db", "br"];

    // ponytail: crochet tunisien sans dictionnaire de points (designer désactivé pour cette technique).
    public static IReadOnlyList<StitchDef> For(PatternType technique) => technique switch
    {
        PatternType.Crochet => Crochet,
        PatternType.Tricot => Tricot,
        _ => []
    };

    /// <summary>Forme canonique : « aug ms » (le 2 est omis), « aug3 db ».</summary>
    public static string IncDecAbbr(bool isIncrease, int n, string baseAbbr) =>
        $"{(isIncrease ? "aug" : "dim")}{(n == 2 ? "" : n.ToString(CultureInfo.InvariantCulture))} {baseAbbr}";

    public static IncDec? ParseIncDec(string abbr)
    {
        var m = IncDecRegex().Match(abbr);
        return m.Success ? new IncDec(m.Groups[1].Value == "aug", m.Groups[2].Length > 0 ? m.Groups[2].Value[0] - '0' : 2, m.Groups[3].Value) : null;
    }

    /// <summary>
    /// Cherche un point (insensible à la casse et aux accents). Au crochet, les augmentations / diminutions
    /// génériques (« aug3 db », « dim br ») ne sont pas dans la table : elles sont synthétisées.
    /// </summary>
    public static StitchDef? Find(PatternType technique, string abbr)
    {
        var key = Normalize(abbr);
        var found = For(technique).FirstOrDefault(s => Normalize(s.Abbr) == key);
        if (found is not null || technique != PatternType.Crochet) return found;
        var inc = ParseIncDec(abbr);
        if (inc is null) return null;
        var baseDef = Crochet.First(s => s.Abbr == inc.Base);
        return inc.IsIncrease
            ? new StitchDef(abbr, "Designer_Stitch_Inc", 1, inc.N, baseDef.H, inc)
            : new StitchDef(abbr, "Designer_Stitch_Dec", inc.N, 1, baseDef.H, inc);
    }

    internal static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().ToLowerInvariant();
    }

    [GeneratedRegex("^(aug|dim)([2-9]?) (mc|ms|db|br)$")]
    private static partial Regex IncDecRegex();
}
