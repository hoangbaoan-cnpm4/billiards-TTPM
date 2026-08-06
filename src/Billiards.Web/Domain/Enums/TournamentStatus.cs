using System.ComponentModel.DataAnnotations;

namespace Billiards.Web.Domain.Enums
{
    public enum TournamentStatus
    {
        [Display(Name = "Bản nháp")]
        Draft,
        [Display(Name = "Mở đăng ký")]
        RegistrationOpen,
        [Display(Name = "Đóng đăng ký")]
        RegistrationClosed,
        [Display(Name = "Đang xếp lịch")]
        SetupLocked,
        [Display(Name = "Đang diễn ra")]
        InProgress,
        [Display(Name = "Đã kết thúc")]
        Completed,
        [Display(Name = "Đã hủy")]
        Cancelled,
        [Display(Name = "Đã lưu trữ")]
        Archived
    }
}
