# Contador de FPS — Plano de Implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Um `.exe` WPF que lê eventos ETW de apresentação de quadros e mostra o FPS do jogo em primeiro plano num mostrador translúcido, click-through, no canto da tela.

**Architecture:** Uma sessão ETW em thread de fundo (`PresentCapture`) alimenta um `FrameTracker` (estatísticas por PID, thread-safe). Um `DispatcherTimer` de 250 ms na UI pega o PID da janela em primeiro plano, lê o snapshot e atualiza o `OverlayWindow`. Bandeja, atalho global e janela de configurações completam o app; configurações persistem em JSON.

**Tech Stack:** .NET 11 (`net11.0-windows`), WPF + WinForms (só `NotifyIcon`), `Microsoft.Diagnostics.Tracing.TraceEvent`, xUnit, `System.Text.Json`.

**Spec:** `docs/superpowers/specs/2026-12-12-fps-counter-design.md`

## Global Constraints

- Nada é injetado no processo do jogo; só ETW.
- App roda como administrador (`requireAdministrator` no `app.manifest`), DPI `PerMonitorV2`.
- Toda a interface visível ao usuário em **português**.
- Overlay: nunca recebe foco nem cliques (`WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`).
- Leveza: UI atualiza 4x/s; nenhuma alocação por evento de quadro no caminho quente.
- Configurações em `%AppData%\FpsCounter\settings.json`.
- Padrões: canto superior esquerdo, tamanho Médio, opacidade 0.55, verde ≥ 60, amarelo ≥ 30, atalho **Ctrl+Shift+F**.
- Sem commits (pasta não é repositório git; o usuário não pediu).

## Review Focus

1. **Jogo pausa/trava/minimiza (quadros param):** o FPS deve cair para "—" em ≤ 1 s, nunca congelar no último valor. → teste em Task 1.
2. **FPS muito alto (1000+ por 10 s):** buffers não podem estourar nem distorcer 1% low. → teste em Task 1.
3. **`settings.json` corrompido, vazio, com campos faltando ou valores absurdos:** carrega padrões/normaliza, nunca derruba o app. → testes em Task 3.
4. **Atalho já usado por outro programa:** registro falha, o usuário é avisado em português, o app continua rodando. → Task 6 (verificação manual) e Task 7 (aviso na janela).
5. **App aberto duas vezes / sessão ETW órfã após crash:** segunda instância avisa e sai; sessão órfã de mesmo nome é parada ao iniciar. → Task 4 e Task 6.

---

### Task 1: Estrutura da solução + `FrameStats`

**Files:**
- Create: `FpsCounter.sln`, `src/FpsCounter/FpsCounter.csproj`, `src/FpsCounter/app.manifest`
- Create: `src/FpsCounter/Stats/FrameStats.cs`, `src/FpsCounter/Stats/StatsSnapshot.cs`
- Create: `tests/FpsCounter.Tests/FpsCounter.Tests.csproj`
- Test: `tests/FpsCounter.Tests/FrameStatsTests.cs`

**Interfaces:**
- Produces:
  - `public readonly record struct StatsSnapshot(double Fps, double FrameTimeMs, double OnePercentLowFps, float[] History, bool HasData)` — `History` = últimos até 120 tempos de quadro (ms), do mais antigo ao mais novo.
  - `public sealed class FrameStats` com `FrameStats(int capacity = 32768)`, `void AddFrame(double timestampMs)`, `StatsSnapshot GetSnapshot(double nowMs)`, `double LastFrameMs { get; }` (`double.NegativeInfinity` sem quadros).

- [ ] **Step 1: Criar a solução**

```
dotnet new sln -n FpsCounter
dotnet new wpf -n FpsCounter -o src/FpsCounter -f net11.0
dotnet new xunit -n FpsCounter.Tests -o tests/FpsCounter.Tests -f net11.0
dotnet sln add src/FpsCounter tests/FpsCounter.Tests
dotnet add tests/FpsCounter.Tests reference src/FpsCounter
```
Ajustes: test project com `<TargetFramework>net11.0-windows</TargetFramework>` e `<UseWPF>true</UseWPF>`. App: `<UseWindowsForms>true</UseWindowsForms>`, `<ApplicationManifest>app.manifest</ApplicationManifest>`, `<Nullable>enable</Nullable>`. `app.manifest` com `requestedExecutionLevel level="requireAdministrator"` e `<dpiAwareness>PerMonitorV2</dpiAwareness>`. Resolver ambiguidades WPF×WinForms com `<Using Remove="System.Windows.Forms" />` / aliases onde precisar.

- [ ] **Step 2: Escrever os testes que falham** (`FrameStatsTests.cs`)

Helper: `Feed(FrameStats s, double start, double intervalMs, int count)` — adiciona quadros em `start + i * intervalMs` (multiplicação, não soma acumulada) e retorna o timestamp do último.

```csharp
[Fact] public void Steady_100fps_reports_100fps_10ms()
{   var s = new FrameStats(); var last = Feed(s, 0, 10, 201);   // 2 s
    var snap = s.GetSnapshot(last);
    Assert.True(snap.HasData);
    Assert.Equal(100, snap.Fps, 0);
    Assert.Equal(10, snap.FrameTimeMs, 2);
    Assert.Equal(100, snap.OnePercentLowFps, 1); }

[Fact] public void OnePercentLow_is_average_of_worst_1pct_frametimes()
{   // 990 intervalos de 10 ms + 10 de 50 ms dentro de 10 s → 1% low = 20 fps
    var s = new FrameStats(); double t = 0; s.AddFrame(t);
    for (int i = 0; i < 1000; i++) { t += (i % 100 == 50) ? 50 : 10; s.AddFrame(t); }
    Assert.Equal(20, s.GetSnapshot(t).OnePercentLowFps, 1); }

[Fact] public void Stale_frames_report_no_data_after_1s()           // Review Focus 1
{   var s = new FrameStats(); var last = Feed(s, 0, 16.667, 120);
    var snap = s.GetSnapshot(last + 1001);
    Assert.False(snap.HasData); Assert.Equal(0, snap.Fps); }

[Fact] public void Very_high_fps_for_12s_stays_correct()             // Review Focus 2
{   var s = new FrameStats(); var last = Feed(s, 0, 0.5, 24001);     // 2000 fps
    var snap = s.GetSnapshot(last);
    Assert.Equal(2000, snap.Fps, 0); Assert.Equal(2000, snap.OnePercentLowFps, 0); }

[Fact] public void History_holds_last_120_frametimes_oldest_first()
{   var s = new FrameStats(); double t = 0; s.AddFrame(t);
    for (int i = 1; i <= 200; i++) { t += i; s.AddFrame(t); }
    var h = s.GetSnapshot(t).History;
    Assert.Equal(120, h.Length); Assert.Equal(81f, h[0]); Assert.Equal(200f, h[^1]); }

[Fact] public void Single_frame_has_no_frametime()
{   var s = new FrameStats(); s.AddFrame(5);
    var snap = s.GetSnapshot(5);
    Assert.Equal(1, snap.Fps); Assert.Equal(0, snap.FrameTimeMs); }
```

- [ ] **Step 3: Rodar e ver falhar** — `dotnet test` → FAIL (tipos não existem / compilação).

- [ ] **Step 4: Implementar `FrameStats`**

Buffer circular de `double` com timestamps (capacidade 32768, cobre 10 s a > 3000 fps). Definições:
- `Fps` = nº de quadros com `ts > nowMs - 1000`.
- `FrameTimeMs` = média dos intervalos entre quadros consecutivos dentro dessa janela (0 se < 2 quadros).
- `OnePercentLowFps` = intervalos com fim em `(nowMs - 10000, nowMs]`; pega os `ceil(n * 0.01)` maiores, média, `1000 / média` (0 se não houver intervalos).
- `HasData` = `Fps > 0`.
- Ordenação parcial usa um array de rascunho reutilizado (sem alocação por quadro; alocar em `GetSnapshot` é aceitável, ocorre 4x/s).

- [ ] **Step 5: Rodar e ver passar** — `dotnet test` → todos PASS.

---

### Task 2: `FrameTracker` (por PID) e regra de cor

**Files:**
- Create: `src/FpsCounter/Stats/FrameTracker.cs`, `src/FpsCounter/Stats/PresentSource.cs`, `src/FpsCounter/Stats/FpsLevel.cs`
- Test: `tests/FpsCounter.Tests/FrameTrackerTests.cs`, `tests/FpsCounter.Tests/FpsLevelTests.cs`

**Interfaces:**
- Consumes: `FrameStats`, `StatsSnapshot` (Task 1).
- Produces:
  - `public enum PresentSource { Dxgi, D3D9, DxgKrnl }`
  - `public sealed class FrameTracker` com `void OnPresent(int pid, PresentSource source, double timestampMs)`, `StatsSnapshot? GetSnapshot(int pid, double nowMs)` (null se PID desconhecido), `void Prune(double nowMs)` (remove PIDs sem quadros há > 5000 ms). Thread-safe (um `lock`).
  - `public enum FpsLevel { Good, Ok, Bad }` e `public static class FpsLevels { public static FpsLevel Classify(double fps, int goodMin, int okMin); }` (`fps >= goodMin` → Good; `>= okMin` → Ok; senão Bad).

- [ ] **Step 1: Testes que falham**

```csharp
[Fact] public void Kernel_only_process_is_counted()
{   var t = new FrameTracker();
    for (int i = 0; i <= 60; i++) t.OnPresent(42, PresentSource.DxgKrnl, i * 16.667);
    Assert.Equal(60, t.GetSnapshot(42, 1000)!.Value.Fps, 0); }

[Fact] public void Kernel_events_ignored_once_process_uses_dxgi()
{   var t = new FrameTracker();
    for (int i = 0; i <= 60; i++) { t.OnPresent(7, PresentSource.Dxgi, i * 16.667);
                                    t.OnPresent(7, PresentSource.DxgKrnl, i * 16.667 + 0.1); }
    Assert.Equal(60, t.GetSnapshot(7, 1000)!.Value.Fps, 0); }

[Fact] public void Unknown_pid_returns_null() => Assert.Null(new FrameTracker().GetSnapshot(1, 0));

[Fact] public void Prune_drops_idle_pids_after_5s()
{   var t = new FrameTracker(); t.OnPresent(9, PresentSource.Dxgi, 0);
    t.Prune(5001); Assert.Null(t.GetSnapshot(9, 5001)); }

[Theory] [InlineData(60, FpsLevel.Good)] [InlineData(59.9, FpsLevel.Ok)]
[InlineData(30, FpsLevel.Ok)] [InlineData(29.9, FpsLevel.Bad)]
public void Classify_uses_thresholds(double fps, FpsLevel expected)
    => Assert.Equal(expected, FpsLevels.Classify(fps, 60, 30));
```

- [ ] **Step 2: Rodar e ver falhar** — `dotnet test` → FAIL (compilação).
- [ ] **Step 3: Implementar** `FrameTracker` (`Dictionary<int, Entry>` com `FrameStats` + flag `usesRuntimeEvents`), `PresentSource`, `FpsLevel`/`FpsLevels`.
- [ ] **Step 4: Rodar e ver passar** — `dotnet test` → PASS.

---

### Task 3: Configurações (modelo + persistência)

**Files:**
- Create: `src/FpsCounter/Settings/AppSettings.cs`, `src/FpsCounter/Settings/SettingsStore.cs`
- Test: `tests/FpsCounter.Tests/SettingsStoreTests.cs`

**Interfaces:**
- Produces:
  - `public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }`, `public enum OverlaySize { Small, Medium, Large }`
  - `public sealed class AppSettings` (propriedades mutáveis, padrões): `Corner Position = TopLeft`, `OverlaySize Size = Medium`, `double BackgroundOpacity = 0.55`, `bool ShowFrameTime = true`, `bool ShowOnePercentLow = true`, `bool ShowGraph = true`, `bool ShowProcessName = false`, `bool ColorByFps = true`, `int GoodFpsMin = 60`, `int OkFpsMin = 30`, `bool HideWhenNoGame = false`, `bool OverlayVisible = true`, `System.Windows.Input.ModifierKeys HotkeyModifiers = Control | Shift`, `System.Windows.Input.Key HotkeyKey = Key.F`; `AppSettings Clone()`; `void Normalize()`; `static double ScaleFor(OverlaySize s)` → 0.8 / 1.0 / 1.3.
  - `public static class SettingsStore` com `string DefaultPath` (`%AppData%\FpsCounter\settings.json`), `AppSettings Load(string path)`, `void Save(AppSettings s, string path)` (cria pasta; grava em `.tmp` e renomeia).
- JSON com `JsonStringEnumConverter`, indentado.
- `Normalize`: opacidade em [0.1, 1.0]; `GoodFpsMin` em [1, 1000]; `OkFpsMin` em [0, GoodFpsMin - 1] (se inválido → 60/30); `HotkeyKey == Key.None` → padrão.

- [ ] **Step 1: Testes que falham** (cada um usa um arquivo temporário)

```csharp
[Fact] public void Missing_file_gives_defaults()
    => Assert.Equal(Corner.TopLeft, SettingsStore.Load(TempPath()).Position);

[Fact] public void Roundtrip_preserves_values()
{   var p = TempPath(); var s = new AppSettings { Position = Corner.BottomRight, HotkeyKey = Key.F9, GoodFpsMin = 144 };
    SettingsStore.Save(s, p); var l = SettingsStore.Load(p);
    Assert.Equal(Corner.BottomRight, l.Position); Assert.Equal(Key.F9, l.HotkeyKey); Assert.Equal(144, l.GoodFpsMin); }

[Theory] [InlineData("")] [InlineData("{ isto não é json")] [InlineData("null")]   // Review Focus 3
public void Corrupt_file_gives_defaults(string content)
{   var p = TempPath(); File.WriteAllText(p, content);
    Assert.Equal(0.55, SettingsStore.Load(p).BackgroundOpacity); }

[Fact] public void Missing_fields_keep_defaults()
{   var p = TempPath(); File.WriteAllText(p, "{\"Position\":\"TopRight\"}");
    var l = SettingsStore.Load(p); Assert.Equal(Corner.TopRight, l.Position); Assert.True(l.ShowGraph); }

[Fact] public void Absurd_values_are_normalized()
{   var p = TempPath(); File.WriteAllText(p, "{\"BackgroundOpacity\":7,\"GoodFpsMin\":20,\"OkFpsMin\":90}");
    var l = SettingsStore.Load(p);
    Assert.Equal(1.0, l.BackgroundOpacity); Assert.Equal(60, l.GoodFpsMin); Assert.Equal(30, l.OkFpsMin); }
```

- [ ] **Step 2: Rodar e ver falhar** — `dotnet test` → FAIL.
- [ ] **Step 3: Implementar** `AppSettings` e `SettingsStore` (qualquer exceção de leitura/parse → `new AppSettings()`; sempre `Normalize()` após carregar).
- [ ] **Step 4: Rodar e ver passar** — `dotnet test` → PASS.

---

### Task 4: Captura ETW (`PresentCapture`) + modo sonda

**Files:**
- Modify: `src/FpsCounter/FpsCounter.csproj` (`dotnet add src/FpsCounter package Microsoft.Diagnostics.Tracing.TraceEvent`)
- Create: `src/FpsCounter/Capture/PresentCapture.cs`, `src/FpsCounter/Capture/EtwProviders.cs`, `src/FpsCounter/Capture/Probe.cs`

**Interfaces:**
- Consumes: `FrameTracker.OnPresent`, `PresentSource` (Task 2).
- Produces:
  - `public sealed class PresentCapture : IDisposable` com `PresentCapture(FrameTracker tracker)`, `void Start()` (lança `PresentCaptureException` com mensagem em português se falhar), `double NowMs { get; }` (mesma escala de `TimeStampRelativeMSec`: `(DateTime.Now - source.SessionStartTime).TotalMilliseconds`), `Dispose()` para a sessão e a thread.
  - `public static class Probe { public static void Run(string outputPath, int seconds = 10); }`

Valores iniciais (a sonda confirma):

| Provedor | GUID | Eventos | Origem |
|---|---|---|---|
| Microsoft-Windows-DXGI | `CA11C036-0102-4A2D-A6AD-F03CFED5D3C9` | 42 `Present_Start`, 55 `PresentMultiplaneOverlay_Start` | `Dxgi` |
| Microsoft-Windows-D3D9 | `783ACA0A-790E-4D7F-8451-AA850511C6B9` | 1 `Present_Start` | `D3D9` |
| Microsoft-Windows-DxgKrnl | `802EC45A-1E99-4B83-9920-87C98277BA9D` | 184 `Present_Info` (keywords `0x1` + `0x8000000000000000`) | `DxgKrnl` |

- Sessão `TraceEventSession("FpsCounterSession")`; antes, `TraceEventSession.GetActiveSession("FpsCounterSession")?.Stop()` (Review Focus 5). `StopOnDispose = true`.
- Habilitar cada provedor com `TraceEventProviderOptions { EventIDsToEnable = [...] }`, nível `Informational`.
- Assinar `source.AllEvents`; despachar por `ProviderGuid` + `(int)ID` → `tracker.OnPresent(data.ProcessID, origem, data.TimeStampRelativeMSec)`. Sem parsing de payload.
- `source.Process()` roda numa thread de fundo (`IsBackground = true`).
- Sonda: mesma sessão, DxgKrnl só com keywords (sem filtro de ID), conta eventos por (processo, provedor, ID) durante N s e grava tabela em texto.

- [ ] **Step 1: Implementar `EtwProviders`, `PresentCapture`, `Probe`** e ligar a sonda: `App.OnStartup` com argumento `--probe` → `Probe.Run(%AppData%\FpsCounter\probe.txt)` e encerra.
- [ ] **Step 2: Compilar** — `dotnet build` → `Build succeeded`, 0 erros.
- [ ] **Step 3: Verificar a sonda** — abrir um vídeo/animação no navegador (e, se possível, um jogo), rodar `FpsCounter.exe --probe` (aceitar UAC). Esperado em `probe.txt`: o processo do navegador/jogo com DXGI ID 42 ≈ taxa de atualização × 10 s, e DxgKrnl ID 184 aparecendo para o mesmo PID. Se os IDs divergirem, corrigir `EtwProviders` com os valores observados.

---

### Task 5: Mostrador (`OverlayCard`, `FrameGraph`, `OverlayWindow`)

**Files:**
- Create: `src/FpsCounter/Overlay/OverlayData.cs`, `src/FpsCounter/Overlay/FrameGraph.cs`, `src/FpsCounter/Overlay/OverlayCard.xaml(.cs)`, `src/FpsCounter/Overlay/OverlayWindow.xaml(.cs)`, `src/FpsCounter/Overlay/Win32.cs`

**Interfaces:**
- Consumes: `StatsSnapshot`, `FpsLevels` (Tasks 1–2), `AppSettings`, `Corner` (Task 3).
- Produces:
  - `public readonly record struct OverlayData(StatsSnapshot? Stats, string? ProcessName)`
  - `public sealed class FrameGraph : FrameworkElement` com `void SetData(float[] frameTimes)` (desenha em `OnRender` com `StreamGeometry` congelada; escala Y pelo máximo, mínimo 33 ms).
  - `public partial class OverlayCard : UserControl` com `void ApplySettings(AppSettings s)`, `void Show(OverlayData d)`.
  - `public partial class OverlayWindow : Window` com `void ApplySettings(AppSettings s)`, `void Show(OverlayData d)`, `void PlaceOnMonitorOf(IntPtr hwnd)`.
  - `internal static class Win32` com P/Invoke: `GetForegroundWindow`, `GetWindowThreadProcessId`, `GetWindowLong/SetWindowLong` (ex-style), `SetWindowPos`, `MonitorFromWindow`, `GetMonitorInfo`, `RegisterHotKey`, `UnregisterHotKey`.

Visual (cartão): `Border` com `CornerRadius 10`, fundo `#0E1116` com opacidade configurável, borda sutil `#22FFFFFF`; FPS em fonte **Cascadia Mono / Consolas** semibold 34 px (× escala) + rótulo "FPS" 12 px; cores `Good #3DDC84`, `Ok #FFC857`, `Bad #FF5A5F` (branco `#F2F4F8` se `ColorByFps` desligado); linha secundária 12 px `#9AA4B2` com "6.9 ms · 1% 118"; `FrameGraph` 140×28 (× escala). Sem dados: FPS "—" com opacidade 0.5. Escala aplicada via `LayoutTransform`.

Janela: `WindowStyle=None`, `AllowsTransparency=True`, `Background=Transparent`, `Topmost`, `ShowInTaskbar=False`, `ShowActivated=False`, `SizeToContent=WidthAndHeight`. Em `SourceInitialized` aplicar os ex-styles das Global Constraints. `PlaceOnMonitorOf`: `rcMonitor` do monitor da janela-alvo, margem 16 px físicos, `SetWindowPos(HWND_TOPMOST, ..., SWP_NOSIZE | SWP_NOACTIVATE)` em pixels físicos (tamanho físico = `ActualWidth × DPI scale`).

- [ ] **Step 1: Implementar** os arquivos acima.
- [ ] **Step 2: Compilar** — `dotnet build` → 0 erros.
- [ ] **Step 3: Verificação visual** — temporariamente em `App.OnStartup`, mostrar `OverlayWindow` com dados falsos (144 fps, histórico aleatório); confirmar no canto superior esquerdo, que cliques atravessam e que o foco não muda. Remover o código temporário.

---

### Task 6: Montagem do app (ciclo de vida, detecção, bandeja, atalho)

**Files:**
- Modify: `src/FpsCounter/App.xaml(.cs)` (remover `MainWindow.xaml(.cs)` do template; `ShutdownMode="OnExplicitShutdown"`)
- Create: `src/FpsCounter/Tray/TrayIcon.cs`, `src/FpsCounter/Tray/IconFactory.cs`, `src/FpsCounter/Overlay/GlobalHotkey.cs`, `src/FpsCounter/ForegroundWatcher.cs`

**Interfaces:**
- Consumes: tudo das Tasks 1–5.
- Produces:
  - `public sealed class GlobalHotkey : IDisposable` com `bool Register(ModifierKeys m, Key k)` (false se em uso), `event Action? Pressed`. Janela de mensagens `HwndSource` com `ParentWindow = HWND_MESSAGE (-3)`.
  - `public sealed class TrayIcon : IDisposable` com eventos `ToggleRequested`, `SettingsRequested`, `ExitRequested`, `void ShowWarning(string message)` (balão). Menu: "Mostrar/ocultar contador", "Configurações…", "Sair". Duplo clique → configurações. Tooltip "Contador de FPS".
  - `internal static class IconFactory { public static System.Drawing.Icon Create(); }` — ícone 32×32 desenhado em código (quadrado arredondado escuro, "FPS" em verde `#3DDC84`).
  - `public static class ForegroundWatcher { public static (int Pid, IntPtr Hwnd) Current(); public static string? ProcessName(int pid); }` — nome com cache por PID, `null` se o processo já saiu (captura `ArgumentException`/`InvalidOperationException`).
  - `App` expõe `AppSettings Settings`, `void ApplySettings(AppSettings s)` (aplica, salva, re-registra atalho; retorna se o atalho registrou) — usado pela Task 7.

Fluxo em `OnStartup`:
1. `--probe` → sonda (Task 4).
2. `Mutex` `Local\FpsCounter.SingleInstance`; se já existe → `MessageBox` "O Contador de FPS já está aberto (veja o ícone perto do relógio)." e sai. (Review Focus 5)
3. `SettingsStore.Load`; `PresentCapture.Start()` — em `PresentCaptureException` → `MessageBox` com a mensagem e sai.
4. Cria `OverlayWindow`, `TrayIcon`, `GlobalHotkey`. Se `Register` falhar → `tray.ShowWarning("O atalho Ctrl+Shift+F já está em uso por outro programa. Escolha outro em Configurações.")` (texto com o atalho real). (Review Focus 4)
5. `DispatcherTimer` 250 ms: `ForegroundWatcher.Current()` → `tracker.GetSnapshot(pid, capture.NowMs)` → `overlay.Show(...)`; se `HideWhenNoGame` e sem dados → esconde; reposiciona no monitor do primeiro plano; a cada 5 s `tracker.Prune`.
6. Sair: para timer, descarta hotkey, bandeja, captura; `Shutdown()`.

- [ ] **Step 1: Implementar** os arquivos e o fluxo.
- [ ] **Step 2: Compilar e testar** — `dotnet build` e `dotnet test` → 0 erros, testes PASS.
- [ ] **Step 3: Verificação manual** — abrir o app (UAC), abrir vídeo no navegador em primeiro plano: mostrador exibe FPS ≈ taxa do vídeo/monitor; trocar para o Explorer → "—". Ctrl+Shift+F esconde/mostra. Abrir o app de novo → aviso de já aberto. Sair pelo menu da bandeja → ícone some e `logman query -ets` não lista `FpsCounterSession`.

---

### Task 7: Janela de configurações

**Files:**
- Create: `src/FpsCounter/Settings/SettingsWindow.xaml(.cs)`, `src/FpsCounter/Themes/Dark.xaml` (estilos: janela, cartões de seção, `ToggleButton` estilo switch, `Slider`, `RadioButton` estilo segmento, botão primário)
- Modify: `src/FpsCounter/App.xaml` (mesclar `Themes/Dark.xaml`), `src/FpsCounter/App.xaml.cs` (abrir uma única instância da janela via `TrayIcon.SettingsRequested`)

**Interfaces:**
- Consumes: `AppSettings` (Task 3), `OverlayCard` (Task 5), `App.ApplySettings` (Task 6).

Layout (≈ 720×520, fundo `#0B0D12`, cartões `#141820`, destaque `#3DDC84`, fonte Segoe UI Variable/Segoe UI):
- Esquerda: seções **Posição** (seletor visual de 4 cantos num retângulo de "monitor"), **Tamanho** (Pequeno/Médio/Grande segmentado), **Aparência** (slider de opacidade; switches "Tempo de quadro", "1% low", "Mini gráfico", "Nome do jogo", "Cores por FPS"; dois campos numéricos "Verde a partir de" / "Amarelo a partir de"), **Comportamento** (switch "Ocultar quando não houver jogo"; caixa de atalho que captura a combinação ao pressionar teclas, exige ao menos um modificador).
- Direita: **Prévia** — `OverlayCard` sobre um fundo de cena escura, animado com dados falsos (FPS oscilando ~ 70–150) por um `DispatcherTimer` de 250 ms.
- Toda alteração aplica na hora (`App.ApplySettings` com um `Clone()`); se o atalho não registrar, mostra abaixo da caixa em vermelho: "Esse atalho já está em uso por outro programa." (Review Focus 4)
- Rodapé: "Restaurar padrões" e "Fechar".

- [ ] **Step 1: Implementar** tema e janela.
- [ ] **Step 2: Compilar e testar** — `dotnet build`, `dotnet test` → 0 erros, PASS.
- [ ] **Step 3: Verificação manual** — cada controle muda a prévia e o mostrador real na hora; fechar e reabrir o app mantém as escolhas; "Restaurar padrões" volta ao canto superior esquerdo/Médio/Ctrl+Shift+F.

---

### Task 8: Publicação e README

**Files:**
- Modify: `src/FpsCounter/FpsCounter.csproj` (`<AssemblyName>FpsCounter</AssemblyName>`, `<Product>Contador de FPS</Product>`, `<Version>1.0.0</Version>`)
- Create: `README.md`, `publish.ps1`

- [ ] **Step 1: `publish.ps1`** — `dotnet publish src/FpsCounter -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist`.
- [ ] **Step 2: Rodar** — esperado: `dist/FpsCounter.exe` existe.
- [ ] **Step 3: README em português** — o que é; como abrir (aceitar o pedido de administrador e por quê); atalho; configurações; limitação de tela cheia exclusiva (usar "janela sem bordas"); funciona com anti-cheat porque não injeta nada; como compilar.
- [ ] **Step 4: Verificação final** — `dotnet test` PASS; abrir `dist/FpsCounter.exe` e repetir a verificação manual da Task 6 (passos principais).
