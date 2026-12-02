// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Text.Json;
using System.Text.Json.Serialization;
using Looma.Domain.Designer;

namespace Looma.Infrastructure.Mapping;

/// <summary>
/// Sérialisation des colonnes JSON du designer. Le design est enveloppé dans <c>{ "version": 1, "design": … }</c>
/// pour pouvoir faire évoluer le format ; les propriétés inconnues sont ignorées.
/// Un JSON illisible lève une exception (le repository la transforme en échec) plutôt que d'être remplacé
/// silencieusement par un design vide au prochain enregistrement.
/// </summary>
public static class DesignJson
{
    public const int Version = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record Stored(int Version, PatternDesign Design);

    public static string? WriteDesign(PatternDesign? design) =>
        design is null ? null : JsonSerializer.Serialize(new Stored(Version, design), Options);

    public static PatternDesign? ReadDesign(string? json)
    {
        if (json is null) return null;
        var stored = JsonSerializer.Deserialize<Stored>(json, Options)
                     ?? throw new JsonException("Empty pattern design.");
        if (stored.Version > Version) throw new JsonException($"Pattern design version {stored.Version} is newer than {Version}.");
        return stored.Design;
    }

    public static string? WriteProgress(IReadOnlyDictionary<Guid, int> progress) =>
        progress.Count == 0 ? null : JsonSerializer.Serialize(progress, Options);

    // Une progression illisible repart du début : ce n'est qu'un marque-page, pas une donnée à préserver.
    public static IReadOnlyDictionary<Guid, int> ReadProgress(string? json)
    {
        if (json is null) return new Dictionary<Guid, int>();
        try { return JsonSerializer.Deserialize<Dictionary<Guid, int>>(json, Options) ?? []; }
        catch (JsonException) { return new Dictionary<Guid, int>(); }
    }
}
