// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Globalization;
using System.Text.RegularExpressions;
using Looma.Domain.Core;
using Looma.Domain.Localization;

namespace Looma.Domain.Designer;

/// <summary>Élément d'un rang : point, répétition ou texte libre.</summary>
public abstract record NotationItem;

public sealed record StitchItem(string Abbr, int Count) : NotationItem;

/// <summary>Texte libre dans le rang (« "changer de couleur" ») : ne compte aucune maille.</summary>
public sealed record NoteItem(string Text) : NotationItem;

/// <summary>Répétition d'un groupe ; <see cref="Times"/> null = « xfin » (jusqu'à la fin du rang).</summary>
public sealed record RepeatItem(IReadOnlyList<NotationItem> Items, int? Times) : NotationItem
{
    public bool UntilEnd => Times is null;

    public bool Equals(RepeatItem? other) =>
        other is not null && Times == other.Times && Items.SequenceEqual(other.Items);

    public override int GetHashCode() => HashCode.Combine(Times, Items.Count);
}

/// <summary>Erreur de notation ou de comptage : clé du dictionnaire + arguments.</summary>
public sealed record NotationError(string Key, IReadOnlyList<object> Args)
{
    public NotationError(string key) : this(key, []) { }

    public string Message => Localizer.Format(Key, [.. Args]);

    public bool Equals(NotationError? other) => other is not null && Key == other.Key && Args.SequenceEqual(other.Args);

    public override int GetHashCode() => Key.GetHashCode();
}

public sealed record RowParse(IReadOnlyList<NotationItem>? Items, NotationError? Error)
{
    public bool IsSuccess => Error is null;
}

internal sealed class NotationException(NotationError error) : Exception(error.Key)
{
    public NotationError Error { get; } = error;

    public static NotationException Of(string key, params object[] args) => new(new NotationError(key, args));
}

/// <summary>
/// Notation des rangs en mots-clés : « 6 ms, (1 ms, aug ms) x6, aug3 db, (2 end, 2 env) xfin, "texte" ».
/// </summary>
public static partial class RowNotation
{
    private enum TokKind { Num, Word, Sym, Times, Note }

    private readonly record struct Tok(TokKind Kind, string Text, int Value = 0, int? Times = null);

    public static RowParse Parse(string text, PatternType technique)
    {
        var src = text.Trim();
        if (src.Length == 0) return new RowParse(null, new NotationError("Designer_Errors_EmptyRow"));
        try
        {
            var p = new Parser(Tokenize(src), technique);
            var items = p.List();
            if (p.Peek() is { } rest) throw NotationException.Of("Designer_Errors_Unexpected", Show(rest));
            return new RowParse(items, null);
        }
        catch (NotationException e)
        {
            return new RowParse(null, e.Error);
        }
    }

    /// <summary>Écriture en mots-clés (texte stocké) ; l'aller-retour avec <see cref="Parse"/> est stable.</summary>
    public static string Format(IEnumerable<NotationItem> items) => string.Join(", ", items.Select(it => it switch
    {
        StitchItem s => $"{s.Count} {s.Abbr}",
        NoteItem n => $"\"{n.Text}\"",
        RepeatItem r => $"({Format(r.Items)}) x{(r.Times is { } t ? t.ToString(CultureInfo.InvariantCulture) : "fin")}",
        _ => throw new ArgumentOutOfRangeException(nameof(items))
    }));

    /// <summary>Écriture lisible pour la fiche : « *1 ms, 1 aug ms* 6 fois ».</summary>
    public static string Describe(IEnumerable<NotationItem> items) => string.Join(", ", items.Select(it => it switch
    {
        StitchItem s => $"{s.Count} {s.Abbr}",
        NoteItem n => n.Text,
        RepeatItem r => $"*{Describe(r.Items)}* " + (r.Times is { } t
            ? Localizer.Format("Designer_Notation_Times", t)
            : Localizer.Get("Designer_Notation_UntilEnd")),
        _ => throw new ArgumentOutOfRangeException(nameof(items))
    }));

    private static List<Tok> Tokenize(string src)
    {
        var toks = new List<Tok>();
        var end = src.TrimEnd().Length;
        var pos = 0;
        while (pos < end)
        {
            var m = TokenRegex().Match(src, pos);
            if (!m.Success)
            {
                var c = src[pos..].Trim()[0];
                throw "\"“«".Contains(c)
                    ? NotationException.Of("Designer_Errors_MissingQuote")
                    : NotationException.Of("Designer_Errors_UnexpectedChar", c.ToString());
            }
            pos = m.Index + m.Length;
            if (m.Groups[1].Success) toks.Add(new Tok(TokKind.Note, m.Groups[1].Value));
            else if (m.Groups[2].Success)
            {
                var v = m.Groups[2].Value;
                toks.Add(new Tok(TokKind.Times, v, Times: char.IsDigit(v[0]) ? ToInt(v) : null));
            }
            else if (m.Groups[3].Success) toks.Add(new Tok(TokKind.Sym, m.Groups[3].Value));
            else if (m.Groups[4].Value.All(char.IsAsciiDigit)) toks.Add(new Tok(TokKind.Num, m.Groups[4].Value, ToInt(m.Groups[4].Value)));
            else toks.Add(new Tok(TokKind.Word, m.Groups[4].Value));
        }
        return toks;
    }

    // Les nombres démesurés sont plafonnés : le garde-fou « rang trop long » les refuse ensuite.
    private static int ToInt(string digits) => int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue;

    private static string Show(Tok t) => t.Kind switch
    {
        TokKind.Times => "x" + (t.Times?.ToString(CultureInfo.InvariantCulture) ?? "fin"),
        TokKind.Note => $"\"{t.Text}\"",
        _ => t.Text
    };

    private static bool IsSym(Tok? t, string v) => t is { Kind: TokKind.Sym } tok && tok.Text == v;

    private sealed class Parser(List<Tok> toks, PatternType tech)
    {
        private int _i;

        public Tok? Peek() => _i < toks.Count ? toks[_i] : null;

        private Tok? Next() => _i < toks.Count ? toks[_i++] : null;

        public List<NotationItem> List()
        {
            var items = new List<NotationItem> { Item() };
            while (IsSym(Peek(), ","))
            {
                Next();
                items.Add(Item());
            }
            return items;
        }

        private NotationItem Item()
        {
            if (Next() is not { } tok) throw NotationException.Of("Designer_Errors_RowIncomplete");
            if (tok.Kind == TokKind.Note) return new NoteItem(tok.Text);
            if (IsSym(tok, "("))
            {
                var inner = List();
                if (!IsSym(Next(), ")")) throw NotationException.Of("Designer_Errors_MissingParen");
                if (Next() is not { Kind: TokKind.Times } r) throw NotationException.Of("Designer_Errors_MissingRepeatCount");
                if (r.Times == 0) throw NotationException.Of("Designer_Errors_RepeatAtLeastOne");
                return new RepeatItem(inner, r.Times);
            }

            var count = 1;
            string word;
            if (tok.Kind == TokKind.Num)
            {
                count = tok.Value;
                if (Next() is not { Kind: TokKind.Word } w) throw NotationException.Of("Designer_Errors_StitchExpectedAfter", tok.Text);
                word = w.Text;
            }
            else if (tok.Kind == TokKind.Word)
            {
                // « 3ms » collé toléré, sauf si le mot est lui-même un point (« 2ens »)
                var m = LeadingCountRegex().Match(tok.Text);
                if (m.Success && Stitches.Find(tech, tok.Text) is null)
                {
                    count = ToInt(m.Groups[1].Value);
                    word = m.Groups[2].Value;
                }
                else word = tok.Text;
            }
            else throw NotationException.Of("Designer_Errors_Unexpected", Show(tok));

            if (count < 1) throw NotationException.Of("Designer_Errors_StitchCountAtLeastOne");

            // crochet : aug / dim + nombre collé (2 par défaut) + maille de base (ms par défaut)
            var inc = tech == PatternType.Crochet ? IncDecWordRegex().Match(word) : Match.Empty;
            if (inc.Success)
            {
                var n = inc.Groups[2].Length > 0 ? ToInt(inc.Groups[2].Value) : 2;
                if (n is < 2 or > 9) throw NotationException.Of("Designer_Errors_IncDecRange", word);
                var baseAbbr = "ms";
                if (Peek() is { Kind: TokKind.Word } b && Stitches.IncDecBases.Contains(b.Text.ToLowerInvariant()))
                {
                    Next();
                    baseAbbr = b.Text.ToLowerInvariant();
                }
                return new StitchItem(Stitches.IncDecAbbr(inc.Groups[1].Value.Equals("aug", StringComparison.OrdinalIgnoreCase), n, baseAbbr), count);
            }

            var def = Stitches.Find(tech, word) ?? throw NotationException.Of("Designer_Errors_UnknownStitch", word,
                string.Join(", ", Stitches.For(tech).Select(s => s.Abbr)) + (tech == PatternType.Crochet ? ", aug, dim" : ""));
            return new StitchItem(def.Abbr, count);
        }
    }

    [GeneratedRegex(@"\G\s*(?:[""“«]\s*([^""”»]*?)\s*[""”»]|[x×]\s*(fin|\d+)(?![\p{L}\d])|([(),])|([\p{L}\d]+))", RegexOptions.IgnoreCase)]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"^(\d+)(.+)$")]
    private static partial Regex LeadingCountRegex();

    [GeneratedRegex("^(aug|dim)(\\d*)$", RegexOptions.IgnoreCase)]
    private static partial Regex IncDecWordRegex();
}
