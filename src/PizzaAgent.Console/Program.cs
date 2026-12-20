using System.Globalization;
using System.Text;
using PizzaAgent.ConsoleClient;

const string Help = "Comandos: /ubicacion <lat> <lon>, /nueva, /salir";

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;

var url = new Uri(Environment.GetEnvironmentVariable("PIZZA_API_URL") ?? "http://localhost:5090");
int timeoutMinutes = int.TryParse(Environment.GetEnvironmentVariable("PIZZA_TIMEOUT_MINUTES"), CultureInfo.InvariantCulture, out int minutes) && minutes > 0 ? minutes : 30;
using var http = new HttpClient { BaseAddress = url, Timeout = TimeSpan.FromMinutes(timeoutMinutes) };
using var stop = new CancellationTokenSource();
var api = new ChatApi(http);
var terminal = new Terminal();
var watcher = new OrderWatcher(api, terminal, TimeSpan.FromSeconds(5));
Task watching = watcher.RunAsync(stop.Token);

Guid? conversationId = null;
terminal.Write($"Pizzería ({url}). {Help}\nLa primera respuesta puede tardar más de un minuto mientras carga el modelo.\n");
while (true)
{
    terminal.Write("Tú: ");
    string? input = Console.ReadLine()?.Trim();
    if (input is null or "/salir")
    {
        break;
    }

    if (input.Length == 0)
    {
        continue;
    }

    if (input == "/nueva")
    {
        conversationId = null;
        watcher.Watch(null);
        terminal.Write("Conversación nueva.\n");
        continue;
    }

    ChatLocation? location = null;
    if (input.StartsWith('/'))
    {
        location = ParseLocation(input);
        if (location is null)
        {
            terminal.Write($"{Help}. Ejemplo: /ubicacion 4.81 -75.69\n");
            continue;
        }

        input = "Esta es mi ubicación.";
    }

    try
    {
        Task<ChatReply> pending = api.SendAsync(conversationId, input, location);
        TimeSpan elapsed = await terminal.WaitAsync(pending);
        ChatReply reply = await pending;
        conversationId = reply.ConversationId;
        watcher.Watch(reply.OrderId);
        terminal.Write($"Agente: {reply.Reply}\n({elapsed.TotalSeconds:0.0} s)\n\n");
    }
    catch (ChatApiException error)
    {
        terminal.Write($"[Error] {error.Message}\n");
    }
    catch (HttpRequestException)
    {
        terminal.Write($"[Error] No pude conectar con la API en {url}.\n");
    }
    catch (TaskCanceledException)
    {
        terminal.Write($"[Error] No hubo respuesta en {timeoutMinutes} minutos.\n");
    }
}

await stop.CancelAsync();
await watching.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

static ChatLocation? ParseLocation(string input) =>
    input.Split(' ', StringSplitOptions.RemoveEmptyEntries) is ["/ubicacion", var latitude, var longitude]
    && double.TryParse(latitude, NumberStyles.Float, CultureInfo.InvariantCulture, out double lat)
    && double.TryParse(longitude, NumberStyles.Float, CultureInfo.InvariantCulture, out double lon)
        ? new ChatLocation(lat, lon)
        : null;
