using System.Collections.Immutable;

namespace Cards;

public closed record TableState
{
    public sealed record Open : TableState;
    public sealed record Occupied(Meld Lead, int Leader, ImmutableHashSet<Suit> LockedSuits) : TableState;
}

public enum PlacementReason { WentOut, Remaining, Downfall, Foul }
public sealed record Placement(int Seat, PlacementReason Reason);

public closed record DaifugoRound
{
    public sealed record Running : DaifugoRound
    {
        public DealtHands Hands { get; internal init; }
        public int CurrentSeat { get; internal init; }
        public bool Reversed { get; internal init; }
        public TableState Table { get; internal init; } = new TableState.Open();

        internal ImmutableArray<Placement> WentOut { get; init; } = [];
        internal ImmutableArray<Placement> Fouls { get; init; } = [];
        internal int? PreviousChampion { get; init; }
        internal Placement? Downfall { get; init; }
        internal int Passed { get; init; }

        internal Running(DealtHands hands, int starter) => (Hands, CurrentSeat) = (hands, starter);
    }

    public sealed record Ranked : DaifugoRound
    {
        public ImmutableArray<Placement> Places { get; }
        internal Ranked(ImmutableArray<Placement> places) => Places = places;
    }
}

public closed record DaifugoAction
{
    public sealed record Pass : DaifugoAction;
    public sealed record Play(ImmutableArray<int> Slots, bool AsRun) : DaifugoAction;
}

public sealed record LegalPlay(DaifugoAction.Play Action, Meld Meld, bool FoulFinish);

public closed record DaifugoResult
{
    public sealed record Applied(DaifugoRound Round, int Seat, Meld? Played, bool Cleared, Placement? Exit, Placement? Downfall) : DaifugoResult;
    public sealed record Rejected(string Reason) : DaifugoResult;
}

public static class Daifugo
{
    public static DaifugoRound.Running Start(CardSet.WithTwoJokers set, Random random, DaifugoRound.Ranked? previous = null)
    {
        ArgumentNullException.ThrowIfNull(set);
        var starter = previous is null ? 0 : previous.Places[^1].Seat;
        var hands = set.Shuffle(random).SetAsideOrdinary(2).Deal(4, (starter + 1) % 4);
        if (previous is null) return new(hands, starter);

        // Lower seats give their strongest cards. The sample chooses the weakest
        // for upper seats, one valid strategy for their free choice.
        var places = previous.Places;
        var dealt = Exchange(hands.InSeatOrder, places[0].Seat, places[3].Seat, 2);
        dealt = Exchange(dealt, places[1].Seat, places[2].Seat, 1);
        return new(new DealtHands(dealt), starter) { PreviousChampion = places[0].Seat };
    }

    private static ImmutableArray<CardHand> Exchange(ImmutableArray<CardHand> hands, int upper, int lower, int count)
    {
        static int Strength(Card card) => card switch
        {
            Card.Standard standard => MeldRules.Order(standard.Rank),
            Card.Joker => 13
        };
        var top = hands[upper].Cards;
        var bottom = hands[lower].Cards;
        var give = top.OrderBy(Strength).Take(count).ToArray();
        var receive = bottom.OrderByDescending(Strength).Take(count).ToArray();
        return hands.SetItem(upper, new([.. top.Except(give), .. receive]))
            .SetItem(lower, new([.. bottom.Except(receive), .. give]));
    }

    public static IEnumerable<LegalPlay> LegalPlays(DaifugoRound.Running round)
    {
        var cards = round.Hands.ForSeat(round.CurrentSeat).Cards;
        var needed = round.Table is TableState.Occupied occupied ? occupied.Lead.Cards.Length : 0;
        for (var mask = 1; mask < (1 << cards.Length); mask++)
        {
            var count = System.Numerics.BitOperations.PopCount((uint)mask);
            if (needed != 0 && count != needed) continue;
            var slots = Enumerable.Range(0, cards.Length).Where(slot => (mask & (1 << slot)) != 0).ToImmutableArray();
            foreach (var meld in Candidates(round, cards, slots))
                yield return new(new DaifugoAction.Play(slots, meld is Meld.Run), meld, count == cards.Length && IsFoul(meld, round.Reversed));
        }
    }

    private static IEnumerable<Meld> Candidates(DaifugoRound.Running round, ImmutableArray<Card> hand, ImmutableArray<int> slots) =>
        MeldRules.Interpret([.. slots.Select(slot => hand[slot])], round.Reversed)
            .Where(meld => MeldRules.Beats(meld, round.Table, round.Reversed));

    public static DaifugoResult Apply(DaifugoRound round, DaifugoAction action) => round switch
    {
        DaifugoRound.Ranked => new DaifugoResult.Rejected("この対戦は終了しています。"),
        DaifugoRound.Running turn => action switch
        {
            DaifugoAction.Pass => Pass(turn),
            DaifugoAction.Play play => Play(turn, play)
        }
    };

    private static DaifugoResult Pass(DaifugoRound.Running turn)
    {
        if (turn.Table is not TableState.Occupied table)
            return new DaifugoResult.Rejected("場が空のときはパスできません。");

        var seat = turn.CurrentSeat;
        var next = turn with { Passed = turn.Passed | (1 << seat) };
        var cleared = AllOthersPassed(next, table.Leader);
        next = NextTurn(next, seat, table.Leader, cleared);
        return new DaifugoResult.Applied(next, seat, null, cleared, null, null);
    }

    private static DaifugoResult Play(DaifugoRound.Running turn, DaifugoAction.Play action)
    {
        var seat = turn.CurrentSeat;
        var hand = turn.Hands.ForSeat(seat).Cards;
        if (action.Slots.IsDefaultOrEmpty || action.Slots.Any(slot => slot < 0 || slot >= hand.Length)
            || action.Slots.Distinct().Count() != action.Slots.Length)
            return new DaifugoResult.Rejected("手札から異なる札を選んでください。");

        var meld = Candidates(turn, hand, action.Slots).FirstOrDefault(meld => (meld is Meld.Run) == action.AsRun);
        if (meld is null) return new DaifugoResult.Rejected("場の枚数・組み合わせ・強さ・縛りを確認してください。");

        var remaining = hand.Except(meld.Cards).ToImmutableArray();
        var hands = turn.Hands.InSeatOrder.SetItem(seat, new(remaining));
        Placement? exit = null;
        Placement? downfall = null;
        if (remaining.IsEmpty)
        {
            exit = new(seat, IsFoul(meld, turn.Reversed) ? PlacementReason.Foul : PlacementReason.WentOut);
            if (exit.Reason == PlacementReason.WentOut && turn.WentOut.IsEmpty
                && turn.PreviousChampion is int champion && champion != seat && hands[champion].Count != 0)
            {
                downfall = new(champion, PlacementReason.Downfall);
                hands = hands.SetItem(champion, new([]));
            }
        }

        var locked = LockSuits(turn.Table, meld);
        var next = turn with
        {
            Hands = new DealtHands(hands),
            Reversed = turn.Reversed ^ (meld is Meld.Group { Cards.Length: >= 4 }),
            WentOut = exit?.Reason == PlacementReason.WentOut ? turn.WentOut.Add(exit) : turn.WentOut,
            Fouls = exit?.Reason == PlacementReason.Foul ? turn.Fouls.Add(exit) : turn.Fouls,
            Downfall = downfall ?? turn.Downfall,
            Table = new TableState.Occupied(meld, seat, locked)
        };

        var cleared = IsEightCut(meld) || MeldRules.IsSpadeThreeReturn(meld, turn.Table)
            || meld is Meld.Run { IsStrongest: true } or Meld.Jokers { Cards.Length: 2 }
            || meld is Meld.Group { Cards.Length: 6 } || AllOthersPassed(next, seat);

        var active = Enumerable.Range(0, hands.Length).Where(s => hands[s].Count != 0).ToArray();
        DaifugoRound result = active.Length <= 1
            ? new DaifugoRound.Ranked([.. next.WentOut,
                .. active.Select(s => new Placement(s, PlacementReason.Remaining)),
                .. next.Downfall is null ? Array.Empty<Placement>() : new[] { next.Downfall },
                .. next.Fouls.Reverse()])
            : NextTurn(next, seat, seat, cleared);

        return new DaifugoResult.Applied(result, seat, meld, cleared, exit, downfall);
    }

    private static bool IsEightCut(Meld meld) => meld is Meld.Group { Rank: Rank.Eight };

    private static bool IsFoul(Meld meld, bool reversed) =>
        MeldRules.HasJoker(meld) || IsEightCut(meld) || MeldRules.IsSpadeThree(meld)
        || meld.Cards.OfType<Card.Standard>().Any(c => reversed ? c.Rank is Rank.Three : c.Rank is Rank.Two);

    private static ImmutableHashSet<Suit> LockSuits(TableState table, Meld meld)
    {
        if (table is not TableState.Occupied occupied) return [];
        if (!occupied.LockedSuits.IsEmpty) return occupied.LockedSuits;
        if (MeldRules.HasJoker(occupied.Lead) || MeldRules.HasJoker(meld)) return [];

        var suits = MeldRules.Suits(meld);
        return suits.SetEquals(MeldRules.Suits(occupied.Lead)) ? suits : [];
    }

    private static bool IsActive(DaifugoRound.Running turn, int seat) => turn.Hands.ForSeat(seat).Count != 0;

    private static bool AllOthersPassed(DaifugoRound.Running turn, int leader) =>
        Enumerable.Range(0, 4).All(seat => seat == leader || !IsActive(turn, seat) || (turn.Passed & (1 << seat)) != 0);

    private static DaifugoRound.Running NextTurn(DaifugoRound.Running turn, int after, int leader, bool cleared)
    {
        static IEnumerable<int> Following(int seat) => Enumerable.Range(1, 4).Select(offset => (seat + offset) % 4);
        if (cleared)
        {
            var starter = IsActive(turn, leader) ? leader : Following(leader).First(seat => IsActive(turn, seat));
            return turn with { CurrentSeat = starter, Table = new TableState.Open(), Passed = 0 };
        }

        var next = Following(after).First(seat => IsActive(turn, seat) && (turn.Passed & (1 << seat)) == 0);
        return turn with { CurrentSeat = next };
    }
}
