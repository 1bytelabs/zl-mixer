using System;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace ZLMixer.Native;

/// <summary>
/// Avisa quando o Windows muda o dispositivo padrão ou a lista de dispositivos de áudio.
/// Usa as notificações do próprio Windows: não há consulta periódica, então não gasta CPU nem
/// disputa com o serviço de áudio. Várias notificações seguidas viram um único aviso (debounce).
/// </summary>
public sealed class DefaultWatcher : IMMNotificationClient, IDisposable
{
    private const int DebounceMs = 600;

    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly Timer _debounce;

    /// <summary>Disparado numa thread do sistema; quem escuta deve levar o trabalho para a thread certa.</summary>
    public event Action Changed;

    public DefaultWatcher()
    {
        _debounce = new Timer(_ => Changed?.Invoke(), null, Timeout.Infinite, Timeout.Infinite);
        _enumerator.RegisterEndpointNotificationCallback(this);
    }

    private void Poke() => _debounce.Change(DebounceMs, Timeout.Infinite);

    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId) => Poke();
    public void OnDeviceAdded(string deviceId) => Poke();
    public void OnDeviceRemoved(string deviceId) => Poke();
    public void OnDeviceStateChanged(string deviceId, DeviceState newState) => Poke();
    public void OnPropertyValueChanged(string deviceId, PropertyKey key) { }

    public void Dispose()
    {
        try { _enumerator.UnregisterEndpointNotificationCallback(this); } catch { }
        _debounce.Dispose();
        _enumerator.Dispose();
    }
}
