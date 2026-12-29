using System.ComponentModel.DataAnnotations;

namespace Billiards.Web.Domain.Enums
{
    public enum BreakRule
    {
        [Display(Name = "Người thắng phá")]
        WinnerBreaks = 1,
        [Display(Name = "Phá luân phiên")]
        AlternateBreaks = 2,
        [Display(Name = "Người thua phá")]
        LoserBreaks = 3
    }
}
