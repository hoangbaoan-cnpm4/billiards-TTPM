using System.ComponentModel.DataAnnotations;

namespace Billiards.Web.Domain.Enums
{
    public enum TieBreakerRule
    {
        [Display(Name = "Hiệu số ván (Game Difference)")]
        GameDifference,
        [Display(Name = "Đối đầu trực tiếp (Head-to-Head)")]
        HeadToHead,
        [Display(Name = "Tổng ván thắng (Games Won)")]
        GamesWon
    }
}
