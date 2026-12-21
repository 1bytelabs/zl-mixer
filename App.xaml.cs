using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace ZLMixer;

public partial class App : Application
{
    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint uPeriod);

    private const string InstanceName = "ZLMixer-SingleInstance";
    private const string ShowEventName = "ZLMixer-ShowWindow";
    private Mutex _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Resolução de 1 ms para o laço de mistura acompanhar o tempo real (padrão do Windows: ~15 ms).
        timeBeginPeriod(1);

        // Usado pelo desinstalador: devolve a saída de áudio padrão e sai, sem abrir a janela.
        if (e.Args.Contains("--restore-default"))
        {
            ZLMixer.Native.DefaultOutput.RecoverIfNeeded();
            Shutdown();
            return;
        }

        // Só uma instância do mixer por vez. Se já estiver aberto, a instância atual mostra a janela e esta sai.
        _instance = new Mutex(true, InstanceName, out bool first);
        if (!first)
        {
            try
            {
                using var show = EventWaitHandle.OpenExisting(ShowEventName);
                show.Set();
            }
            catch
            {
                // A instância aberta ainda não criou o evento: nada a fazer além de sair.
            }
            Shutdown();
            return;
        }

        StartShowListener();
        base.OnStartup(e);

        // A janela é criada aqui, e não por StartupUri: o WPF cria a janela do StartupUri MESMO depois de
        // Shutdown(). A segunda instância construiria a janela principal antes de sair, e o construtor devolve
        // a saída padrão do Windows para a placa de som por baixo do mixer que já está rodando (som dobrado).
        var main = new MainWindow();
        MainWindow = main;
        main.Show();
    }

    /// <summary>Escuta o pedido de outra instância e traz a janela principal para frente.</summary>
    private void StartShowListener()
    {
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var listener = new Thread(() =>
        {
            while (show.WaitOne())
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (MainWindow is MainWindow main) main.ShowFromTray();
                });
            }
        }) { IsBackground = true, Name = "ZLMixer show listener" };
        listener.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        timeEndPeriod(1);
        _instance?.ReleaseMutex();
        _instance?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Duplo clique em qualquer slider: volta ao valor padrão (100% nos faders, 0 nos ganhos do EQ).</summary>
    public void SliderReset_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not System.Windows.Controls.Slider slider) return;
        slider.Value = DefaultOf(slider);
        e.Handled = true;
    }

    private static double DefaultOf(System.Windows.Controls.Slider slider)
    {
        // Valor padrão explícito (Tag="1.1", por exemplo, no Q do EQ).
        if (slider.Tag is string tag &&
            double.TryParse(tag, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d))
            return d;
        if (slider.Minimum < 0) return 0;
        return slider.Maximum >= 200 ? 100 : slider.Minimum;
    }
}
