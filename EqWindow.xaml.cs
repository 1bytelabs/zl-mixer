using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ZLMixer.Audio;
using ZLMixer.Localization;

namespace ZLMixer;

/// <summary>
/// Janela de EQ de um canal: interruptor, ganho antes do fader, curva com pontos arrastáveis,
/// cinco bandas (Hz, ganho e Q) e presets. Cada mudança vale na hora e vai para o áudio do canal.
/// </summary>
public partial class EqWindow : Window
{
    // Escala do gráfico: 20 Hz a 20 kHz em log (x), +18 a -18 dB (y), 0 dB na linha do meio.
    private const double GraphLeft = 40, GraphWidth = 860, ZeroY = 75, PxPerDb = 65.0 / 18.0;
    private static readonly string[] PointColors = { "#5EE6C4", "#F3B95F", "#A98BF2", "#86EFAC", "#93C5FD" };

    private readonly ChannelEq _eq;
    private readonly string _channelName;
    private readonly Ellipse[] _points = new Ellipse[ChannelEq.Bands];
    private readonly Polyline _curve = new()
    {
        Stroke = new SolidColorBrush(Color.FromRgb(0xC9, 0xD3, 0xDF)),
        StrokeThickness = 2,
    };
    private Dictionary<string, EqPreset> _presets = new();
    private bool _loading = true;
    private bool _presetBusy;
    private int _drag = -1;

    public EqWindow(string channelName, ChannelEq eq)
    {
        InitializeComponent();
        _eq = eq;
        _channelName = channelName;
        Relabel();
        Loc.Changed += Relabel;
        Closed += (_, _) => Loc.Changed -= Relabel;

        SwitchEq.IsChecked = eq.Enabled;
        PreGain.Value = eq.PreDb;
        PreGainV.Text = $"{eq.PreDb:F0} dB";
        LoadBands();

        // Curva e pontos (por cima das linhas do gráfico).
        Graph.Children.Add(_curve);
        for (int i = 0; i < ChannelEq.Bands; i++)
        {
            var dot = new Ellipse
            {
                Width = 14, Height = 14, StrokeThickness = 2,
                Stroke = Brushes.White,
                Fill = (Brush)new BrushConverter().ConvertFromString(PointColors[i]),
                Cursor = Cursors.SizeAll,
                Tag = i,
            };
            dot.MouseLeftButtonDown += Point_Down;
            Graph.Children.Add(dot);
            _points[i] = dot;
        }

        _loading = false;
        SwitchEq.Checked += (_, _) => SetEnabled(true);
        SwitchEq.Unchecked += (_, _) => SetEnabled(false);
        PreGain.ValueChanged += (_, _) => SetPre();
        for (int i = 0; i < ChannelEq.Bands; i++)
        {
            int b = i;
            Hz(b).TextChanged += (_, _) => SetHz(b);
            Q(b).ValueChanged += (_, _) => SetQ(b);
            G(b).ValueChanged += (_, _) => SetGain(b);
        }

        // Mostra o preset que estava escolhido quando o app fechou.
        RefreshPresets(string.IsNullOrEmpty(eq.PresetName) ? FlatItem : eq.PresetName);
        Redraw();
    }

    /// <summary>Textos desta janela no idioma atual.</summary>
    private void Relabel()
    {
        Title = Loc.T("eq_title", _channelName);
        Heading.Text = Loc.T("eq_heading", _channelName);
        for (int i = 0; i < ChannelEq.Bands; i++)
            BandTitle(i).Text = Loc.T("band" + (i + 1));
    }

    private TextBlock BandTitle(int i) => (TextBlock)FindName($"BandTitle{i}");

    // ---------- Controles das bandas ----------

    private void LoadBands()
    {
        _loading = true;
        for (int i = 0; i < ChannelEq.Bands; i++)
        {
            Hz(i).Text = Format(_eq.Hz[i]);
            Q(i).Value = _eq.Q[i];
            QV(i).Text = Format(Math.Round(_eq.Q[i], 2));
            G(i).Value = _eq.GainDb[i];
            Db(i).Text = $"{_eq.GainDb[i]:F0} dB";
        }
        _loading = false;
    }

    private TextBox Hz(int i) => (TextBox)FindName($"Hz{i}");
    private Slider Q(int i) => (Slider)FindName($"Q{i}");
    private TextBlock QV(int i) => (TextBlock)FindName($"QV{i}");
    private Slider G(int i) => (Slider)FindName($"G{i}");
    private TextBlock Db(int i) => (TextBlock)FindName($"Db{i}");

    /// <summary>Recalcula o EQ do canal e redesenha a curva.</summary>
    private void Apply()
    {
        _eq.Rebuild();
        Redraw();
    }

    private void SetEnabled(bool on)
    {
        if (_loading) return;
        _eq.Enabled = on;
        Apply();
    }

    private void SetPre()
    {
        if (_loading) return;
        _eq.PreDb = PreGain.Value;
        PreGainV.Text = $"{PreGain.Value:F0} dB";
        Apply();
    }

    private void SetHz(int b)
    {
        if (_loading || !ChannelEq.TryNumber(Hz(b).Text, out double v) || v <= 0) return;
        _eq.Hz[b] = Math.Clamp(v, 20, 20000);
        Apply();
    }

    private void SetQ(int b)
    {
        if (_loading) return;
        _eq.Q[b] = Q(b).Value;
        QV(b).Text = Format(Math.Round(_eq.Q[b], 2));
        Apply();
    }

    private void SetGain(int b)
    {
        if (_loading) return;
        _eq.GainDb[b] = G(b).Value;
        Db(b).Text = $"{_eq.GainDb[b]:F0} dB";
        Apply();
    }

    private void Zero_Click(object sender, RoutedEventArgs e)
    {
        _loading = true;
        PreGain.Value = 0;
        PreGainV.Text = "0 dB";
        for (int i = 0; i < ChannelEq.Bands; i++)
        {
            G(i).Value = 0;
            _eq.GainDb[i] = 0;
            Db(i).Text = "0 dB";
        }
        _loading = false;
        _eq.PreDb = 0;
        Apply();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    // ---------- Curva arrastável ----------

    private static double FreqToX(double f) => GraphLeft + Math.Log10(f / 20.0) / 3.0 * GraphWidth;
    private static double XToFreq(double x) => 20.0 * Math.Pow(10, (x - GraphLeft) / GraphWidth * 3.0);
    private static double DbToY(double db) => ZeroY - db * PxPerDb;
    private static double YToDb(double y) => (ZeroY - y) / PxPerDb;

    private void Redraw()
    {
        var pts = new PointCollection();
        for (int i = 0; i <= 120; i++)
        {
            double f = 20 * Math.Pow(1000, i / 120.0);
            double db = Math.Clamp(_eq.ResponseDb(f), -18, 18);
            pts.Add(new Point(FreqToX(f), DbToY(db)));
        }
        _curve.Points = pts;

        for (int i = 0; i < ChannelEq.Bands; i++)
        {
            Canvas.SetLeft(_points[i], FreqToX(_eq.Hz[i]) - 7);
            Canvas.SetTop(_points[i], DbToY(_eq.GainDb[i]) - 7);
        }
    }

    private void Point_Down(object sender, MouseButtonEventArgs e)
    {
        _drag = (int)((FrameworkElement)sender).Tag;
        Graph.CaptureMouse();
        e.Handled = true;
    }

    private void Graph_MouseMove(object sender, MouseEventArgs e)
    {
        if (_drag < 0) return;
        var p = e.GetPosition(Graph);
        double f = Math.Clamp(XToFreq(p.X), 20, 20000);
        double db = Math.Clamp(YToDb(p.Y), -18, 18);

        _eq.Hz[_drag] = f;
        _eq.GainDb[_drag] = db;
        // Atualiza os campos e faders sem disparar as ligações de volta.
        _loading = true;
        Hz(_drag).Text = Format(Math.Round(f));
        G(_drag).Value = db;
        Db(_drag).Text = $"{db:F0} dB";
        _loading = false;
        Apply();
    }

    private void Graph_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _drag = -1;
        Graph.ReleaseMouseCapture();
    }

    /// <summary>
    /// Roda do mouse no gráfico: para cima afina (Q sobe), para baixo alarga (Q desce).
    /// Vale para a banda cuja frequência está mais perto do cursor.
    /// </summary>
    private void Graph_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        var p = e.GetPosition(Graph);
        int b = 0;
        double best = double.MaxValue;
        for (int i = 0; i < ChannelEq.Bands; i++)
        {
            double d = Math.Abs(FreqToX(_eq.Hz[i]) - p.X);
            if (d < best) { best = d; b = i; }
        }
        double q = Math.Clamp(e.Delta > 0 ? _eq.Q[b] * 1.12 : _eq.Q[b] / 1.12, 0.3, 8);
        _eq.Q[b] = q;
        _loading = true;
        Q(b).Value = q;
        QV(b).Text = Format(Math.Round(q, 2));
        _loading = false;
        Apply();
        e.Handled = true;
    }

    // ---------- Presets ----------

    private EqPreset Snapshot() => new()
    {
        PreDb = _eq.PreDb,
        Hz = (double[])_eq.Hz.Clone(),
        GainDb = (double[])_eq.GainDb.Clone(),
        Q = (double[])_eq.Q.Clone(),
    };

    private void ApplyPreset(EqPreset p)
    {
        _eq.PreDb = p.PreDb;
        Array.Copy(p.Hz, _eq.Hz, ChannelEq.Bands);
        Array.Copy(p.GainDb, _eq.GainDb, ChannelEq.Bands);
        Array.Copy(p.Q, _eq.Q, ChannelEq.Bands);
        _loading = true;
        PreGain.Value = _eq.PreDb;
        PreGainV.Text = $"{_eq.PreDb:F0} dB";
        _loading = false;
        LoadBands();
        Apply();
    }

    private void RefreshPresets(string select)
    {
        _presetBusy = true;
        _presets = EqPresetStore.Load();
        var names = _presets.Keys.ToList();
        if (_pending != null && !names.Contains(_pending)) names.Add(_pending); // nome novo, ainda não salvo
        var items = new List<string> { NewPresetItem, FlatItem };
        items.AddRange(names.OrderBy(k => k));
        PresetCombo.ItemsSource = items;
        PresetCombo.SelectedItem = select;
        _presetBusy = false;
    }

    private static string NewPresetItem => Loc.T("preset_new");
    private static string FlatItem => Loc.T("preset_flat");

    /// <summary>Padrão: faders todos em 0 dB, frequências e Q de fábrica.</summary>
    private void ApplyFlat() => ApplyPreset(new EqPreset
    {
        PreDb = 0,
        Hz = new double[] { 60, 250, 1000, 4000, 12000 },
        GainDb = new double[ChannelEq.Bands],
        Q = Enumerable.Repeat(1.1, ChannelEq.Bands).ToArray(),
    });

    private void PresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_presetBusy) return;
        if (PresetCombo.SelectedItem is not string name) return;

        if (name == NewPresetItem)
        {
            string typed = AskPresetName();
            if (typed == null)
            {
                RefreshPresets(_lastPreset); // cancelou: volta para o preset anterior
                return;
            }
            _pending = typed;
            RefreshPresets(typed);
            Say(Loc.T("eq_name_ready", typed));
            return;
        }

        _pending = null;
        if (name == FlatItem)
        {
            _lastPreset = FlatItem;
            _eq.PresetName = "";
            ApplyFlat();
            return;
        }

        _lastPreset = name;
        _eq.PresetName = name;
        if (_presets.TryGetValue(name, out var p))
            ApplyPreset(p);
    }

    private string _pending;      // nome de preset criado agora, aguardando "Salvar preset"
    private string _lastPreset;   // último preset escolhido (para voltar ao cancelar)

    private string AskPresetName()
    {
        var win = new PresetNameWindow { Owner = this };
        return win.ShowDialog() == true ? win.Result : null;
    }

    /// <summary>Mostra uma mensagem curta ao lado dos botões de preset.</summary>
    private void Say(string text, bool error = false)
    {
        PresetStatus.Text = text;
        PresetStatus.Foreground = error ? new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x84))
                                        : new SolidColorBrush(Color.FromRgb(0x86, 0xEF, 0xAC));
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (PresetCombo.SelectedItem is not string name || name == NewPresetItem || name == FlatItem)
        {
            Say(Loc.T("eq_need_name"), error: true);
            return;
        }
        _presets = EqPresetStore.Load();
        _presets[name] = Snapshot();
        EqPresetStore.Save(_presets);
        _pending = null;
        _lastPreset = name;
        _eq.PresetName = name;
        RefreshPresets(name);
        Say(Loc.T("eq_saved", name));
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        string old = PresetCombo.SelectedItem as string;
        if (old == null || old == NewPresetItem)
        {
            Say(Loc.T("eq_pick_rename"), error: true);
            return;
        }
        string name = AskPresetName();
        if (name == null || name == old)
        {
            Say(Loc.T("eq_new_name"), error: true);
            return;
        }
        _presets = EqPresetStore.Load();
        if (!_presets.TryGetValue(old, out var p)) return;
        _presets.Remove(old);
        _presets[name] = p;
        EqPresetStore.Save(_presets);
        _eq.PresetName = name;
        RefreshPresets(name);
        Say(Loc.T("eq_renamed", name));
    }

    private void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        if (PresetCombo.SelectedItem is not string old)
        {
            Say(Loc.T("eq_pick_duplicate"), error: true);
            return;
        }
        _presets = EqPresetStore.Load();
        if (!_presets.TryGetValue(old, out var p)) return;
        string name = old + Loc.T("copy_suffix");
        for (int n = 2; _presets.ContainsKey(name); n++) name = old + Loc.T("copy_suffix_n", n);
        _presets[name] = p;
        EqPresetStore.Save(_presets);
        _eq.PresetName = name;
        RefreshPresets(name);
        Say(Loc.T("eq_copy_created", name));
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (PresetCombo.SelectedItem is not string old)
        {
            Say(Loc.T("eq_pick_delete"), error: true);
            return;
        }
        _presets = EqPresetStore.Load();
        _presets.Remove(old);
        EqPresetStore.Save(_presets);
        _eq.PresetName = "";
        _lastPreset = FlatItem;
        RefreshPresets(FlatItem);
        Say(Loc.T("eq_deleted", old));
    }

    private static string Format(double v) => v.ToString("0.##", CultureInfo.GetCultureInfo("pt-BR"));
}
