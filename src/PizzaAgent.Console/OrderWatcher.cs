namespace PizzaAgent.ConsoleClient;

/// <summary>Asks for the status of the last order every few seconds and announces its changes.</summary>
internal sealed class OrderWatcher(ChatApi api, Terminal terminal, TimeSpan interval)
{
    private sealed record Watched(Guid Id, string? Status);

    private volatile Watched? _order;

    public void Watch(Guid? orderId)
    {
        if (orderId != _order?.Id)
        {
            _order = orderId is { } id ? new Watched(id, null) : null;
        }
    }

    public async Task RunAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(interval);
        while (await timer.WaitForNextTickAsync(ct))
        {
            if (_order is not { } order || order.Status is "delivered" or "cancelled")
            {
                continue;
            }

            try
            {
                string status = await api.StatusAsync(order.Id, ct);

                // Skipped if the user started another conversation meanwhile.
                if (status != order.Status && Interlocked.CompareExchange(ref _order, order with { Status = status }, order) == order && order.Status is not null)
                {
                    terminal.Write($"[Aviso] {Describe(status)}\nTú: ");
                }
            }
            catch (HttpRequestException)
            {
                // The API may be restarting: the next tick asks again.
            }
        }
    }

    private static string Describe(string status) => status switch
    {
        "preparing" => "Tu pedido está en preparación.",
        "on_the_way" => "Tu pedido va en camino.",
        "delivered" => "¡Entregado! Gracias por tu pedido.",
        "cancelled" => "Tu pedido fue cancelado.",
        _ => $"Tu pedido cambió de estado: {status}.",
    };
}
