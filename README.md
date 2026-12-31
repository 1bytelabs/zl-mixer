<div align="center">

<picture><source media="(max-width: 600px)" srcset="assets/readme/banner-m.svg"><img src="assets/readme/banner.svg" width="100%" alt="ZL MIXER — 1Byte Labs" /></picture>

Mixer de áudio para Windows com canais por programa, no estilo dos mixers de streaming. Cada programa (jogo, chat, mídia, navegador, editor de vídeo etc.) vai para um canal, e cada canal tem volume, envio para as saídas, equalizador e predefinições próprias.

Gratuito e de código aberto, licença MIT.

<a href="https://github.com/1bytelabs/zl-mixer/releases/latest"><img src="assets/readme/baixar.svg" width="200" alt="Baixar o instalador" /></a>
<a href="https://livepix.gg/1bytelabs"><img src="assets/readme/apoiar.svg" width="200" alt="Apoiar o projeto" /></a>
<a href="https://www.youtube.com/@1bytelabs"><img src="assets/readme/youtube.svg" width="200" alt="YouTube da 1Byte Labs" /></a>

<picture><source media="(max-width: 600px)" srcset="assets/readme/t-recursos-m.svg"><img src="assets/readme/t-recursos.svg" width="100%" alt="Recursos" /></picture>

<p><img src="assets/readme/r1.svg" width="300" alt="Procurar atualização: pela aba Sobre, ou sozinho ao abrir o programa (dá para desligar). Só avisa; o botão Atualizar agora abre a página da última release." />
<img src="assets/readme/r2.svg" width="300" alt="Canais por programa: Jogo, Chat, Mídia, Auxiliar e Live, mais o Microfone." /></p>

<p><img src="assets/readme/r3.svg" width="300" alt="Programas detectados sozinhos: quando um programa começa a tocar som, ele entra automaticamente no canal Jogo, ou no canal que você já escolheu para ele." />
<img src="assets/readme/r4.svg" width="300" alt="Adicionar programas abertos: em cada canal, o botão + Adicionar lista os programas abertos, mesmo que estejam em silêncio. O programa escolhido fica vinculado a esse canal e volta a ele sempre que for aberto de novo, inclusive depois de reiniciar o computador." /></p>

<p><img src="assets/readme/r5.svg" width="300" alt="Remover do canal: o botão ✕ tira o programa do canal. Ele deixa de ser lembrado e, quando tocar som de novo, volta a ser detectado normalmente." />
<img src="assets/readme/r6.svg" width="300" alt="Arrastar entre canais: arraste o programa de um canal para outro, ou da janela Apps para um canal. O destino vira o canal dele." /></p>

<p><img src="assets/readme/r7.svg" width="300" alt="Saída escolhida no programa: se o programa tem a opção de dispositivo de saída, escolher &quot;ZL Mixer - Chat&quot;, &quot;ZL Mixer - Mídia&quot; ou &quot;ZL Mixer - Auxiliar&quot; nele coloca o programa no canal correspondente. Se você arrastar o programa para outro canal, a sua escolha vale enquanto ele continuar na mesma saída." />
<img src="assets/readme/r8.svg" width="300" alt="Apps que usam WebView2: programas feitos com WebView2 (como o ZL Cut) aparecem com o próprio nome e ícone, e não como msedgewebview2." /></p>

<p><img src="assets/readme/r9.svg" width="300" alt="Saídas: duas saídas físicas (Saída 1 e Saída 2), com troca de dispositivo sem reiniciar o mixer, e saída de Live para transmissão." />
<img src="assets/readme/r10.svg" width="300" alt="Equalizador de 5 bandas por canal, com predefinições salvas e predefinições de microfone prontas." /></p>

<p><img src="assets/readme/r11.svg" width="300" alt="Redução de ruído com IA (RNNoise) no microfone, com intensidade ajustável." />
<img src="assets/readme/r12.svg" width="300" alt="Reiniciar mixer: botão na janela principal que recria o motor de áudio sem fechar o programa." /></p>

<p><img src="assets/readme/r13.svg" width="300" alt="Inicialização com o Windows (opcional) e ícone na bandeja do sistema." />
<img src="assets/readme/r14.svg" width="300" alt="Idiomas: português, inglês e espanhol." /></p>

<picture><source media="(max-width: 600px)" srcset="assets/readme/t-telas-m.svg"><img src="assets/readme/t-telas.svg" width="100%" alt="Telas" /></picture>

<img src="assets/captura-mixer.png" width="100%" alt="Painel de canais: cada programa vai para um canal, com volume, envio e medidor para as saídas." />

<sub>Painel de canais: cada programa vai para um canal, com volume, envio e medidor para as saídas.</sub>

<picture><source media="(max-width: 600px)" srcset="assets/readme/t-mais-m.svg"><img src="assets/readme/t-mais.svg" width="100%" alt="Mais informações" /></picture>

</div>

## Requisitos

- Windows 10 versão 2004 (build 19041) ou mais recente, 64 bits.
- Permissão para instalar o driver USB/IP (usbip-win2), usado para os canais virtuais aparecerem no Windows.

## Instalação

1. Baixe o `ZLMixer-Setup-0.1.13.exe` na página de [Releases](https://github.com/1bytelabs/zl-mixer/releases/latest).
2. Execute o instalador e siga as telas. Ele instala o programa e o driver usbip-win2.
3. Abra o ZL Mixer pelo atalho ou pelo menu Iniciar.

Para atualizar, execute o instalador da versão nova por cima da anterior. Suas configurações e vínculos são mantidos.

O Windows pode mostrar um aviso de editor desconhecido, porque o instalador não tem assinatura digital. Confira a origem do arquivo antes de executar.

## Como usar

1. Abra o programa que vai tocar som (um jogo, navegador, editor de vídeo etc.). Quando ele tocar, aparece no canal Jogo.
2. Para mudar o canal, arraste o programa para outro canal, ou clique no canal e use **+ Adicionar**.
3. Para tirar um programa do canal, clique no ✕ dele na janela do canal.
4. Se o som parar de sair por algum motivo, use o botão **Reiniciar mixer** na janela principal.

## Problemas conhecidos

- **Programas da Microsoft Store (apps PWA):** um app instalado como PWA roda dentro do navegador, então o mixer pode mostrar o navegador em vez do app.
- **Programas com janela em outro processo:** alguns programas podem não aparecer em **+ Adicionar** se a janela pertence a outro processo.
- **Atraso no primeiro som:** em alguns casos, o primeiro som depois de um programa começar a tocar pode demorar alguns segundos para sair pelo mixer, enquanto o mixer identifica a fonte.

Se você encontrar outro problema, abra uma [issue](https://github.com/1bytelabs/zl-mixer/issues) descrevendo o programa e o que aconteceu.

## Portas usadas

Apenas no próprio computador (loopback), sem exposição à rede:

- `127.0.0.1:3240`: servidor de canais USB/IP.
- `127.0.0.1:3241`: feed local de áudio do microfone e do Live.

## Dados salvos

Tudo fica em `%LOCALAPPDATA%\ZLMixer`:

- `state.json`: canais, ganhos, envios, equalizador, saídas, microfone e vínculos dos programas.
- `eq-presets.json`: predefinições de equalizador.

Para restaurar as configurações de fábrica, feche o programa e abra com o argumento `--restore-default`.

## Desinstalar

Use **Configurações > Aplicativos** do Windows, ou o atalho de desinstalação no menu Iniciar. A desinstalação remove o programa e o driver usbip-win2 instalado por ele.

## Compilar a partir do código

Você precisa do [.NET 8 SDK](https://dotnet.microsoft.com/download) e, para gerar o instalador, do [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
dotnet publish src\ZLMixer.csproj -c Release -r win-x64 --self-contained true -o "src\publish\ZLMixer"
```

Depois, compile o instalador:

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" "src\installer\ZLMixer.iss"
```

O instalador é gerado em `dist\`.

## Dependências e licenças

- [NAudio](https://github.com/naudio/NAudio) (NAudio.Wasapi 2.2.1): licença MIT.
- [RNNoise](https://gitlab.xiph.org/xiph/rnnoise) (`src\Resources\rnnoise.dll`): licença BSD de 3 cláusulas.
- [usbip-win2](https://github.com/vadimgrn/usbip-win2) (driver instalado pelo instalador): conforme o projeto original.
- [Inno Setup](https://jrsoftware.org/isinfo.php) (usado para gerar o instalador): licença própria do projeto.

## Licença

Distribuído sob a [licença MIT](LICENSE).

## Nome e logo

O nome "ZL Mixer", a logo ZM e a marca 1Byte Labs pertencem à 1Byte Labs e **não fazem parte da licença MIT**. O código pode ser usado, modificado e distribuído conforme a licença, mas uma versão modificada precisa usar outro nome e outra logo, sem dar a entender que é oficial. Compartilhar o instalador oficial, sem alterações, é permitido.
