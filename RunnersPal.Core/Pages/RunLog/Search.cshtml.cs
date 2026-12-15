using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunnersPal.Core.Models;
using RunnersPal.Core.Repository;
using RunnersPal.Core.Services;

namespace RunnersPal.Core.Pages.RunLog;

[Authorize]
public class SearchModel(
    ILogger<SearchModel> logger,
    IUserAccountRepository userAccountRepository,
    IUserService userService,
    IPaceService paceService,
    IRunLogRepository runLogRepository)
    : PageModel
{
    private UserAccount? _userAccount;

    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? D1 { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? D2 { get; set; }
    [BindProperty(SupportsGet = true)] public string? T1 { get; set; }
    [BindProperty(SupportsGet = true)] public string? T2 { get; set; }
    public IEnumerable<Models.RunLog> Activities { get; set; } = [];
    public Pagination Pagination { get; private set; } = Pagination.Empty;
    public string? UserDistanceUnits { get; private set; }

    public bool ShowResults => !string.IsNullOrWhiteSpace(Q) || DistanceRange != (null, null) || TimeTakenRange != (null, null);

    public async Task OnGet()
    {
        UserAccount userAccount = await GetUserAccountAsync();
        UserDistanceUnits = (DistanceUnits)userAccount.DistanceUnits switch { DistanceUnits.Miles => "miles", DistanceUnits.Kilometers => "km", _ => "" };

        if (!ShowResults)
        {
            logger.LogDebug("No search query, empty results");
            Activities = [];
            Pagination = Pagination.Empty;
            return;
        }

        var searchQuery = runLogRepository
            .GetAllLogRunsAsync(userAccount, null);
        if (!string.IsNullOrWhiteSpace(Q))
        {
            logger.LogDebug("Searching for string match [{Q}]", Q);
            searchQuery = searchQuery.Where(r =>
                (r.Comment?.Contains(Q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                r.Route.Name.Contains(Q, StringComparison.OrdinalIgnoreCase) ||
                (r.Route.Notes?.Contains(Q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var (distanceFrom, distanceTo) = DistanceRange;
        if (distanceFrom != null || distanceTo != null)
        {
            logger.LogDebug("Searching for distance match [{DistanceFrom}]-[{DistanceTo}]", distanceFrom, distanceTo);
            if (distanceFrom != null)
            {
                distanceFrom = userService.ToDistanceInMeters(distanceFrom.Value, userAccount);
                searchQuery = searchQuery.Where(r => r.Route.Distance >= distanceFrom);
            }
            if (distanceTo != null)
            {
                distanceTo = userService.ToDistanceInMeters(distanceTo.Value, userAccount);
                searchQuery = searchQuery.Where(r => r.Route.Distance <= distanceTo);
            }
        }

        List<Models.RunLog> activities;
        var (timeTakenFrom, timeTakenTo) = TimeTakenRange;
        if (timeTakenFrom != null || timeTakenTo != null)
        {
            logger.LogDebug("Searching for time taken match [{TimeTakenFrom}]-[{TimeTakenTo}]", timeTakenFrom, timeTakenTo);
            activities = await searchQuery
                .OrderByDescending(r => r.Date)
                .ThenBy(r => r.CreatedDate)
                .ToListAsync();

            IEnumerable<Models.RunLog> activitiesFiltered = activities;
            if (timeTakenFrom != null)
                activitiesFiltered = activitiesFiltered.Where(r => paceService.TimeTaken(r.TimeTaken) >= timeTakenFrom);
            if (timeTakenTo != null)
                activitiesFiltered = activitiesFiltered.Where(r => paceService.TimeTaken(r.TimeTaken) <= timeTakenTo);
            activities = [.. activitiesFiltered];
        }
        else
        {
            activities = await searchQuery
                .OrderByDescending(r => r.Date)
                .ThenBy(r => r.CreatedDate)
                .ToListAsync();
        }

        var runLogs = Pagination.Paginate(activities, PageNumber);
        Activities = runLogs.Items;
        Pagination = new(runLogs.Page, runLogs.PageCount);
    }

    private async Task<UserAccount> GetUserAccountAsync() => _userAccount ??= await userAccountRepository.GetUserAccountAsync(User);

    public async Task<string> RunLogTitleAsync(Models.RunLog runLog) => $"{userService.ToUserDistance(runLog.Route.Distance, await GetUserAccountAsync())} in {paceService.TimeTakenDisplayFormat(runLog.TimeTaken)}";
    public async Task<string> RunLogPaceAsync(Models.RunLog runLog) => paceService.CalculatePace(await GetUserAccountAsync(), runLog);

    private (decimal? DistanceFrom, decimal? DistanceTo) DistanceRange
    {
        get
        {
            if (D1 == null || D2 == null)
                return (D1, D2);
            return (D1 > D2) ? (D2, D1) : (D1, D2);
        }
    }

    private (TimeSpan? TimeTakenFrom, TimeSpan? TimeTakenTo) TimeTakenRange
    {
        get
        {
            var t1 = paceService.TimeTaken(T1);
            var t2 = paceService.TimeTaken(T2);
            if (t1 == null || t2 == null)
                return (t1, t2);
            return (t1 > t2) ? (t2, t1) : (t1, t2);
        }
    }
}
