using System.Windows;

namespace TalentScout.Bureau.Outils;

/// <summary>Adapte la taille d'une fenêtre à l'écran (portables, écrans zoomés à 125 % ou 150 %).</summary>
public static class Ecran
{
    public static void Ajuster(Window w, bool agrandirSiPetit)
    {
        var zone = SystemParameters.WorkArea;
        w.MinWidth = Math.Min(w.MinWidth, zone.Width);
        w.MinHeight = Math.Min(w.MinHeight, zone.Height);
        if (agrandirSiPetit && (zone.Width < 1500 || zone.Height < 900)) { w.WindowState = WindowState.Maximized; return; }
        w.Width = Math.Min(w.Width, zone.Width - 20);
        w.Height = Math.Min(w.Height, zone.Height - 20);
    }
}
