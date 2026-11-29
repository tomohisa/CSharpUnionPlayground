namespace Cards;

// The web boundary projects the server-side state without exposing CPU hand contents.
internal sealed class GameSession(Guid id, GameState initial)
{
    public const int HumanSeat = 0;
    public Guid Id { get; } = id;
    public GameState State { get; private set; } = initial;
    public int Revision { get; private set; }
    private OldMaidMove? lastMove;
    private int discardedCount = initial is GameState.InProgress turn
        ? 53 - turn.Hands.Sum(hand => hand.Cards.Length)
        : 52;

    public GameView View() => State switch
    {
        GameState.InProgress turn => new(
            Revision, turn.CurrentSeat, turn.SourceSeat, null,
            [.. turn.Hands.Select(hand => hand.Cards.Length)],
            [.. turn.Hands[HumanSeat].Cards.Select(CardView.From)],
            lastMove, discardedCount),
        GameState.Finished finished => new(
            Revision, null, null, finished.LoserSeat, [], [], lastMove, discardedCount)
    };

    public GameView Apply(GameState.InProgress before, TurnResult.Played played, int position)
    {
        var pair = played.Pairing is Pairing.Discarded discard
            ? new[] { CardView.From(discard.Held), CardView.From(discard.Drawn) }
            : Array.Empty<CardView>();
        var reveal = before.CurrentSeat == HumanSeat || before.SourceSeat == HumanSeat || pair.Length > 0;
        discardedCount += pair.Length;
        lastMove = new(before.CurrentSeat, before.SourceSeat, position,
            before.Hands[before.SourceSeat].Cards.Length,
            reveal ? CardView.From(played.Drawn) : null, pair);

        State = played.Next;
        Revision++;
        return View();
    }

}

internal sealed record TurnRequest(int Revision, int? Position);
internal sealed record GameView(
    int Revision, int? CurrentSeat, int? SourceSeat, int? LoserSeat,
    int[] Counts, CardView[] YourHand, OldMaidMove? LastMove, int DiscardedCount);
internal sealed record OldMaidMove(int Actor, int Source, int Position, int SourceCount, CardView? Drawn, CardView[] Pair);

internal sealed record CardView(string Label, string SuitGlyph, string RankLabel, bool Red)
{
    public static CardView From(Card card) => card switch
    {
        Card.Standard standard => Standard(standard),
        Card.Joker => new("ジョーカー", "✦", "JOKER", false)
    };

    private static CardView Standard(Card.Standard card)
    {
        var suit = card.Suit switch
        {
            Suit.Clubs => "♣", Suit.Diamonds => "♦", Suit.Hearts => "♥", Suit.Spades => "♠",
            _ => throw new ArgumentOutOfRangeException(nameof(card))
        };
        var rank = ShowRank(card.Rank);
        return new(suit + rank, suit, rank, card.Suit is Suit.Hearts or Suit.Diamonds);
    }

    public static string ShowRank(Rank rank) => rank switch
    {
        Rank.Ace => "A", Rank.Jack => "J", Rank.Queen => "Q", Rank.King => "K",
        _ => ((int)rank).ToString()
    };
}
