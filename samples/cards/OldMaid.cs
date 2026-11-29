using System.Collections.Immutable;

namespace Cards;

public closed record GameState
{
    public sealed record InProgress : GameState
    {
        public ImmutableArray<Hand> Hands { get; }
        public int CurrentSeat { get; }
        public int SourceSeat { get; }

        internal InProgress(ImmutableArray<Hand> hands, int currentSeat, int sourceSeat) =>
            (Hands, CurrentSeat, SourceSeat) = (hands, currentSeat, sourceSeat);
    }

    public sealed record Finished : GameState
    {
        public int LoserSeat { get; }
        internal Finished(int loserSeat) => LoserSeat = loserSeat;
    }
}

public closed record TurnResult
{
    public sealed record Played(GameState Next, Card Drawn, Pairing Pairing) : TurnResult;
    public sealed record InvalidPosition(int SourceCardCount) : TurnResult;
    public sealed record AlreadyFinished : TurnResult;
}

public closed record Pairing
{
    public sealed record Kept(Hand Hand) : Pairing;
    public sealed record Discarded(Hand Hand, Card.Standard Held, Card.Standard Drawn) : Pairing;
}

public sealed class Hand
{
    public ImmutableArray<Card> Cards { get; }

    private Hand(ImmutableArray<Card> cards) => Cards = cards;

    internal static Hand FromDeal(ImmutableArray<Card> cards) =>
        cards.Aggregate(new Hand([]), (hand, card) => UnpairedCards(hand.Receive(card)));

    internal Pairing Receive(Card card)
    {
        if (card is Card.Standard incoming)
        {
            for (var i = 0; i < Cards.Length; i++)
            {
                if (Cards[i] is Card.Standard held && held.Rank == incoming.Rank)
                    return new Pairing.Discarded(Without(i), held, incoming);
            }
        }

        return new Pairing.Kept(new Hand(Cards.Add(card)));
    }

    internal Hand Without(int index) => new(Cards.RemoveAt(index));

    internal static Hand UnpairedCards(Pairing pairing) => pairing switch
    {
        Pairing.Kept kept => kept.Hand,
        Pairing.Discarded discarded => discarded.Hand
    };
}

public static class OldMaid
{
    public static GameState Start(DrawPile pile, int seatCount)
    {
        if (seatCount is < 2 or > 6)
            throw new ArgumentOutOfRangeException(nameof(seatCount), "2〜6人で遊びます。");

        if (pile.Count != 53 || pile.JokerCount != 1)
            throw new ArgumentException("ババ抜きには通常札52枚とジョーカー1枚が必要です。", nameof(pile));

        var hands = pile.Deal(seatCount).InSeatOrder.Select(hand => Hand.FromDeal(hand.Cards)).ToImmutableArray();
        return Advance(hands, afterSeat: hands.Length - 1);
    }

    public static TurnResult Play(GameState state, int position) => state switch
    {
        GameState.InProgress turn => DrawFromNeighbor(turn, position),
        GameState.Finished => new TurnResult.AlreadyFinished()
    };

    // The position is one-based, matching the face-down slots shown to the player.
    private static TurnResult DrawFromNeighbor(GameState.InProgress turn, int position)
    {
        var source = turn.Hands[turn.SourceSeat];
        if (position < 1 || position > source.Cards.Length)
            return new TurnResult.InvalidPosition(source.Cards.Length);

        var drawn = source.Cards[position - 1];
        var pairing = turn.Hands[turn.CurrentSeat].Receive(drawn);
        var hands = turn.Hands
            .SetItem(turn.SourceSeat, source.Without(position - 1))
            .SetItem(turn.CurrentSeat, Hand.UnpairedCards(pairing));
        return new TurnResult.Played(Advance(hands, turn.CurrentSeat), drawn, pairing);
    }

    private static GameState Advance(ImmutableArray<Hand> hands, int afterSeat)
    {
        var active = Enumerable.Range(1, hands.Length)
            .Select(offset => (afterSeat + offset) % hands.Length)
            .Where(seat => !hands[seat].Cards.IsEmpty)
            .ToArray();

        // Each non-joker rank starts with four cards and is only removed in pairs.
        // If one hand remains, it contains only the joker.
        return active.Length == 1
            ? new GameState.Finished(active[0])
            : new GameState.InProgress(hands, active[0], active[1]);
    }
}
