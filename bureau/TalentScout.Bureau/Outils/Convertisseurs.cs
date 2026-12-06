using System.Globalization;
using System.Windows.Data;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Outils;

/// <summary>Affiche la photo d'un joueur (ou ses initiales) dans une liste.</summary>
public sealed class AvatarConvertisseur : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Joueur j ? Ui.Avatar(j.Photo, j.NomComplet, parameter is string t ? double.Parse(t, CultureInfo.InvariantCulture) : 30) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
