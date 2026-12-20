# Pizza Agent POC

Proof of concept of a vertical agent that takes pizza orders by chat, with a local language model. The model understands the customer and asks for functions; the code owns the menu, the prices, the summary and the order. The full definition of the POC (in Spanish) is in [docs/poc-agente-pizza.md](docs/poc-agente-pizza.md).

Not included yet: reminders and expiration of inactive orders, changes to confirmed orders, and WhatsApp.

## Requirements

- .NET SDK 10.0.400 or a later 10.0 feature band
- Docker with Compose
- [Ollama](https://ollama.com) with the model: `ollama pull qwen2.5:7b`

## Run it

1. Create your local settings and choose a password in `.env`. Letters and digits only, because it is also used inside a connection string.

   ```bash
   cp .env.example .env
   ```

2. Start the database. Compose starts PostgreSQL, applies the migrations, loads the sample data, and leaves only PostgreSQL running. The first run builds the migrations image and takes a few minutes.

   ```bash
   docker compose up -d
   ```

3. Give the API its connection string, with the password and port of your `.env`. It is stored in User Secrets, outside the repository.

   ```bash
   dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=pizza_agent;Username=pizza;Password=<your password>" --project src/PizzaAgent.Api
   ```

4. Run the API and open <http://localhost:5090/scalar>.

   ```bash
   dotnet run --project src/PizzaAgent.Api
   ```

5. In another terminal, talk to the agent (in Spanish).

   ```bash
   dotnet run --project src/PizzaAgent.Console
   ```

   Share a location with `/ubicacion 4.81 -75.69`, start over with `/nueva` and leave with `/salir`. The console also announces the changes of status of your order.

Without a GPU the model is slow: the first reply can take more than a minute, because it loads the model.

To start again with an empty database, run `docker compose down -v` (this deletes all local orders) and then `docker compose up -d`.

## Try it

In Scalar, send this body to `POST /orders`:

```json
{
  "items": [
    { "optionId": "7c1e2f10-0000-0000-0000-000000000001", "quantity": 1, "notes": "no onions" },
    { "optionId": "7c1e2f10-0000-0000-0000-000000000009", "quantity": 1 }
  ],
  "customer": { "name": "Carlos", "phone": "+573001234567" },
  "address": "Calle 10 # 5-20, Pereira",
  "location": { "latitude": 4.81, "longitude": -75.69 },
  "confirmed": true
}
```

Copy the `id` of the response and send `{ "status": "preparing" }` to `PATCH /orders/{id}/status`. Sending `{ "status": "delivered" }` next answers `409 invalid_status_transition`, because the order has to be `on_the_way` first.

## Settings

In `src/PizzaAgent.Api/appsettings.json`, or as environment variables such as `Model__Name`:

| Setting | Default | Purpose |
|---|---|---|
| `Model:Endpoint` | `http://localhost:11434` | Address of Ollama |
| `Model:Name` | `qwen2.5:7b` | Model to use; it must support tools |
| `Model:TimeoutSeconds` | 300 | Limit of each call to the model. One message can need several calls |
| `Model:ContextTokens` | 8192 | Context size sent to Ollama |
| `Model:MaxOutputTokens` | 300 | Longest answer of the model |
| `Model:Temperature` | 0 | 0 gives the most repeatable answers |
| `Model:KeepAlive` | `30m` | How long Ollama keeps the model loaded |
| `Agent:MaxIterations` | 5 | Calls to the model allowed per message |
| `Agent:HistoryMessages` | 20 | Previous messages sent to the model |

The console reads `PIZZA_API_URL` (default `http://localhost:5090`) and `PIZZA_TIMEOUT_MINUTES` (default 30).

## Endpoints

| Endpoint | Purpose |
|---|---|
| `POST /chat` | Send a message to the agent: `{ conversationId?, message, location? }` |
| `GET /menu?category=` | Menu with prices and availability |
| `GET /menu/options/{optionId}/availability?quantity=` | Whether an option can be ordered |
| `POST /coverage/checks` | Restaurants that deliver to a location, nearest first |
| `POST /orders/quotes` | Total of an order without creating it |
| `POST /orders` | Create an order; requires `confirmed: true` |
| `GET /orders/{id}` | Order status |
| `POST /orders/{id}/cancellation` | Cancel while `confirmed` or `preparing` |
| `PATCH /orders/{id}/status` | Back-office: move the order to its next status |

Amounts are whole Colombian pesos (COP) and dates are UTC. In a quote without `restaurantId`, `deliveryFee` is `null` and `total` equals `subtotal`.

Errors are Problem Details (RFC 9457) with a stable `code`:

| Status | Codes |
|---|---|
| 400, 415 | `invalid_parameters` |
| 404 | `order_not_found`, `conversation_not_found`, `resource_not_found` (unknown route) |
| 405 | `method_not_allowed` |
| 409 | `order_not_modifiable`, `invalid_status_transition`, `conversation_busy` (one message at a time per conversation) |
| 422 | `product_not_found`, `option_unavailable`, `restaurant_not_found`, `delivery_zone_not_covered`, `confirmation_required` |
| 500 | `internal_error` |
| 503 | `model_unavailable` |
| 504 | `model_timeout` |

## Tests

```bash
dotnet test
```

The integration tests start their own temporary PostgreSQL container, so Docker must be running. They do not use the Compose database or Ollama: a scripted model takes its place.

## Project layout

```
src/PizzaAgent.Api/
  Agent/            conversation loop, functions of the model, order in progress
  Features/         one folder per use case: endpoint, request, response, validator, handler
  Domain/           business rules: pricing, status transitions, errors
  Infrastructure/   database, distance calculation, HTTP conventions, model client
  Configuration/    database, agent and OpenAPI setup
src/PizzaAgent.Console/   chat client
database/           sample data and the migrations image
tests/              unit and integration tests
```

## Change the database schema

After editing the entities in `src/PizzaAgent.Api/Infrastructure/Database`, with the connection string already set:

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/PizzaAgent.Api --output-dir Infrastructure/Database/Migrations
docker compose up -d --build
```
