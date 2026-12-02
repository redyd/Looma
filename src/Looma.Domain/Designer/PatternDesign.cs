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
/// répété <see cref="Times"/> fois (= autant de rangs physiques).
/// </summary>
public sealed record DesignRow(Guid Id, string Text, int Times = 1, string? Color = null, string? Note = null);

/// <summary>Une partie du patron ; <see cref="StartCount"/> = 0 en rond = cercle magique.</summary>
public sealed record DesignPart(Guid Id, string Name, Construction Construction, int StartCount, IReadOnlyList<DesignRow> Rows);
