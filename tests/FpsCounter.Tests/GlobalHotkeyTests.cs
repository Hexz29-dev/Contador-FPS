using System.Runtime.ExceptionServices;
using System.Windows.Input;
using FpsCounter.Overlay;

namespace FpsCounter.Tests;

/// <summary>Suspender/retomar o atalho global com RegisterHotKey de verdade (combinação incomum).</summary>
public class GlobalHotkeyTests
{
    private const ModifierKeys Mods = ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift;
    private const Key TestKey = Key.F23;
    private const Key OtherKey = Key.F22;

    [Fact]
    public void Suspend_releases_and_resume_reregisters()
    {
        RunSta(() =>
        {
            using var hotkey = new GlobalHotkey();
            using var probe = new GlobalHotkey(); // outro "programa" tentando a mesma combinação

            Assert.True(hotkey.Register(Mods, TestKey));
            Assert.False(probe.Register(Mods, TestKey)); // ocupado

            hotkey.Suspend();
            Assert.True(hotkey.IsSuspended);
            Assert.True(probe.Register(Mods, TestKey)); // liberado enquanto suspenso
            probe.Register(Mods, OtherKey);             // devolve F23

            // Registrar suspenso só testa a disponibilidade, sem prender a combinação.
            Assert.True(hotkey.Register(Mods, TestKey));
            Assert.True(probe.Register(Mods, TestKey));
            Assert.False(hotkey.Register(Mods, TestKey)); // agora está com o "outro programa"
            probe.Register(Mods, OtherKey);

            Assert.True(hotkey.Resume());
            Assert.False(hotkey.IsSuspended);
            Assert.False(probe.Register(Mods, TestKey)); // voltou a valer
        });
    }

    private static void RunSta(Action action)
    {
        ExceptionDispatchInfo? error = null;
        var t = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        error?.Throw();
    }
}
