using System;
using System.Windows;
using System.Windows.Input;

namespace ZLMixer;

/// <summary>
/// Arrastar um programa de um canal para outro. Quem recebe o programa vira o canal dele (vínculo salvo).
/// A origem começa o arrasto com o botão esquerdo; o destino aceita o nome do programa.
/// </summary>
public static class AppDrag
{
    private const string Format = "ZLMixer.AppName";
    private const double Threshold = 6;
    private static Point _start;
    private static bool _armed;

    /// <summary>Guarda onde o mouse foi pressionado (chamar no botão para baixo).</summary>
    public static void Down(FrameworkElement source, MouseButtonEventArgs e)
    {
        if (source == null) return;
        _start = e.GetPosition(source);
        _armed = true;
    }

    /// <summary>Inicia o arrasto quando o mouse anda o suficiente com o botão esquerdo apertado.</summary>
    public static void Move(FrameworkElement source, MouseEventArgs e, string name)
    {
        if (!_armed || source == null || string.IsNullOrEmpty(name) || e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition(source);
        if (Math.Abs(p.X - _start.X) < Threshold && Math.Abs(p.Y - _start.Y) < Threshold) return;
        _armed = false;
        var data = new DataObject(Format, name);
        DragDrop.DoDragDrop(source, data, DragDropEffects.Move);
    }

    /// <summary>Nome do programa arrastado, ou null se o arrasto não for de um programa.</summary>
    public static string NameOf(IDataObject data) =>
        data != null && data.GetDataPresent(Format) ? data.GetData(Format) as string : null;
}
