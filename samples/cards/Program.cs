using Cards;
using Microsoft.Extensions.Caching.Memory;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5084");
builder.Services.AddMemoryCache();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

const string SessionCookie = "cards-game";

app.MapGet("/api/game", (HttpContext context, IMemoryCache cache) =>
{
    if (!TryGetGame(context, cache, out var session))
        return Results.NotFound();

    lock (session) return Results.Ok(session.View());
});

app.MapPost("/api/game", (HttpContext context, IMemoryCache cache) =>
{
    if (TryGetGame(context, cache, out var previous))
        cache.Remove(previous.Id);

    var session = new GameSession(Guid.NewGuid(), OldMaid.Start(CardSet.OldMaid.Shuffle(Random.Shared), 4));
    cache.Set(session.Id, session, TimeSpan.FromHours(4));
    context.Response.Cookies.Append(SessionCookie, session.Id.ToString("N"), new CookieOptions
    {
        HttpOnly = true,
        IsEssential = true,
        SameSite = SameSiteMode.Strict
    });

    return Results.Ok(session.View());
});

app.MapPost("/api/game/turn", (HttpContext context, IMemoryCache cache, TurnRequest request) =>
{
    if (!TryGetGame(context, cache, out var session))
        return Results.NotFound();

    lock (session)
    {
        if (session.Revision != request.Revision || session.State is not GameState.InProgress turn)
            return Results.Conflict(session.View());

        const int human = GameSession.HumanSeat;
        if ((turn.CurrentSeat == human) != request.Position.HasValue)
            return Results.BadRequest("手番に合った操作を選んでください。");

        var count = turn.Hands[turn.SourceSeat].Cards.Length;
        var position = request.Position ?? Random.Shared.Next(count) + 1;
        return OldMaid.Play(turn, position) switch
        {
            TurnResult.InvalidPosition => Results.BadRequest("表示された札の中から選んでください。"),
            TurnResult.AlreadyFinished => Results.Conflict(session.View()),
            TurnResult.Played played => Results.Ok(session.Apply(turn, played, position))
        };
    }
});

app.MapDaifugo();
app.Run();

static bool TryGetGame(HttpContext context, IMemoryCache cache,
    [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out GameSession? session)
{
    session = null;
    return Guid.TryParseExact(context.Request.Cookies[SessionCookie], "N", out var id)
        && cache.TryGetValue(id, out session) && session is not null;
}
