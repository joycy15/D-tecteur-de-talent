using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.Services;
using FootTalent.UI;
using Microsoft.Win32;

namespace FootTalent.Views;

/// <summary>Formulaire « Enregistrer un joueur » / « Modifier le joueur ».</summary>
public partial class EditionView : PageBase
{
    private const long MaxPhotoSize = 2 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    private readonly int? _playerId;
    private PlayerForm _form = new();
    private string? _newPhotoPath;     // photo choisie mais pas encore copiée
    private bool _removePhoto;
    private Brush? _photoBrush;

    public EditionView(int? playerId)
    {
        InitializeComponent();
        _playerId = playerId;

        PositionBox.ItemsSource = Positions.All;
        FootBox.ItemsSource = Feet.All;
        NameBox.TextChanged += (_, _) => RefreshAvatar();
        PositionBox.SelectionChanged += (_, _) => RefreshAvatar();
    }

    public override string PageTitle => _playerId == null ? "Enregistrer un joueur" : "Modifier le joueur";

    public override async Task LoadAsync()
    {
        var me = Me;
        var forbidden = false;

        if (_playerId == null)
        {
            forbidden = me.IsPlayer;   // un joueur ne crée pas d'autres joueurs
        }
        else
        {
            var player = await AppServices.Players.GetPlayerAsync(_playerId.Value);
            if (player == null || !PlayerService.CanEdit(player, me)) forbidden = true;
            else _form = PlayerForm.From(player);
        }

        if (forbidden)
        {
            FormScroll.Visibility = Visibility.Collapsed;
            DeniedHost.Content = UiKit.EmptyState("IconWarning", "Action non autorisée",
                "Vous n'avez pas le droit d'enregistrer ou de modifier ce joueur.");
            return;
        }

        FormScroll.Visibility = Visibility.Visible;
        DeniedHost.Content = null;

        TitleText.Text = PageTitle;
        SubtitleText.Text = _playerId == null
            ? "Renseignez les informations du joueur que vous souhaitez suivre."
            : "Mettez à jour les informations de la fiche.";

        NameBox.Text = _form.Name;
        AgeBox.Text = _form.Age.ToString();
        PositionBox.SelectedItem = _form.Position;
        FootBox.SelectedItem = _form.PreferredFoot;
        CityBox.Text = _form.City;
        ClubBox.Text = _form.Club;

        _newPhotoPath = null;
        _removePhoto = false;
        ErrorBox.Visibility = Visibility.Collapsed;
        RefreshPhoto();
    }

    // ---------- Photo ----------
    private void RefreshPhoto()
    {
        var source = _removePhoto ? null : (_newPhotoPath ?? _form.PhotoUrl);
        var image = UiKit.LoadImage(source, 320);
        _photoBrush = image == null ? null : new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        RefreshAvatar();
    }

    private void RefreshAvatar()
    {
        if (_photoBrush != null)
        {
            PhotoEllipse.Fill = _photoBrush;
            PhotoInitials.Text = "";
        }
        else
        {
            var position = PositionBox.SelectedItem as string ?? "Milieu";
            PhotoEllipse.Fill = UiKit.Hex(UiKit.AvatarColor(position));
            PhotoInitials.Text = UiKit.Initials(string.IsNullOrWhiteSpace(NameBox.Text) ? "?" : NameBox.Text);
        }
        RemovePhotoButton.Visibility = _photoBrush != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChoosePhoto_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choisir une photo de profil",
            Filter = "Images (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp"
        };
        if (dialog.ShowDialog() != true) return;

        var extension = System.IO.Path.GetExtension(dialog.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            ShowError("Format non accepté (JPG, PNG ou WEBP).");
            return;
        }
        if (new FileInfo(dialog.FileName).Length > MaxPhotoSize)
        {
            ShowError("La photo dépasse 2 Mo.");
            return;
        }

        ErrorBox.Visibility = Visibility.Collapsed;
        _newPhotoPath = dialog.FileName;
        _removePhoto = false;
        RefreshPhoto();
    }

    private void RemovePhoto_Click(object sender, RoutedEventArgs e)
    {
        _newPhotoPath = null;
        _removePhoto = true;
        RefreshPhoto();
    }

    // ---------- Formulaire ----------
    private void Age_PreviewTextInput(object sender, TextCompositionEventArgs e)
        => e.Handled = !e.Text.All(char.IsDigit);

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorBox.Visibility = Visibility.Visible;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorBox.Visibility = Visibility.Collapsed;

        if (!int.TryParse(AgeBox.Text.Trim(), out var age))
        {
            ShowError("L'âge doit être un nombre entier.");
            return;
        }

        _form.Name = NameBox.Text;
        _form.Age = age;
        _form.Position = PositionBox.SelectedItem as string ?? "";
        _form.PreferredFoot = FootBox.SelectedItem as string ?? "";
        _form.City = CityBox.Text;
        _form.Club = ClubBox.Text;

        // Mêmes règles de validation que le formulaire Blazor (attributs de PlayerForm)
        var errors = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        if (!Validator.TryValidateObject(_form, new ValidationContext(_form), errors, true))
        {
            ShowError(string.Join("\n", errors.Select(r => "• " + r.ErrorMessage)));
            return;
        }

        // Photo : copie dans le dossier de données de l'application
        try
        {
            if (_newPhotoPath != null)
            {
                Directory.CreateDirectory(AppPaths.UploadsDir);
                var fileName = Guid.NewGuid().ToString("N") + System.IO.Path.GetExtension(_newPhotoPath).ToLowerInvariant();
                File.Copy(_newPhotoPath, System.IO.Path.Combine(AppPaths.UploadsDir, fileName), true);
                _form.PhotoUrl = "uploads/profils/" + fileName;
            }
            else if (_removePhoto)
            {
                _form.PhotoUrl = null;
            }
        }
        catch (Exception ex)
        {
            ShowError("Impossible d'enregistrer la photo : " + ex.Message);
            return;
        }

        var savedId = await AppServices.Players.SaveAsync(_playerId, _form, Me);
        if (savedId == null)
        {
            ShowError("Action non autorisée.");
            return;
        }

        if (Nav == null) return;
        if (_playerId == null) await Nav.OpenAsync(new FicheView(savedId.Value), replaceCurrent: true);
        else await Nav.BackAsync();
    }

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (Nav != null) await Nav.BackAsync();
    }
}
