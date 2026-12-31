using System.Windows;

namespace ZLMixer;

/// <summary>Caixinha pequena que pede o nome de um novo preset de EQ.</summary>
public partial class PresetNameWindow : Window
{
    public PresetNameWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => NameBox.Focus();
    }

    /// <summary>Nome digitado (sem espaços nas pontas); null se cancelou.</summary>
    public string Result { get; private set; }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        if (name.Length == 0) return;
        Result = name;
        DialogResult = true;
    }
}
