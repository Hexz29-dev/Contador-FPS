# Instalador do Contador de FPS — Design

Data: 2026-12-12 · Pedido pelo usuário após a v1 ficar pronta.

## Decisões do usuário
- Instalador **NSIS** (compilador instalado em `C:\Program Files (x86)\NSIS\makensis.exe`, v3.13).
- App empacotado **com o .NET embutido** (self-contained), para rodar em qualquer Windows 10/11 x64 sem instalar runtime.
- Opção **"Iniciar com o Windows"** no instalador, abrindo o app já elevado no login (tarefa agendada), sem UAC a cada login.

## Escopo
- Assistente em **português do Brasil** (MUI2, `PortugueseBR`): Boas-vindas → Pasta → Componentes → Instalação → Concluir.
- Pasta padrão: `$PROGRAMFILES64\Contador de FPS`. `RequestExecutionLevel admin`.
- Componentes:
  - **Contador de FPS** (obrigatório): `FpsCounter.exe` + atalho no Menu Iniciar "Contador de FPS".
  - **Atalho na Área de Trabalho** (marcado por padrão).
  - **Iniciar com o Windows** (marcado por padrão).
- Página final com caixa **"Abrir o Contador de FPS agora"**.
- Registro em "Adicionar ou remover programas" (HKLM Uninstall): nome "Contador de FPS", versão, ícone, local, tamanho estimado, desinstalador; sem Modificar/Reparar.
- Atualização por cima: se o app estiver rodando, fechá-lo antes de copiar arquivos.
- Desinstalador: fecha o app, remove arquivos, atalhos, a tarefa agendada e a chave de registro; pergunta (Sim/Não, padrão **Não**) se remove também as configurações em `%AppData%\FpsCounter`.

## Iniciar com o Windows (tarefa agendada)
- Nome da tarefa: `Contador de FPS`.
- Gatilho: logon do usuário que instalou; atraso de ~10 s para a bandeja existir.
- Executa `"$INSTDIR\FpsCounter.exe"` com **privilégios mais altos** (RunLevel Highest), logon interativo.
- Configurações obrigatórias (os padrões do Windows atrapalham): **iniciar mesmo na bateria**, **não parar ao ir para a bateria**, **sem limite de tempo de execução** (o padrão de 3 dias mataria o app), **não iniciar nova instância se já estiver rodando**.

## Ícone do app
- Hoje o ícone é desenhado em tempo de execução (`IconFactory`); o `.exe`, os atalhos e o instalador ficariam com ícone genérico.
- Gerar um `.ico` multi-tamanho (16, 24, 32, 48, 64, 256) com o mesmo desenho (quadrado escuro arredondado, "FPS" verde `#3DDC84`), salvar em `src/FpsCounter/Assets/app.ico`, usar como `<ApplicationIcon>` e como `MUI_ICON`/`MUI_UNICON`.

## Build
- `build-installer.ps1`: publish self-contained (`win-x64`, `PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`, `EnableCompressionInSingleFile`, `DebugType=None`) para `dist/installer-app/`, depois `makensis` → `dist/Setup-ContadorFPS-<versão>.exe`. Funciona sem `dotnet`/`makensis` no PATH (caminhos padrão como fallback).
- README: seção "Instalação" (baixar e rodar o Setup; opção de iniciar com o Windows; como desinstalar).

## Fora de escopo
- Assinatura digital do instalador (o Windows SmartScreen pode avisar "editor desconhecido"; documentar no README).
- Atualização automática.
- Alternar "Iniciar com o Windows" pela janela de configurações do app.
