using System;
using System.Diagnostics;
using System.Windows;
using ZLMixer.Localization;

namespace ZLMixer;

/// <summary>Tela "Sobre" no padrão dos programas ZL: cartão do programa, atualizações, Site/Apoiar/Licenças e rodapé.</summary>
public partial class AboutWindow : Window
{
    private const string SiteUrl = "https://1bytelabs.com.br";
    private const string SupportUrl = "https://livepix.gg/1bytelabs";

    private UpdateResult _result;

    public AboutWindow()
    {
        InitializeComponent();
        string version = Updater.CurrentVersion;
        VersionText.Text = Loc.T("about_version", version);
        DepsText.Text = string.Join(Environment.NewLine, new[]
        {
            "NAudio — MIT",
            "RNNoise (redução de ruído) — BSD-3-Clause",
            "WPF / .NET 8 — MIT",
            "usbip-win2 (driver USB/IP) — licença conforme o projeto original",
            "Inno Setup (instalador) — licença própria",
        });

        AutoSwitch.IsChecked = Updater.AutoCheck;
        // Se já houve uma busca nesta execução (ao abrir o programa), mostra o resultado dela.
        Apply(Updater.Last ?? new UpdateResult { State = UpdateState.Idle });
    }

    private void Apply(UpdateResult r)
    {
        _result = r;
        UpdNotes.Visibility = Visibility.Collapsed;
        UpdBtn.IsEnabled = true;
        UpdBtn.Content = Loc.T("upd_btn");
        switch (r.State)
        {
            case UpdateState.Checking:
                UpdTitle.Text = Loc.T("upd_checking");
                UpdSub.Text = Loc.T("upd_using", Updater.CurrentVersion);
                UpdBtn.IsEnabled = false;
                break;
            case UpdateState.Available:
                UpdTitle.Text = Loc.T("upd_new", r.Version);
                UpdSub.Text = Loc.T("upd_using", Updater.CurrentVersion);
                UpdBtn.Content = Loc.T("upd_download");
                if (!string.IsNullOrWhiteSpace(r.Notes))
                {
                    UpdNotes.Text = r.Notes;
                    UpdNotes.Visibility = Visibility.Visible;
                }
                break;
            case UpdateState.Latest:
                UpdTitle.Text = Loc.T("upd_latest");
                UpdSub.Text = Loc.T("about_version", r.Version);
                break;
            case UpdateState.Failed:
                UpdTitle.Text = Loc.T("upd_fail");
                UpdSub.Text = Loc.T("upd_fail_sub");
                break;
            default:
                UpdTitle.Text = Loc.T("upd_title");
                UpdSub.Text = Loc.T("upd_using", Updater.CurrentVersion);
                break;
        }
    }

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        // Com versão nova na tela, o botão vira "Baixar": abre a página/arquivo no navegador. Nada é instalado sozinho.
        if (_result.State == UpdateState.Available && !string.IsNullOrEmpty(_result.Url))
        {
            Open(_result.Url);
            return;
        }
        Apply(new UpdateResult { State = UpdateState.Checking });
        var r = await Updater.CheckAsync();
        Apply(r);
    }

    private void Auto_Click(object sender, RoutedEventArgs e) => Updater.AutoCheck = AutoSwitch.IsChecked == true;

    private void Licenses_Click(object sender, RoutedEventArgs e)
    {
        LicPanel.Visibility = LicPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Site_Click(object sender, RoutedEventArgs e) => Open(SiteUrl);
    private void Support_Click(object sender, RoutedEventArgs e) => Open(SupportUrl);

    private static void Open(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Sem navegador disponível: nada a fazer.
        }
    }
}
