using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RunnersPal.Core.Models;
using RunnersPal.Core.Repository;

namespace RunnersPal.Core.Tests.RunLog;

[TestClass]
public class Search_ByQuery_Tests
{
    private readonly WebApplicationFactoryTest _webApplicationFactory = new();

    [TestInitialize]
    public Task InitializeAsync() => TestStubAuthHandler.AddTestUserAsync(_webApplicationFactory.Services);

    [TestMethod]
    public async Task Should_find_activity_by_comment()
    {
        var log1 = await CreateRunLogAsync(new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "Half-marathon" && r.RouteType == Route.SystemRoute),
            "1:12:13", "this was a Testrun1 run");
        var log2 = await CreateRunLogAsync(new(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "Half-marathon" && r.RouteType == Route.SystemRoute),
            "1:12:14", "this is Testrun2!");

        using var client = _webApplicationFactory.CreateClient(true, false);
        using var response = await client.GetAsync($"/runlog/search?q=TeStRun2");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains($"/runlog/activity?activityid={log2.Id}", page);
        Assert.Contains("<div>this is Testrun2!</div>", page);

        Assert.DoesNotContain($"/runlog/activity?activityid={log1.Id}", page);
        Assert.DoesNotContain("<div>this was a Testrun1 run</div>", page);
    }

    [TestMethod]
    public async Task Should_find_activities_by_route_name()
    {
        var log1 = await CreateRunLogAsync(new(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "10 Kilometers" && r.RouteType == Route.SystemRoute),
            "1:12:10", "Testrun1");
        var log2 = await CreateRunLogAsync(new(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "Half-marathon" && r.RouteType == Route.SystemRoute),
            "1:12:11", "Testrun2");
        var log3 = await CreateRunLogAsync(new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "10 Kilometers" && r.RouteType == Route.SystemRoute),
            "1:12:12", "Testrun3");
        var log4 = await CreateRunLogAsync(new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "5 Kilometers" && r.RouteType == Route.SystemRoute),
            "1:12:13", "Testrun4");

        using var client = _webApplicationFactory.CreateClient(true, false);
        using var response = await client.GetAsync($"/runlog/search?q=10+K");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains($"<a href=\"/runlog/activity?activityid={log1.Id}\">10 Dec 2026</a>", page);
        Assert.Contains("<div>Testrun1</div>", page);
        Assert.Contains("<div>6.2miles in 01:12:10</div>", page);

        Assert.Contains($"<a href=\"/runlog/activity?activityid={log3.Id}\">12 Dec 2026</a>", page);
        Assert.Contains("<div>Testrun3</div>", page);
        Assert.Contains("<div>6.2miles in 01:12:12</div>", page);

        Assert.DoesNotContain($"<a href=\"/runlog/activity?activityid={log2.Id}\">11 Dec 2026</a>", page);
        Assert.DoesNotContain("<div>Testrun2</div>", page);
        Assert.DoesNotContain("<div>6.2miles in 01:12:11</div>", page);

        Assert.DoesNotContain($"<a href=\"/runlog/activity?activityid={log4.Id}\">13 Dec 2026</a>", page);
        Assert.DoesNotContain("<div>Testrun4</div>", page);
        Assert.DoesNotContain("<div>6.2miles in 01:12:13</div>", page);
    }

    [TestMethod]
    public async Task Should_find_activities_by_route_notes()
    {
        var route = await CreateRouteAsync("test route name", "this is mytestroutenote description", 7000);
        var log1 = await CreateRunLogAsync(new(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "10 Kilometers" && r.RouteType == Route.SystemRoute),
            "1:12:10", "Testrun1");
        var log2 = await CreateRunLogAsync(new(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Id == route.Id),
            "1:12:11", "Testrun2");
        var log3 = await CreateRunLogAsync(new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "10 Kilometers" && r.RouteType == Route.SystemRoute),
            "1:12:12", "Testrun3");
        var log4 = await CreateRunLogAsync(new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Id == route.Id),
            "1:12:13", "Testrun4");

        using var client = _webApplicationFactory.CreateClient(true, false);
        using var response = await client.GetAsync($"/runlog/search?q=mytestroutenote");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains($"<a href=\"/runlog/activity?activityid={log2.Id}\">11 Dec 2026</a>", page);
        Assert.Contains("<div>Testrun2</div>", page);
        Assert.Contains("<div>4.3miles in 01:12:11</div>", page);

        Assert.Contains($"<a href=\"/runlog/activity?activityid={log4.Id}\">13 Dec 2026</a>", page);
        Assert.Contains("<div>Testrun4</div>", page);
        Assert.Contains("<div>4.3miles in 01:12:13</div>", page);

        Assert.DoesNotContain($"<a href=\"/runlog/activity?activityid={log2.Id}\">10 Dec 2026</a>", page);
        Assert.DoesNotContain("<div>Testrun1</div>", page);
        Assert.DoesNotContain("<div>6.2miles in 01:12:10</div>", page);

        Assert.DoesNotContain($"<a href=\"/runlog/activity?activityid={log4.Id}\">12 Dec 2026</a>", page);
        Assert.DoesNotContain("<div>Testrun3</div>", page);
        Assert.DoesNotContain("<div>6.2miles in 01:12:12</div>", page);
    }

    [TestCleanup]
    public void Cleanup() => _webApplicationFactory.Dispose();

    private async Task<Route> CreateRouteAsync(string routeName, string routeNotes, decimal distance)
    {
        await using var serviceScope = _webApplicationFactory.Services.CreateAsyncScope();
        await using var context = serviceScope.ServiceProvider.GetRequiredService<SqliteDataContext>();
        var newRun = context.Route.Add(new()
        {
            Name = routeName,
            CreatorAccount = await context.UserAccount.SingleAsync(ua => ua.EmailAddress == TestStubAuthHandler.TestUserEmail),
            Notes = routeNotes,
            Distance = distance
        });
        await context.SaveChangesAsync();
        return newRun.Entity;
    }

    private async Task<Models.RunLog> CreateRunLogAsync(DateTime date,
        Func<SqliteDataContext, Task<Route>> getOrCreateRouteFunc, string timeTaken, string? comment)
    {
        await using var serviceScope = _webApplicationFactory.Services.CreateAsyncScope();
        await using var context = serviceScope.ServiceProvider.GetRequiredService<SqliteDataContext>();
        var newRun = context.RunLog.Add(new()
        {
            Date = date,
            Route = await getOrCreateRouteFunc(context),
            TimeTaken = timeTaken,
            UserAccount = await context.UserAccount.SingleAsync(ua => ua.EmailAddress == TestStubAuthHandler.TestUserEmail),
            LogState = Models.RunLog.LogStateValid,
            Comment = comment
        });
        await context.SaveChangesAsync();
        return newRun.Entity;
    }
}
