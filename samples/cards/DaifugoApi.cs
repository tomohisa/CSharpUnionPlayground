using Microsoft.Extensions.Caching.Memory;

namespace Cards;

internal static class DaifugoApi
{
    private const string CookieName = "daifugo-game";
    private const int Human = 0;

    public static void MapDaifugo(this WebApplication app)
    {
        app.MapGet("/api/daifugo", (HttpContext context, IMemoryCache cache) =>
        {
            if (!TrySession(context, cache, out var session)) return Results.NotFound();
            lock (session) return Results.Ok(session.View());
        });

        app.MapPost("/api/daifugo", (HttpContext context, IMemoryCache cache) =>
        {
            if (TrySession(context, cache, out var session))
            {
                lock (session)
                {
                    if (session.Round is DaifugoRound.Ranked previous) session.NextRound(previous);
                    return Results.Ok(session.View());
                }
            }

            var id = Guid.NewGuid();
            session = new Session();
            cache.Set(id, session, TimeSpan.FromHours(4));
            context.Response.Cookies.Append(CookieName, id.ToString("N"), new CookieOptions
            {
                HttpOnly = true, IsEssential = true, SameSite = SameSiteMode.Strict
            });
            return Results.Ok(session.View());
        });

        app.MapPost("/api/daifugo/turn", (HttpContext context, IMemoryCache cache, ActionRequest request) =>
        {
            if (!TrySession(context, cache, out var session)) return Results.NotFound();
            lock (session)
            {
                if (request.Revision != session.Revision || session.Round is not DaifugoRound.Running turn)
                    return Results.Conflict(session.View());
                if (turn.CurrentSeat != Human && request.Action != "cpu")
                    return Results.BadRequest("CPU の手番です。");

                var action = request.Action switch
                {
                    "cpu" when turn.CurrentSeat != Human => CpuMove(turn),
                    "pass" when turn.CurrentSeat == Human => new DaifugoAction.Pass(),
                    "play" when turn.CurrentSeat == Human && request.Slots is { } slots =>
                        new DaifugoAction.Play([.. slots], request.AsRun),
                    _ => null
                };
                if (action is null) return Results.BadRequest("手番に合った操作を選んでください。");
                return Daifugo.Apply(turn, action) switch
                {
                    DaifugoResult.Rejected rejection => Results.BadRequest(rejection.Reason),
                    DaifugoResult.Applied applied => Results.Ok(session.Apply(applied))
                };
            }
        });
    }

    private static DaifugoAction CpuMove(DaifugoRound.Running turn)
    {
        var plays = Daifugo.LegalPlays(turn).ToArray();
        var preferred = plays.Where(play => !play.FoulFinish)
            .OrderByDescending(play => play.Meld.Cards.Length)
            .ThenBy(play => MeldRules.Strength(play.Meld, turn.Reversed))
            .FirstOrDefault();

        return preferred?.Action
            ?? (turn.Table is TableState.Open ? plays[0].Action : (DaifugoAction)new DaifugoAction.Pass());
    }

    private static bool TrySession(HttpContext context, IMemoryCache cache,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Session? session)
    {
        session = null;
        return Guid.TryParseExact(context.Request.Cookies[CookieName], "N", out var id)
            && cache.TryGetValue(id, out session) && session is not null;
    }

    private sealed class Session
    {
        public DaifugoRound Round { get; private set; } = Daifugo.Start(CardSet.Full, Random.Shared);
        public int Revision { get; private set; }
        private MoveView? lastMove;
        private int roundNumber = 1;

        public void NextRound(DaifugoRound.Ranked previous)
        {
            Round = Daifugo.Start(CardSet.Full, Random.Shared, previous);
            Revision++;
            roundNumber++;
            lastMove = null;
        }

        public RoundView Apply(DaifugoResult.Applied applied)
        {
            lastMove = new(applied.Seat, applied.Played?.Cards.Select(CardView.From).ToArray() ?? [],
                applied.Played is Meld.Run, applied.Cleared, applied.Exit?.Reason.ToString(),
                applied.Downfall?.Seat);
            Round = applied.Round;
            Revision++;
            return View();
        }

        public RoundView View() => Round switch
        {
            DaifugoRound.Running turn => new(
                Revision, roundNumber, turn.CurrentSeat, turn.Reversed,
                turn.Table is TableState.Occupied table ? EncodeLockedSuits(table.LockedSuits) : 0,
                turn.Table is TableState.Occupied occupied ? [.. occupied.Lead.Cards.Select(CardView.From)] : [],
                [.. turn.Hands.InSeatOrder.Select(hand => hand.Count)],
                [.. turn.Hands.ForSeat(Human).InOrder().Select(CardView.From)],
                turn.CurrentSeat == Human && turn.Table is TableState.Occupied,
                turn.CurrentSeat == Human ? [.. Daifugo.LegalPlays(turn).Select(play =>
                    new PlayView([.. play.Action.Slots], play.Action.AsRun, play.FoulFinish, Describe(play.Meld, turn.Reversed)))] : [],
                [], lastMove),
            DaifugoRound.Ranked done => new(
                Revision, roundNumber, null, false, 0, [], [], [], false, [],
                [.. done.Places.Select(place => new PlaceView(place.Seat, place.Reason.ToString()))], lastMove)
        };
    }

    private static string Describe(Meld meld, bool reversed) => meld switch
    {
        Meld.Group group => $"{CardView.ShowRank(group.Rank)} × {group.Cards.Length}",
        Meld.Jokers jokers => $"ジョーカー × {jokers.Cards.Length}",
        Meld.Run run => "階段 " + string.Join("–", Enumerable.Range(run.Weakest, run.Cards.Length)
            .Select(value => value == 13 ? "JK" : CardView.ShowRank(Rank.All
                .Single(rank => MeldRules.Order(rank) == (reversed ? 12 - value : value))))),
    };

    // Stable bit positions for the browser's lockedSuits field.
    private static int EncodeLockedSuits(IEnumerable<Suit> suits) =>
        suits.Aggregate(0, (mask, suit) => mask | (suit switch
        {
            Suit.Clubs => 1,
            Suit.Diamonds => 2,
            Suit.Hearts => 4,
            Suit.Spades => 8
        }));

    private sealed record ActionRequest(int Revision, string Action, int[]? Slots, bool AsRun);
    private sealed record PlayView(int[] Slots, bool AsRun, bool FoulFinish, string Label);
    private sealed record PlaceView(int Seat, string Reason);
    private sealed record MoveView(int Seat, CardView[] Cards, bool Run, bool Cleared, string? Exit, int? Downfall);
    private sealed record RoundView(int Revision, int RoundNumber, int? CurrentSeat, bool Reversed, int LockedSuits,
        CardView[] Table, int[] Counts, CardView[] YourHand, bool CanPass, PlayView[] Plays,
        PlaceView[] Places, MoveView? LastMove);
}
