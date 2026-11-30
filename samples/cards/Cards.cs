using System.Collections.Immutable;

namespace Cards;

public closed record Suit
{
    public sealed record Clubs : Suit;
    public sealed record Diamonds : Suit;
    public sealed record Hearts : Suit;
    public sealed record Spades : Suit;

    public static ImmutableArray<Suit> All { get; } =
        [new Clubs(), new Diamonds(), new Hearts(), new Spades()];
}

public closed record Rank
{
    public sealed record Ace : Rank;
    public sealed record Two : Rank;
    public sealed record Three : Rank;
    public sealed record Four : Rank;
    public sealed record Five : Rank;
    public sealed record Six : Rank;
    public sealed record Seven : Rank;
    public sealed record Eight : Rank;
    public sealed record Nine : Rank;
    public sealed record Ten : Rank;
    public sealed record Jack : Rank;
    public sealed record Queen : Rank;
    public sealed record King : Rank;

    public static ImmutableArray<Rank> All { get; } =
    [
        new Ace(), new Two(), new Three(), new Four(), new Five(), new Six(), new Seven(),
        new Eight(), new Nine(), new Ten(), new Jack(), new Queen(), new King()
    ];
}

public closed record Card
{
    public sealed record Standard : Card
    {
        public Suit Suit { get; }
        public Rank Rank { get; }

        public Standard(Suit suit, Rank rank)
        {
            ArgumentNullException.ThrowIfNull(suit);
            ArgumentNullException.ThrowIfNull(rank);
            Suit = suit;
            Rank = rank;
        }
    }

    public closed record Joker : Card
    {
        public sealed record First : Joker;
        public sealed record Second : Joker;
    }
}

public closed record DrawResult
{
    public sealed record Empty : DrawResult;
    public sealed record Drawn(Card Card, DrawPile Remaining) : DrawResult;
}

public closed record DrawManyResult
{
    public sealed record Drawn(CardHand Cards, DrawPile Remaining) : DrawManyResult;
    public sealed record InsufficientCards(int Available) : DrawManyResult;
}

public closed record CardSet
{
    public sealed record WithoutJokers : CardSet;
    public sealed record WithOneJoker : CardSet;
    public sealed record WithTwoJokers : CardSet;

    public static WithoutJokers Standard { get; } = new();
    public static WithOneJoker OldMaid { get; } = new();
    public static WithTwoJokers Full { get; } = new();

    private static readonly ImmutableArray<Card> OrdinaryCards =
    [
        .. from suit in Suit.All
           from rank in Rank.All
           select new Card.Standard(suit, rank)
    ];

    private static readonly ImmutableArray<Card> OneJokerCards = OrdinaryCards.Add(new Card.Joker.First());
    private static readonly ImmutableArray<Card> TwoJokerCards = OneJokerCards.Add(new Card.Joker.Second());

    public DrawPile Shuffle(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var cards = this switch
        {
            WithoutJokers => OrdinaryCards,
            WithOneJoker => OneJokerCards,
            WithTwoJokers => TwoJokerCards
        };
        var order = cards.ToArray();
        random.Shuffle(order);
        return new DrawPile([.. order]);
    }
}

public sealed class CardHand
{
    internal ImmutableArray<Card> Cards { get; }
    internal CardHand(ImmutableArray<Card> cards) => Cards = cards;
    public int Count => Cards.Length;
    public IEnumerable<Card> InOrder() => Cards;
}

public sealed class DrawPile
{
    private readonly ImmutableArray<Card> cards;
    internal DrawPile(ImmutableArray<Card> cards) => this.cards = cards;
    public int Count => cards.Length;

    public DrawResult Draw() => Draw(1) switch
    {
        DrawManyResult.Drawn draw => new DrawResult.Drawn(draw.Cards.Cards[0], draw.Remaining),
        DrawManyResult.InsufficientCards => new DrawResult.Empty()
    };

    public DrawManyResult Draw(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        return count > Count
            ? new DrawManyResult.InsufficientCards(Count)
            : new DrawManyResult.Drawn(new CardHand(cards[..count]), new DrawPile(cards[count..]));
    }

    // Competition Daifugo sets aside ordinary cards, leaving both jokers in play.
    internal DrawPile SetAsideOrdinary(int count)
    {
        var remaining = cards.ToBuilder();
        for (var i = 0; i < count; i++)
        {
            var index = 0;
            while (index < remaining.Count && remaining[index] is Card.Joker) index++;
            if (index == remaining.Count) throw new InvalidOperationException("通常札が足りません。");
            remaining.RemoveAt(index);
        }
        return new(remaining.ToImmutable());
    }

    public DealtHands Deal(int seatCount, int firstSeat = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seatCount);
        if (firstSeat < 0 || firstSeat >= seatCount)
            throw new ArgumentOutOfRangeException(nameof(firstSeat));

        var hands = Enumerable.Range(0, seatCount)
            .Select(_ => ImmutableArray.CreateBuilder<Card>())
            .ToArray();

        for (var i = 0; i < Count; i++)
            hands[(firstSeat + i) % seatCount].Add(cards[i]);

        return new([.. hands.Select(hand => new CardHand(hand.ToImmutable()))]);
    }
}

public sealed class DealtHands
{
    private readonly ImmutableArray<CardHand> hands;
    internal DealtHands(ImmutableArray<CardHand> hands) => this.hands = hands;
    public int SeatCount => hands.Length;
    public CardHand ForSeat(int seat) => hands[seat];
    internal ImmutableArray<CardHand> InSeatOrder => hands;
}
