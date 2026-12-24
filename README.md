# CareFlow

**A .NET 9 and PostgreSQL backend for veterinary EMR-style workflows with
explicit retention rules for clinical history.**

[![CI](https://github.com/Eddie000321/CareFlow/actions/workflows/dotnet.yml/badge.svg)](https://github.com/Eddie000321/CareFlow/actions/workflows/dotnet.yml)
[![Portfolio case study](https://img.shields.io/badge/Portfolio-Case_Study-006f9c)](https://eddie000321.github.io/#case-careflow)
![.NET 9](https://img.shields.io/badge/.NET-9-512BD4?logo=dotnet)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)
![Tests](https://img.shields.io/badge/tests-29_passing-587812)

CareFlow manages owners, pets, clinical notes, lab reports, and lab results
through documented REST APIs. The project focuses on domain lifecycle rather
than disconnected CRUD: API guards, EF Core relationship configuration,
migrations, and tests all express the same retention policy.

## At a glance

| Area | Evidence |
| --- | --- |
| Domain | Owners, pets, clinical notes, lab reports, and lab results |
| Verification | 29 tests, including HTTP workflows on PostgreSQL 16 in CI; Release build with zero warnings and errors |
| Database contract | EF Core migrations checked against the runtime model and clean PostgreSQL 16 |
| Security posture | Zero known NuGet vulnerabilities at the verified project snapshot |
| Current boundary | Prototype; authentication, soft delete, and audit history are not implemented |

## Domain lifecycle

```mermaid
flowchart LR
    Owner -->|owns| Pet
    Pet --> ClinicalNote[Clinical note]
    Pet --> LabReport[Lab report]
    LabReport --> LabResult[Lab result]
    Delete[Delete request] --> Guard{Dependent history?}
    Guard -->|yes| Block[Block deletion]
    Guard -->|no| Apply[Apply deletion]
```

The diagram describes the implemented retention direction, not a production
compliance claim. Restrictive foreign keys protect retained relationships even
when controller-level checks race.

## Project Goals
1.  **Centralized Medical Data Management**
    -   Safely and systematically store owner, pet, test, and medical record data.
    -   Design a stable data storage structure based on PostgreSQL.

2.  **Scalable and Maintainable Architecture**
    -   Modular structure based on ASP.NET Core + Entity Framework Core.
    -   Clear entity mapping using the Fluent API.

3.  **Developer-Friendly API**
    -   Implementation of CRUD-focused REST APIs.
    -   Automated API documentation through Swagger UI.

4.  **Automated Development Environment**
    -   Automatic schema updates via EF Core Migrations.
    -   Support for running PostgreSQL + API containers with Docker Compose.

---

## Tech Stack
-   **Backend Framework:** ASP.NET Core (.NET 9)
-   **Database:** PostgreSQL
-   **ORM:** Entity Framework Core (with Fluent API mapping)
-   **API Docs:** Swagger / OpenAPI
-   **Container:** Docker, Docker Compose

---

## Project Structure

```
api-dotnet/
│── Controllers/         # Defines API endpoints
│    ├── OwnersController.cs
│    ├── PetsController.cs
│    ├── LabReportsController.cs
│    ├── LabResultsController.cs
│    ├── ClinicalNotesController.cs
│
│── Data/
│    ├── Configuration/  # Entity mapping configurations (Fluent API)
│    ├── CareFlowDb.cs   # DbContext (Manages DB connection)
│    ├── Seed.cs         # Initial data seeding
│    ├── expressions/    # Expressions for data comparison/analysis
│
│── Domain/              # Entity classes (Mapped to DB tables)
│    ├── Pet.cs
│    ├── Owner.cs
│    ├── LabReport.cs
│    ├── LabResult.cs
│    ├── ClinicalNote.cs
│
│── appsettings.json     # Default settings (including DB connection string)
│── appsettings.Development.json # Development-specific settings
│── docker-compose.yml   # Configuration for PostgreSQL + API containers
│── Dockerfile           # Container build instructions for the API
│── Program.cs           # App entry point and service registration
```

---

## Key Features
1.  **Pet Management**
    -   Create / Read / Update / Delete APIs for pets.

2.  **Owner Management**
    -   Create / Read / Update / Delete APIs for owners.

3.  **Lab Report Management**
    -   Create / Read / Update / Delete APIs for lab reports.

4.  **Clinical Note Management**
    -   API for creating and viewing medical records.

5.  **Data Comparison/Change Detection**
    -   Provides Expressions to extract only modified data (`DateDiffExpressions.cs`).

6.  **Structured Logging**
    -   Configured Serilog pipeline with console sink for development visibility.

7.  **Swagger-based API Documentation**
    -   API testing available at the `/swagger` path.

8.  **Automatic DB Migration (in Development mode)**
    -   Executes `await db.Database.MigrateAsync()` in `Program.cs`.

9.  **Retention-Oriented Delete Guards**
    -   Owner and pet deletes are blocked when dependent pets, clinical notes, or lab reports exist.
    -   EF Core relationship configuration uses restrictive delete behavior for retained clinical history.

10. **Testable Age Labels**
    -   Pet age-label calculation is extracted into a reusable domain helper with xUnit coverage.

---

## How to Run (Development Environment)
1.  **Clone the repository**
    ```bash
    git clone https://github.com/Eddie000321/CareFlow.git
    cd CareFlow/api-dotnet
    ```

2.  **Run with Docker**
    ```bash
    docker-compose up --build
    ```

3.  **(Optional) Apply migrations manually**
    ```bash
    dotnet ef database update
    ```

4.  **Access Swagger UI**
    -   Local run (HTTPS profile): `https://localhost:7117/swagger`
    -   Docker Compose: `http://localhost:5000/swagger`

---

## Development Guidelines
1.  **Changing the DB Schema**
    -   Modify entity mappings in `Data/Configuration/`.
    -   Create a migration and update the database.
    ```bash
    dotnet ef migrations add MigrationName
    dotnet ef database update
    ```

2.  **Adding a New Endpoint**
    -   Create an entity class in `Domain/`.
    -   Add a Fluent API configuration in `Data/Configuration/`.
    -   Create a controller in `Controllers/`.
    -   If necessary, add dummy data in `Seed.cs`.

3.  **Deployment Considerations**
    -   Keep automatic migration and sample seeding limited to development mode.
    -   Apply reviewed migrations as a separate production release step.
    -   Manage DB connection strings with environment variables.
    -   Add authentication/authorization logic and enforce HTTPS.

## Build and Test

From the repository root:

```bash
dotnet restore CareFlow.sln
dotnet build CareFlow.sln -c Release --no-restore
dotnet test CareFlow.sln -c Release --no-build
```

The same restore/build/test sequence runs for pushes and pull requests through
`.github/workflows/dotnet.yml`. CI also starts a clean PostgreSQL 16 service and
applies all EF migrations twice; the second application verifies that the
current migration set is idempotent on the resulting schema.

The 29-test xUnit suite covers pet age-label boundaries, owner/pet retention
guards, request validation for bounded lab metadata, runtime-to-migration
schema consistency, and HTTP workflows that create, read, and update every
record type through the real ASP.NET Core middleware and controller pipeline.
The normal local suite runs 28 dependency-free tests and reports the PostgreSQL
provider contract as one explicit skip when `CAREFLOW_TEST_POSTGRES_CONNECTION`
is absent. CI sets that variable, so all 29 tests run and owners, pets, notes,
and lab records persist through the real Npgsql provider and PostgreSQL
constraints.

## Case Study: Retention-Safe Schema Evolution

- **Problem:** Controller guards protected clinical history, but the checked-in EF snapshot still described cascading deletes and the write endpoints exposed EF navigation properties as part of their request contracts.
- **Decision:** Add a reviewed migration that aligns foreign keys, query indexes, and bounded lab metadata with the runtime model, plus a focused request DTO for each write endpoint, so clients send `ownerId`, `petId`, or `labReportId` and never a nested entity. Length preflight checks stop the migration instead of silently trimming existing data.
- **Verification:** A schema-contract test fails when the runtime model and latest snapshot diverge, `WebApplicationFactory` tests exercise exact validation errors, and GitHub Actions applies the complete migration chain to ephemeral PostgreSQL 16 before running a real-provider HTTP workflow across owners, pets, notes, and lab records.
- **Limits:** PostgreSQL CI uses a clean ephemeral schema; it does not validate the migration against representative existing data. Authentication, soft delete, and audit history are not implemented. Running this migration's `Down` method intentionally restores the legacy cascade-delete actions, so downgrade requires an explicit retention-risk review. The API is unversioned despite the request-contract changes, concurrent delete/dependency races are protected by restrictive foreign keys but are not normalized to a stable conflict response, and multi-navigation lab-report query plans have not been profiled at realistic cardinality.
- **Learning:** Retention rules are stronger when API behavior, database constraints, migration artifacts, and automated evidence all express the same policy.

---

## Future Plans
-   User authentication and role-based access control.
-   Soft delete and audit trail for retained medical records.
-   Expand PostgreSQL-backed HTTP integration to concurrent retention conflicts.
-   Real-time clinical note synchronization (SignalR).
-   Cloud deployment (Azure or AWS).
