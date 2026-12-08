# ZL Mixer

Mixer de áudio para Windows com canais por programa, no estilo dos mixers de streaming. Cada programa (jogo, chat, mídia, navegador etc.) vai para um canal, e cada canal tem volume, envio para as saídas, equalizador e predefinições próprias.

Gratuito e de código aberto, licença MIT.

## Recursos

- **Canais por programa:** Jogo, Chat, Mídia, Auxiliar e Live, mais o Microfone.
- **Apps detectados sozinhos:** um programa que começa a tocar som entra automaticamente no canal Jogo, ou no canal que você escolheu para ele antes.
- **Adicionar programas abertos:** pela janela **Apps** de cada canal, você escolhe programas já abertos, mesmo que estejam em silêncio. Eles voltam ao canal escolhido sempre que forem abertos de novo.
- **Arrastar entre canais:** arraste um programa para outro canal, e o destino vira o canal dele.
- **Saídas:** duas saídas físicas (Saída 1 e Saída 2), com troca de dispositivo sem reiniciar o mixer.
- **Equalizador de 5 bandas** por canal, com predefinições salvas e predefinições de microfone prontas.
- **Redução de ruído com IA (RNNoise)** no microfone, com intensidade ajustável.
- **Inicialização com o Windows** (opcional) e ícone na bandeja do sistema.
- **Idiomas:** português, inglês e espanhol.

## Requisitos

- Windows 10 versão 2004 (build 19041) ou mais recente, 64 bits.
- Permissão para instalar o driver USB/IP (usbip-win2), usado para os canais virtuais aparecerem no Windows.

## Instalação

1. Baixe o `ZLMixer-Setup-1.0.0.exe` na página de [Releases](https://github.com/1bytelabs/zl-mixer/releases/latest).
2. Execute o instalador e siga as telas. Ele instala o programa e o driver usbip-win2.
3. Abra o ZL Mixer pelo atalho ou pelo menu Iniciar.

O Windows pode mostrar um aviso de editor desconhecido, porque o instalador não tem assinatura digital. Confira a origem do arquivo antes de executar.

## Portas usadas

Apenas no próprio computador (loopback), sem exposição à rede:

- `127.0.0.1:3240`: servidor de canais USB/IP.
- `127.0.0.1:3241`: feed local de áudio do microfone e do Live.

## Compilar a partir do código

Você precisa do [.NET 8 SDK](https://dotnet.microsoft.com/download) e, para gerar o instalador, do [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
dotnet publish ZLMixer.csproj -c Release -r win-x64 --self-contained true -o "publish\ZLMixer"
```

Depois, compile o instalador:

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" "installer\ZLMixer.iss"
```

O instalador é gerado em `dist\`.

## Dependências e licenças

- [NAudio](https://github.com/naudio/NAudio) (NAudio.Wasapi 2.2.1): licença MIT.
- [RNNoise](https://gitlab.xiph.org/xiph/rnnoise) (`Resources\rnnoise.dll`): licença BSD de 3 cláusulas.
- [usbip-win2](https://github.com/vadimgrn/usbip-win2) (driver instalado pelo instalador): conforme o projeto original.
- [Inno Setup](https://jrsoftware.org/isinfo.php) (usado para gerar o instalador): licença própria do projeto.

## Licença

Distribuído sob a [licença MIT](LICENSE).
