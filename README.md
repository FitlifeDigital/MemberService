# MemberService (`v1.1.0`)

Microservice for bounded context **Medlemskab** i FitLife Digital (medlem, trænerrelation, GDPR-samtykke samt resilient Anti-Corruption Layer mod 2012-medlemssystemet).

## Kvalitet, Resiliens, Sikkerhed & Observability

- **Stabilitetsmønstre (Polly v8 + EF Core):**
  - `LegacyMemberAdapter` beskytter mod 2012-systemet med **Timeout (1,5 s)**, **Exponential Backoff Retry + Jitter** og **Circuit Breaker** (returnerer struktureret `503 Service Unavailable` `ProblemDetails` i stedet for rå `500`-fejl).
  - `EnableRetryOnFailure()` på PostgreSQL håndterer transiente netværksudfald i cloud-miljøet.
- **Horisontal skalering (Stateless & Concurrency-safe):**
  - Opstartsmigrering og seed-data synkroniseres via PostgreSQL advisory lock (`pg_advisory_lock`), så 2+ replikaer kan starte og skalere parallelt bag load balanceren.
  - Returnerer `X-Served-By` med aktivt container-instansnavn.
- **Observability & OpenAPI:**
  - Struktureret JSON-logging med scopes (`CorrelationId`, `Service`, `Instance`) til **Loki & Grafana** samt propagering af `X-Correlation-ID`.
  - **OpenAPI 3.0 + Scalar UI** i udviklingsmiljø (`/openapi/v1.json` & `/scalar/v1`, eksporteret i `openapi/memberservice-openapi.json`).
- **Sikkerhed & CI/CD:**
  - Non-root container (`USER $APP_UID`), security headers, inputvalidering og HS256 JWT med rollebaseret adgangskontrol (`Trainer`, `Member`, `Service`).
  - GitHub Actions workflow (`.github/workflows/ci.yml`) kører alle 31 tests (inkl. Testcontainers PostgreSQL) og publicerer semantisk versioneret Docker-image (`ghcr.io/fitlifedigital/member-service:1.1.0`).

## Kør lokalt med Docker Compose

```bash
docker compose up --build -d
```

- **API:** `http://localhost:5057`
- **Health check (inkl. PostgreSQL):** `http://localhost:5057/health`
- **Scalar API-dokumentation (Development):** `http://localhost:5057/scalar/v1`

## Endpoints

| Metode | Sti | Beskrivelse | Adgangskrav (JWT) |
| :--- | :--- | :--- | :--- |
| `GET` | `/health` | Health check inkl. forbindelse til PostgreSQL | Offentlig |
| `GET` | `/api/members/{id}` | Hent medlem (`trainerId` og `hasConsent`) | Egen `Trainer`, `Member` (selv) eller `Service` |
| `GET` | `/api/trainers/{trainerId}/members` | Hent alle medlemmer tilknyttet en træner | Kun `Trainer` (`sub == trainerId`) |
| `POST` | `/api/members` | Opret nyt medlem (valideret 1–100 tegn) | Kun `Trainer` (`sub == request.TrainerId`) |
| `PUT` | `/api/members/{id}/consent` | Giv eller træk GDPR-samtykke til deling af aktivitetsdata | Kun `Member` (`sub == id`) |
| `GET` | `/api/members/{id}/membership-status` | Betalings- og adgangsstatus via resilient adapter mod 2012-systemet | Egen `Trainer`, `Member` (selv) eller `Service` |

## Tests og Postman

```bash
# Kør alle 31 unit-, resiliens-, Moq-, JWT- og Testcontainers-tests
dotnet test

# Kør med Code Coverage (Coverlet)
dotnet test --collect:"XPlat Code Coverage"
```
