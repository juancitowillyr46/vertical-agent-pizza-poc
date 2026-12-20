# POC: agente vertical para pedir pizza

Creado: 2026-12-19
Estado: concluida el 2026-12-20

## Propósito
Aprender cómo funciona un agente vertical construyendo uno pequeño. Es un ejercicio de aprendizaje, no una idea de negocio validada. La rentabilidad se revisa después, si se decide.

## Qué es una POC (resumen)
Versión mínima para responder una sola pregunta: ¿es técnicamente posible? No es prototipo (cómo se ve) ni MVP (alguien lo usa y paga).

## Pregunta de la POC (reformulada el 2026-12-19: el foco es el agente, no el modelo)
¿Se puede construir un agente vertical que tome un pedido de pizza completo por chat, usando funciones sobre un menú y reglas del negocio, sin inventar productos ni precios, funcionando con un modelo local (Ollama) como medio de prueba?

Nota: el objetivo es validar el agente y su flujo, no evaluar un modelo. El modelo es un componente intercambiable; Qwen2.5 7B se usa por ser gratis y local.

## Criterio de éxito (confirmado el 2026-12-20)
- Completa correctamente 8 de 10 conversaciones de prueba.
- Al menos 3 de las 10 son casos difíciles (ver lista abajo).
- Cero precios o productos inventados en el pedido final.
- Si el modelo local falla en un caso, se anota si el fallo es del modelo o del diseño del agente (instrucciones, funciones, validaciones); solo cuenta contra el agente el segundo tipo.

## Reparto de responsabilidades
| El modelo | El código |
|---|---|
| Entender lenguaje natural | Guardar menú y precios |
| Decidir el siguiente paso (preguntar, consultar, crear) | Validar que el producto existe y está disponible |
| Conversar y confirmar | Calcular el total |
| | Crear el pedido en la base de datos |

## Alcance de la V1
Incluye:
- Menú de ejemplo (10–15 productos, tamaños, precios, extras).
- Tomar pedido, pedir lo que falta, confirmar, guardar.
- Consultar estado del pedido.
- Varios establecimientos ficticios, cada uno con coordenadas y radio de cobertura (distancia con Haversine).
- Cambio de estados simulado desde Scalar o curl (back-office); el cliente ve el estado por consola.

Fuera del alcance (por ahora): WhatsApp (etapa siguiente, ver sección WhatsApp), pagos, despliegue, pedidos en tienda, repartidores reales. El menú es el mismo en todos los establecimientos.

## Supuestos y riesgos técnicos
Riesgo principal (probar primero):
- Fiabilidad de Qwen2.5 7B al llamar funciones: puede elegir mal la función, llenar mal los parámetros o inventar productos y precios.

Otros riesgos:
- Español menos fino que en modelos grandes.
- Lentitud si el equipo no tiene GPU.
- Pedidos largos o cambios a mitad de conversación.

Mitigaciones: instrucciones cortas, pocas funciones con parámetros simples, validación de todo en el código y total calculado siempre por el código.

Supuestos:
- Ollama corre bien en el equipo disponible.
- El tool calling de qwen2.5 en Ollama funciona con la librería elegida.

## Stack decidido
- .NET 10, minimal API, vertical slices.
- Postgres (o Supabase).
- Modelo: Ollama con qwen2.5:7b. Interfaz del modelo aislada para poder cambiar a GPT u otro (p. ej. Microsoft.Extensions.AI).
- Interfaz inicial: consola o chat web simple.
- Documentación y pruebas de la API: OpenAPI integrado de .NET 10 + Scalar (reemplaza a Swagger UI).
- Despliegue: local. Si se publica sin VPS, usar una API de modelo con capa gratuita (verificar límites) o túnel al equipo local.

## Arquitectura (propuesta, ajustable)

### Componentes
```
Cliente (consola / chat web)
        |
        v
API .NET 10 (minimal API)  -- endpoint POST /chat
        |
        v
Orquestador del agente  <----->  Modelo (Ollama, qwen2.5:7b)
        |                         detrás de una interfaz (IChatClient)
        v
Slices / funciones (tools)
        |
        v
Postgres (menú, pedidos)
```

### Flujo de un mensaje
1. El cliente envía un mensaje a /chat con el id de la conversación.
2. El orquestador carga el historial y lo envía al modelo con las instrucciones y la lista de funciones disponibles.
3. Si el modelo pide una función, el orquestador ejecuta la slice correspondiente, valida los parámetros y devuelve el resultado al modelo.
4. Se repite hasta que el modelo responda con texto (con un límite de iteraciones para evitar bucles).
5. La respuesta vuelve al cliente y se registran los mensajes y las llamadas a funciones.

### Principios
- El modelo nunca escribe en la base de datos: solo pide funciones.
- Cada slice valida sus entradas y devuelve errores claros que el modelo pueda entender.
- El total lo calcula siempre el código.
- CreateOrder solo se ejecuta después de una confirmación explícita del cliente sobre el resumen.
- El modelo está aislado detrás de una interfaz para poder cambiar de Qwen a GPT u otro cambiando configuración (candidato: Microsoft.Extensions.AI; verificar compatibilidad con .NET 10 y Ollama).
- Se registra cada llamada a función (nombre, parámetros, resultado) para alimentar el registro de pruebas.

### Estructura de carpetas (vertical slices)
```
src/PizzaAgent.Api/
  Program.cs
  Agent/
    AgentService.cs        (loop: model <-> tools)
    SystemPrompt.cs
    ConversationStore.cs
  Features/
    Menu/
      GetMenu/
      CheckAvailability/
    Coverage/
      CheckDeliveryCoverage/
    Orders/
      CalculateTotal/
      CreateOrder/
      GetOrderStatus/
      CancelOrder/
      UpdateOrder/
      UpdateOrderStatus/   (back-office, no es función del agente)
  Infrastructure/
    Database/
    Geo/                   (DistanceCalculator: Haversine)
    Jobs/                  (expiración de borradores por inactividad)
    Models/                (Ollama / other providers configuration)
tests/
  Cases/                   (test conversations and results)
```

Contenido de una slice (ejemplo con CreateOrder):
```
Features/Orders/CreateOrder/
  CreateOrderRequest.cs    (record de entrada)
  CreateOrderResponse.cs   (record de salida)
  CreateOrderValidator.cs  (validación de entrada y reglas)
  CreateOrderHandler.cs    (lógica del caso de uso)
  CreateOrderEndpoint.cs   (mapeo HTTP, opcional)
  CreateOrderTool.cs       (descripción de la función para el modelo)
```

### Modelo de datos (PostgreSQL, propuesta)

Reglas:
- Tablas y columnas en inglés, snake_case, tablas en plural.
- Ids: uuid con gen_random_uuid().
- Fechas: timestamptz (se guardan en UTC).
- Dinero: integer en pesos (COP), con check >= 0.
- Estados: text con check (más fácil de migrar que un enum nativo).
- order_items guarda una copia (snapshot) del nombre y del precio al momento del pedido, para que cambiar el menú no altere pedidos antiguos.
- El total se guarda en orders, pero lo calcula siempre el código.
- Para la POC el cliente va dentro de orders (sin tabla customers).
- Acceso a datos: EF Core con Npgsql y migraciones, o Dapper (decidir al crear el proyecto).

Relaciones:
```
products 1 ── N product_options
restaurants 1 ── N orders
orders 1 ── N order_status_history
conversations 1 ── N messages
conversations 1 ── N tool_calls
conversations 1 ── N orders      (un pedido nace en una conversación)
orders 1 ── N order_items
product_options 1 ── N order_items
products (combo) 1 ── N combo_items
product_options (component) 1 ── N combo_items
```

Esquema:
```sql
create table products (
  id uuid primary key default gen_random_uuid(),
  name text not null unique,
  category text not null,
  kind text not null default 'item' check (kind in ('item','combo')),
  is_active boolean not null default true
);

create table product_options (
  id uuid primary key default gen_random_uuid(),
  product_id uuid not null references products(id),
  label text not null,                       -- "Medium", "Large", "400 ml"
  price integer not null check (price >= 0),
  is_available boolean not null default true,
  unique (product_id, label)
);

create table combo_items (
  id uuid primary key default gen_random_uuid(),
  combo_product_id uuid not null references products(id),   -- product with kind = 'combo'
  option_id uuid not null references product_options(id),   -- component (e.g. Pepperoni Large)
  quantity integer not null check (quantity > 0),
  unique (combo_product_id, option_id)
);

create table restaurants (
  id uuid primary key default gen_random_uuid(),
  name text not null unique,
  latitude double precision not null check (latitude between -90 and 90),
  longitude double precision not null check (longitude between -180 and 180),
  delivery_radius_km numeric(6,2) not null check (delivery_radius_km > 0),
  delivery_fee integer not null check (delivery_fee >= 0),
  is_active boolean not null default true
);

create table conversations (
  id uuid primary key default gen_random_uuid(),
  status text not null default 'active' check (status in ('active','expired','closed')),
  last_activity_at timestamptz not null default now(),
  created_at timestamptz not null default now()
);

create table messages (
  id uuid primary key default gen_random_uuid(),
  conversation_id uuid not null references conversations(id),
  role text not null check (role in ('system','user','assistant','tool')),
  content text not null,
  created_at timestamptz not null default now()
);

create table tool_calls (
  id uuid primary key default gen_random_uuid(),
  conversation_id uuid not null references conversations(id),
  tool_name text not null,
  arguments jsonb not null,
  result jsonb,
  is_error boolean not null default false,
  duration_ms integer,
  created_at timestamptz not null default now()
);

create table orders (
  id uuid primary key default gen_random_uuid(),
  conversation_id uuid references conversations(id),
  customer_name text not null,
  customer_phone text not null,
  address text not null,
  restaurant_id uuid not null references restaurants(id),
  delivery_latitude double precision not null,
  delivery_longitude double precision not null,
  distance_km numeric(6,2) not null,
  status text not null check (status in
    ('draft','confirmed','preparing','on_the_way','delivered','cancelled')),
  subtotal integer not null check (subtotal >= 0),
  delivery_fee integer not null check (delivery_fee >= 0),
  total integer not null check (total >= 0),
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table order_items (
  id uuid primary key default gen_random_uuid(),
  order_id uuid not null references orders(id) on delete cascade,
  option_id uuid not null references product_options(id),
  product_name text not null,                -- snapshot
  option_label text not null,                -- snapshot
  quantity integer not null check (quantity > 0),
  unit_price integer not null check (unit_price >= 0),  -- snapshot
  notes text,
  contents jsonb                             -- snapshot of combo components (null if not a combo)
);

create table order_status_history (
  id uuid primary key default gen_random_uuid(),
  order_id uuid not null references orders(id) on delete cascade,
  status text not null,
  changed_at timestamptz not null default now()
);

create index ix_status_history_order on order_status_history (order_id, changed_at);
create index ix_messages_conversation on messages (conversation_id, created_at);
create index ix_tool_calls_conversation on tool_calls (conversation_id, created_at);
create index ix_orders_status on orders (status);
create index ix_orders_created_at on orders (created_at);
create index ix_order_items_order on order_items (order_id);
```

Notas:
- product_options son las variantes vendibles de un producto (tamaño o presentación): el cliente elige una. Los extras (p. ej. queso adicional) no van aquí en la V1: se manejan como producto aparte (category = 'extra') o como notas del ítem.
- tool_calls alimenta el registro de pruebas: qué función pidió el modelo, con qué parámetros y qué devolvió.
- El estado draft es opcional: en la V1, CreateOrder puede crear el pedido directamente como confirmed tras la confirmación del cliente.
- Seed: 10–15 productos con sus opciones y 3–4 establecimientos ficticios con coordenadas y radios distintos, p. ej. 3 km, 5 km, 10 km y 100 km (paso 2 del plan).

Combos (V1: combos fijos):
- "Menú" es todo el catálogo; un combo es un tipo de producto (kind = 'combo') dentro del menú, compuesto por otros ítems.
- Un combo tiene una sola opción ("Standard") con su precio propio (no es la suma de sus partes) y sus componentes en combo_items.
- Un combo está disponible solo si todos sus componentes lo están (lo calcula el código).
- En order_items, el combo se guarda como una línea; contents guarda el detalle de componentes para la cocina.
- Fuera de la V1: combos con elección (p. ej. "cualquier pizza grande + bebida"). Pediría slots de elección y es un buen caso para el agente.

Ejemplo de datos (precios en COP):

products
| name | category | kind |
|---|---|---|
| Pepperoni Pizza | pizza | item |
| Margherita Pizza | pizza | item |
| Garlic Bread | side | item |
| Cola | drink | item |
| Pepperoni Combo | combo | combo |
| Family Combo | combo | combo |

product_options
| product | label | price |
|---|---|---|
| Pepperoni Pizza | Medium | 28000 |
| Pepperoni Pizza | Large | 38000 |
| Margherita Pizza | Medium | 24000 |
| Margherita Pizza | Large | 34000 |
| Garlic Bread | Standard | 9000 |
| Cola | 400 ml | 5000 |
| Cola | 1.5 L | 8000 |
| Pepperoni Combo | Standard | 40000 |
| Family Combo | Standard | 78000 |

combo_items
| combo | component | quantity |
|---|---|---|
| Pepperoni Combo | Pepperoni Pizza Large | 1 |
| Pepperoni Combo | Cola 400 ml | 1 |
| Family Combo | Pepperoni Pizza Large | 1 |
| Family Combo | Margherita Pizza Large | 1 |
| Family Combo | Garlic Bread Standard | 1 |
| Family Combo | Cola 1.5 L | 1 |

Ahorro (se calcula, no se guarda): Pepperoni Combo = 43000 por separado vs 40000 (ahorra 3000); Family Combo = 89000 vs 78000 (ahorra 11000).

## Contratos y convenciones de la API (propuesta)

Reemplaza la propuesta anterior de "envelope" (ok/data/error). Se sigue el estándar habitual de la industria: el éxito devuelve el recurso con su código HTTP, y los errores usan ProblemDetails.

### Convenciones generales
- Todo el contrato de la API en inglés: rutas, campos, códigos de error, estados y mensajes de error. El texto que lee el cliente final lo redacta el modelo en español.
- Rutas orientadas a recursos, sustantivos en plural y en minúsculas (kebab-case si hay varias palabras).
- JSON en camelCase.
- Dinero: enteros en pesos colombianos (COP), sin decimales. Campos con sufijo claro (subtotal, deliveryFee, total).
- Fechas: ISO 8601 en UTC.
- Ids: texto (GUID).
- Cada slice define sus propios Request y Response (records); no se comparten DTOs entre slices.
- Sin versionado de API en la POC.

### Respuestas exitosas
- 200 OK: consulta o acción exitosa, con el recurso en el cuerpo.
- 201 Created: recurso creado, con el recurso en el cuerpo y la cabecera Location.
- 204 No Content: sin cuerpo.
- No se envuelve el cuerpo en otro objeto.

### Errores: ProblemDetails (RFC 9457)
Content-Type: application/problem+json. Campos estándar: type, title, status, detail, instance. Extensiones propias:
- `code`: código de error estable en snake_case (ver lista).
- `errors`: solo en errores de validación (formato de validación de ASP.NET Core).

Ejemplo:
```json
{
  "type": "https://httpstatuses.com/422",
  "title": "Product not found",
  "status": 422,
  "detail": "There is no product named 'hawaiian pizza'. Available options: margherita, pepperoni, four-cheese.",
  "code": "product_not_found"
}
```
Se escribe `detail` pensando en que el modelo debe poder corregirse (incluye opciones válidas cuando aplica).

Códigos HTTP:
- 400: validación de entrada (formato, campos faltantes).
- 404: recurso inexistente (p. ej. pedido).
- 409: el estado actual no permite la acción (p. ej. pedido ya en camino).
- 422: regla de negocio incumplida (producto no existe, opción agotada, zona sin cobertura, falta confirmación).

Códigos de error (`code`) iniciales: invalid_parameters, product_not_found, option_unavailable, delivery_zone_not_covered, order_not_found, order_not_modifiable, confirmation_required, invalid_status_transition.

En .NET: AddProblemDetails() y TypedResults.Problem / TypedResults.ValidationProblem; el extension `code` se agrega vía extensions.

### Estados del pedido
draft, confirmed, preparing, on_the_way, delivered, cancelled.

### Contrato de /chat
- POST /chat
- Request: { conversationId?, message, location?{ latitude, longitude } } (la ubicación va como campo aparte, no dentro del texto)
- Response 200: { conversationId, reply, orderId? }

### Endpoints y contratos de las funciones
| Función (slice) | Endpoint | Entrada | Respuesta |
|---|---|---|---|
| GetMenu | GET /menu?category= | category? | 200: { items[{ id, name, category, kind, options[{ id, label, price, available }], includes[{ name, quantity }]? }] } (includes solo en combos) |
| CheckAvailability | GET /menu/options/{optionId}/availability?quantity= | optionId, quantity | 200: { available } |
| CalculateTotal | POST /orders/quotes | items[{ optionId, quantity, notes? }], restaurantId? | 200: { lines[], subtotal, deliveryFee, total } |
| CreateOrder | POST /orders | items, customer{ name, phone }, address, location{ latitude, longitude }, confirmed (el restaurante lo asigna el código y vuelve a validar la cobertura) | 201: { id, total, status } |
| GetOrderStatus | GET /orders/{id} | id | 200: { id, status, estimatedMinutes? } |
| UpdateOrder | PATCH /orders/{id} | id, changes | 200: { id, status } |
| CancelOrder | POST /orders/{id}/cancellation | id | 200: { id, status } |
| CheckDeliveryCoverage | POST /coverage/checks | location{ latitude, longitude } | 200: { covered, restaurants[{ id, name, distanceKm, deliveryFee }] } ordenados por distancia; 422 delivery_zone_not_covered si ninguno cubre |
| UpdateOrderStatus (back-office, no es función del agente) | PATCH /orders/{id}/status | status | 200: { id, status }; 409 invalid_status_transition |

Reglas:
- CreateOrder responde 422 con code `confirmation_required` si `confirmed` no es true.
- Un pedido que ya no admite cambios responde 409 con code `order_not_modifiable`.

### Ejemplos de contratos

POST /orders (request)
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

201 Created, cabecera Location: /orders/{id}
```json
{
  "id": "5b9f8a44-0000-0000-0000-0000000000aa",
  "status": "confirmed",
  "restaurant": { "id": "c2a1e9d0-0000-0000-0000-000000000001", "name": "Centro", "distanceKm": 2.3 },
  "lines": [
    { "optionId": "7c1e2f10-0000-0000-0000-000000000001", "name": "Pepperoni - Large", "quantity": 1, "unitPrice": 38000, "notes": "no onions" },
    { "optionId": "7c1e2f10-0000-0000-0000-000000000009", "name": "Cola 400 ml", "quantity": 1, "unitPrice": 5000 }
  ],
  "subtotal": 43000,
  "deliveryFee": 4000,
  "total": 47000,
  "createdAt": "2026-12-19T21:30:00Z"
}
```

422 Unprocessable Entity (application/problem+json), falta confirmación
```json
{
  "type": "https://httpstatuses.com/422",
  "title": "Confirmation required",
  "status": 422,
  "detail": "The customer has not confirmed the order summary. Show the summary and total, and ask for confirmation before creating the order.",
  "code": "confirmation_required"
}
```

400 Bad Request (validación), con errors
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "items": ["At least one item is required."],
    "customer.phone": ["Phone number is not valid."]
  },
  "code": "invalid_parameters"
}
```

Records de C# de la slice
```csharp
public sealed record CreateOrderRequest(
    IReadOnlyList<OrderItemRequest> Items,
    CustomerRequest Customer,
    string Address,
    LocationRequest Location,
    bool Confirmed);

public sealed record OrderItemRequest(string OptionId, int Quantity, string? Notes);
public sealed record CustomerRequest(string Name, string Phone);
public sealed record LocationRequest(double Latitude, double Longitude);

public sealed record CreateOrderResponse(
    string Id,
    string Status,
    RestaurantResponse Restaurant,
    IReadOnlyList<OrderLineResponse> Lines,
    int Subtotal,
    int DeliveryFee,
    int Total,
    DateTime CreatedAt);

public sealed record RestaurantResponse(string Id, string Name, double DistanceKm);

public sealed record OrderLineResponse(
    string OptionId, string Name, int Quantity, int UnitPrice, string? Notes);
```

### Cómo se entrega el resultado al modelo
- El orquestador llama la función en memoria (sin HTTP).
- Éxito: se entrega el cuerpo de la respuesta serializado como JSON.
- Error: se entrega el ProblemDetails serializado (title, detail, code), para que el modelo pueda corregir y reintentar.
- El endpoint HTTP de cada slice es opcional: sirve para probarla sin el modelo (paso 4, con Scalar) y para un futuro panel. Solo /chat lo usa el cliente.

## Funciones del agente
### Decisión del 2026-12-19: 5 funciones y borrador en el servidor
Reemplaza, para el modelo, la lista de 8 funciones de más abajo. Las slices siguen existiendo y el código las usa por dentro.

| Función | Parámetros | Efecto |
|---|---|---|
| set_item | product, size?, quantity, notes? | Agrega, cambia o quita (cantidad 0) un producto del borrador |
| set_customer | name?, phone?, address? | Guarda los datos del cliente |
| confirm_order | ninguno | Crea el pedido desde el borrador |
| get_order_status | ninguno | Estado del último pedido de la conversación |
| cancel_order | ninguno | Descarta el borrador; si no hay, cancela el último pedido |

- El pedido en curso vive en `conversations.draft` (jsonb). El modelo solo envía cambios.
- El menú va en las instrucciones. La cobertura la calcula el código cuando llega la ubicación.
- El código redacta el resumen y el total. El resumen acompaña a cada respuesta mientras el pedido esté completo, y solo se puede confirmar el último que vio el cliente.
- El código rechaza un producto que nadie mencionó en la conversación: el modelo tiende a cambiar lo que no existe por algo parecido.
- El código solo guarda el nombre, teléfono, dirección y tamaño que el cliente dijo. El modelo llegó a inventar un cliente entero y a elegir "grande" por su cuenta.
- "Cambia X por Y", "Y en vez de X" y "mejor grande" quitan el producto anterior: el modelo añade el nuevo y olvida quitar el otro.
- Si la ubicación no tiene cobertura y el modelo no lo dice, lo añade el código.
- Si el modelo dice que agregó, confirmó o canceló algo sin llamar a la función, inventa un importe o un avance del pedido, o escribe su propio "Resumen de tu pedido", se le pide corregirlo. Si insiste, el cliente recibe un texto fijo.
- Si el cliente nombra un producto del menú con un pedido en curso y el modelo no llama a ninguna función del pedido, se le pregunta una segunda vez con el pedido real delante.
- Un "sí" sin nada más después del resumen, una cancelación clara ("cancela el pedido") y las preguntas habituales por el estado los resuelve el código, sin el modelo. "Sí, pero..." lo interpreta el modelo.
- El historial que recibe el modelo incluye las funciones que llamó y no incluye los resúmenes.

### Diseño inicial (8 funciones)
Cada función es un caso de uso (una slice). No es lo mismo que un endpoint: contiene la lógica y devuelve un resultado; el endpoint solo la expone por HTTP.
- GetMenu
- CheckAvailability
- CalculateTotal
- CreateOrder
- GetOrderStatus
- UpdateOrder
- CancelOrder
- CheckDeliveryCoverage

UpdateOrderStatus no es función del agente: es un endpoint de back-office que simula al establecimiento y al repartidor. El modelo solo consulta el estado, nunca lo cambia.

## Flujo del agente
### Diagrama de flujo
```mermaid
flowchart TD
    A(["Customer message"]) --> B["Check coverage<br/>customer shares location"]
    B -->|covered| C["Build the order<br/>menu and availability"]
    B -->|not covered| X["Out of coverage<br/>explain and end"]
    C --> D["Show summary<br/>items, delivery fee, total"]
    D --> E{"Customer confirms?"}
    E -->|wants changes| C
    E -->|cancels or no reply| Y["Draft expires"]
    E -->|yes| F["Create order<br/>status confirmed"]
    F --> G["Track status<br/>customer asks or is notified"]
```

### Resumen en pasos
1. Mensaje del cliente.
2. Comprobar cobertura (el cliente comparte su ubicación). Si queda fuera de todos los establecimientos: se explica y termina.
3. Armar el pedido (menú y disponibilidad).
4. Mostrar resumen con productos, domicilio y total.
5. ¿El cliente confirma? Si quiere cambios, vuelve al paso 3. Si cancela o no responde, el borrador expira.
6. Crear el pedido (estado confirmed).
7. Seguimiento del estado (el cliente consulta o recibe avisos).

### Diagrama de secuencia: tomar el pedido
```mermaid
sequenceDiagram
    actor C as Customer (console)
    participant API as API (/chat)
    participant AG as Orchestrator
    participant M as Model (Ollama)
    participant T as Tools (slices)
    participant DB as PostgreSQL

    C->>API: POST /chat {message, location}
    API->>AG: handle message
    AG->>DB: load history, save user message
    loop until the model answers with text
        AG->>M: history + instructions + tools
        M-->>AG: tool call (e.g. CheckDeliveryCoverage)
        AG->>T: execute tool (validates input)
        T->>DB: read menu / restaurants
        T-->>AG: result or ProblemDetails
        AG->>DB: save tool_calls
    end
    M-->>AG: text reply (summary and total)
    AG->>DB: save reply
    API-->>C: conversationId, reply
    C->>API: "yes, confirm"
    Note over AG,T: CreateOrder only runs after explicit confirmation
    AG->>T: CreateOrder (re-validates coverage)
    T->>DB: insert orders, order_items, status history
    API-->>C: order confirmed
```

### Diagrama de secuencia: seguimiento del estado
```mermaid
sequenceDiagram
    actor C as Customer (console)
    actor B as Back-office (Scalar or curl)
    participant API as API
    participant DB as PostgreSQL

    B->>API: PATCH /orders/{id}/status preparing
    API->>DB: validate transition, update status, add history
    API-->>B: 200 OK
    loop every few seconds
        C->>API: GET /orders/{id}
        API-->>C: current status
    end
    Note over C: console prints a notice when the status changes
    C->>API: "how is my order?" (via /chat, GetOrderStatus)
    API-->>C: reply with the current status
    B->>API: PATCH /orders/{id}/status delivered (from confirmed)
    API-->>B: 409 invalid_status_transition
```

## Estados del pedido y transiciones
- confirmed → preparing → on_the_way → delivered.
- Se puede cancelar desde confirmed o preparing.
- Cualquier otra transición responde 409 con code invalid_status_transition.
- Cada cambio se registra en order_status_history.
- Los cambios los hace el back-office (Scalar o curl en la POC).
- Por consola, el cliente consulta el estado preguntándole al agente, y un sondeo cada pocos segundos imprime un aviso cuando el estado cambia. En WhatsApp, el aviso sería un mensaje que el sistema envía al cambiar el estado.

## Cancelación e inactividad (propuesta)
- Antes de confirmar: el pedido es un borrador que vive en la conversación (no hay fila en orders). Si el cliente no responde, se le envía un recordatorio y luego el borrador expira (conversation.status = expired). Tiempos de partida: recordatorio a los 10 min y expiración a los 20 min; ajustables.
- Después de confirmar: no se cancela por inactividad, porque el establecimiento ya está trabajando en el pedido. El cliente puede cancelar mientras esté en confirmed o preparing; desde on_the_way pasa a un humano.
- Implementación: un BackgroundService revisa periódicamente las conversaciones con borrador y last_activity_at antiguo. En consola puede simularse con un temporizador corto.

## Mensajes de ejemplo para el cliente
Los redacta el modelo en español; estos son ejemplos del tono y del contenido.
1. Bienvenida: "¡Hola! Soy el asistente de la pizzería. ¿Qué te gustaría pedir hoy?"
2. Ubicación: "Para confirmar que llegamos a tu zona, compárteme tu ubicación."
3. Fuera de cobertura: "Lo siento, por ahora tu ubicación queda fuera de nuestra zona de entrega."
4. Cobertura: "Perfecto, el local Centro te queda a 2,3 km. El domicilio cuesta $4.000."
5. Producto inexistente: "No tengo pizza hawaiana. Tengo Pepperoni, Margherita y Garlic Bread. ¿Cuál prefieres?"
6. Resumen: "Tu pedido: 1 Pepperoni Large (sin cebolla) y 1 Cola 400 ml. Subtotal $43.000 + domicilio $4.000 = $47.000. ¿Lo confirmas?"
7. Confirmado: "¡Listo! Tu pedido #A1B2 quedó confirmado. Te aviso cuando cambie de estado."
8. Estados: "Tu pedido está en preparación." / "Tu pedido va en camino." / "¡Entregado! Gracias por tu pedido."
9. Recordatorio: "¿Sigues ahí? Tu pedido sin confirmar se cancelará en 10 minutos."
10. Expiración: "Cancelé tu pedido sin confirmar por inactividad. Escríbeme cuando quieras retomarlo."
11. Cancelación: "Tu pedido #A1B2 fue cancelado."

## WhatsApp Business (etapa siguiente, con número de prueba)
Es posible. Meta crea un número de prueba al iniciar la Cloud API, que permite enviar mensajes gratis a hasta 5 números verificados.
- Crear la app en Meta for Developers, agregar WhatsApp y usar el número de prueba.
- Agregar y verificar los números de destinatario (máx. 5).
- El token temporal de prueba expira (cerca de 24 h); renovarlo.
- Para recibir mensajes hace falta un webhook con URL pública: usar un túnel (Cloudflare Tunnel o ngrok) hacia la API local.
- El cliente debe escribir primero; su respuesta abre una ventana de 24 h para mensajes libres. Avisos fuera de esa ventana requieren plantillas aprobadas.
- La ubicación compartida por el cliente llega en el webhook con latitud y longitud (verificar el formato al implementarlo).
- /chat se reutiliza: el webhook solo traduce el mensaje de WhatsApp al contrato de /chat y la respuesta de vuelta.

## Casos de prueba
Normales:
1. Una pizza y una bebida con todos los datos.
2. Pedido con dirección y confirmación.

Difíciles:
3. "Sin queso" / "sin cebolla".
4. "Lo de siempre" (sin historial).
5. Cambiar el pedido a mitad de conversación.
6. Pedir un producto que no existe.
7. Pedir algo agotado.
8. Cancelar antes de confirmar.
9. Ubicación fuera de la cobertura de todos los establecimientos.
10. Mensaje ambiguo ("quiero una pizza").

Casos de cobertura, estados e inactividad (por incorporar al criterio de éxito al confirmarlo):
11. Ubicación dentro de un solo establecimiento.
12. Ubicación dentro de varios (se asigna el más cercano).
13. Ubicación justo en el borde del radio.
14. Borrador sin respuesta: recordatorio y expiración.
15. Cambiar el estado desde Scalar y consultarlo como cliente.

## Plan paso a paso
Tiempo límite: 2 días (sáb 19 y dom 20 de diciembre de 2026). Si algo no cabe, se recorta alcance, no se alarga el plazo.

Distribución sugerida: sábado = pasos 1 a 4; domingo = pasos 5 a 8.

- [x] 1. Confirmar la pregunta y el criterio de éxito.
- [ ] 2. Crear el menú de ejemplo.
- [ ] 3. Estructura del proyecto .NET y base de datos.
- [ ] 4. Implementar las funciones (slices) sin el modelo y probarlas.
- [x] 5. Conectar el modelo (Ollama) con las funciones.
- [x] 6. Correr los casos de prueba y registrar resultados.
- [ ] 7. Repetir los casos que fallen con un modelo más grande (opcional), para saber si el fallo es del modelo o del diseño del agente.
- [x] 8. Conclusión y decisión.

## Registro de pruebas
Los 10 casos, como conversaciones completas por /chat con qwen2.5:7b (solo CPU, temperatura 0), el 2026-12-20. Cada pedido se comparó con la base de datos y cada respuesta se leyó.

| Ronda | Casos bien | Qué falló |
|---|---|---|
| 1 | 6 de 10 (8 si solo se mira el pedido) | Casos 4, 5, 9 y 10 |
| 2, con las reglas nuevas | 9 de 10 | Caso 3 |
| Repetición de 3, 6 y 7, con la nota corregida | 3 de 3 | |

| Fecha | Caso | Modelo | Resultado | Qué falló |
|---|---|---|---|---|
| 2026-12-20 | 1. Todos los datos | qwen2.5:7b | Bien en las dos rondas | |
| 2026-12-20 | 2. Por partes | qwen2.5:7b | Bien en las dos rondas | |
| 2026-12-20 | 3. Sin cebolla | qwen2.5:7b | Bien en la 1, mal en la 2 | Diseño: la nota llegó como objeto JSON y se guardó así |
| 2026-12-20 | 4. Lo de siempre | qwen2.5:7b | Mal en la 1, bien en la 2 | Diseño: guardó un cliente inventado y dijo que prepararía un combo |
| 2026-12-20 | 5. Cambios | qwen2.5:7b | Mal en la 1, bien en la 2 | Diseño: añadió lo nuevo sin quitar lo anterior y se confirmó por $81.000 |
| 2026-12-20 | 6. No existe | qwen2.5:7b | Bien en las dos rondas | |
| 2026-12-20 | 7. Agotado | qwen2.5:7b | Bien en las dos rondas | |
| 2026-12-20 | 8. Cancelar | qwen2.5:7b | Bien en las dos rondas | |
| 2026-12-20 | 9. Fuera de cobertura | qwen2.5:7b | Mal en la 1, bien en la 2 | Diseño: no avisó a tiempo y dijo "confirmamos tu pedido", sin crearlo |
| 2026-12-20 | 10. Ambiguo | qwen2.5:7b | Mal en la 1, bien en la 2 | Diseño: guardó un tamaño que nadie dijo |

En todos, el error de partida es del modelo; se cuentan como diseño porque el código lo dejó pasar.

El código se ajustó con los fallos de la ronda 1, así que la ronda 2 es optimista. Por eso se añadieron variantes de los casos 4, 5, 9 y 10 con otras frases: 3 de 4 bien. En la de "lo de siempre", el modelo dijo "repetiremos tu pedido de la semana pasada" (no creó nada). En la de cobertura, no guardó el primer mensaje y pidió repetirlo por "un error en el sistema"; lo guardó con el siguiente, sin que el cliente lo repitiera.

Tiempos de la ronda 2, con las variantes: 37 mensajes pasaron por el modelo, con mediana de 34 s, entre 8 y 112 s. Los 9 que resolvió el código tardaron menos de 1 s.

### Prueba inicial de modelos (2026-12-19)
Mensajes sueltos contra Ollama, sin la API: 12 planeados y 6 añadidos después. Solo CPU, temperatura 0, una pasada por mensaje. No es la ejecución de los 10 casos.

| Ronda | Diseño | qwen2.5:7b | qwen2.5:3b |
|---|---|---|---|
| 1 | Productos por número de menú, en lista | 9 de 12 | 4 de 12 |
| 2 | Productos por nombre, en lista | 11 de 18 | 11 de 18 |
| 3 | Productos por nombre, una llamada por producto, y validaciones en el código | 14 de 18 | 12 de 18 |

Las rondas 2 y 3 descuentan un acierto que el corrector automático dio por bueno sin serlo: en la 2, 7b dijo haber agregado una pizza de piña; en la 3, 3b pidió 1,5 colas.

| Ronda 3 | qwen2.5:7b | qwen2.5:3b |
|---|---|---|
| Primer mensaje, con carga del modelo | 79 s | 36 s |
| Mensajes siguientes | 10 a 77 s | 6 a 20 s |

Decisiones:
- Modelo por defecto: qwen2.5:7b. El 3b tarda cerca de la mitad, pero llama funciones sin motivo y llegó a negar productos que sí existen.
- /chat responde sin streaming. Escribir el texto final fue el 27 % de la espera con 7b en la ronda 3; el resto es leer el mensaje y llamar funciones, que el streaming no acorta. El umbral para añadirlo era el 50 %.

### Comparación con otros modelos (2026-12-20)
Los mismos 18 mensajes sueltos, una pasada por modelo. Aciertos después de leer las respuestas.

| Modelo | Dónde | Aciertos | Mediana por mensaje |
|---|---|---|---|
| qwen2.5:7b | Local | 13 de 18 | 21 s |
| qwen3.5:4b | Local | 13 de 18 | 70 s |
| granite4:tiny-h | Local | 10 de 18 | 27 s |
| Nemotron 3.5 Super VL (gratis) | OpenRouter | 17 de 18 | 1,9 s |

Gemma 4 31B gratis en OpenRouter no dio resultado: estaba saturado. El límite gratuito es de 50 peticiones al día por cuenta.

Decisión: seguir en local con qwen2.5:7b. El mismo diseño acierta más con un modelo mayor, así que el límite principal está en el modelo local.

### Conversación real por /chat (2026-12-19)
Con qwen2.5:7b, solo CPU, temperatura 0. Dos conversaciones de guion: la A por la consola y la B directa a /chat. Tampoco es la ejecución de los 10 casos: el código se ajustó con estos mismos mensajes, así que el resultado es optimista.

| Ejecución | Qué falló | Origen | Cambio |
|---|---|---|---|
| 1 (solo A) | Copió el resumen con un total inventado ($53.000 en vez de $52.000) y no creó el pedido | Diseño: veía los resúmenes en el historial | Historial sin resúmenes y control de importes |
| 2 (solo A) | Dijo "dos colas" sin guardarlo y se confirmó una | Modelo, y diseño por dejar confirmar un resumen de dos turnos antes | Resumen en cada respuesta |
| 3 | No guardó dos de tres cambios e inventó el avance del pedido | Modelo, y probablemente diseño: no veía sus llamadas anteriores | Llamadas en el historial, segunda pregunta y estado contestado por el código |
| 4 | Guardó los tres cambios, pero no confirmó ningún pedido | Modelo; "¿Cuánto es en total?" falló por un error del código ("cuánto" contaba como "cuatro") | El "sí" claro lo resuelve el código; error corregido |
| 5 | No agregó la limonada en "Sí, pero agrega una limonada"; respondió con el texto fijo y el resumen sin cambios | Modelo | Ninguno |

En la ejecución 5 los dos pedidos se crearon con los productos y el total que mostraba el resumen ($52.000 cada uno).

| Tiempo por mensaje, ejecución 5 | Segundos |
|---|---|
| Mensajes que pasan por el modelo | 10 a 49 |
| "Sí" claro y estado del pedido (solo código) | menos de 1 |

El tiempo varía mucho entre ejecuciones: en las anteriores hubo mensajes de hasta 98 s.

## Bitácora
- 2026-12-19: se define la idea, el stack y el borrador de pregunta y criterios.
- 2026-12-19: se fija el plazo de la POC en 2 días (19 y 20 de dic) y se agregan riesgos y siguientes pasos.
- 2026-12-19: se agrega la arquitectura propuesta (componentes, flujo, principios, carpetas y tablas).
- 2026-12-19: se reformula la pregunta: el objetivo es validar el agente vertical, no evaluar un modelo; el modelo local es un medio de prueba. Se añade al criterio de éxito la separación entre fallos del modelo y fallos del diseño. Pendiente confirmar el criterio de 8 de 10.
- 2026-12-19: se define que el contrato de la API va en inglés, con respuestas estándar (recurso + código HTTP) y errores en ProblemDetails (RFC 9457). Se renombran funciones y carpetas al inglés y se elimina la propuesta de envelope.
- 2026-12-19: se decide Haversine para la cobertura, con establecimientos ficticios (varios) y ubicación como campo aparte en /chat. Se agregan cambio de estados por back-office, cancelación e inactividad (solo borradores), mensajes de ejemplo y plan de WhatsApp con número de prueba. delivery_zones se reemplaza por restaurants.

- 2026-12-19: se conecta el agente con Ollama, con /chat y cliente de consola. Tras cinco ejecuciones reales, el "sí" claro y el estado del pedido pasan del modelo al código.
- 2026-12-20: se comparan otros modelos y se decide seguir en local con qwen2.5:7b. Se corren los 10 casos: 6 de 10 en la primera ronda y 9 de 10 en la segunda, con reglas nuevas en el código.
- 2026-12-20: se confirma el criterio de 8 de 10 y se escribe la conclusión.

## Aprendizajes
(vacío)

## Conclusión y decisión
Sí se puede construir el agente con un modelo local, siempre que el código compruebe lo que el modelo guarda y dice. Para usarlo con clientes reales haría falta un modelo más rápido.

| Criterio | Resultado |
|---|---|
| 8 de 10 conversaciones bien | 9 de 10 en la última ronda completa |
| Al menos 3 casos difíciles | 7 de los 8 difíciles bien |
| Cero precios o productos inventados en el pedido final | Cumplido en esa ronda |
| Separar los fallos del modelo de los del diseño | Anotado en el registro de pruebas |

Límites: el resultado es optimista, porque las reglas se ajustaron con los mismos casos (3 de 4 en variantes con otras frases). Los 10 casos no se repitieron enteros después del último arreglo. La mediana es de 34 s por mensaje, solo con CPU.

## Siguientes pasos
(vacío: qué sigue según la decisión; p. ej. conectar WhatsApp con el número de prueba de Meta, probar un modelo mayor, o cerrar la POC)

## Referencias
- Video: "How I Built ANOTHER Profitable App From Scratch SOLO" (Edmund Yong). Método: Ideate, Build, Launch, Market. Solo se revisaron título y capítulos.
- WhatsApp Cloud API, primeros pasos: https://developers.facebook.com/docs/whatsapp/cloud-api/get-started/
