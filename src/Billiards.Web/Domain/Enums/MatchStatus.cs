using System.ComponentModel.DataAnnotations;

namespace Billiards.Web.Domain.Enums
{
    public enum MatchStatus
    {
        [Display(Name = "Đã lên lịch")]
        Scheduled,
        [Display(Name = "Đang thi đấu")]
        InProgress,
        [Display(Name = "Chờ xác nhận")]
        AwaitingConfirmation,
        [Display(Name = "Đã xác nhận")]
        Confirmed,
        [Display(Name = "Đã hoàn thành")]
        Completed,
        [Display(Name = "Đã hủy")]
        Cancelled,
        [Display(Name = "Xử thắng (Walkover)")]
        Walkover // Xử thắng
    }
}
