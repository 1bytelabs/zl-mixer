using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace ZLMixer;

/// <summary>Lista os programas com áudio abertos para o usuário escolher quais adicionar.</summary>
public partial class PickAppsWindow : Window
{
    public PickAppsWindow(IReadOnlyList<KeyValuePair<string, int>> apps)
    {
        InitializeComponent();
        List.ItemsSource = apps;
        Empty.Visibility = apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Programas escolhidos: nome e PID.</summary>
    public List<KeyValuePair<string, int>> Chosen { get; private set; } = new();

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Chosen = List.SelectedItems.Cast<KeyValuePair<string, int>>().ToList();
        DialogResult = Chosen.Count > 0;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
