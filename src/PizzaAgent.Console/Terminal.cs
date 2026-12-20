using System.Diagnostics;

namespace PizzaAgent.ConsoleClient;

/// <summary>Writes one thing at a time, so order notices and the waiting indicator do not mix.</summary>
internal sealed class Terminal
{
    private readonly Lock _lock = new();

    public void Write(string text)
    {
        lock (_lock)
        {
            ClearLine();
            Console.Write(text);
        }
    }

    /// <summary>Shows the elapsed seconds until the work ends, and returns how long it took.</summary>
    public async Task<TimeSpan> WaitAsync(Task work)
    {
        long start = Stopwatch.GetTimestamp();
        while (await Task.WhenAny(work, Task.Delay(1000)) != work)
        {
            if (!Console.IsOutputRedirected)
            {
                Write($"Escribiendo... {Stopwatch.GetElapsedTime(start).TotalSeconds:0} s");
            }
        }

        Write("");
        return Stopwatch.GetElapsedTime(start);
    }

    private static void ClearLine()
    {
        if (!Console.IsOutputRedirected)
        {
            Console.Write($"\r{new string(' ', 30)}\r");
        }
    }
}
