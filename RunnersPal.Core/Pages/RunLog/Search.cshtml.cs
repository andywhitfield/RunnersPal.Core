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
    public IEnumerable<Models.RunLog> Activities { get; set; } = [];
    public Pagination Pagination { get; private set; } = Pagination.Empty;

    public bool ShowResults => !string.IsNullOrWhiteSpace(Q);

    public async Task OnGet()
    {
        if (string.IsNullOrWhiteSpace(Q))
        {
            logger.LogDebug("No search query, empty results");
            Activities = [];
            Pagination = Pagination.Empty;
            return;
        }

        logger.LogDebug("Searching for activites [{Q}]", Q);
        var activities = await runLogRepository
            .GetAllLogRunsAsync(await GetUserAccountAsync(), null)
            .Where(r =>
                (r.Comment?.Contains(Q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                r.Route.Name.Contains(Q, StringComparison.OrdinalIgnoreCase) ||
                (r.Route.Notes?.Contains(Q, StringComparison.OrdinalIgnoreCase) ?? false))
            .OrderByDescending(r => r.Date)
            .ThenBy(r => r.CreatedDate)
            .ToListAsync();
        var runLogs = Pagination.Paginate(activities, PageNumber);
        Activities = runLogs.Items;
        Pagination = new(runLogs.Page, runLogs.PageCount);
    }

    private async Task<UserAccount> GetUserAccountAsync() => _userAccount ??= await userAccountRepository.GetUserAccountAsync(User);

    public async Task<string> RunLogTitleAsync(Models.RunLog runLog) => $"{userService.ToUserDistance(runLog.Route.Distance, await GetUserAccountAsync())} in {paceService.TimeTakenDisplayFormat(runLog.TimeTaken)}";
    public async Task<string> RunLogPaceAsync(Models.RunLog runLog) => paceService.CalculatePace(await GetUserAccountAsync(), runLog);
}
