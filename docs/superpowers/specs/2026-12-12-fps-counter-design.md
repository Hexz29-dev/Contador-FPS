# Contador de FPS — Design

Data: 2026-12-12

## Intenção

O usuário quer ver o FPS dos seus jogos **no canto da tela enquanto joga**, com uma
interface bonita e intuitiva. Roda localmente no Windows 10, sem serviços externos.

## Objetivos

- Mostrar em tempo real o FPS do jogo que está em primeiro plano, num mostrador
  pequeno e translúcido sobreposto à tela.
- Funcionar com jogos que usam anti-cheat: **nada é injetado no processo do jogo**.
- Ser fácil de usar: abre, detecta o jogo sozinho, mostra o número. Ajustes ficam
  numa janela de configurações bonita, acessada pela bandeja do sistema.

## Não-objetivos (v1)

- Gravar/exportar logs, benchmarks ou relatórios pós-partida.
- Mostrar temperatura/uso de CPU/GPU.
- Aparecer sobre jogos em **tela cheia exclusiva** (só janela/janela sem bordas).
- Iniciar junto com o Windows.

## Anti-objetivos (seria um fracasso mesmo "funcionando")

- O mostrador roubar o foco do jogo ou capturar cliques do mouse.
- O app pesar no desempenho do jogo (alvo: < 1% de CPU, sem alocação contínua relevante).
- Ser detectado como trapaça por anti-cheat.

## Restrições

- Windows 10 Pro, .NET SDK 11 (`net11.0-windows`, WPF) já instalado.
- Ler eventos ETW em tempo real exige **executar como administrador** (prompt do
  UAC ao abrir).
- Interface em português.

## Abordagens consideradas

| Abordagem | Prós | Contras |
|---|---|---|
| **A) App C# WPF lendo ETW direto (escolhida)** | Um único exe, leve, sem dependência de terceiros, controle total | Lógica de medição própria; Vulkan/OpenGL pode ser menos exato |
| B) Mesma UI usando PresentMon.exe por baixo | Medição de nível profissional em qualquer API | Depende de exe externo (~5 MB) baixado do GitHub, mais pesado |
| C) Python/Electron | — | Pesado e menos confiável para overlay; descartada |

O usuário escolheu **A**.

## Design

### Medição (ETW)

- Sessão ETW em tempo real via NuGet `Microsoft.Diagnostics.Tracing.TraceEvent`.
- Provedores:
  - `Microsoft-Windows-DXGI` — eventos `Present_Start` (DX10/11/12).
  - `Microsoft-Windows-D3D9` — eventos `Present_Start` (DX9).
  - `Microsoft-Windows-DxgKrnl` — eventos de apresentação do kernel, como fallback
    para Vulkan/OpenGL (processos sem eventos DXGI/D3D9).
- Cada evento de Present vira um carimbo de tempo (QPC, ms) associado ao PID.
  Para um PID que emite DXGI/D3D9, ignora-se o DxgKrnl (evita contagem dupla).
- A sessão tem nome fixo (`FpsCounterSession`); ao iniciar, uma sessão órfã de
  mesmo nome é parada antes. Ao sair, a sessão é sempre encerrada.

### Estatísticas (lógica pura, testada)

`FrameStats` por PID, alimentado por carimbos de tempo:
- **FPS**: quadros nos últimos 1000 ms.
- **Tempo de quadro (ms)**: média dos intervalos no último segundo.
- **1% low**: FPS equivalente ao percentil 99 dos tempos de quadro nos últimos 10 s.
- **Histórico**: últimos ~120 tempos de quadro para o mini gráfico.
- Buffer circular, sem alocação por quadro. PIDs sem eventos há 5 s são descartados.

### Detecção do jogo

- A cada 250 ms: `GetForegroundWindow` → `GetWindowThreadProcessId` → PID.
- Se esse PID tem quadros recentes, o mostrador exibe os números dele e o nome do
  processo (opcional). Caso contrário, mostra "—" esmaecido (ou se esconde, conforme
  configuração).

### Mostrador (overlay)

- Janela WPF sem borda, `AllowsTransparency`, `Topmost`, fora da barra de tarefas.
- Estilos estendidos `WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW |
  WS_EX_NOACTIVATE`: o mouse atravessa e nunca recebe foco.
- Posicionado no canto escolhido **do monitor onde está o jogo**; reafirma
  "sempre no topo" periodicamente.
- Atualiza a tela 4x por segundo (números) — leve.
- Visual: cartão escuro translúcido com cantos arredondados, número grande em fonte
  monoespaçada; cor do número segue faixas (verde ≥ 60, amarelo ≥ 30, vermelho < 30,
  limites configuráveis); linhas menores opcionais com tempo de quadro, 1% low e
  mini gráfico.

```
┌───────────────────┐
│ 144  FPS          │
│ 6.9 ms · 1% 118   │
│ ▁▂▂▃▂▂▅▂▂▂▃▂▂▂▂   │
└───────────────────┘
```

### Bandeja e atalho

- Ícone na bandeja (NotifyIcon do WinForms) com menu: Mostrar/ocultar contador,
  Configurações, Sair.
- Atalho global (`RegisterHotKey`), padrão **Ctrl+Shift+F**, para mostrar/ocultar.
  Configurável.

### Janela de configurações

Tema escuro moderno, com prévia ao vivo do mostrador. Opções:
- Posição: 4 cantos (seletor visual).
- Tamanho: Pequeno / Médio / Grande.
- Opacidade do fundo.
- Exibir: tempo de quadro, 1% low, mini gráfico, nome do jogo.
- Cores por faixa de FPS e seus limites.
- Ocultar quando não houver jogo.
- Atalho de mostrar/ocultar.

Salvas em `%AppData%\FpsCounter\settings.json`, aplicadas na hora.

### Estrutura

```
fps-counter/
  FpsCounter.sln
  src/FpsCounter/            app WPF (net11.0-windows, manifest requireAdministrator)
    Capture/                 sessão ETW → carimbos por PID
    Stats/                   FrameStats (lógica pura)
    Overlay/                 janela do mostrador + interop Win32
    Settings/                modelo, persistência, janela
    Tray/                    ícone e menu
  tests/FpsCounter.Tests/    xUnit para Stats e Settings
```

### Entrega

`dotnet publish` como exe único dependente do runtime já instalado
(`win-x64`, `PublishSingleFile`). README curto em português com como usar e a
limitação de tela cheia exclusiva.

## Decisões deixadas ao construtor

- IDs exatos dos eventos DxgKrnl usados no fallback (validar empiricamente com um
  jogo/app Vulkan ou OpenGL).
- Detalhes visuais finos (espaçamentos, fonte exata) dentro do estilo descrito.
- Ícone do app.
