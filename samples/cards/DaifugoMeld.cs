using System.Collections.Immutable;

namespace Cards;

public closed record Meld(ImmutableArray<Card> Cards)
{
    public sealed record Group(Rank Rank, ImmutableArray<Card> Values) : Meld(Values);
    public sealed record Run(Suit Suit, int Weakest, bool IsStrongest, ImmutableArray<Card> Values) : Meld(Values);
    public sealed record Jokers(ImmutableArray<Card> Values) : Meld(Values);
}

internal static class MeldRules
{
    public static int Order(Rank rank) => rank switch
    {
        Rank.Three => 0,
        Rank.Four => 1,
        Rank.Five => 2,
        Rank.Six => 3,
        Rank.Seven => 4,
        Rank.Eight => 5,
        Rank.Nine => 6,
        Rank.Ten => 7,
        Rank.Jack => 8,
        Rank.Queen => 9,
        Rank.King => 10,
        Rank.Ace => 11,
        Rank.Two => 12
    };

    public static int Strength(Meld meld, bool reversed) => meld switch
    {
        Meld.Group group => reversed ? 12 - Order(group.Rank) : Order(group.Rank),
        Meld.Run run => run.Weakest,
        Meld.Jokers => 13
    };

    public static IEnumerable<Meld> Interpret(ImmutableArray<Card> cards, bool reversed)
    {
        var ordinary = cards.OfType<Card.Standard>().ToArray();
        if (ordinary.Length == 0)
        {
            yield return new Meld.Jokers(cards);
            yield break;
        }

        var first = ordinary[0];
        if (ordinary.All(card => card.Rank == first.Rank))
            yield return new Meld.Group(first.Rank, cards);

        if (cards.Length < 3 || ordinary.Any(card => card.Suit != first.Suit)
            || ordinary.Select(card => card.Rank).Distinct().Count() != ordinary.Length)
            yield break;

        var ranks = ordinary.Select(card => reversed ? 12 - Order(card.Rank) : Order(card.Rank)).ToArray();
        var weakest = ranks.Min();
        var strongest = ranks.Max();
        var limit = cards.Length > ordinary.Length ? 13 : 12;

        // A joker may fill a gap or the high end. Choose the strongest valid run.
        var start = Math.Min(weakest, limit - cards.Length + 1);
        if (start >= 0 && start + cards.Length - 1 >= strongest)
            yield return new Meld.Run(first.Suit, start, start + cards.Length - 1 == 13, cards);
    }

    public static ImmutableHashSet<Suit> Suits(Meld meld) => meld switch
    {
        Meld.Run run => [run.Suit],
        Meld.Group group => [.. group.Cards.OfType<Card.Standard>().Select(card => card.Suit)],
        Meld.Jokers => []
    };

    public static bool HasJoker(Meld meld) => meld.Cards.Any(card => card is Card.Joker);
    public static bool IsSpadeThree(Meld meld) =>
        meld.Cards is [Card.Standard { Suit: Suit.Spades, Rank: Rank.Three }];
    public static bool IsSpadeThreeReturn(Meld meld, TableState table) =>
        table is TableState.Occupied { Lead: Meld.Jokers { Cards.Length: 1 } } && IsSpadeThree(meld);

    public static bool Beats(Meld meld, TableState table, bool reversed) => table switch
    {
        TableState.Open => true,
        TableState.Occupied occupied => IsSpadeThreeReturn(meld, table)
            || (meld.Cards.Length == occupied.Lead.Cards.Length
                && (meld is Meld.Run) == (occupied.Lead is Meld.Run)
                && (occupied.LockedSuits.IsEmpty || Suits(meld).IsSubsetOf(occupied.LockedSuits))
                && Strength(meld, reversed) > Strength(occupied.Lead, reversed))
    };
}
