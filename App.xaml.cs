using System.Runtime.InteropServices;
using System.Windows;

namespace ZLMixer;

public partial class App : Application
{
    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint uPeriod);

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
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        timeEndPeriod(1);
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
