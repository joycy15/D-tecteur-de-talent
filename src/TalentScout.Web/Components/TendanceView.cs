using Microsoft.AspNetCore.Components;
using TalentScout.Web.Services;

namespace TalentScout.Web.Components;

public static class TendanceView
{
    public static MarkupString Fleche(Tendance t) => t switch
    {
        Tendance.Hausse => new MarkupString("<span class=\"trend-up\">▲ en hausse</span>"),
        Tendance.Baisse => new MarkupString("<span class=\"trend-down\">▼ en baisse</span>"),
        _ => new MarkupString("<span class=\"trend-flat\">– pas assez de matchs</span>"),
    };
}
