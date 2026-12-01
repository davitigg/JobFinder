namespace JobFinder.Features.Fetching.Sources.HrGe;

internal sealed record HrGeSearchRequest(int Start, int Limit, IReadOnlyList<string> SpecializationCodes);

internal sealed record HrGeSearchResponse(HrGeSearchData? Data);

internal sealed record HrGeSearchData(HrGeAnnouncementPage? Announcements);

internal sealed record HrGeAnnouncementPage(int TotalCount, List<HrGeAnnouncement> Items);

internal sealed record HrGeAnnouncement(
    long AnnouncementId,
    string Title,
    string? CustomerName,
    bool IsAnonymous,
    DateTime? PublishDate,
    DateTime? DeadlineDate,
    List<string>? Locations,
    bool IsWorkFromHome);

internal sealed record HrGeDetailResponse(HrGeDetailData? Data);

internal sealed record HrGeDetailData(HrGeAnnouncementDetail? Announcement);

internal sealed record HrGeAnnouncementDetail(
    string? Description,
    decimal? SalaryFrom,
    decimal? SalaryTo,
    bool? HideSalary,
    bool IsWorkFromHome,
    List<string>? Languages,
    HrGeApplicationDetails? ApplicationDetails);

internal sealed record HrGeApplicationDetails(string? Email, string? WebsiteUrl, string? ApplicationUrl);
