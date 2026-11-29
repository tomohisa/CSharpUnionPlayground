using System.Collections.Immutable;

namespace Cards;

public enum Suit { Clubs, Diamonds, Hearts, Spades }

public enum Rank
{
    Ace = 1, Two, Three, Four, Five, Six, Seven, Eight, Nine, Ten, Jack, Queen, King
}

public closed record Card
{
    public sealed record Standard : Card
    {
        public Suit Suit { get; }
        public Rank Rank { get; }

        public Standard(Suit suit, Rank rank)
        {
            if (!Enum.IsDefined(suit)) throw new ArgumentOutOfRangeException(nameof(suit));
            if (!Enum.IsDefined(rank)) throw new ArgumentOutOfRangeException(nameof(rank));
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

public sealed class CardSet
{
    private readonly ImmutableArray<Card> cards;
    private CardSet(ImmutableArray<Card> cards) => this.cards = cards;

    public static CardSet Standard { get; } = new(
    [
        .. from suit in Enum.GetValues<Suit>()
           from rank in Enum.GetValues<Rank>()
           select (Card)new Card.Standard(suit, rank)
    ]);

    public static CardSet OldMaid { get; } = new(Standard.cards.Add(new Card.Joker.First()));
    public static CardSet Full { get; } = new(OldMaid.cards.Add(new Card.Joker.Second()));

    public DrawPile Shuffle(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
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
    internal int JokerCount => cards.Count(card => card is Card.Joker);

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
