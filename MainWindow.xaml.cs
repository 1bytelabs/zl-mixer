using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;
using ZLMixer.Audio;
using ZLMixer.Localization;
using ZLMixer.Native;

namespace ZLMixer;

public partial class MainWindow : Window
{
    // Valor neutro para "sem saída" / "sem microfone" (não depende do idioma).
    private const string Off = "—";

    private readonly AudioEngine _engine = new();
    private readonly ObservableCollection<AppRow> _rows = new();
    private readonly ObservableCollection<ChannelRow> _channels = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly WinForms.NotifyIcon _tray;
    private bool _exiting; // true só quando o usuário escolhe "Sair" na bandeja
    private string _lastSaved = "";
    private int _saveTick;
    private int _scanTick;
    private readonly Dictionary<string, DateTime> _lastSeen = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _lastDevice = new(StringComparer.OrdinalIgnoreCase);   // última saída ZL vista por programa
    // Canal de cada programa, lembrado pelo nome: o app volta para o canal escolhido da próxima vez que tocar som.
    private readonly Dictionary<string, int> _appChannels = new(StringComparer.OrdinalIgnoreCase);
    // Programas adicionados pela janela Apps: entram no canal ao abrir, mesmo sem som.
    private readonly HashSet<string> _pinned = new(StringComparer.OrdinalIgnoreCase);
    // Caminho do executável de cada programa já visto, para o ícone aparecer com ele fechado.
    private readonly Dictionary<string, string> _exePaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly WinForms.ToolStripMenuItem _openItem;
    private readonly WinForms.ToolStripMenuItem _exitItem;

    public MainWindow()
    {
        InitializeComponent();
        EqPresetStore.EnsureSeeds();

        for (int i = 0; i < AudioEngine.AppChannelCount; i++)
            _channels.Add(new ChannelRow(_engine.Channels[i], i));
        MicRow = new ChannelRow(_engine.Channels[AudioEngine.MicIndex], AudioEngine.MicIndex);
        // Ganhos, envios, EQ e volumes mestres voltam antes de a tela ser ligada aos valores.
        var saved = AppState.Load();
        ApplyEngineState(saved);

        FoneOut = new OutputRow(() => _engine.MasterFone, v => _engine.MasterFone = v);
        CaixasOut = new OutputRow(() => _engine.MasterCaixas, v => _engine.MasterCaixas = v);
        LiveOut = new OutputRow(() => _engine.MasterLive, v => _engine.MasterLive = v);
        DataContext = this;

        LangCombo.ItemsSource = Loc.LanguageNames;
        LangCombo.SelectedIndex = Loc.Instance.Index;
        AutoStartBox.IsChecked = AutoStart.IsEnabled();

        var outputs = AudioEngine.ListOutputs();
        FillOutput(FoneCombo, outputs, "2nd output", fallbackFirst: true);
        FillOutput(CaixasCombo, outputs, "Speakers (Realtek", fallbackFirst: false);
        LoadMics();
        ApplyDeviceChoices(saved);
        RestoreApps(saved);

        // Ícone na bandeja: abre a janela, ou sai do app pelo menu.
        _tray = new WinForms.NotifyIcon { Text = "ZL Mixer", Visible = true, Icon = LoadTrayIcon() };
        var menu = new WinForms.ContextMenuStrip();
        _openItem = new WinForms.ToolStripMenuItem(Loc.T("tray_open"), null, (_, _) => ShowFromTray());
        _exitItem = new WinForms.ToolStripMenuItem(Loc.T("tray_exit"), null, (_, _) => { _exiting = true; Dispatcher.Invoke(Close); });
        menu.Items.Add(_openItem);
        menu.Items.Add(_exitItem);
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowFromTray();
        _ = CheckUpdateOnStartAsync();
        // Minimizar esconde a janela na bandeja (o mixer continua ligado).
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) Hide(); };
        // O X só esconde a janela: o app continua na bandeja. Sair de fato só pelo menu da bandeja.
        Closing += (_, e) =>
        {
            if (_exiting) return;
            e.Cancel = true;
            Hide();
        };

        Loc.Changed += OnLanguageChanged;
        // O mixer liga sozinho ao abrir o app (inclusive quando o app inicia com o Windows).
        Loaded += (_, _) => StartMixer();

        _timer.Tick += OnTick;
        _timer.Start();
        // Se o app fechou antes sem restaurar o padrão, devolve a saída anterior agora.
        DefaultOutput.RecoverIfNeeded();
        Closed += (_, _) =>
        {
            SaveState();
            Loc.Changed -= OnLanguageChanged;
            _timer.Stop();
            _tray.Visible = false;
            _tray.Dispose();
            foreach (var row in _rows) row.Stop(_engine);
            _engine.Stop();
            _defaultWatcher?.Dispose();
            // Ordem: restaurar o padrão antes de desconectar, para o Windows não escolher outro dispositivo.
            DefaultOutput.Restore();
            UsbIpServer.DetachAll();
            UsbIpServer.Stop();
        };
    }

    private void OnLanguageChanged()
    {
        _openItem.Text = Loc.T("tray_open");
        _exitItem.Text = Loc.T("tray_exit");
        foreach (var c in _channels) c.Relabel();
        MicRow.Relabel();
    }

    internal void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>Carrega o mesmo ícone do app (embutido no projeto) para a bandeja.</summary>
    private static System.Drawing.Icon LoadTrayIcon()
    {
        var uri = new Uri("pack://application:,,,/Resources/zlmixer.ico");
        using var stream = System.Windows.Application.GetResourceStream(uri).Stream;
        return new System.Drawing.Icon(stream);
    }

    public IEnumerable<ChannelRow> Channels => _channels;
    public ChannelRow MicRow { get; }
    public OutputRow FoneOut { get; }
    public OutputRow CaixasOut { get; }
    public OutputRow LiveOut { get; }

    private static void FillOutput(ComboBox combo, IList<string> outputs, string hint, bool fallbackFirst)
    {
        var list = new List<string> { Off };
        list.AddRange(outputs);
        combo.ItemsSource = list;
        int idx = list.FindIndex(s => s.Contains(hint, StringComparison.OrdinalIgnoreCase));
        combo.SelectedIndex = idx >= 0 ? idx : (fallbackFirst && list.Count > 1 ? 1 : 0);
    }

    /// <summary>Preenche a lista de microfones, mantendo a escolha atual quando ela ainda existe.</summary>
    private void LoadMics()
    {
        string current = MicCombo.SelectedItem as string;
        var list = new List<string> { Off };
        list.AddRange(AudioEngine.ListMicrophones());
        MicCombo.ItemsSource = list;
        int idx = current != null ? list.IndexOf(current) : -1;
        MicCombo.SelectedIndex = idx >= 0 ? idx : 0;
    }

    private void MicCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MicCombo.SelectedItem is not string name) return;
        try
        {
            _engine.SetMic(name == Off ? "" : name);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.T("mic_error", ex.Message);
        }
    }

    private void LangCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        Loc.Set(LangCombo.SelectedIndex);
    }

    private void AutoStartBox_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            AutoStart.Set(AutoStartBox.IsChecked == true);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.T("error_generic", ex.Message);
            AutoStartBox.IsChecked = AutoStart.IsEnabled();
        }
    }

    /// <summary>Trocar a saída com o mixer ligado: reinicia o motor com os novos dispositivos.</summary>
    private void OutputCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_engine.IsRunning) return;
        RestartMixer();
    }

    /// <summary>Reinicia o motor com as configurações atuais (útil quando o áudio trava).</summary>
    private bool _restarting;

    private void RestartMixer()
    {
        // Clique repetido enquanto um reinício já está em andamento não faz nada.
        if (_restarting) return;
        _restarting = true;
        try
        {
            foreach (var row in _rows) row.Stop(_engine);
            _engine.Stop();
            DefaultOutput.Restore();
            StartMixer();
        }
        finally
        {
            _restarting = false;
        }
    }

    private void RestartMixer_Click(object sender, RoutedEventArgs e)
    {
        RestartMixer();
    }

    private void OnTick(object sender, EventArgs e)
    {
        // Procura programas com som a cada ~1 s.
        if (++_scanTick >= 25 && !_scanning)
        {
            _scanTick = 0;
            // A consulta ao Windows roda fora da janela (a primeira leva ~1 s); só aplicar o resultado fica aqui.
            _scanning = true;
            System.Threading.Tasks.Task.Run(() =>
            {
                try { return AudioEngine.ListAudioApps(); }
                catch { return null; }
            }).ContinueWith(t =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    try { if (t.Result != null) ScanApps(t.Result); }
                    finally { _scanning = false; }
                }));
            });
        }
        // Salva a cada ~2 s, só quando algo mudou: sobrevive a fechar pela bandeja, desligar ou travar.
        if (++_saveTick >= 50)
        {
            _saveTick = 0;
            SaveState();
        }
        foreach (var c in _channels)
        {
            c.Tick();
        }
        MicRow.Tick();
        foreach (var row in _rows) row.Tick();

        if (_engine.IsRunning)
        {
            var f = _engine.Fone;
            double ms = f.Fill * 1000.0 / (AudioEngine.Rate * 2);
            string status = Loc.T("mixer_on", ms, Interlocked.Read(ref f.Underruns));
            if (_engine.Caixas != null)
                status += Loc.T("mixer_on_speakers",
                    _engine.Caixas.Fill * 1000.0 / (AudioEngine.Rate * 2),
                    Interlocked.Read(ref _engine.Caixas.Underruns));
            // Na barra só aparece "Mixer ligado"; os números (buffer e faltas) ficam no tooltip.
            StatusText.Text = Loc.T("mixer_running");
            StatusText.ToolTip = status;
        }
    }

    // O Windows avisa quando o padrão ou a lista de dispositivos muda: não há consulta periódica.
    private DefaultWatcher _defaultWatcher;

    private void StartDefaultWatcher()
    {
        if (_defaultWatcher != null) return;
        _defaultWatcher = new DefaultWatcher();
        _defaultWatcher.Changed += () => Dispatcher.BeginInvoke(new Action(UpdateDefaultBanner));
    }

    /// <summary>Mostra o aviso quando o Windows trocou o padrão com o mixer ligado; some quando volta ao normal.</summary>
    // A consulta aos dispositivos do Windows é lenta: roda fora da janela para não travar a interface.
    private bool _checkingDefault;

    private async void UpdateDefaultBanner()
    {
        if (!_engine.IsRunning)
        {
            DefaultBanner.Visibility = Visibility.Collapsed;
            return;
        }
        if (_checkingDefault) return;
        _checkingDefault = true;
        try
        {
            var r = await System.Threading.Tasks.Task.Run(() =>
            {
                bool precisa = DefaultOutput.NeedsFix(out string saida, out string entrada);
                return (precisa, saida, entrada);
            });
            if (!_engine.IsRunning || !r.precisa)
            {
                DefaultBanner.Visibility = Visibility.Collapsed;
                return;
            }
            DefaultBannerText.Text = Loc.T("default_notice", r.saida, r.entrada);
            DefaultBanner.Visibility = Visibility.Visible;
        }
        catch (Exception)
        {
            // Falha na consulta do padrão não deve afetar o mixer; tenta de novo no próximo ciclo.
        }
        finally
        {
            _checkingDefault = false;
        }
    }

    private void DefaultFix_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            DefaultOutput.Fix();
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.T("error_generic", ex.Message);
        }
        UpdateDefaultBanner();
    }

    /// <summary>Liga o mixer com as saídas escolhidas. Não há botão: roda ao abrir o app e fecha junto com ele.</summary>
    private void StartMixer()
    {
        if (_engine.IsRunning) return;
        try
        {
            string fone = FoneCombo.SelectedItem as string;
            string caixas = CaixasCombo.SelectedItem as string;
            if (fone == null || fone == Off)
            {
                StatusText.Text = Loc.T("pick_fone");
                return;
            }
            if (caixas == Off) caixas = "";
            bool freshServer = UsbIpServer.EnsureRunning();
            UsbIpServer.AttachAll(freshServer);
            _engine.Start(fone, caixas ?? "");
            DefaultOutput.SwitchToJogo(out string msg);
            StatusText.Text = msg;
            StartDefaultWatcher();
            UpdateDefaultBanner();
            // Programas já visíveis entram no canal Jogo ao iniciar.
            foreach (var row in _rows) row.Start(_engine);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.T("error_generic", ex.Message);
        }
    }

    private void BtnRefresh_Click(object sender, RoutedEventArgs e)
    {
        LoadMics();
        ScanApps();
    }

    public bool HasApp(string name) => _rows.Any(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Lista de programas que estão tocando som agora (os botões da janela Apps).</summary>
    public IEnumerable<AppRow> PlayingApps => _rows;

    private void AddRow(string name, int pid, int channel, string exePath = null)
    {
        var row = new AppRow(name, pid, exePath) { ChannelIndex = channel };
        _appChannels[name] = channel;
        if (!string.IsNullOrEmpty(row.ExePath)) _exePaths[name] = row.ExePath;
        _rows.Add(row);
        if (_engine.IsRunning && pid > 0) row.Start(_engine);
    }

    /// <summary>
    /// Automático, a cada ~2 s: programa com som novo entra no canal lembrado (Jogo, se for a primeira vez).
    /// Se o programa foi fechado e abriu de novo (PID novo), a linha é refeita no mesmo canal.
    /// </summary>
    private bool _scanning;

    private void ScanApps(Dictionary<string, int> playing = null)
    {
        try
        {
            var now = DateTime.UtcNow;
            playing ??= AudioEngine.ListAudioApps(); // só programas com som agora
            foreach (var kv in playing)
            {
                _lastSeen[kv.Key] = now;

                // Saída escolhida no próprio programa (ex.: "ZL Mixer - Auxiliar" no Reaper): o programa vai para esse
                // canal quando é novo no mixer ou quando ele troca de saída. Se você arrastou o programa para outro
                // canal e ele continua na mesma saída, a sua escolha vale.
                int followChannel = -1;
                if (AudioEngine.DeviceChannel.TryGetValue(kv.Key, out int seen))
                {
                    bool had = _lastDevice.TryGetValue(kv.Key, out int prev);
                    _lastDevice[kv.Key] = seen;
                    if (had ? prev != seen : !_appChannels.ContainsKey(kv.Key)) followChannel = seen;
                }

                var existing = _rows.FirstOrDefault(r => r.Name.Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                if (followChannel >= 0 && existing != null && existing.ChannelIndex != followChannel)
                {
                    existing.ChannelIndex = followChannel;
                    _appChannels[kv.Key] = followChannel;
                }
                if (existing == null)
                {
                    int ch = followChannel >= 0 ? followChannel : (_appChannels.TryGetValue(kv.Key, out int c) ? c : 0);
                    AddRow(kv.Key, kv.Value, ch);
                }
                else if (existing.Pid != kv.Value && !IsAlive(existing.Pid))
                {
                    // Abriu de novo (PID novo): refaz a linha no mesmo canal.
                    int channel = existing.ChannelIndex;
                    existing.Stop(_engine);
                    _rows.Remove(existing);
                    AddRow(kv.Key, kv.Value, channel);
                }
            }

            // Recria capturas paradas (programa tocando sem áudio, ou captura que morreu).
            _engine.CheckCaptures(new HashSet<string>(playing.Keys, StringComparer.OrdinalIgnoreCase));

            // Programas adicionados pela janela Apps ficam no canal sempre, aberto ou fechado.
            foreach (var name in _pinned.ToList())
            {
                int pid = FindPid(name);
                int chan = _appChannels.TryGetValue(name, out int pc) ? pc : 0;
                var existing = _rows.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (pid <= 0)
                {
                    // Fechado: mostra a linha com o ícone salvo, sem captura.
                    if (existing == null) AddRow(name, 0, chan, _exePaths.GetValueOrDefault(name));
                    continue;
                }
                if (existing == null)
                {
                    AddRow(name, pid, chan);
                }
                else if (existing.Pid != pid && !IsAlive(existing.Pid))
                {
                    int channel = existing.ChannelIndex;
                    existing.Stop(_engine);
                    _rows.Remove(existing);
                    AddRow(name, pid, channel);
                }
            }

            // O programa só sai do canal quando é fechado; ficar em silêncio não tira ele da lista.
            foreach (var row in _rows.ToList())
            {
                // Processo de sistema que já estava na lista (ex.: explorer): sai, mesmo se estiver aberto.
                if (AudioEngine.IsSystemOrOwn(row.Name))
                {
                    row.Stop(_engine);
                    _rows.Remove(row);
                    continue;
                }
                if (IsRunning(row.Name)) continue;
                row.Stop(_engine);
                // Programa fixado no canal continua na lista (ícone e canal), só que sem captura.
                if (_pinned.Contains(row.Name)) continue;
                _rows.Remove(row);
            }
            SyncChannels();
        }
        catch
        {
            // Falha ao listar os áudios: tenta de novo no próximo ciclo.
        }
    }

    /// <summary>Deixa cada canal com os seus programas (os ícones aparecem no título do canal).</summary>
    private void SyncChannels()
    {
        foreach (var c in _channels)
        {
            c.Apps.Clear();
            foreach (var r in _rows)
                if (r.ChannelIndex == c.Index) c.Apps.Add(r);
        }
    }

    /// <summary>Há algum processo com este nome aberto (um programa pode ter vários processos).</summary>
    private static bool IsRunning(string name)
    {
        var procs = System.Diagnostics.Process.GetProcessesByName(name);
        bool any = procs.Length > 0;
        foreach (var p in procs) p.Dispose();
        return any;
    }

    /// <summary>PID do programa, preferindo o que tem janela. 0 se não estiver aberto.</summary>
    private static int FindPid(string name)
    {
        int pid = 0;
        var procs = System.Diagnostics.Process.GetProcessesByName(name);
        foreach (var p in procs)
        {
            try
            {
                if (pid == 0 || p.MainWindowHandle != IntPtr.Zero) pid = p.Id;
            }
            catch
            {
                if (pid == 0) pid = p.Id;
            }
        }
        foreach (var p in procs) p.Dispose();
        return pid;
    }

    private static bool IsAlive(int pid)
    {
        try
        {
            using var p = System.Diagnostics.Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Restaura os canais, ganhos, envios e EQ salvos (antes da tela ser ligada aos valores).</summary>
    private void ApplyEngineState(SavedState s)
    {
        for (int i = 0; i < s.Channels.Count && i < _engine.Channels.Length; i++)
        {
            var sc = s.Channels[i];
            var ch = _engine.Channels[i];
            // Faders salvos na escala antiga (100% = ganho 1,0): começam de novo no 100% novo, uma única vez.
            if (sc.Gain.Length == 3 && s.GainScale >= 2)
            {
                ch.GainFone = sc.Gain[0];
                ch.GainCaixas = sc.Gain[1];
                ch.GainLive = sc.Gain[2];
            }
            if (sc.Send.Length == 3)
            {
                ch.SendFone = sc.Send[0];
                ch.SendCaixas = sc.Send[1];
                ch.SendLive = sc.Send[2];
            }
            if (sc.Eq != null)
            {
                ch.Eq.Enabled = sc.Eq.Enabled;
                ch.Eq.PreDb = sc.Eq.PreDb;
                ch.Eq.PresetName = sc.Eq.PresetName ?? "";
                CopyBands(sc.Eq.Hz, ch.Eq.Hz);
                CopyBands(sc.Eq.GainDb, ch.Eq.GainDb);
                CopyBands(sc.Eq.Q, ch.Eq.Q);
                ch.Eq.Rebuild();
            }
        }
        if (s.MasterOut.Length == 3)
        {
            _engine.MasterFone = s.MasterOut[0];
            _engine.MasterCaixas = s.MasterOut[1];
            _engine.MasterLive = s.MasterOut[2];
        }
        _engine.MicNoiseOn = s.MicNoiseOn;
        _engine.MicNoiseAmount = Math.Clamp(s.MicNoiseAmount, 0f, 1f);
        NoiseToggle.IsChecked = _engine.MicNoiseOn;
        NoiseSlider.Value = _engine.MicNoiseAmount * 100.0;
    }

    private static void CopyBands(double[] from, double[] to)
    {
        int n = Math.Min(from.Length, to.Length);
        Array.Copy(from, to, n);
    }

    /// <summary>Seleciona as saídas e o microfone salvos, se ainda existirem no Windows.</summary>
    private static void SelectSaved(ComboBox combo, string name)
    {
        if (string.IsNullOrEmpty(name)) return;
        foreach (var item in combo.Items)
        {
            if (item is string s && s == name)
            {
                combo.SelectedItem = s;
                return;
            }
        }
    }

    private void ApplyDeviceChoices(SavedState s)
    {
        SelectSaved(FoneCombo, s.Fone);
        SelectSaved(CaixasCombo, s.Caixas);
        SelectSaved(MicCombo, s.Mic);
    }

    /// <summary>Recria os programas salvos que já estão abertos com áudio; os demais esperam em segundo plano.</summary>
    private void RestoreApps(SavedState s)
    {
        foreach (var a in s.Apps)
        {
            // Entradas salvas de processos de sistema/host (ex.: msedgewebview2) não são programas:
            // ficam de fora, mesmo que tenham sido fixadas antes, e saem do arquivo no próximo salvamento.
            if (AudioEngine.IsSystemOrOwn(a.Name)) continue;
            _appChannels[a.Name] = a.Channel;
            if (!string.IsNullOrEmpty(a.ExePath)) _exePaths[a.Name] = a.ExePath;
            if (a.Pinned) _pinned.Add(a.Name);
        }
        ScanApps();
    }

    private SavedState BuildState()
    {
        var channels = new List<SavedChannel>();
        for (int i = 0; i < _engine.Channels.Length; i++)
        {
            var ch = _engine.Channels[i];
            channels.Add(new SavedChannel
            {
                Gain = new[] { ch.GainFone, ch.GainCaixas, ch.GainLive },
                Send = new[] { ch.SendFone, ch.SendCaixas, ch.SendLive },
                Eq = new SavedEq
                {
                    Enabled = ch.Eq.Enabled,
                    PreDb = ch.Eq.PreDb,
                    PresetName = ch.Eq.PresetName,
                    Hz = (double[])ch.Eq.Hz.Clone(),
                    GainDb = (double[])ch.Eq.GainDb.Clone(),
                    Q = (double[])ch.Eq.Q.Clone(),
                },
            });
        }
        return new SavedState
        {
            Fone = FoneCombo.SelectedItem as string ?? "",
            Caixas = CaixasCombo.SelectedItem as string ?? "",
            Mic = MicCombo.SelectedItem as string ?? "",
            MasterOut = new[] { _engine.MasterFone, _engine.MasterCaixas, _engine.MasterLive },
            GainScale = 2,
            MicNoiseOn = _engine.MicNoiseOn,
            MicNoiseAmount = _engine.MicNoiseAmount,
            Channels = channels,
            Apps = _appChannels.Select(kv => new SavedApp
            {
                Name = kv.Key,
                Channel = kv.Value,
                Pinned = _pinned.Contains(kv.Key),
                ExePath = _exePaths.TryGetValue(kv.Key, out var exe) ? exe : "",
            }).ToList(),
        };
    }

    private void SaveState()
    {
        try
        {
            string json = AppState.Serialize(BuildState());
            if (json == _lastSaved) return;
            AppState.Write(json);
            _lastSaved = json;
        }
        catch
        {
            // Sem permissão ou disco cheio: o mixer segue funcionando sem salvar.
        }
    }

    /// <summary>Muda o canal dos programas escolhidos (captura continua se já estiver ativa).</summary>
    public void MoveApps(IEnumerable<AppRow> rows, int channel)
    {
        foreach (var r in rows.ToList())
        {
            r.ChannelIndex = channel;
            _appChannels[r.Name] = channel;
        }
        SyncChannels();
        StatusText.Text = Loc.T("apps_moved", Loc.ChannelName(channel));
    }

    private void App_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        AppDrag.Down(sender as FrameworkElement, e);

    private void App_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is AppRow row) AppDrag.Move(fe, e, row.Name);
    }

    /// <summary>Arrastar sobre um canal: aceita só programas.</summary>
    private void Channel_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = AppDrag.NameOf(e.Data) != null ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>Soltar um programa num canal: ele passa a ser deste canal (vínculo salvo).</summary>
    private void Channel_Drop(object sender, DragEventArgs e)
    {
        string name = AppDrag.NameOf(e.Data);
        if (name == null || (sender as FrameworkElement)?.DataContext is not ChannelRow channel) return;
        PinApp(name, channel.Index);
        e.Handled = true;
    }

    /// <summary>Tira o programa do canal: ele deixa de ser lembrado e, quando tocar som, é detectado de novo normalmente (Jogo).</summary>
    public void ForgetApp(string name)
    {
        _pinned.Remove(name);
        _appChannels.Remove(name);
        _exePaths.Remove(name);
        var row = _rows.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (row != null) row.ChannelIndex = 0;
        SyncChannels();
        StatusText.Text = Loc.T("apps_forgotten", name);
    }

    /// <summary>Coloca um programa aberto no canal, mesmo sem som: ele volta a este canal sempre que abrir.</summary>
    public void PinApp(string name, int channel)
    {
        _pinned.Add(name);
        _appChannels[name] = channel;
        var row = _rows.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (row != null)
        {
            row.ChannelIndex = channel;
        }
        else
        {
            int pid = FindPid(name);
            if (pid > 0) AddRow(name, pid, channel);
        }
        SyncChannels();
        StatusText.Text = Loc.T("apps_moved", Loc.ChannelName(channel));
    }

    /// <summary>Programas abertos com janela (nome, PID e canal atual). Sem processos do sistema nem o próprio mixer.</summary>
    public List<(string Name, int Pid, int Channel)> OpenWindowedNames()
    {
        var found = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in System.Diagnostics.Process.GetProcesses())
        {
            try
            {
                if (p.MainWindowHandle == IntPtr.Zero) continue;
                string name = p.ProcessName;
                if (p.Id == Environment.ProcessId || AudioEngine.IsSystemOrOwn(name)) continue;
                if (!found.ContainsKey(name)) found[name] = p.Id;
            }
            catch
            {
                // Processo que já fechou ou sem acesso: ignora.
            }
            finally
            {
                p.Dispose();
            }
        }
        return found
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => (kv.Key, kv.Value, _appChannels.TryGetValue(kv.Key, out int c) ? c : 0))
            .ToList();
    }

    private void NoiseToggle_Click(object sender, RoutedEventArgs e)
    {
        _engine.MicNoiseOn = NoiseToggle.IsChecked == true;
    }

    private void NoiseSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        _engine.MicNoiseAmount = (float)(e.NewValue / 100.0);
    }

    private void Support_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://livepix.gg/1bytelabs") { UseShellExecute = true });
        }
        catch
        {
            // Sem navegador disponível: nada a fazer.
        }
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        new AboutWindow { Owner = this }.ShowDialog();
    }

    // "Procurar ao abrir o programa" (ligado de início): uma busca em segundo plano, um pouco depois de abrir.
    // Só avisa pela bandeja; clicar no aviso abre a tela Sobre, onde está o botão Baixar.
    private async System.Threading.Tasks.Task CheckUpdateOnStartAsync()
    {
        try
        {
            if (!Updater.AutoCheck) return;
            await System.Threading.Tasks.Task.Delay(8000);
            if (_exiting) return;
            var r = await Updater.CheckAsync();
            if (r.State != UpdateState.Available) return;
            _tray.BalloonTipClicked += (_, _) =>
                new AboutWindow { WindowStartupLocation = WindowStartupLocation.CenterScreen }.ShowDialog();
            _tray.ShowBalloonTip(10000, "ZL Mixer", Loc.T("upd_new", r.Version), WinForms.ToolTipIcon.Info);
        }
        catch
        {
            // Sem internet ou bandeja já encerrada: o aviso é só uma cortesia.
        }
    }

    private void WindowsMixer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("mmsys.cpl") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.T("mixer_win_error", ex.Message);
        }
    }

    private void AppsButton_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not ChannelRow row) return;
        new AppsWindow(this, _rows, row.Index) { Owner = this }.Show();
    }

    private void EqButton_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not ChannelRow row) return;
        new EqWindow(row.Name, row.Channel.Eq) { Owner = this }.Show();
    }
}

/// <summary>Uma linha de canal: nome, quantidade de programas e as três rotas (Fone, Caixas, Live).</summary>
public sealed class ChannelRow : INotifyPropertyChanged
{
    public ChannelRow(MixChannel ch, int index)
    {
        Channel = ch;
        Index = index;
        Fone = new RouteCell(ch, 0);
        Caixas = new RouteCell(ch, 1);
        Live = new RouteCell(ch, 2);
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public MixChannel Channel { get; }
    public int Index { get; }
    public string Name => Loc.ChannelName(Index);

    /// <summary>Ícone (Segoe MDL2 Assets) de cada canal, como no mockup.</summary>
    public string Icon => Index switch
    {
        0 => "",   // Jogo: controle
        1 => "",   // Chat: balão
        2 => "",   // Mídia: nota musical
        3 => "",   // Auxiliar: ajustes
        _ => "",   // Microfone
    };

    public RouteCell Fone { get; }
    public RouteCell Caixas { get; }
    public RouteCell Live { get; }
    /// <summary>Programas tocando neste canal agora (ícones no título do canal).</summary>
    public ObservableCollection<AppRow> Apps { get; } = new();

    /// <summary>Idioma mudou: recalcula os textos derivados (nome do canal e contagem de apps).</summary>
    public void Relabel()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    public void Tick()
    {
        Fone.Tick();
        Caixas.Tick();
        Live.Tick();
    }
}

/// <summary>Uma rota de um canal para uma saída: ganho próprio, envio e medidor.</summary>
public sealed class RouteCell : INotifyPropertyChanged
{
    private readonly MixChannel _ch;
    private readonly int _route;   // 0 = Fone, 1 = Caixas, 2 = Live

    public RouteCell(MixChannel ch, int route)
    {
        _ch = ch;
        _route = route;
        // Cor da rota, como no mockup: Fone teal, Caixas âmbar, Live roxo.
        var color = route switch
        {
            0 => Color.FromRgb(0x5E, 0xE6, 0xC4),
            1 => Color.FromRgb(0xF3, 0xB9, 0x5F),
            _ => Color.FromRgb(0xA9, 0x8B, 0xF2),
        };
        Accent = new SolidColorBrush(color);
        Accent.Freeze();
    }

    public Brush Accent { get; }

    public event PropertyChangedEventHandler PropertyChanged;

    public double Gain
    {
        get => (_route switch { 0 => _ch.GainFone, 1 => _ch.GainCaixas, _ => _ch.GainLive }) / MixChannel.GainRef * 100.0;
        set
        {
            float v = (float)(value / 100.0 * MixChannel.GainRef);
            switch (_route)
            {
                case 0: _ch.GainFone = v; break;
                case 1: _ch.GainCaixas = v; break;
                default: _ch.GainLive = v; break;
            }
            Notify(nameof(Gain));
        }
    }

    public bool Send
    {
        get => _route switch { 0 => _ch.SendFone, 1 => _ch.SendCaixas, _ => _ch.SendLive };
        set
        {
            switch (_route)
            {
                case 0: _ch.SendFone = value; break;
                case 1: _ch.SendCaixas = value; break;
                default: _ch.SendLive = value; break;
            }
        }
    }

    public double PeakPercent => Math.Min(100.0, _ch.Peak * 100.0);

    public void Tick() => Notify(nameof(PeakPercent));

    private void Notify(string property) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}

/// <summary>Volume mestre de uma saída (Fone, Caixas ou Live).</summary>
public sealed class OutputRow : INotifyPropertyChanged
{
    private readonly Func<float> _get;
    private readonly Action<float> _set;

    public OutputRow(Func<float> get, Action<float> set)
    {
        _get = get;
        _set = set;
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public double Gain
    {
        get => _get() * 100.0;
        set
        {
            _set((float)(value / 100.0));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Gain)));
        }
    }
}

/// <summary>Um programa capturado: canal, estado e medidor.</summary>
public sealed class AppRow : INotifyPropertyChanged
{
    private AppChannel _app;
    private int _channelIndex;

    public AppRow(string name, int pid, string exePath = null)
    {
        Name = name;
        Pid = pid;
        ExePath = pid > 0 ? (ExePathOf(pid) ?? exePath) : exePath;
        Icon = LoadIcon(ExePath);
    }

    /// <summary>Caminho do executável (guardado para o ícone aparecer com o programa fechado).</summary>
    public string ExePath { get; }

    private static string ExePathOf(int pid)
    {
        try
        {
            return System.Diagnostics.Process.GetProcessById(pid).MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Ícone do executável do programa; null quando não dá para ler (aí aparece a inicial).</summary>
    public ImageSource Icon { get; }
    public string Initial => string.IsNullOrEmpty(Name) ? "?" : Name.Substring(0, 1).ToUpperInvariant();
    public Visibility InitialVisibility => Icon == null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Apps da Microsoft Store: o logo oficial fica no pacote (AppxManifest.xml), e não no .exe.
    /// </summary>
    private static ImageSource LoadPackageLogo(string exePath)
    {
        try
        {
            var dir = System.IO.Path.GetDirectoryName(exePath);
            var manifest = System.IO.Path.Combine(dir ?? "", "AppxManifest.xml");
            if (!System.IO.File.Exists(manifest)) return null;

            var logoRel = System.Xml.Linq.XDocument.Load(manifest).Descendants()
                .FirstOrDefault(e => e.Name.LocalName == "Logo")?.Value;
            if (string.IsNullOrWhiteSpace(logoRel)) return null;

            // O manifesto aponta para o arquivo base (ex.: Assets\StoreLogo.png); as escalas ficam como StoreLogo.scale-200.png.
            var basePath = System.IO.Path.Combine(dir, logoRel);
            var candidates = System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(basePath) ?? "",
                System.IO.Path.GetFileNameWithoutExtension(basePath) + "*.png");
            var file = candidates.FirstOrDefault(f => f.Contains("scale-200"))
                       ?? candidates.FirstOrDefault()
                       ?? (System.IO.File.Exists(basePath) ? basePath : null);
            if (file == null) return null;

            var bmp = new System.Windows.Media.Imaging.BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 64;
            bmp.UriSource = new Uri(file);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource LoadIcon(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (path.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase))
            {
                var logo = LoadPackageLogo(path);
                if (logo != null) return logo;
            }
            using var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
            if (icon == null) return null;
            var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        catch
        {
            return null;
        }
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public string Name { get; }
    public int Pid { get; }
    public string Error { get; private set; } = "";

    public string ToggleText => _app == null ? "Capturar" : "Parar";

    public int ChannelIndex
    {
        get => _channelIndex;
        set
        {
            _channelIndex = value;
            if (_app != null) _app.ChannelIndex = value;
            Notify(nameof(ChannelIndex));
        }
    }

    public double PeakPercent => Math.Min(100.0, (_app?.Peak ?? 0f) * 100.0);

    public string Status
    {
        get
        {
            if (!string.IsNullOrEmpty(Error)) return Error;
            if (_app == null) return Loc.T("status_waiting");
            if (!string.IsNullOrEmpty(_app.Capture.LastError)) return Loc.T("status_error", _app.Capture.LastError);
            return Loc.T("status_capturing", _app.Ring.Count * 1000 / (AudioEngine.Rate * 2), _app.Starved);
        }
    }

    public void Start(AudioEngine engine)
    {
        if (_app != null) return;
        try
        {
            _app = engine.AddApp(Pid, Name, _channelIndex);
            Error = "";
        }
        catch (Exception ex)
        {
            _app = null;
            Error = Loc.T("status_failed", ex.Message);
        }
        Notify(nameof(ToggleText));
    }

    public void Stop(AudioEngine engine)
    {
        if (_app == null) return;
        engine.RemoveApp(_app);
        _app = null;
        Notify(nameof(ToggleText));
    }

    public void Tick()
    {
        Notify(nameof(PeakPercent));
        Notify(nameof(ToggleText));
    }

    private void Notify(string property) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
