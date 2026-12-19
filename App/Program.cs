using System;
using System.Threading;
using System.Windows;

namespace GhostDesktop;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        using var owner = new Mutex(true, @"Local\GhostDesktop-Boo-3bc31021", out bool first);
        using var recall = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GhostDesktop-Boo-Recall-3bc31021");
        if (!first)
        {
            recall.Set();
            return;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var pet = new PetWindow();
        var wait = ThreadPool.RegisterWaitForSingleObject(recall,
            (_, _) => app.Dispatcher.BeginInvoke(pet.Recall), null, Timeout.Infinite, false);
        try { app.Run(pet); }
        finally
        {
            wait.Unregister(null);
            owner.ReleaseMutex();
        }
    }
}
