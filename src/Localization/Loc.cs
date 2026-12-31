using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Markup;

namespace ZLMixer.Localization;

/// <summary>
/// Textos da interface em Português (pt), Inglês (en) e Espanhol (es).
/// No XAML: {loc:T chave}. No código: Loc.T("chave", args...).
/// A escolha fica salva em %LOCALAPPDATA%\ZLMixer\lang.txt; na primeira vez usa o idioma do Windows.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    private static readonly string[] Codes = { "pt", "en", "es" };
    public static readonly string[] LanguageNames = { "Português", "English", "Español" };

    private static readonly Dictionary<string, string[]> Dict = new()
    {
        // Cabeçalho e rodapé
        ["server_info"] = new[] { "Servidor de canais: 127.0.0.1:3240 · feed local: 127.0.0.1:3241 (só este computador)", "Channel server: 127.0.0.1:3240 · local feed: 127.0.0.1:3241 (this computer only)", "Servidor de canales: 127.0.0.1:3240 · feed local: 127.0.0.1:3241 (solo este equipo)" },
        ["btn_windows_mixer"] = new[] { "Mixer do Windows", "Windows Mixer", "Mezclador de Windows" },
        ["btn_refresh_apps"] = new[] { "Atualizar apps", "Refresh apps", "Actualizar apps" },
        ["apps_hint"] = new[] { "Os programas deste canal aparecem aqui. Clique num para devolvê-lo ao Jogo.", "Programs in this channel show up here. Click one to send it back to Game.", "Los programas de este canal aparecen aquí. Haz clic en uno para devolverlo a Juego." },
        ["apps_add"] = new[] { "+ Adicionar", "+ Add", "+ Agregar" },
        ["apps_pick_title"] = new[] { "Programas abertos", "Open programs", "Programas abiertos" },
        ["apps_open_none"] = new[] { "Nenhum programa aberto com janela.", "No open program with a window.", "Ningún programa abierto con ventana." },
        ["apps_none"] = new[] { "Nenhum programa tocando som agora.", "No program is playing sound right now.", "Ningún programa está reproduciendo sonido ahora." },
        ["apps_none_here"] = new[] { "Nenhum programa neste canal ainda. Clique em Adicionar e escolha um programa aberto.", "No program in this channel yet. Click Add and pick an open program.", "Ningún programa en este canal todavía. Haz clic en Agregar y elige un programa abierto." },
        ["apps_here_label"] = new[] { "Neste canal", "In this channel", "En este canal" },
        ["apps_in_other"] = new[] { "Em {0}", "In {0}", "En {0}" },
        ["btn_start_mixer"] = new[] { "Iniciar mixer", "Start mixer", "Iniciar mezclador" },
        ["btn_stop_mixer"] = new[] { "Parar mixer", "Stop mixer", "Detener mezclador" },
        ["status_ready"] = new[] { "Pronto.", "Ready.", "Listo." },
        ["lang_label"] = new[] { "Idioma", "Language", "Idioma" },
        ["autostart"] = new[] { "Iniciar com o Windows", "Start with Windows", "Iniciar con Windows" },

        // Tabela de canais
        ["channels_header"] = new[] { "Canais", "Channels", "Canales" },
        ["out_fone"] = new[] { "Saída 1", "Output 1", "Salida 1" },
        ["out_caixas"] = new[] { "Saída 2", "Output 2", "Salida 2" },
        ["out_live"] = new[] { "Live", "Live", "Live" },
        ["virtual_live"] = new[] { "Virtual · ZL Mixer - Live", "Virtual · ZL Mixer - Live", "Virtual · ZL Mixer - Live" },
        ["mic_label"] = new[] { "Microfone", "Microphone", "Micrófono" },
        ["btn_eq"] = new[] { "EQ", "EQ", "EQ" },
        ["btn_apps"] = new[] { "Apps", "Apps", "Apps" },
        ["ch_jogo"] = new[] { "Jogo", "Game", "Juego" },
        ["ch_chat"] = new[] { "Chat", "Chat", "Chat" },
        ["ch_midia"] = new[] { "Mídia", "Media", "Medios" },
        ["ch_aux"] = new[] { "Auxiliar", "Auxiliary", "Auxiliar" },
        ["no_apps"] = new[] { "Sem aplicativos", "No apps", "Sin aplicaciones" },
        ["one_app"] = new[] { "1 aplicativo", "1 app", "1 aplicación" },
        ["n_apps"] = new[] { "{0} aplicativos", "{0} apps", "{0} aplicaciones" },
        ["no_mic"] = new[] { "Desativado", "Off", "Desactivado" },

        // Mensagens de estado
        ["mic_error"] = new[] { "Microfone: {0}", "Microphone: {0}", "Micrófono: {0}" },
        ["mixer_on"] = new[] { "Mixer ligado · fone: {0:F0} ms no buffer, faltas {1}", "Mixer on · headphones: {0:F0} ms buffered, underruns {1}", "Mezclador encendido · auriculares: {0:F0} ms en búfer, faltas {1}" },
        ["mixer_on_speakers"] = new[] { " · caixas: {0:F0} ms, faltas {1}", " · speakers: {0:F0} ms, underruns {1}", " · altavoces: {0:F0} ms, faltas {1}" },
        ["mixer_off"] = new[] { "Mixer desligado. Padrão restaurado.", "Mixer off. Default output restored.", "Mezclador apagado. Salida predeterminada restaurada." },
        ["pick_fone"] = new[] { "Escolha a saída do fone.", "Choose the headphone output.", "Elige la salida de los auriculares." },
        ["error_generic"] = new[] { "Erro: {0}", "Error: {0}", "Error: {0}" },
        ["no_new_apps"] = new[] { "Nenhum programa novo.", "No new programs.", "No hay programas nuevos." },
        ["apps_added"] = new[] { "{0} programa(s) em {1}.", "{0} program(s) in {1}.", "{0} programa(s) en {1}." },
        ["apps_forget"] = new[] { "Remover do canal", "Remove from channel", "Quitar del canal" },
        ["apps_forgotten"] = new[] { "{0} removido do canal. Ele volta ao Jogo quando tocar som.", "{0} removed from the channel. It goes back to Game when it plays sound.", "{0} quitado del canal. Vuelve a Juego cuando suene." },
        ["apps_moved"] = new[] { "Programas movidos para {0}.", "Programs moved to {0}.", "Programas movidos a {0}." },
        ["mixer_win_error"] = new[] { "Não foi possível abrir o Mixer do Windows: {0}", "Could not open Windows Mixer: {0}", "No se pudo abrir el Mezclador de Windows: {0}" },
        ["msg_jogo_off"] = new[] { "ZL Mixer - Jogo não está disponível: o servidor USB/IP está rodando?", "ZL Mixer - Game is not available: is the USB/IP server running?", "ZL Mixer - Juego no está disponible: ¿está en ejecución el servidor USB/IP?" },
        ["msg_default"] = new[] { "Padrão: ZL Mixer - Jogo", "Default: ZL Mixer - Game", "Predeterminado: ZL Mixer - Juego" },

        // Estado de um programa
        ["status_waiting"] = new[] { "Aguardando o mixer", "Waiting for the mixer", "Esperando al mezclador" },
        ["status_capturing"] = new[] { "Capturando · {0} ms · faltas {1}", "Capturing · {0} ms · underruns {1}", "Capturando · {0} ms · faltas {1}" },
        ["status_failed"] = new[] { "Falhou: {0}", "Failed: {0}", "Falló: {0}" },
        ["status_error"] = new[] { "Erro: {0}", "Error: {0}", "Error: {0}" },

        // Tray
        ["tray_open"] = new[] { "Abrir ZL Mixer", "Open ZL Mixer", "Abrir ZL Mixer" },
        ["tray_exit"] = new[] { "Sair", "Exit", "Salir" },

        // Janela de apps
        ["apps_title"] = new[] { "Apps · {0}", "Apps · {0}", "Apps · {0}" },
        ["apps_heading"] = new[] { "Aplicativos em {0}", "Apps in {0}", "Aplicaciones en {0}" },
        ["btn_add"] = new[] { "Adicionar", "Add", "Añadir" },
        ["btn_move"] = new[] { "Mover para...", "Move to...", "Mover a..." },
        ["btn_back_game"] = new[] { "Voltar para Jogo", "Back to Game", "Volver a Juego" },

        // Escolha de apps
        ["pick_title"] = new[] { "Adicionar apps", "Add apps", "Añadir apps" },
        ["pick_head"] = new[] { "Programas com áudio abertos", "Open apps with audio", "Apps abiertas con audio" },
        ["pick_hint"] = new[] { "Selecione um ou mais e clique em Adicionar. Eles começam a ser capturados sozinhos.", "Select one or more and click Add. They start being captured automatically.", "Selecciona una o más y haz clic en Añadir. Se capturan solas." },
        ["pick_empty"] = new[] { "Nenhum programa novo com áudio aberto agora.", "No new apps with open audio right now.", "No hay apps nuevas con audio abierto ahora." },
        ["btn_cancel"] = new[] { "Cancelar", "Cancel", "Cancelar" },

        // Equalizador
        ["eq_title"] = new[] { "ZL Mixer · EQ de {0}", "ZL Mixer · EQ for {0}", "ZL Mixer · EQ de {0}" },
        ["eq_heading"] = new[] { "{0} · Ganho e EQ", "{0} · Gain and EQ", "{0} · Ganancia y EQ" },
        ["btn_switch_eq"] = new[] { "Ativar EQ", "Enable EQ", "Activar EQ" },
        ["presets_label"] = new[] { "Presets", "Presets", "Presets" },
        ["preset_name_tip"] = new[] { "Nome do preset", "Preset name", "Nombre del preset" },
        ["preset_new"] = new[] { "+ Novo preset", "+ New preset", "+ Nuevo preset" },
        ["btn_about"] = new[] { "Sobre", "About", "Acerca de" },
        ["btn_restart"] = new[] { "Reiniciar mixer", "Restart mixer", "Reiniciar mezclador" },
        ["btn_default_fix"] = new[] { "Voltar ao padrão ZL", "Back to ZL default", "Volver al predeterminado ZL" },
        ["default_notice"] = new[] { "O Windows trocou o padrão. Saída: {0} · Entrada: {1}", "Windows changed the default. Output: {0} · Input: {1}", "Windows cambió el predeterminado. Salida: {0} · Entrada: {1}" },
        ["mixer_running"] = new[] { "● Mixer ligado", "● Mixer on", "● Mezclador encendido" },
        ["noise_label"] = new[] { "Ruído IA", "AI noise", "Ruido IA" },
        ["about_title"] = new[] { "Sobre o ZL Mixer", "About ZL Mixer", "Acerca de ZL Mixer" },
        ["about_version"] = new[] { "Versão {0}", "Version {0}", "Versión {0}" },
        ["about_by"] = new[] { "Desenvolvido por", "Developed by", "Desarrollado por" },
        ["btn_site"] = new[] { "Visitar site", "Visit website", "Visitar sitio" },
        ["btn_support"] = new[] { "Apoiar projeto", "Support project", "Apoyar proyecto" },
        ["about_tagline"] = new[] { "Mixer de áudio leve, um volume por programa.", "Lightweight audio mixer, one volume per program.", "Mezclador de audio ligero, un volumen por programa." },
        ["upd_title"] = new[] { "Atualizações", "Updates", "Actualizaciones" },
        ["upd_using"] = new[] { "Você está usando a versão {0}.", "You are using version {0}.", "Estás usando la versión {0}." },
        ["upd_btn"] = new[] { "Procurar atualização", "Check for updates", "Buscar actualización" },
        ["upd_checking"] = new[] { "Procurando…", "Checking…", "Buscando…" },
        ["upd_new"] = new[] { "Versão nova disponível: {0}", "New version available: {0}", "Nueva versión disponible: {0}" },
        ["upd_download"] = new[] { "Atualizar agora", "Update now", "Actualizar ahora" },
        ["upd_latest"] = new[] { "Você está na versão mais recente", "You are on the latest version", "Estás en la versión más reciente" },
        ["upd_fail"] = new[] { "Não foi possível procurar agora", "Could not check right now", "No se pudo buscar ahora" },
        ["upd_fail_sub"] = new[] { "Verifique a internet e tente de novo.", "Check your internet and try again.", "Revisa tu internet e inténtalo de nuevo." },
        ["upd_auto"] = new[] { "Procurar ao abrir o programa", "Check when the program starts", "Buscar al abrir el programa" },
        ["upd_auto_sub"] = new[] { "Só avisa; nada é instalado sem você mandar.", "It only notifies; nothing is installed unless you say so.", "Solo avisa; no se instala nada sin que lo pidas." },
        ["tile_site"] = new[] { "Site", "Website", "Sitio" },
        ["tile_support"] = new[] { "Apoiar o projeto", "Support the project", "Apoyar el proyecto" },
        ["tile_support_sub"] = new[] { "Contribua pelo LivePix", "Contribute via LivePix", "Contribuye por LivePix" },
        ["tile_lic"] = new[] { "Licenças", "Licenses", "Licencias" },
        ["tile_lic_sub"] = new[] { "Componentes usados", "Components used", "Componentes usados" },
        ["about_footer"] = new[] { "Um produto 1Byte Labs", "A 1Byte Labs product", "Un producto de 1Byte Labs" },
        ["about_deps"] = new[] { "Dependências e licenças", "Dependencies and licenses", "Dependencias y licencias" },
        ["preset_flat"] = new[] { "Padrão (flat)", "Default (flat)", "Predeterminado (plano)" },
        ["preset_name_title"] = new[] { "Novo preset", "New preset", "Nuevo preset" },
        ["preset_name_prompt"] = new[] { "Nome do preset:", "Preset name:", "Nombre del preset:" },
        ["preset_ok"] = new[] { "OK", "OK", "OK" },
        ["eq_name_ready"] = new[] { "Preset \"{0}\" pronto. Clique em Salvar preset.", "Preset \"{0}\" ready. Click Save preset.", "Preset \"{0}\" listo. Haz clic en Guardar preset." },
        ["btn_save_preset"] = new[] { "Salvar preset", "Save preset", "Guardar preset" },
        ["btn_rename"] = new[] { "Renomear", "Rename", "Renombrar" },
        ["btn_duplicate"] = new[] { "Duplicar", "Duplicate", "Duplicar" },
        ["btn_delete"] = new[] { "Excluir", "Delete", "Eliminar" },
        ["eq_hint"] = new[] { "Arraste o ponto: ganho e frequência · Roda do mouse no gráfico: afina ou alarga a banda mais próxima", "Drag the point: gain and frequency · Mouse wheel on the graph: adjusts or widens the nearest band", "Arrastra el punto: ganancia y frecuencia · Rueda del ratón en la gráfica: ajusta o ensancha la banda más cercana" },
        ["pregain"] = new[] { "Ganho antes do fader", "Gain before fader", "Ganancia antes del fader" },
        ["btn_zero"] = new[] { "Zerar ajustes", "Reset settings", "Restablecer ajustes" },
        ["btn_close"] = new[] { "Fechar", "Close", "Cerrar" },
        ["band1"] = new[] { "Banda 1", "Band 1", "Banda 1" },
        ["band2"] = new[] { "Banda 2", "Band 2", "Banda 2" },
        ["band3"] = new[] { "Banda 3", "Band 3", "Banda 3" },
        ["band4"] = new[] { "Banda 4", "Band 4", "Banda 4" },
        ["band5"] = new[] { "Banda 5", "Band 5", "Banda 5" },
        ["eq_need_name"] = new[] { "Digite um nome na caixa ao lado.", "Type a name in the box next to it.", "Escribe un nombre en la casilla de al lado." },
        ["eq_saved"] = new[] { "Preset \"{0}\" salvo.", "Preset \"{0}\" saved.", "Preset \"{0}\" guardado." },
        ["eq_pick_rename"] = new[] { "Escolha um preset na lista para renomear.", "Choose a preset in the list to rename.", "Elige un preset de la lista para renombrar." },
        ["eq_new_name"] = new[] { "Digite o novo nome na caixa ao lado.", "Type the new name in the box next to it.", "Escribe el nuevo nombre en la casilla de al lado." },
        ["eq_renamed"] = new[] { "Preset renomeado para \"{0}\".", "Preset renamed to \"{0}\".", "Preset renombrado a \"{0}\"." },
        ["eq_pick_duplicate"] = new[] { "Escolha um preset na lista para duplicar.", "Choose a preset in the list to duplicate.", "Elige un preset de la lista para duplicar." },
        ["copy_suffix"] = new[] { " (cópia)", " (copy)", " (copia)" },
        ["copy_suffix_n"] = new[] { " (cópia {0})", " (copy {0})", " (copia {0})" },
        ["eq_copy_created"] = new[] { "Cópia criada: \"{0}\".", "Copy created: \"{0}\".", "Copia creada: \"{0}\"." },
        ["eq_pick_delete"] = new[] { "Escolha um preset na lista para excluir.", "Choose a preset in the list to delete.", "Elige un preset de la lista para eliminar." },
        ["eq_deleted"] = new[] { "Preset \"{0}\" excluído.", "Preset \"{0}\" deleted.", "Preset \"{0}\" eliminado." },
    };

    public static readonly Loc Instance = new();

    private int _lang;

    private Loc()
    {
        _lang = Read();
    }

    public event PropertyChangedEventHandler PropertyChanged;

    /// <summary>Disparado quando o idioma muda (para quem precisa recalcular textos no código).</summary>
    public static event Action Changed;

    public int Index => _lang;

    /// <summary>Índice do idioma: 0 = pt, 1 = en, 2 = es.</summary>
    public string this[string key] => T(key);

    public static string T(string key, params object[] args)
    {
        if (!Dict.TryGetValue(key, out var v)) return key;
        string s = v[Instance._lang];
        return args.Length == 0 ? s : string.Format(CultureInfo.InvariantCulture, s, args);
    }

    public static string ChannelName(int index) => index switch
    {
        0 => T("ch_jogo"),
        1 => T("ch_chat"),
        2 => T("ch_midia"),
        3 => T("ch_aux"),
        _ => T("mic_label"),
    };

    public static void Set(int index)
    {
        if (index < 0 || index >= Codes.Length || index == Instance._lang) return;
        Instance._lang = index;
        try
        {
            string dir = Path.GetDirectoryName(StatePath);
            Directory.CreateDirectory(dir);
            File.WriteAllText(StatePath, Codes[index]);
        }
        catch (IOException) { }
        Instance.PropertyChanged?.Invoke(Instance, new PropertyChangedEventArgs(string.Empty));
        Changed?.Invoke();
    }

    private static string StatePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZLMixer", "lang.txt");

    private static int Read()
    {
        try
        {
            if (File.Exists(StatePath))
            {
                int i = Array.IndexOf(Codes, File.ReadAllText(StatePath).Trim());
                if (i >= 0) return i;
            }
        }
        catch (IOException) { }
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
        {
            "pt" => 0,
            "es" => 2,
            _ => 1,
        };
    }
}

/// <summary>Uso no XAML: Text="{loc:T btn_add}".</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }

    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
