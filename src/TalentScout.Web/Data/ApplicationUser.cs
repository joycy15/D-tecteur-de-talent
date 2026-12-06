using Microsoft.AspNetCore.Identity;

namespace TalentScout.Web.Data;

public class ApplicationUser : IdentityUser
{
    public string NomAffiche { get; set; } = "";
}
