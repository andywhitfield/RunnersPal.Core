using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RunnersPal.Core.Models;
using RunnersPal.Core.Repository;

namespace RunnersPal.Core.Tests.RunLog;

[TestClass]
public class Search_ByTimeDistance_Tests
{
    private readonly WebApplicationFactoryTest _webApplicationFactory = new();

    [TestInitialize]
    public async Task InitializeAsync()
    {
        await TestStubAuthHandler.AddTestUserAsync(_webApplicationFactory.Services);
        await using var serviceScope = _webApplicationFactory.Services.CreateAsyncScope();
        await using var context = serviceScope.ServiceProvider.GetRequiredService<SqliteDataContext>();
        var testUser = await context.UserAccount.SingleAsync(ua => ua.EmailAddress == TestStubAuthHandler.TestUserEmail);
        testUser.DistanceUnits = (int)DistanceUnits.Kilometers;
        await context.SaveChangesAsync();
    }

    [TestMethod]
    [DataRow("", "1:12:13", true, false)]
    [DataRow("1:12:13", "1:12:13", true, false)]
    [DataRow("1:12:14", "", false, true)]
    [DataRow("1:12:14", "1:12:14", false, true)]
    [DataRow("", "", false, false)]
    [DataRow("", "1:12:12", false, false)]
    [DataRow("1:12:15", "", false, false)]
    [DataRow("1:12:13", "1:12:14", true, true)]
    [DataRow("1:12:14", "1:12:13", true, true)]
    [DataRow("1:12:10", "1:12:20", true, true)]
    [DataRow("1:12:20", "1:12:10", true, true)]
    public async Task Should_find_activity_by_time(string timeFrom, string timeTo, bool expectLog1, bool expectLog2)
    {
        var log1 = await CreateRunLogAsync(new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "Half-marathon" && r.RouteType == Route.SystemRoute),
            "1:12:13");
        var log2 = await CreateRunLogAsync(new(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "Half-marathon" && r.RouteType == Route.SystemRoute),
            "1:12:14");

        using var client = _webApplicationFactory.CreateClient(true, false);
        using var response = await client.GetAsync($"/runlog/search?t1={timeFrom}&t2={timeTo}");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadAsStringAsync();

        if (expectLog1)
            Assert.Contains($"<a href=\"/runlog/activity?activityid={log1.Id}\">13 Dec 2026</a>", page);
        else
            Assert.DoesNotContain($"<a href=\"/runlog/activity?activityid={log1.Id}\">13 Dec 2026</a>", page);

        if (expectLog2)
            Assert.Contains($"<a href=\"/runlog/activity?activityid={log2.Id}\">14 Dec 2026</a>", page);
        else
            Assert.DoesNotContain($"<a href=\"/runlog/activity?activityid={log2.Id}\">14 Dec 2026</a>", page);
    }

    [TestMethod]
    [DataRow(null, 9, false, false)]
    [DataRow(null, 10, true, false)]
    [DataRow(11, null, false, true)]
    [DataRow(21, null, false, true)]
    [DataRow(21, 22, false, true)]
    [DataRow(22, 21, false, true)]
    [DataRow(22, null, false, false)]
    [DataRow(10, 22, true, true)]
    [DataRow(22, 10, true, true)]
    public async Task Should_find_activity_by_distance(int? distanceFrom, int? distanceTo, bool expectLog1, bool expectLog2)
    {
        var log1 = await CreateRunLogAsync(new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "10 Kilometers" && r.RouteType == Route.SystemRoute),
            "1:12:13");
        var log2 = await CreateRunLogAsync(new(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc),
            ctx => ctx.Route.SingleAsync(r => r.Name == "Half-marathon" && r.RouteType == Route.SystemRoute),
            "1:12:14");

        using var client = _webApplicationFactory.CreateClient(true, false);
        using var response = await client.GetAsync($"/runlog/search?d1={distanceFrom}&d2={distanceTo}");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadAsStringAsync();

        if (expectLog1)
            Assert.Contains($"<a href=\"/runlog/activity?activityid={log1.Id}\">13 Dec 2026</a>", page);
        else
            Assert.DoesNotContain($"<a href=\"/runlog/activity?activityid={log1.Id}\">13 Dec 2026</a>", page);

        if (expectLog2)
            Assert.Contains($"<a href=\"/runlog/activity?activityid={log2.Id}\">14 Dec 2026</a>", page);
        else
            Assert.DoesNotContain($"<a href=\"/runlog/activity?activityid={log2.Id}\">14 Dec 2026</a>", page);
    }

    [TestCleanup]
    public void Cleanup() => _webApplicationFactory.Dispose();

    private async Task<Models.RunLog> CreateRunLogAsync(DateTime date,
        Func<SqliteDataContext, Task<Route>> getOrCreateRouteFunc, string timeTaken)
    {
        await using var serviceScope = _webApplicationFactory.Services.CreateAsyncScope();
        await using var context = serviceScope.ServiceProvider.GetRequiredService<SqliteDataContext>();
        var newRun = context.RunLog.Add(new()
        {
            Date = date,
            Route = await getOrCreateRouteFunc(context),
            TimeTaken = timeTaken,
            UserAccount = await context.UserAccount.SingleAsync(ua => ua.EmailAddress == TestStubAuthHandler.TestUserEmail),
            LogState = Models.RunLog.LogStateValid
        });
        await context.SaveChangesAsync();
        return newRun.Entity;
    }
}
