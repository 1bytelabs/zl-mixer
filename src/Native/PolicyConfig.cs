using System.Runtime.InteropServices;

namespace ZLMixer.Native;

// Interface interna do Windows (usada pelas configurações de som) para definir o dispositivo padrão.
// A ordem da vtable é fixa; SetDefaultEndpoint é o método de índice 13. Validada em padrao-teste.
[ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
internal class PolicyConfigClient { }

[ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPolicyConfig
{
    int GetMixFormat(IntPtr deviceName, IntPtr format);
    int GetDeviceFormat(IntPtr deviceName, bool isDefault, IntPtr format);
    int ResetDeviceFormat(IntPtr deviceName);
    int SetDeviceFormat(IntPtr deviceName, IntPtr endpointFormat, IntPtr mixFormat);
    int GetProcessingPeriod(IntPtr deviceName, bool isDefault, IntPtr def, IntPtr min);
    int SetProcessingPeriod(IntPtr deviceName, IntPtr period);
    int GetShareMode(IntPtr deviceName, IntPtr mode);
    int SetShareMode(IntPtr deviceName, IntPtr mode);
    int GetPropertyValue(IntPtr deviceName, bool fx, IntPtr key, IntPtr value);
    int SetPropertyValue(IntPtr deviceName, bool fx, IntPtr key, IntPtr value);
    int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
    int SetEndpointVisibility(IntPtr deviceName, bool visible);
}

internal static class PolicyConfig
{
    /// <summary>Define o dispositivo como padrão para console, multimídia e comunicação.</summary>
    public static void SetDefault(string deviceId)
    {
        var policy = (IPolicyConfig)new PolicyConfigClient();
        foreach (int role in new[] { 0, 1, 2 })
            Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(deviceId, role));
    }
}
