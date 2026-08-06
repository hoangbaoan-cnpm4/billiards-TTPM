using System.ComponentModel.DataAnnotations;

namespace Billiards.Web.Domain.Enums
{
    public enum PoolGameType
    {
        [Display(Name = "Pool 8 bi")]
        Pool8,
        [Display(Name = "Pool 9 bi")]
        Pool9,
        [Display(Name = "Pool 10 bi")]
        Pool10
    }
}
