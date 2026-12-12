# Contador de FPS

Um contador de FPS para Windows que aparece por cima do jogo. Mostra FPS, tempo de quadro (ms), o "1% low" e um mini gráfico. Fica no canto da tela que você escolher e não atrapalha o mouse (os cliques passam direto pelo contador).

## Como funciona (e por que é seguro com anti-cheat)

O programa **não injeta nada no jogo**. Ele só escuta os eventos de apresentação de quadros que o próprio Windows já publica (ETW: DXGI, D3D9 e DxgKrnl). Como não mexe na memória nem em DLLs do jogo, ele não deve ser tratado como cheat pelos anti-cheats. Mesmo assim, nenhum programa pode garantir isso por conta de cada anti-cheat: use por sua conta e risco.

## Como abrir

1. Instale o **.NET 11 Desktop Runtime** (x64), se ainda não tiver.
2. Dê dois cliques em `FpsCounter.exe`. Ele pode ser copiado para qualquer pasta.
3. O Windows vai pedir **permissão de administrador** (UAC). Aceite. Isso é necessário porque a captura dos eventos de quadros (sessão ETW em tempo real) só funciona com privilégios elevados.
4. Um ícone aparece na bandeja do sistema (perto do relógio). Só uma cópia do programa roda por vez.

## Como usar

- **Ícone da bandeja**: clique com o botão direito para abrir o menu:
  - *Mostrar/ocultar contador*
  - *Configurações…*
  - *Sair*

  Clique duplo no ícone abre as configurações.
- **Atalho**: `Ctrl+Shift+F` mostra/oculta o contador (dá para mudar nas configurações).
- **Configurações**: janela escura com pré-visualização ao vivo. Você escolhe o canto da tela, o que mostrar e o atalho. As opções ficam salvas em `%AppData%\FpsCounter\settings.json`.
- O contador aparece no monitor onde o jogo está rodando.

## Dica importante: use "janela sem bordas"

O contador só aparece por cima de jogos em **modo janela** ou **janela sem bordas** (também chamado de "tela cheia em janela" / "borderless"). Em **tela cheia exclusiva** o Windows não deixa outras janelas aparecerem por cima. Se o contador sumir no jogo, troque o modo de vídeo nas opções do jogo.

Navegadores e apps Electron são medidos pelo processo de GPU deles.

## Problemas comuns

- **Mostra "—" ou "aguardando jogo"**: nenhum jogo foi detectado ainda. Abra o jogo e deixe alguns segundos. Confirme que o programa está rodando como administrador.
- **Mostra "sem quadros"**: o programa achou o processo, mas não chegam eventos de quadros. Costuma ser tela cheia exclusiva (veja acima) ou um jogo que usa uma API gráfica não suportada.
- **O atalho não funciona / "atalho em uso"**: outro programa já usa essa combinação. Escolha outra nas configurações.
- **Modo diagnóstico**: rode `FpsCounter.exe --probe`. Durante 10 segundos ele conta os eventos recebidos e grava o resultado em `%AppData%\FpsCounter\probe.txt`. Esse arquivo ajuda a descobrir por que um jogo não é detectado.

## Como compilar

Requisitos: **.NET SDK 11** e Windows.

```powershell
dotnet test          # roda os testes
.\publish.ps1        # gera dist\FpsCounter.exe
```

O `publish.ps1` gera um único arquivo `dist\FpsCounter.exe` (a pasta `dist` não vai para o git). O `.pdb` ao lado é opcional.
