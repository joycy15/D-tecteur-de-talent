using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using FootTalent.Data;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class LoginView : UserControl
{
    private enum Mode { Login, Register, Forgot, Reset }
    private Mode _mode = Mode.Login;

    /// <summary>Déclenché quand la connexion réussit.</summary>
    public event Action<AppUser>? LoggedIn;

    public LoginView()
    {
        InitializeComponent();
        BuildFeatures();
        DemoHint.Text = "Comptes de test (mot de passe " + DbSeeder.DemoPassword + ") : admin@foot.test, coach@foot.test, joueur1@foot.test";
        SetMode(Mode.Login);
    }

    /// <summary>Retour à l'écran de connexion, avec un message (ex. compte désactivé pendant la session).</summary>
    public void Reset(string? notice = null)
    {
        PasswordBox.Clear();
        SetMode(Mode.Login);
        if (notice != null) Show(notice, ok: false);
    }

    private void BuildFeatures()
    {
        string[] features =
        {
            "Score calculé sur les 5 derniers matchs",
            "Favoris et notes privées par recruteur",
            "Demandes de contact validées par le joueur"
        };

        foreach (var text in features)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var badge = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = UiKit.Hex("#1FC47F"),
                Child = UiKit.Icon("IconCheck", 13, UiKit.Hex("#06281B"))
            };
            badge.Child.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            row.Children.Add(badge);
            row.Children.Add(new TextBlock
            {
                Text = text, Foreground = UiKit.Hex("#D6EBDF"), FontSize = 14,
                Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            });
            FeatureList.Children.Add(row);
        }
    }

    // ---------- Affichage selon le mode ----------
    private void SetMode(Mode mode)
    {
        _mode = mode;
        NoticeBox.Visibility = Visibility.Collapsed;
        PasswordBox.Clear();
        ConfirmBox.Clear();

        bool register = mode == Mode.Register, forgot = mode == Mode.Forgot, reset = mode == Mode.Reset;
        NameGroup.Visibility = register ? Visibility.Visible : Visibility.Collapsed;
        RoleGroup.Visibility = register ? Visibility.Visible : Visibility.Collapsed;
        ConfirmGroup.Visibility = register || reset ? Visibility.Visible : Visibility.Collapsed;
        CodeGroup.Visibility = reset ? Visibility.Visible : Visibility.Collapsed;
        PasswordGroup.Visibility = forgot ? Visibility.Collapsed : Visibility.Visible;
        PasswordLabel.Text = reset ? "Nouveau mot de passe" : "Mot de passe";
        EmailBox.IsEnabled = !reset;
        DemoHint.Visibility = mode == Mode.Login ? Visibility.Visible : Visibility.Collapsed;

        (FormTitle.Text, FormSubtitle.Text, SubmitButton.Content) = mode switch
        {
            Mode.Register => ("Créer un compte", "Un compte recruteur doit ensuite être validé par un administrateur.", "Créer mon compte"),
            Mode.Forgot => ("Mot de passe oublié", "Saisissez votre e-mail : nous vous envoyons un code à 6 chiffres.", "Recevoir le code"),
            Mode.Reset => ("Nouveau mot de passe", "Saisissez le code reçu, puis choisissez un nouveau mot de passe (8 caractères minimum, avec lettres et chiffres).", "Changer le mot de passe"),
            _ => ("Connexion", "Connectez-vous avec votre adresse e-mail et votre mot de passe.", "Se connecter")
        };

        ForgotLink.Inlines.Clear();
        SwitchLink.Inlines.Clear();
        if (mode == Mode.Login)
        {
            ForgotLink.Inlines.Add(Link("Mot de passe oublié ?", () => SetMode(Mode.Forgot)));
            SwitchLink.Inlines.Add(new Run("Pas encore de compte ? ") { Foreground = UiKit.Muted });
            SwitchLink.Inlines.Add(Link("Créer un compte", () => SetMode(Mode.Register)));
        }
        else
        {
            SwitchLink.Inlines.Add(Link("← Retour à la connexion", () => SetMode(Mode.Login)));
        }
    }

    private static Hyperlink Link(string text, Action click)
    {
        var link = new Hyperlink(new Run(text)) { Foreground = UiKit.Primary, FontWeight = FontWeights.SemiBold };
        link.Click += (_, _) => click();
        return link;
    }

    private void Show(string message, bool ok)
    {
        NoticeBox.Background = UiKit.Hex(ok ? "#E3F6EC" : "#FDECEA");
        NoticeText.Foreground = UiKit.Hex(ok ? "#0B6B4D" : "#C8362D");
        NoticeText.Text = message;
        NoticeBox.Visibility = Visibility.Visible;
    }

    // ---------- Actions ----------
    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        SubmitButton.IsEnabled = false;
        try
        {
            switch (_mode)
            {
                case Mode.Login: await LoginAsync(); break;
                case Mode.Register: await RegisterAsync(); break;
                case Mode.Forgot: await ForgotAsync(); break;
                case Mode.Reset: await ResetAsync(); break;
            }
        }
        catch (Exception ex)
        {
            Show("Une erreur est survenue : " + ex.Message, ok: false);
        }
        finally
        {
            SubmitButton.IsEnabled = true;
        }
    }

    private async Task LoginAsync()
    {
        var result = await AppServices.Auth.LoginAsync(EmailBox.Text, PasswordBox.Password);
        if (result.Status != Services.LoginStatus.Ok) { Show(result.Message, ok: false); return; }
        PasswordBox.Clear();
        LoggedIn?.Invoke(result.User!);
    }

    private async Task RegisterAsync()
    {
        if (PasswordBox.Password != ConfirmBox.Password) { Show("Les deux mots de passe sont différents.", ok: false); return; }
        var role = RoleBox.SelectedIndex == 1 ? AppRoles.Recruteur : AppRoles.Joueur;
        var (ok, message) = await AppServices.Auth.RegisterAsync(NameBox.Text, EmailBox.Text, PasswordBox.Password, role);
        if (!ok) { Show(message, ok: false); return; }
        SetMode(Mode.Login);
        Show(message, ok: true);
    }

    private async Task ForgotAsync()
    {
        var (message, demoCode) = await AppServices.Auth.RequestResetAsync(EmailBox.Text);
        SetMode(Mode.Reset);
        Show(demoCode == null ? message : $"{message}\nCode : {demoCode}", ok: true);
    }

    private async Task ResetAsync()
    {
        if (PasswordBox.Password != ConfirmBox.Password) { Show("Les deux mots de passe sont différents.", ok: false); return; }
        var (ok, message) = await AppServices.Auth.ResetPasswordAsync(EmailBox.Text, CodeBox.Text, PasswordBox.Password);
        if (!ok) { Show(message, ok: false); return; }
        CodeBox.Clear();
        SetMode(Mode.Login);
        Show(message, ok: true);
    }
}
