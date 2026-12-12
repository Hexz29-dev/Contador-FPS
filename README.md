# Contador de FPS

Um contador de FPS para Windows que fica no canto da tela enquanto você joga. Ele mostra:

- o **FPS** do jogo;
- o **tempo de quadro** em milissegundos;
- o **1% low**, ou seja, o FPS nos piores momentos (é ele que mostra as travadinhas);
- um **mini gráfico** dos últimos segundos.

O número muda de cor conforme o desempenho: **verde** a partir de 60 FPS, **amarelo** de 30 a 59 e **vermelho** abaixo de 30. Os limites podem ser ajustados nas configurações.

<p>
  <img src="docs/images/contador-144.png" alt="Contador verde mostrando 144 FPS" width="220">
  <img src="docs/images/contador-45.png" alt="Contador amarelo mostrando 45 FPS" width="220">
  <img src="docs/images/contador-20.png" alt="Contador vermelho mostrando 20 FPS" width="220">
</p>

O contador é transparente aos cliques: o mouse passa direto por ele, então ele não atrapalha o jogo. Ele detecta sozinho o jogo que está na frente e aparece no monitor onde esse jogo está.

## Antes de baixar, saiba que

- **Funciona no Windows 10 e 11 de 64 bits.** O instalador já traz tudo o que o programa precisa, então não é preciso instalar mais nada.
- **Ocupa cerca de 180 MB** depois de instalado. O instalador tem cerca de 52 MB.
- **Pede permissão de administrador.** O Windows só entrega as informações de quadros para programas com essa permissão. Se você marcar "Iniciar com o Windows", o UAC não é pedido a cada login.
- **Ao instalar, o Windows deve mostrar o aviso "editor desconhecido"** (a tela azul do SmartScreen), porque o instalador não tem assinatura digital paga. Para continuar, clique em **Mais informações** e depois em **Executar assim mesmo**.
- **Não funciona em tela cheia exclusiva.** Nesse modo o Windows não deixa nada aparecer por cima do jogo. Use **janela sem bordas** (também chamada de "borderless" ou "tela cheia em janela") ou **modo janela**. Quase todos os jogos atuais têm essa opção.
- **Jogos suportados:** os testes foram feitos com DirectX 9, 10, 11 e 12 e com OpenGL. Jogos em **Vulkan** devem funcionar, mas isso ainda não foi confirmado. Navegadores e apps como Discord também são medidos.
- **Não mexe no jogo.** O programa não injeta nada no jogo e não lê a memória dele. Ele só lê os avisos de "quadro pronto" que o próprio Windows publica. Por isso não deve ser visto como trapaça pelos sistemas anti-cheat. Mesmo assim, não há como garantir isso para todos os anti-cheats existentes: use por sua conta e risco.
- **Não usa internet e não coleta nada.** O programa não se conecta a nenhum servidor. Suas configurações ficam só no seu computador.

## Instalação

1. Na [página de download](https://github.com/Hexz29-dev/Contador-FPS/releases/latest), baixe o arquivo `Setup-ContadorFPS-1.0.0.exe` e dê dois cliques nele.
2. Se aparecer o aviso do SmartScreen, clique em **Mais informações** e depois em **Executar assim mesmo**.
3. Aceite o pedido de administrador e siga o assistente. A pasta padrão é `C:\Program Files\Contador de FPS`.
4. Na etapa **Componentes** há duas opções, ambas já marcadas:
   - **Atalho na Área de Trabalho**;
   - **Iniciar com o Windows**: o contador abre sozinho cerca de 10 segundos depois que você entra no Windows. Essa opção só funciona se o programa ficar na pasta Arquivos de Programas.
5. Na última tela, deixe marcado **Abrir o Contador de FPS agora**.

**Para atualizar**, rode um instalador mais novo por cima. Ele fecha o programa, troca os arquivos e mantém suas configurações.

## Como usar

Depois de aberto, o programa fica no **ícone da bandeja**, perto do relógio. No Windows 10 o ícone pode estar escondido na setinha **^**; arraste-o para a barra de tarefas para deixá-lo sempre visível.

- **Clique com o botão direito** no ícone para abrir o menu: *Mostrar/ocultar contador*, *Configurações…*, *Reiniciar captura* e *Sair*.
- **Clique duplo** no ícone abre as configurações.
- **`Ctrl+Shift+F`** mostra ou oculta o contador durante o jogo. Se você programa no VS Code, no Visual Studio ou em IDEs da JetBrains, saiba que esse atalho é o mesmo do "Localizar nos arquivos" deles. Nesse caso, troque o atalho nas configurações.

### Configurações

<img src="docs/images/configuracoes.png" alt="Janela de configurações do Contador de FPS" width="600">

Nas configurações você escolhe:

- o canto da tela;
- o tamanho (pequeno, médio ou grande);
- a opacidade do fundo;
- o que aparece: tempo de quadro, 1% low, mini gráfico e nome do jogo;
- as cores por FPS;
- se o contador some quando não há jogo aberto;
- o atalho.

A prévia ao lado mostra o resultado na hora, e tudo é salvo automaticamente.

## Problemas comuns

- **Aparece "aguardando jogo":** nenhum jogo foi detectado. Clique no jogo para ele ficar na frente e espere alguns segundos.
- **Aparece "sem quadros":** o programa achou o jogo, mas não recebe os quadros dele. Quase sempre o jogo está em tela cheia exclusiva; mude para janela sem bordas.
- **O contador não aparece por cima do jogo:** também é tela cheia exclusiva. Mude para janela sem bordas.
- **Aparece "captura parada":** a leitura dos quadros foi interrompida. O programa tenta voltar sozinho em poucos segundos. Para tentar na hora, use **Reiniciar captura** no menu do ícone.
- **O ícone da bandeja sumiu:** abra o Contador de FPS de novo pelo atalho. O ícone volta e as configurações abrem.
- **O atalho não funciona ou aparece "atalho em uso":** outro programa já usa essa combinação de teclas. Escolha outra nas configurações.
- **Um jogo específico não é detectado:** rode `FpsCounter.exe --probe` (pode ser com o contador aberto e o jogo rodando). Durante 10 segundos ele conta os quadros recebidos e salva o resultado em `%AppData%\FpsCounter\probe.txt`. Esse arquivo ajuda a descobrir o problema.

## Como desinstalar

Abra **Configurações > Aplicativos** do Windows (ou "Adicionar ou remover programas"), escolha **Contador de FPS** e clique em **Desinstalar**. O desinstalador remove:

- o programa;
- os atalhos;
- a inicialização com o Windows.

No fim, ele pergunta se você também quer apagar suas configurações. A resposta padrão é **Não**.

---

## Para desenvolvedores

### Versão sem instalador

`publish.ps1` gera um `dist\FpsCounter.exe` único, que roda de qualquer pasta. Ele exige o [.NET 11 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/11.0) instalado. Só uma cópia roda por vez; abrir de novo traz o ícone de volta e abre as configurações. As configurações ficam em `%AppData%\FpsCounter\settings.json`.

### Como funciona

A captura usa ETW em tempo real com os eventos de apresentação de quadros de três provedores:

- DXGI (ids 42 e 55);
- D3D9 (id 1);
- DxgKrnl (id 184).

Os eventos do DxgKrnl de um processo são ignorados depois que ele emite eventos de DXGI ou D3D9, para não contar o mesmo quadro duas vezes. O processo medido é o da janela em primeiro plano. Se esse processo não apresenta quadros, o programa procura um processo filho que apresente, como o processo de GPU do Chromium.

### Como compilar

Requisitos: **.NET SDK 11** e Windows. Para o instalador, também o **NSIS 3** (`makensis`, normalmente em `C:\Program Files (x86)\NSIS`).

```powershell
dotnet test              # roda os testes
.\publish.ps1            # gera dist\FpsCounter.exe
.\build-installer.ps1    # gera dist\Setup-ContadorFPS-1.0.0.exe
```

O `build-installer.ps1` publica o app com o .NET embutido em `dist\installer-app\` e monta o instalador a partir de `installer\installer.nsi`. A publicação gera uma pasta de arquivos, não um exe único, porque o WPF não carrega de dentro de um exe único.

O ícone (`src\FpsCounter\Assets\app.ico`) é gerado a partir do mesmo desenho do ícone da bandeja. Para regerá-lo, rode `FPS_WRITE_ICON=1 dotnet test --filter AppIconTests`; no PowerShell, defina antes `$env:FPS_WRITE_ICON=1`.
