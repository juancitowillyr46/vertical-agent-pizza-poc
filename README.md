# 🍕 Pizza Agent

[![api](https://github.com/juancitowillyr46/vertical-agent-pizza-poc/actions/workflows/api.yml/badge.svg?branch=main)](https://github.com/juancitowillyr46/vertical-agent-pizza-poc/actions/workflows/api.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white)
![Ollama](https://img.shields.io/badge/Ollama-qwen2.5%3A7b-000000?logo=ollama&logoColor=white)

**Un agente que toma pedidos de pizza por chat, en español y con un modelo de lenguaje que corre en tu propio equipo.**

El modelo entiende al cliente; el código se encarga de todo lo que no puede fallar: el menú, los precios, el resumen y el pedido.

```text
🧑 Cambia la limonada por un agua

🤖 Perfecto, ya cambiamos la limonada por un agua. Tu pedido ahora incluye
   una Pepperoni mediana y un agua. ¿Estás listo para confirmar el pedido?

   Resumen de tu pedido:
   - 1 x Pepperoni Pizza - Medium: $28.000
   - 1 x Water - 600 ml: $4.000
   Subtotal: $32.000
   Domicilio desde Centro: $4.000
   Total: $36.000
   Entrega: Iván Mora, 3015550105, Avenida 30 # 14-22
   ¿Lo confirmas?
```

<sub>Fragmento de una prueba real con <code>qwen2.5:7b</code> y datos ficticios. El resumen lo escribe el código, no el modelo.</sub>

## 🎯 ¿Funcionó?

Sí. Esta prueba de concepto está **concluida**: se puede construir el agente con un modelo local, siempre que el código compruebe lo que el modelo guarda y dice.

| Qué se midió | Resultado |
|---|---|
| Conversaciones completas bien resueltas | **9 de 10** (la meta era 8) |
| Las mismas situaciones con otras frases | 3 de 4 |
| Precios o productos inventados en los pedidos de esa ronda | **0** |
| Espera por mensaje, solo con CPU | 34 s de mediana, 112 s el más lento |

El 9 de 10 es algo optimista, porque las reglas se ajustaron con esos mismos casos. Para usarlo con clientes reales haría falta un modelo más rápido. Las pruebas, los fallos y las decisiones están en [el documento de la POC](docs/poc-agente-pizza.md).

## 🧠 Cómo funciona

```mermaid
flowchart LR
    C["Cliente<br/>(consola)"] -->|mensaje| A["API<br/>POST /chat"]
    A --> G["Agente"]
    G <-->|"propone una función"| M["Modelo local<br/>(Ollama)"]
    G -->|"valida y ejecuta"| F["Funciones<br/>del pedido"]
    F --> D[("PostgreSQL")]
    G -->|"respuesta y resumen"| C
```

| El modelo | El código |
|---|---|
| Entiende lo que pide el cliente | Guarda el menú, los precios y la cobertura |
| Propone qué función usar | Valida cada dato antes de guardarlo |
| Conversa | Calcula el total y escribe el resumen |
| | Crea el pedido solo si el cliente aceptó ese resumen |

Algunas cosas que el código no deja pasar:

- **Clientes y tamaños inventados:** solo se guarda lo que el cliente dijo.
- **Cambios a medias:** «cambia la limonada por un agua» también quita la limonada.
- **Promesas falsas:** si el modelo dice que confirmó algo y no es cierto, tiene que corregirlo.

## 🚀 Ponlo en marcha

**Necesitas**

- SDK de .NET 10.0.400 o una versión 10.0 posterior
- Docker con Compose
- [Ollama](https://ollama.com) con el modelo: `ollama pull qwen2.5:7b`

**Pasos**

1. Crea tu configuración local y elige una contraseña en `.env`. Usa solo letras y números, porque también va dentro de una cadena de conexión.

   ```bash
   cp .env.example .env
   ```

2. Inicia la base de datos. Compose arranca PostgreSQL, aplica las migraciones y carga los datos de ejemplo. La primera vez tarda unos minutos.

   ```bash
   docker compose up -d
   ```

3. Dale a la API su cadena de conexión, con la contraseña y el puerto de tu `.env`. Se guarda en User Secrets, fuera del repositorio.

   ```bash
   dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=pizza_agent;Username=pizza;Password=<tu contraseña>" --project src/PizzaAgent.Api
   ```

4. Inicia la API. La documentación interactiva queda en <http://localhost:5090/scalar>.

   ```bash
   dotnet run --project src/PizzaAgent.Api
   ```

5. En otra terminal, habla con el agente.

   ```bash
   dotnet run --project src/PizzaAgent.Console
   ```

> [!NOTE]
> Sin GPU el modelo es lento: la primera respuesta puede tardar más de un minuto, porque tiene que cargarlo.

## 💬 Haz tu primer pedido

Escribe esto en la consola, línea por línea:

```text
Quiero una pepperoni grande sin cebolla y una limonada
/ubicacion 4.81 -75.69
Soy Carlos, 3001234567, Calle 10 # 5-20
Sí, confirmo
```

| Comando | Qué hace |
|---|---|
| `/ubicacion <lat> <lon>` | Comparte tu ubicación para comprobar la cobertura |
| `/nueva` | Empieza otra conversación |
| `/salir` | Cierra la consola |

La consola también avisa cuando tu pedido cambia de estado. Para verlo, busca el `id` del último pedido:

```bash
docker compose exec postgres psql -U pizza -d pizza_agent -c "select id, status from orders order by created_at desc limit 1"
```

Después, envía `{ "status": "preparing" }` a `PATCH /orders/{id}/status` desde Scalar.

<details>
<summary><b>Crear un pedido sin el agente</b></summary>

En Scalar, envía esto a `POST /orders`. La respuesta trae el `id` del pedido:

```json
{
  "items": [
    { "optionId": "7c1e2f10-0000-0000-0000-000000000001", "quantity": 1, "notes": "sin cebolla" },
    { "optionId": "7c1e2f10-0000-0000-0000-000000000009", "quantity": 1 }
  ],
  "customer": { "name": "Carlos", "phone": "+573001234567" },
  "address": "Calle 10 # 5-20, Pereira",
  "location": { "latitude": 4.81, "longitude": -75.69 },
  "confirmed": true
}
```

Los estados van en orden: pasar de `preparing` a `delivered` responde `409 invalid_status_transition`, porque antes tiene que estar `on_the_way`.

</details>

<details>
<summary><b>Empezar con la base de datos vacía</b></summary>

El primer comando **borra todos los pedidos locales**:

```bash
docker compose down -v
docker compose up -d
```

</details>

## 📚 Referencia

<details>
<summary><b>Endpoints y errores</b></summary>

| Endpoint | Para qué sirve |
|---|---|
| `POST /chat` | Enviar un mensaje al agente: `{ conversationId?, message, location? }` |
| `GET /menu?category=` | Menú con precios y disponibilidad |
| `GET /menu/options/{optionId}/availability?quantity=` | Saber si una opción se puede pedir |
| `POST /coverage/checks` | Restaurantes que llegan a una ubicación, del más cercano al más lejano |
| `POST /orders/quotes` | Total de un pedido sin crearlo |
| `POST /orders` | Crear un pedido; exige `confirmed: true` |
| `GET /orders/{id}` | Estado del pedido |
| `POST /orders/{id}/cancellation` | Cancelar mientras esté `confirmed` o `preparing` |
| `PATCH /orders/{id}/status` | Uso interno: pasar el pedido al siguiente estado |

Los importes son pesos colombianos enteros (COP) y las fechas van en UTC. En una cotización sin `restaurantId`, `deliveryFee` es `null` y `total` es igual a `subtotal`.

Los errores usan Problem Details (RFC 9457) con un `code` estable:

| Estado | Códigos |
|---|---|
| 400, 415 | `invalid_parameters` |
| 404 | `order_not_found`, `conversation_not_found`, `resource_not_found` (ruta desconocida) |
| 405 | `method_not_allowed` |
| 409 | `order_not_modifiable`, `invalid_status_transition`, `conversation_busy` (un mensaje a la vez por conversación) |
| 422 | `product_not_found`, `option_unavailable`, `restaurant_not_found`, `delivery_zone_not_covered`, `confirmation_required` |
| 500 | `internal_error` |
| 503 | `model_unavailable` |
| 504 | `model_timeout` |

</details>

<details>
<summary><b>Configuración</b></summary>

En `src/PizzaAgent.Api/appsettings.json`, o como variables de entorno del tipo `Model__Name`:

| Ajuste | Valor inicial | Para qué sirve |
|---|---|---|
| `Model:Endpoint` | `http://localhost:11434` | Dirección de Ollama |
| `Model:Name` | `qwen2.5:7b` | Modelo que se usa; tiene que admitir funciones (tools) |
| `Model:TimeoutSeconds` | 300 | Límite de cada llamada al modelo. Un mensaje puede necesitar varias |
| `Model:ContextTokens` | 8192 | Tamaño del contexto que se pide a Ollama |
| `Model:MaxOutputTokens` | 300 | Respuesta más larga del modelo |
| `Model:Temperature` | 0 | Con 0, las respuestas varían lo menos posible |
| `Model:KeepAlive` | `30m` | Cuánto tiempo mantiene Ollama el modelo cargado |
| `Agent:MaxIterations` | 5 | Llamadas al modelo permitidas por mensaje |
| `Agent:HistoryMessages` | 20 | Mensajes anteriores que recibe el modelo |

La consola lee `PIZZA_API_URL` (por defecto `http://localhost:5090`) y `PIZZA_TIMEOUT_MINUTES` (por defecto 30).

</details>

<details>
<summary><b>Estructura del proyecto</b></summary>

```text
src/PizzaAgent.Api/
  Agent/            conversación, funciones del modelo y pedido en curso
  Features/         una carpeta por caso de uso: endpoint, request, response, validador y handler
  Domain/           reglas del negocio: precios, cambios de estado y errores
  Infrastructure/   base de datos, distancias, convenciones HTTP y cliente del modelo
  Configuration/    configuración de la base de datos, el agente y OpenAPI
src/PizzaAgent.Console/   cliente de chat
database/           datos de ejemplo e imagen de las migraciones
tests/              pruebas unitarias y de integración
```

</details>

<details>
<summary><b>Cambiar el esquema de la base de datos</b></summary>

Después de editar las entidades de `src/PizzaAgent.Api/Infrastructure/Database`, y con la cadena de conexión ya configurada:

```bash
dotnet tool restore
dotnet ef migrations add <Nombre> --project src/PizzaAgent.Api --output-dir Infrastructure/Database/Migrations
docker compose up -d --build
```

</details>

## 🧪 Pruebas

```bash
dotnet test
```

Las pruebas de integración crean su propio PostgreSQL temporal, así que Docker tiene que estar en marcha. No usan Ollama: un modelo simulado ocupa su lugar.

## 🚧 Fuera del alcance

La POC terminó sin recordatorios ni caducidad de pedidos inactivos, sin cambios en pedidos ya confirmados y sin WhatsApp.
