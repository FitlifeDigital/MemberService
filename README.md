# MemberService

Microservice for bounded context **Medlemskab** i FitLife Digital (medlem, trænerrelation, samtykke samt Anti-Corruption Layer mod 2012-medlemssystemet).

## Kør med Docker Compose

```bash
docker compose up --build -d
```

- **API:** `http://localhost:5057`
- **Health check (inkl. PostgreSQL):** `http://localhost:5057/health`
- **OpenAPI 3.0-kontrakt:** `http://localhost:5057/openapi/v1.json` (og eksporteret i `openapi/memberservice-openapi.json`)

## Endpoints

| Metode | Sti | Beskrivelse | Adgangskrav (JWT) |
| :--- | :--- | :--- | :--- |
| `GET` | `/health` | Health check inkl. forbindelse til PostgreSQL | Offentlig |
| `GET` | `/api/members/{id}` | Hent medlem (`trainerId` og `hasConsent`) | Egen `Trainer`, `Member` (selv) eller `Service` |
| `GET` | `/api/trainers/{trainerId}/members` | Hent alle medlemmer tilknyttet en træner | Kun `Trainer` (`sub == trainerId`) |
| `POST` | `/api/members` | Opret nyt medlem | Kun `Trainer` (`sub == request.TrainerId`) |
| `PUT` | `/api/members/{id}/consent` | Giv eller træk samtykke til deling af aktivitetsdata | Kun `Member` (`sub == id`) |
| `GET` | `/api/members/{id}/membership-status` | Betalings- og adgangsstatus via adapter mod 2012-systemet | Egen `Trainer`, `Member` (selv) eller `Service` |

## Tests og Postman

```bash
# Kør alle 25 unit-, Moq-, JWT- og Testcontainers-tests
dotnet test

# Kør med Code Coverage (Coverlet)
dotnet test --collect:"XPlat Code Coverage"
```

Postman-collections til API- og integrationstest ligger i `postman/`:
- `postman/MemberService_API_Tests.postman_collection.json` – 12 succes- og fejlscenarier (`200`, `201`, `204`, `401`, `403`, `404`)
- `postman/Identity_MemberService_Integration.postman_collection.json` – integrationstest på tværs af `IdentityService` og `MemberService`
