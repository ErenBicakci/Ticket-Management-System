# Ticket Management System

An internal ticket system: employees open tickets for a department, the department assigns and works on
them, and a manager approves the result.

I built it during my internship at ARY Holding, over two terms (August-September 2025 and
September-October 2026). The backend is three .NET 9 services behind an APISIX gateway, with a Vue 3
frontend, and .NET Aspire starts everything locally. The user interface and some API messages are in Turkish.

## Architecture

```mermaid
flowchart LR
    UI[Vue 3 frontend] --> GW[Apache APISIX]
    GW --> Auth[AuthService]
    GW --> General[GeneralService]
    GW --> Ticket[TicketManagement]

    Auth --> PG[(PostgreSQL)]
    General --> PG
    Ticket --> PG
    General --> Redis[(Redis)]
    GW -->|rate limit counters| Redis

    Ticket -->|ticket created| Kafka{{Kafka}}
    Kafka --> General

    GW -->|non-GET request logs| ES[(Elasticsearch / Kibana)]
    Prometheus[Prometheus / Grafana] -->|scrapes| GW
```

| Service | Responsibility | Gateway routes |
| --- | --- | --- |
| AuthService | Registration, login, JWT creation | `/api/auth` |
| GeneralService | Departments, roles, categories, severities, dashboards | `/api/department`, `/api/category`, `/api/severity`, `/api/user` |
| TicketManagement | Tickets, comments, history, statistics; owns the database migrations | `/api/ticket`, `/api/comment`, `/api/ticketHistory`, `/api/stats` |

Each service separates controllers, MediatR commands and handlers, and EF Core repositories. FluentValidation
validators run in the MediatR pipeline, before the handler, and invalid input returns 400 with the field errors.

## Interesting parts

**Ticket workflow.** The handlers enforce the allowed transitions and the caller's level in the ticket's
department. A status change and its history entry are saved in one transaction.

```mermaid
stateDiagram-v2
    [*] --> PENDING: create
    PENDING --> ACCEPTED: assign
    ACCEPTED --> ACCEPTED: reassign
    ACCEPTED --> WAITING_APPROVAL: assignee submits
    WAITING_APPROVAL --> APPROVED: manager approves
    WAITING_APPROVAL --> ACCEPTED: manager rejects
```

**One trace across Kafka.** When a ticket is created, TicketManagement writes the W3C `traceparent` of its
producer span into the message headers. The GeneralService consumer uses it as the parent of its own span,
so the HTTP request, the publish and the consume appear in one trace.
See [KafkaTicketEventPublisher](Aryholding.Tms.TicketManagement/Aryholding.Tms.TicketManagement/Application/Services/Implementations/KafkaTicketEventPublisher.cs)
and [TicketEventConsumerService](Aryholding.Tms.GeneralService/Aryholding.Tms.GeneralService/Messaging/TicketEventConsumerService.cs).

**Response caching.** `[RedisCache]` and `[ClearCache]` are MVC action filters. Categories and severities are
cached for ten minutes, and creating a category clears the category list.

**Gateway.** [apisix.yaml](infrastructure/apisix/apisix.yaml) holds the routes. APISIX limits each client IP to
1000 requests per minute on each of the general and ticket routes, with the counters in Redis, sends non-GET request
logs to Elasticsearch, and starts a trace for every request.

## Running it

You need Docker, the .NET 10 SDK with the .NET 9 runtime, and Node.js 20 or newer.

### With Aspire

```bash
cd Aryholding-Tms-FrontEnd/aryholding-tms-frontend && npm ci && cd ../..

cd Aryholding.Aspire/Aryholding.Aspire.AppHost
dotnet user-secrets set "Parameters:postgres-password" "<password>"
dotnet user-secrets set "Parameters:jwt-key" "<at least 32 characters>"
dotnet user-secrets set "Parameters:grafana-admin-password" "<password>"
dotnet run
```

The first run may download the Aspire CLI. The console then prints the link to the Aspire dashboard, which
shows the logs and traces of every service. The app opens at http://localhost:8080.

### With Docker Compose

Compose starts the infrastructure, and the services run from the command line.

```bash
cd infrastructure
cp .env.example .env    # then edit the values
docker compose up -d
cd ..

# The three services share one user-secrets store, so this is needed once.
dotnet user-secrets set --id aryholding-tms-services "JWT:Key" "<at least 32 characters>"
dotnet user-secrets set --id aryholding-tms-services "ConnectionStrings:DevConnection" \
  "Host=localhost;Port=5444;Database=ticketsystemdb;Username=ticketsystemdb;Password=<POSTGRES_PASSWORD from .env>"

# One terminal each. TicketManagement goes first because it creates the schema.
dotnet run --project Aryholding.Tms.TicketManagement/Aryholding.Tms.TicketManagement
dotnet run --project Aryholding.Tms.AuthService/Aryholding.Tms.AuthService
dotnet run --project Aryholding.Tms.GeneralService/Aryholding.Tms.GeneralService
cd Aryholding-Tms-FrontEnd/aryholding-tms-frontend && npm ci && npm run serve
```

The gateway container reaches the services through `host.docker.internal`, which works for services bound to
localhost with Docker Desktop. To export the services' traces too, set
`OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317` before starting them, and read the spans with
`docker logs apisix-otel-collector`.

Outside development, set `JWT__Key` and `ConnectionStrings__DevConnection` as environment variables instead.
A service does not start when the JWT key is missing or shorter than 32 bytes.

### First manager

Departments and levels (1 to 10) are seeded, but new accounts have no role and only a manager (level 7 or
higher) can grant one. After signing up, promote the first user in the database and log in again:

```sql
INSERT INTO "UserDepartmentRoles"
  ("UserId", "DepartmentId", "PriorityLevelId", "Description", "IsActive", "CreatedAt", "UpdatedAt")
SELECT u."Id", d."DepartmentId", p."PriorityLevelId", 'First manager', true, now(), now()
FROM "AspNetUsers" u, "Departments" d, "PriorityLevels" p
WHERE u."UserName" = '<username>' AND d."DepartmentCode" = 'IT' AND p."Level" = 10;
```

### Ports

| Port | What |
| --- | --- |
| 8080 | Frontend (`npm run serve`) |
| 9080 | APISIX gateway |
| 5094 / 5203 / 5247 | AuthService / GeneralService / TicketManagement (the last two serve Swagger UI at `/`) |
| 5444, 6379, 9092 | PostgreSQL, Redis, Kafka |
| 9200, 5601 | Elasticsearch, Kibana |
| 9090, 3000 | Prometheus, Grafana |

## Tests

```bash
dotnet test tests/Aryholding.Tms.Tests
```

The tests cover the ticket workflow, access to statistics, role changes, login, request validation, caching
and trace propagation. The handlers run against the real repositories on an in-memory SQLite database. CI
builds the solution, runs the tests, and lints and builds the frontend.

## Limitations

- The three services share one PostgreSQL database and repeat some entity classes, so they are not
  independent of each other's schema.
- Only ticket creation is published to Kafka, and the consumer only logs the event for now.
- The event is published after the database commit without an outbox. If Kafka is down at that moment, the
  ticket is saved but the event is lost.
- Access tokens last 60 minutes and there are no refresh tokens. Role changes apply after the next login.
- There are no automated integration or frontend tests, and the setup is for local use: no TLS between services, and
  Elasticsearch security is turned off.
