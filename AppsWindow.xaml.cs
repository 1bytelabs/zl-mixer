using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ZLMixer.Localization;

namespace ZLMixer;

/// <summary>Janela de um canal: lista os programas deste canal e um seletor "Adicionar" com os programas abertos.</summary>
public partial class AppsWindow : Window
{
    private readonly MainWindow _owner;
    private readonly ObservableCollection<AppRow> _rows;
    private readonly int _channel;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private string _signature = "";
    private bool _picking;

    public AppsWindow(MainWindow owner, ObservableCollection<AppRow> rows, int channel)
    {
        InitializeComponent();
        _owner = owner;
        _rows = rows;
        _channel = channel;

        Relabel();
        Loc.Changed += Relabel;
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Closed += (_, _) =>
        {
            _timer.Stop();
            Loc.Changed -= Relabel;
        };
    }

    /// <summary>Textos desta janela no idioma atual.</summary>
    private void Relabel()
    {
        Title = Loc.T("apps_title", Loc.ChannelName(_channel));
        Heading.Text = Loc.T("apps_heading", Loc.ChannelName(_channel));
        Hint.Text = Loc.T("apps_hint");
        AddBtn.Content = Loc.T("apps_add");
        PickTitle.Text = Loc.T("apps_pick_title");
        ChannelTitle.Text = Loc.T("apps_here_label");
        _signature = ""; // textos das linhas mudam com o idioma: redesenha
        Refresh();
    }

    /// <summary>Mostra ou esconde o seletor de programas abertos.</summary>
    private void AddBtn_Click(object sender, RoutedEventArgs e)
    {
        _picking = !_picking;
        _signature = "";
        Refresh();
    }

    /// <summary>Redesenha só quando a lista de programas, canais ou programas abertos mudam.</summary>
    private void Refresh()
    {
        var here = _rows.Where(r => r.ChannelIndex == _channel)
                        .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var open = _picking
            ? _owner.OpenWindowedNames().Where(o => o.Channel != _channel).ToList()
            : new List<(string Name, int Pid, int Channel)>();

        string signature = _picking + "|" + string.Join("|", here.Select(r => r.Name)) + "#" +
                           string.Join("|", open.Select(o => o.Name + ":" + o.Channel));
        if (signature == _signature) return;
        _signature = signature;

        Rounds.ItemsSource = here.Select(r => new AppButton(r, true)).ToList();

        // Seletor aberto: programas com janela que ainda não estão neste canal (clicar traz para cá).
        PickTitle.Visibility = _picking ? Visibility.Visible : Visibility.Collapsed;
        Picker.Visibility = _picking ? Visibility.Visible : Visibility.Collapsed;
        Picker.ItemsSource = _picking
            ? open.Select(o => new AppButton(new AppRow(o.Name, o.Pid) { ChannelIndex = o.Channel }, false)).ToList()
            : null;
        PickEmpty.Text = Loc.T("apps_open_none");
        PickEmpty.Visibility = _picking && open.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // Mensagem do canal vazio.
        Empty.Text = Loc.T("apps_none_here");
        Empty.Visibility = here.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Row_Down(object sender, MouseButtonEventArgs e) =>
        AppDrag.Down(sender as FrameworkElement, e);

    private void Row_Move(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is AppButton button) AppDrag.Move(fe, e, button.Name);
    }

    /// <summary>Arrastar sobre a janela: aceita só programas.</summary>
    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = AppDrag.NameOf(e.Data) != null ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>Soltar um programa nesta janela: ele passa para o canal desta janela.</summary>
    private void Window_Drop(object sender, DragEventArgs e)
    {
        string name = AppDrag.NameOf(e.Data);
        if (name == null) return;
        _owner.PinApp(name, _channel);
        _signature = "";
        Refresh();
        e.Handled = true;
    }

    /// <summary>Clique numa linha: programa de outro canal vai para cá; programa deste canal volta ao Jogo.</summary>
    private void Row_Click(object sender, MouseButtonEventArgs e)
    {
        // Clique no botão ✕ não deve mover o programa; ele tem o próprio handler.
        if (IsInside<System.Windows.Controls.Button>(e.OriginalSource as DependencyObject)) return;
        if (sender is not FrameworkElement fe || fe.DataContext is not AppButton button) return;
        int target = button.Row.ChannelIndex == _channel ? 0 : _channel;
        _owner.PinApp(button.Row.Name, target);
        _signature = "";
        Refresh();
    }

    /// <summary>Botão ✕: tira o programa deste canal (ele volta a ser detectado normalmente).</summary>
    private void Forget_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not AppButton button) return;
        _owner.ForgetApp(button.Row.Name);
        _signature = "";
        Refresh();
        e.Handled = true;
    }

    private static bool IsInside<T>(DependencyObject start) where T : DependencyObject
    {
        for (var d = start; d != null; d = VisualTreeHelper.GetParent(d))
            if (d is T) return true;
        return false;
    }
}

/// <summary>Uma linha da janela: programa, ícone, em qual canal está (borda roxa se for este).</summary>
public sealed class AppButton
{
    public AppButton(AppRow row, bool here)
    {
        Row = row;
        RemoveVisibility = here ? Visibility.Visible : Visibility.Collapsed;
        var color = here ? Color.FromRgb(0x7C, 0x5C, 0xE0) : Color.FromRgb(0x2A, 0x36, 0x44);
        Outline = new SolidColorBrush(color);
        Outline.Freeze();

        Where = here
            ? Loc.T("apps_here_label")
            : Loc.T("apps_in_other", Loc.ChannelName(row.ChannelIndex));
        var textColor = here ? Color.FromRgb(0xA9, 0x8B, 0xF2) : Color.FromRgb(0x8C, 0x9A, 0xAB);
        WhereBrush = new SolidColorBrush(textColor);
        WhereBrush.Freeze();
    }

    public AppRow Row { get; }
    public Brush Outline { get; }
    public string Where { get; }
    public Brush WhereBrush { get; }
    public Visibility RemoveVisibility { get; }
    public string RemoveTooltip => Loc.T("apps_forget");
    public string Name => Row.Name;
    public ImageSource Icon => Row.Icon;
    public string Initial => Row.Initial;
    public Visibility InitialVisibility => Row.InitialVisibility;
}
