using System.ComponentModel.DataAnnotations;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Public.Tournaments;

public class RegisterModel : PageModel
{
    private readonly AppDbContext _context;

    public RegisterModel(AppDbContext context)
    {
        _context = context;
    }

    public Tournament Tournament { get; set; } = null!;

    [BindProperty]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên phải từ 2 đến 100 ký tự")]
    public string? PlayerName { get; set; }

    [BindProperty]
    public Guid? ExistingAthleteId { get; set; }

    [BindProperty]
    public bool ChangeName { get; set; }

    public List<Athlete> AvailableAthletes { get; set; } = new();
    public bool IsSuccess { get; set; }

    public async Task<IActionResult> OnGetAsync(string slug)
    {
        var tournament = await _context.Tournaments.SingleOrDefaultAsync(item => item.Slug == slug);
        if (tournament is null) return NotFound();

        Tournament = tournament;
        if (Tournament.Status == TournamentStatus.RegistrationOpen)
        {
            await LoadAvailableAthletesAsync();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string slug)
    {
        var tournament = await _context.Tournaments.SingleOrDefaultAsync(item => item.Slug == slug);
        if (tournament is null) return NotFound();

        Tournament = tournament;
        await LoadAvailableAthletesAsync();

        if (Tournament.Status != TournamentStatus.RegistrationOpen)
        {
            ModelState.AddModelError(string.Empty, "Giải đấu không ở trạng thái mở đăng ký.");
            return Page();
        }

        if (Tournament.Format == TournamentFormat.Team)
        {
            ModelState.AddModelError(string.Empty, "Production V1 không hỗ trợ đăng ký thể thức đồng đội.");
            return Page();
        }

        Athlete? selectedAthlete = null;
        if (ExistingAthleteId is Guid selectedAthleteId)
        {
            selectedAthlete = await _context.Athletes.SingleOrDefaultAsync(athlete =>
                athlete.Id == selectedAthleteId && athlete.IsActive && !athlete.IsMerged);
            if (selectedAthlete is null)
            {
                ModelState.AddModelError(nameof(ExistingAthleteId), "Vận động viên được chọn không hợp lệ.");
            }
            else if (!ChangeName)
            {
                PlayerName = selectedAthlete.DisplayName;
                ModelState.Remove(nameof(PlayerName));
            }
        }

        if (string.IsNullOrWhiteSpace(PlayerName))
        {
            ModelState.AddModelError(nameof(PlayerName), "Vui lòng nhập họ tên.");
        }
        else if (PlayerName.Any(char.IsControl))
        {
            ModelState.AddModelError(nameof(PlayerName), "Họ tên không được chứa ký tự điều khiển.");
        }

        if (!ModelState.IsValid) return Page();

        // Athlete identity is only resolved by ID. Names are display data and are never
        // used to associate a request with an existing athlete.
        if (selectedAthlete is not null && await _context.RegistrationRequests.AnyAsync(request =>
                request.TournamentId == Tournament.Id &&
                request.ExistingAthleteId == selectedAthlete.Id &&
                (request.Status == RegistrationRequestStatus.Pending ||
                 request.Status == RegistrationRequestStatus.Approved)))
        {
            ModelState.AddModelError(nameof(ExistingAthleteId), "Vận động viên này đã đăng ký hoặc đang chờ duyệt.");
            return Page();
        }

        _context.RegistrationRequests.Add(new RegistrationRequest
        {
            TournamentId = Tournament.Id,
            PlayerName = PlayerName!.Trim(),
            ExistingAthleteId = selectedAthlete?.Id,
            Status = RegistrationRequestStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        });

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException) when (selectedAthlete is not null)
        {
            ModelState.AddModelError(nameof(ExistingAthleteId), "Vận động viên này vừa được đăng ký ở một phiên khác.");
            return Page();
        }

        IsSuccess = true;
        return Page();
    }

    private async Task LoadAvailableAthletesAsync()
    {
        AvailableAthletes = await _context.Athletes
            .Where(athlete => athlete.IsActive && !athlete.IsMerged)
            .OrderBy(athlete => athlete.DisplayName)
            .ToListAsync();
    }
}
