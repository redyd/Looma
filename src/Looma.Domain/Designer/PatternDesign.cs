// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

namespace Looma.Domain.Designer;

public enum Construction
{
    Flat = 0,
    Round = 1
}

/// <summary>Échantillon : mailles × rangs pour 10 × 10 cm.</summary>
public sealed record Gauge(int Stitches, int Rows);

/// <summary>
/// Un rang tel que saisi : <see cref="Text"/> en notation mots-clés est la source de vérité,
/// répété <see cref="Times"/> fois (= autant de rangs physiques). <see cref="Color"/> = id de <see cref="YarnColors"/>.
/// </summary>
public sealed record DesignRow(Guid Id, string Text, int Times = 1, string? Color = null, string? Note = null);

/// <summary>
/// Une partie du patron ; <see cref="StartCount"/> = 0 en rond = cercle magique.
/// <see cref="ImageIds"/> = documents du patron affichés à la fin de la partie.
/// </summary>
public sealed record DesignPart(
    Guid Id,
    string Name,
    Construction Construction,
    int StartCount,
    IReadOnlyList<DesignRow> Rows,
    IReadOnlyList<Guid>? ImageIds = null);

/// <summary>
/// Contenu d'un patron conçu dans Looma. Les photos sont des documents du patron, référencés par id
/// (la première de <see cref="ImageIds"/> sert de couverture).
/// </summary>
public sealed record PatternDesign
{
    public const int MaxRowTimes = 200;

    public string? Description { get; init; }

    /// <summary>Laine en texte libre ; <see cref="WoolId"/> si elle a été choisie dans le stock.</summary>
    public string? Yarn { get; init; }

    public int? WoolId { get; init; }

    /// <summary>Ex. « Crochet 3 mm », « Aiguilles 4 mm ».</summary>
    public string? Tool { get; init; }

    public Gauge? Gauge { get; init; }

    public IReadOnlyList<DesignPart> Parts { get; init; } = [];

    /// <summary>Parties dessinées dans la section schémas ; null = toutes.</summary>
    public IReadOnlyList<Guid>? SchematicPartIds { get; init; }

    public IReadOnlyList<Guid> ImageIds { get; init; } = [];

    public IReadOnlyList<DesignPart> SchematicParts() =>
        SchematicPartIds is null ? Parts : Parts.Where(p => SchematicPartIds.Contains(p.Id)).ToList();

    /// <summary>Vérifie les bornes que l'éditeur garantit déjà (garde-fou avant écriture en base).</summary>
    public bool IsValid() =>
        Gauge is null or { Stitches: > 0, Rows: > 0 }
        && Parts.All(p =>
            !string.IsNullOrWhiteSpace(p.Name)
            && p.StartCount is >= 0 and <= PatternEngine.MaxOps
            && p.Rows.All(r => r.Times is >= 1 and <= MaxRowTimes && (r.Color is null || YarnColors.All.Any(c => c.Id == r.Color))));
}

/// <summary>Couleurs de fil d'un patron (données du patron, pas du thème de l'application).</summary>
public static class YarnColors
{
    public static readonly IReadOnlyList<(string Id, string Hex)> All =
    [
        ("A", "#f472b6"),
        ("B", "#f5b700"),
        ("C", "#3f9e5a"),
        ("D", "#c9b79c"),
        ("E", "#4a7fd6"),
        ("F", "#8e3b8e")
    ];
}
