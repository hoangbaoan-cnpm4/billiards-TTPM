using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Billiards.Web.Pages;

public class NotFoundModel : PageModel
{
    public void OnGet()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
    }
}
