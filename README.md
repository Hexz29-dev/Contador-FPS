# Contador de FPS

Um contador de FPS para Windows que aparece por cima do jogo. Mostra FPS, tempo de quadro (ms), o "1% low" e um mini gráfico. Fica no canto da tela que você escolher e não atrapalha o mouse (os cliques passam direto pelo contador).

## Como funciona (e por que é seguro com anti-cheat)

O programa **não injeta nada no jogo**. Ele só escuta os eventos de apresentação de quadros que o próprio Windows já publica (ETW: DXGI, D3D9 e DxgKrnl). Como não mexe na memória nem em DLLs do jogo, ele não deve ser tratado como cheat pelos anti-cheats. Mesmo assim, nenhum programa pode garantir isso por conta de cada anti-cheat: use por sua conta e risco.

**APIs gráficas testadas:** DirectX 9, 10, 11 e 12 e OpenGL. Vulkan deve funcionar pelo evento de apresentação do kernel (DxgKrnl), mas ainda não foi testado.

## Instalação

A forma mais fácil: use o instalador. Ele já traz o .NET embutido, então **não precisa instalar mais nada** (Windows 10 ou 11, 64 bits).

1. Baixe o arquivo `Setup-ContadorFPS-1.0.0.exe` e dê dois cliques nele.
2. Se o Windows mostrar a tela azul do **SmartScreen** dizendo "editor desconhecido" (o instalador ainda não tem assinatura digital), clique em **Mais informações** e depois em **Executar assim mesmo**.
3. Aceite o pedido de administrador (UAC) e siga o assistente: Boas-vindas, pasta, componentes e instalação. A pasta padrão é `C:\Program Files\Contador de FPS`.
4. Em **Componentes** você escolhe:
   - **Atalho na Área de Trabalho** (marcado por padrão);
   - **Iniciar com o Windows** (marcado por padrão): o contador abre sozinho cerca de 10 segundos depois que você entra no Windows, já como administrador e **sem pedir o UAC** a cada login. Se não quiser isso, desmarque a caixa.
5. Na última tela, deixe marcado **Abrir o Contador de FPS agora** para já começar a usar.

Se o Windows pedir a senha de outra conta de administrador, o "Abrir agora" e a pergunta sobre remover as configurações (ao desinstalar) valem para a conta que autorizou a instalação. A inicialização com o Windows vale para a conta que está usando o Windows, e só é oferecida quando o programa fica em Arquivos de Programas.

Para atualizar, é só rodar um Setup mais novo por cima: o instalador fecha o programa, troca os arquivos e mantém suas configurações.

**Como desinstalar:** abra **Configurações > Aplicativos** (ou "Adicionar ou remover programas"), escolha **Contador de FPS** e clique em **Desinstalar**. O desinstalador fecha o programa, remove os arquivos, os atalhos e a inicialização com o Windows, e pergunta se você também quer apagar as configurações salvas (o padrão é **Não**).

## Como abrir sem instalar

Se preferir não instalar, use o `FpsCounter.exe` solto (gerado por `publish.ps1`):

1. Instale o **.NET 11 Desktop Runtime** (x64), se ainda não tiver: https://dotnet.microsoft.com/download/dotnet/11.0 (o `FpsCounter.exe` não traz o runtime junto).
2. Dê dois cliques em `FpsCounter.exe`. Ele pode ser copiado para qualquer pasta.
3. O Windows vai pedir **permissão de administrador** (UAC). Aceite. Isso é necessário porque a captura dos eventos de quadros (sessão ETW em tempo real) só funciona com privilégios elevados.
4. Um ícone aparece na bandeja do sistema (perto do relógio). No Windows 10 ele pode ficar escondido na setinha **"^"** ao lado do relógio: arraste-o de lá para a barra de tarefas para deixá-lo sempre visível.
5. Só uma cópia do programa roda por vez. Abrir o `FpsCounter.exe` de novo com ele já aberto traz o ícone de volta à bandeja e abre as configurações.

## Como usar

- **Ícone da bandeja**: clique com o botão direito para abrir o menu:
  - *Mostrar/ocultar contador*
  - *Configurações…*
  - *Sair*

  Clique duplo no ícone abre as configurações.
- **Atalho**: `Ctrl+Shift+F` mostra/oculta o contador (dá para mudar nas configurações). Atenção: enquanto o contador está aberto, ele fica com essa combinação, que no VS Code, no Visual Studio e nas IDEs da JetBrains é o "Localizar nos arquivos". Se você usa esses programas, troque o atalho em **Configurações**.
- **Configurações**: janela escura com pré-visualização ao vivo. Você escolhe o canto da tela, o que mostrar e o atalho. As opções ficam salvas em `%AppData%\FpsCounter\settings.json`.
- O contador aparece no monitor onde o jogo está rodando.

## Dica importante: use "janela sem bordas"

O contador só aparece por cima de jogos em **modo janela** ou **janela sem bordas** (também chamado de "tela cheia em janela" / "borderless"). Em **tela cheia exclusiva** o Windows não deixa outras janelas aparecerem por cima. Se o contador sumir no jogo, troque o modo de vídeo nas opções do jogo.

Navegadores e apps Electron são medidos pelo processo de GPU deles.

## Problemas comuns

- **Mostra "—" ou "aguardando jogo"**: nenhum jogo foi detectado ainda. Abra o jogo e deixe alguns segundos. Confirme que o programa está rodando como administrador.
- **Mostra "sem quadros"**: o programa achou o processo, mas não chegam eventos de quadros. Costuma ser tela cheia exclusiva (veja acima) ou um jogo que usa uma API gráfica não suportada.
- **Mostra "captura parada"** (e a dica do ícone da bandeja diz "Contador de FPS — captura parada"): a captura dos eventos de quadros parou (por exemplo, outro programa encerrou a sessão ETW). O contador tenta reiniciar sozinho (depois de 1 s, 2 s, 5 s, 10 s e então a cada 30 s) e avisa "Captura retomada." quando volta. Para tentar na hora, use **Reiniciar captura** no menu do ícone da bandeja.
- **O ícone da bandeja sumiu**: abra o `FpsCounter.exe` de novo; o ícone volta e as configurações abrem.
- **O atalho não funciona / "atalho em uso"**: outro programa já usa essa combinação. Escolha outra nas configurações.
- **Modo diagnóstico**: rode `FpsCounter.exe --probe` (pode ser com o contador aberto). Durante 10 segundos ele conta os eventos recebidos, grava o resultado em `%AppData%\FpsCounter\probe.txt` e avisa quando termina. Esse arquivo ajuda a descobrir por que um jogo não é detectado.

## Como compilar

Requisitos: **.NET SDK 11** e Windows.

```powershell
dotnet test          # roda os testes
.\publish.ps1        # gera dist\FpsCounter.exe
.\build-installer.ps1  # gera dist\Setup-ContadorFPS-1.0.0.exe
```

O `build-installer.ps1` precisa do **NSIS 3** (`makensis`, normalmente em `C:\Program Files (x86)\NSIS`). Ele publica o app com o .NET embutido (uma pasta de arquivos, não um exe único, porque o WPF não carrega de dentro de um exe único) em `dist\installer-app\` e monta o instalador a partir de `installer\installer.nsi`. O ícone do app (`src\FpsCounter\Assets\app.ico`) vem do mesmo desenho do ícone da bandeja; para regerá-lo, rode `FPS_WRITE_ICON=1 dotnet test --filter AppIconTests` (no PowerShell: `$env:FPS_WRITE_ICON=1`).

O `publish.ps1` gera um único arquivo `dist\FpsCounter.exe` (a pasta `dist` não vai para o git) e nenhum outro arquivo de programa: não há `.pdb` nem DLLs ao lado, e o exe não extrai arquivos para a pasta temporária ao abrir.
