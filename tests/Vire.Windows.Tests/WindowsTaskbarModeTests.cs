using System.Collections.Concurrent;
using Microsoft.Win32;
using Xunit;

namespace Vire.Windows.Tests;

public sealed class WindowsTaskbarModeTests
{
    [Fact]
    public void WatchesWindowsModeWhenPersonalizeIsCreatedAndReplaced()
    {
        var path = $@"Software\Vire.TaskbarModeTests.{Guid.NewGuid():N}";
        using var root = Registry.CurrentUser.CreateSubKey(path);
        try
        {
            using var ui = new QueuedContext();
            var changes = new List<bool>();
            using var mode = new WindowsTaskbarMode(ui, changes.Add, path, fallbackPath: null);
            Assert.False(mode.IsLight);

            using (var personalize = root.CreateSubKey("Personalize"))
            {
                personalize.SetValue("SystemUsesLightTheme", 1);
                ui.Dispatch();
                Assert.True(mode.IsLight);
                Assert.Equal([true], changes);

                personalize.SetValue("AppsUseLightTheme", 0);
                ui.Dispatch();
                Assert.True(mode.IsLight);
                Assert.Equal([true], changes);
            }

            root.DeleteSubKey("Personalize");
            ui.Dispatch();
            Assert.True(mode.IsLight);

            using var replacement = root.CreateSubKey("Personalize");
            replacement.SetValue("SystemUsesLightTheme", 0);
            ui.Dispatch();
            Assert.False(mode.IsLight);
            Assert.Equal([true, false], changes);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(path);
        }
    }

    private sealed class QueuedContext : SynchronizationContext, IDisposable
    {
        private readonly BlockingCollection<Action> _callbacks = new();

        public override void Post(SendOrPostCallback d, object? state) => _callbacks.Add(() => d(state));

        internal void Dispatch()
        {
            Assert.True(_callbacks.TryTake(out var callback, TimeSpan.FromSeconds(5)),
                "The registry change did not reach the UI context.");
            callback();
        }

        public void Dispose() => _callbacks.Dispose();
    }
}
