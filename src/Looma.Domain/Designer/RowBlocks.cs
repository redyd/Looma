// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;

namespace Looma.Domain.Designer;

/// <summary>
/// Opérations pures de l'éditeur par blocs. Un chemin (<c>path</c>) = indices imbriqués depuis la racine du rang
/// (vide = le rang lui-même). Les listes ne sont jamais modifiées : chaque opération en renvoie une nouvelle.
/// </summary>
public static class RowBlocks
{
    private static IReadOnlyList<NotationItem> MapContainer(
        IReadOnlyList<NotationItem> items, IReadOnlyList<int> path, Func<IReadOnlyList<NotationItem>, IReadOnlyList<NotationItem>> fn)
    {
        if (path.Count == 0) return fn(items);
        var i = path[0];
        return items.Select((it, j) => j == i && it is RepeatItem r
            ? r with { Items = MapContainer(r.Items, path.Skip(1).ToList(), fn) }
            : it).ToList();
    }

    public static IReadOnlyList<NotationItem> ContainerAt(IReadOnlyList<NotationItem> items, IReadOnlyList<int> path) =>
        path.Aggregate(items, (c, i) => i < c.Count && c[i] is RepeatItem r ? r.Items : []);

    private static NotationItem? ItemAt(IReadOnlyList<NotationItem> items, IReadOnlyList<int> path)
    {
        var c = ContainerAt(items, path.Take(path.Count - 1).ToList());
        var i = path[^1];
        return i < c.Count ? c[i] : null;
    }

    /// <summary>Où insérer : à la fin d'une répétition sélectionnée, juste après un bloc sélectionné, sinon en fin de rang.</summary>
    public static (IReadOnlyList<int> Container, int At) InsertionPoint(IReadOnlyList<NotationItem> items, IReadOnlyList<int> selection)
    {
        var it = selection.Count > 0 ? ItemAt(items, selection) : null;
        if (it is null or RepeatItem) return (selection, ContainerAt(items, selection).Count);
        return (selection.Take(selection.Count - 1).ToList(), selection[^1] + 1);
    }

    /// <summary>Insère un point en <paramref name="at"/> (défaut : fin) ; fusionne avec le point juste avant s'il est identique.</summary>
    public static IReadOnlyList<NotationItem> InsertStitch(IReadOnlyList<NotationItem> items, IReadOnlyList<int> path, string abbr, int? at = null) =>
        MapContainer(items, path, c =>
        {
            var i = at ?? c.Count;
            if (i > 0 && c[i - 1] is StitchItem prev && prev.Abbr == abbr)
                return c.Select((x, j) => j == i - 1 ? prev with { Count = prev.Count + 1 } : x).ToList();
            return [.. c.Take(i), new StitchItem(abbr, 1), .. c.Skip(i)];
        });

    /// <summary>Insère un élément et renvoie le chemin où il se trouve.</summary>
    public static (IReadOnlyList<NotationItem> Items, IReadOnlyList<int> Path) InsertItem(
        IReadOnlyList<NotationItem> items, IReadOnlyList<int> path, NotationItem item, int? at = null)
    {
        var i = at ?? ContainerAt(items, path).Count;
        return (MapContainer(items, path, c => [.. c.Take(i), item, .. c.Skip(i)]), [.. path, i]);
    }

    public static IReadOnlyList<NotationItem> UpdateAt(IReadOnlyList<NotationItem> items, IReadOnlyList<int> path, Func<NotationItem, NotationItem> fn) =>
        MapContainer(items, path.Take(path.Count - 1).ToList(), c => c.Select((it, j) => j == path[^1] ? fn(it) : it).ToList());

    public static IReadOnlyList<NotationItem> RemoveAt(IReadOnlyList<NotationItem> items, IReadOnlyList<int> path) =>
        MapContainer(items, path.Take(path.Count - 1).ToList(), c => c.Where((_, j) => j != path[^1]).ToList());

    /// <summary>Une répétition vide n'a pas de forme texte : on la retire avant d'écrire le rang.</summary>
    public static IReadOnlyList<NotationItem> Prune(IReadOnlyList<NotationItem> items) =>
        items.SelectMany<NotationItem, NotationItem>(it =>
        {
            if (it is not RepeatItem r) return [it];
            var inner = Prune(r.Items);
            return inner.Count > 0 ? [r with { Items = inner }] : [];
        }).ToList();

    /// <summary>
    /// Correction proposée quand le rang ne consomme pas exactement <paramref name="available"/> mailles :
    /// d'abord le nombre de répétitions d'un groupe, sinon le nombre du dernier point ; null si impossible ou déjà juste.
    /// </summary>
    public static IReadOnlyList<NotationItem>? SuggestFix(IReadOnlyList<NotationItem> items, PatternType tech, int available)
    {
        if (available <= 0) return null;
        int? Consumed(IReadOnlyList<NotationItem> list) => PatternEngine.TryTally(list, tech, available)?.Consumes;
        if (Consumed(items) == available) return null;
        int? Without(int i) => Consumed(items.Where((_, j) => j != i).ToList());
        IReadOnlyList<NotationItem> Replace(int i, NotationItem x) => items.Select((it, j) => j == i ? x : it).ToList();

        for (var i = 0; i < items.Count; i++)
        {
            if (items[i] is not RepeatItem { Times: { } times } r) continue;
            if (Need(Without(i), Consumed(r.Items)) is { } need && need != times)
                return Replace(i, r with { Times = need });
        }
        for (var i = items.Count - 1; i >= 0; i--)
        {
            if (items[i] is not StitchItem s) continue;
            if (Need(Without(i), Stitches.Find(tech, s.Abbr)?.Consumes) is { } need && need != s.Count)
                return Replace(i, s with { Count = need });
        }
        return null;

        // nombre de fois qu'il faut un élément consommant « per » mailles pour compléter « others »
        int? Need(int? others, int? per) =>
            others is { } o && per is > 0 && (available - o) % per.Value == 0 && (available - o) / per.Value >= 1
                ? (available - o) / per.Value
                : null;
    }
}
