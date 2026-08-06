using System.ComponentModel.DataAnnotations;

namespace Billiards.Web.Domain.Enums
{
    public enum StageType
    {
        [Display(Name = "Vòng tròn (Round Robin)")]
        RoundRobin,
        [Display(Name = "Loại trực tiếp (Single Elimination)")]
        SingleElimination,
        [Display(Name = "Nhánh thắng - Nhánh thua (Double Elimination)")]
        DoubleElimination,
        [Display(Name = "Giải League (League)")]
        League,
        [Display(Name = "Hệ Thụy Sĩ (Swiss System)")]
        SwissSystem,
        [Display(Name = "Vòng bảng + Loại trực tiếp")]
        GroupToSingleElimination
    }
}
