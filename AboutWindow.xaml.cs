using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using ZLMixer.Localization;

namespace ZLMixer;

/// <summary>Tela "Sobre": versão, empresa, links e dependências com as licenças.</summary>
public partial class AboutWindow : Window
{
    private const string SiteUrl = "https://1bytelabs.com.br";
    private const string SupportUrl = "https://livepix.gg/1bytelabs";

    public AboutWindow()
    {
        InitializeComponent();
        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        VersionText.Text = Loc.T("about_version", version);
        DepsText.Text = string.Join(Environment.NewLine, new[]
        {
            "NAudio — MIT",
            "WPF / .NET 8 — MIT",
            "usbip-win2 (driver USB/IP) — licença conforme o projeto original",
            "Inno Setup (instalador) — licença própria",
        });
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
