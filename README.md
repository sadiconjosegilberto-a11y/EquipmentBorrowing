# Campus Equipment Borrowing System

## Group Member
- **SADICON, JOSE GILBERTO F.** (`2024300607`)
- **ARPON, MARC RANDOLPH H.** (`024300008`)

## Laboratory Activity 1 — Domain and Application Layer

### Overview
This project is a simple Campus Equipment Borrowing System built with layered architecture:

- **EquipmentBorrowing.Domain**: Holds models (`Student`, `Equipment`, `Borrowing`, and `BorrowingStatus`).
- **EquipmentBorrowing.Application**: Contains repository interfaces and services like `BorrowEquipmentService`.
- **EquipmentBorrowing.Infrastructure**: In-memory repository storage.
- **EquipmentBorrowing.Console**: Console test app from Lab 1.

### Borrowing Rules
- The student must exist and have borrowing privileges.
- The equipment must exist and be available.
- A student cannot borrow more than 3 active items at a time.

---

## Laboratory Activity 2 — Avalonia Desktop UI

### 1. Desktop Project
`EquipmentBorrowing.Desktop` adds a graphical interface using Avalonia and the MVVM pattern.

Its main jobs are:
- Show available equipment and active borrowings.
- Take user input (choose student, equipment, return date).
- Send actions to application services through ViewModels.
- Show success or error messages to the user.

It references the Application and Infrastructure layers to run the system. No business logic is placed in the Desktop project.

### 2. Updated Architecture

```text
Avalonia View (EquipmentView, BorrowingsView)
     │
     │ Data Binding / Commands
     ▼
ViewModel (EquipmentViewModel, BorrowingsViewModel)
     │
     │ Calls Service
     ▼
Application Service (BorrowEquipmentService, ReturnEquipmentService)
     │
     ├──────────► Domain Models (Student, Equipment, Borrowing)
     │
     ▼
Repository Interface (IEquipmentRepository, IStudentRepository, IBorrowingRepository)
     ▲
     │ Implements
Infrastructure (InMemory Repositories)
```

### 3. Borrow Equipment Flow
1. The user selects a student, an equipment item, and a return date.
2. The user clicks **Borrow Equipment**.
3. `EquipmentViewModel` verifies that required fields are selected (presentation check).
4. `EquipmentViewModel` calls `BorrowEquipmentService.ExecuteAsync(...)`.
5. The service checks the business rules (availability, student status, borrow limit).
6. If valid, the borrowing is created, equipment availability updates to "In Use", and a success message appears.
7. If invalid, the service returns the reason, and an error message is shown.

### 4. Return Equipment Flow
1. The user goes to the **Active Borrowings** section.
2. The user selects an active borrowing from the list.
3. The user clicks **Return Equipment**.
4. `BorrowingsViewModel` calls `ReturnEquipmentService.ExecuteAsync(...)`.
5. The service marks the borrowing as returned and makes the equipment available again.
6. The list refreshes, removing the item from active borrowings, and a success message appears.

### 5. Architectural Reflection

- **Why should the View not call a repository directly?**  
  The View should only handle UI display. Calling a repository directly skips business rules and mixes UI code with data handling.

- **Why should business rules not be implemented in the ViewModel?**  
  Business rules belong in the Application/Domain layer. Putting them in the ViewModel duplicates logic, makes testing harder, and causes inconsistencies across different UIs.

- **What is the responsibility of the ViewModel?**  
  The ViewModel connects the View to the Application layer. It stores UI state, runs commands, checks simple input rules (like empty fields), and calls application services.

- **Why can the existing Application layer work without knowing that Avalonia is being used?**  
  The Application layer only depends on domain models and repository interfaces. It has no dependencies on Avalonia, so it works with any UI.

- **What advantage is gained from registering dependencies in one composition point?**  
  All objects and services are set up in one spot (`App.axaml.cs`). This makes dependencies easy to manage, update, and change without editing multiple files.

- **If the in-memory repository were replaced by SQLite later, which parts of the current interface should remain largely unchanged?**  
  The Views and ViewModels would remain completely unchanged. Only the Infrastructure repository classes and the registrations in `App.axaml.cs` would need to be updated.

---

## Laboratory Activity 4 — PostgreSQL Integration and Advanced Workflows

### 1. Setup, Configuration, and Execution

#### Prerequisites
- .NET SDK (.NET 8.0 or later)
- PostgreSQL (15+ or 16+) running locally
- EF Core CLI tools (`dotnet tool install --global dotnet-ef`)
- Git

#### Installation & Secret-Free Configuration
1. Clone the repository and restore packages:
   ```bash
   git clone [https://github.com/sadiconjosegilberto-a11y/EquipmentBorrowing.git](https://github.com/sadiconjosegilberto-a11y/EquipmentBorrowing.git)
   cd EquipmentBorrowing
   dotnet restore
   ```

2. Configure the local PostgreSQL connection string without committing credentials (via .NET User Secrets or an environment variable):
   ```bash
   dotnet user-secrets init --project src/EquipmentBorrowing.Desktop
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=campus_borrowing_db;Username=YOUR_PG_USER;Password=YOUR_PG_PASSWORD" --project src/EquipmentBorrowing.Desktop
   ```
   *(Or set `ConnectionStrings__DefaultConnection` as an environment variable.)*

#### Database Migrations & Initial Data
1. Apply EF Core migrations to create the PostgreSQL schema, keys, and constraints:
   ```bash
   dotnet ef database update --project src/EquipmentBorrowing.Infrastructure --startup-project src/EquipmentBorrowing.Desktop
   ```

2. **Initial Seed Data:** On startup, the initializer checks whether student or equipment records already exist. Safe initial records are added only when the database is empty so existing records and borrowing histories are never overwritten across restarts.

3. **Running the Application:**
   ```bash
   dotnet run --project src/EquipmentBorrowing.Desktop
   ```

### 2. Updated Architecture

```text
Avalonia View (Equipment, Students, Borrowings, Histories, Search)
     │
     │ Data Binding / Async Commands
     ▼
ViewModel (CommunityToolkit.Mvvm — UI State, Loading & Error Feedback)
     │
     │ Calls Service
     ▼
Application Service (Borrow, Multi-Checkout, Return, Student, Equipment, History/Search)
     │
     ├──────────► Domain Models & Business Rules (BR-01 to BR-19)
     │
     ▼
Repository Interface (IEquipmentRepository, IStudentRepository, IBorrowingRepository)
     ▲
     │ Implements
Infrastructure (EF Core + Npgsql Repositories, Migrations, DbContext Factory)
     │
     ▼
PostgreSQL Database (Keys, Foreign Keys, Unique & Single-Active-Item Indexes)
```

### 3. Multi-Item Checkout Flow (UC-06)
1. The custodian selects an eligible student, at least two distinct available items, and an expected return date.
2. The custodian clicks **Check Out Selected Items**.
3. The ViewModel performs basic input checks and invokes the application service asynchronously.
4. Inside a single database transaction, the service revalidates current student eligibility, active borrowing count (at most 3 total), distinct item count (at least 2), return date validity, and item availability.
5. If valid, all active borrowing records and equipment availability updates are committed together in one atomic transaction.
6. If any validation or write fails, the transaction rolls back with zero partial changes and displays a clear rejection or error reason.

### 4. Student/Equipment Management & History/Search Flows (UC-07–UC-09, UC-12–UC-16)
1. The custodian registers or updates student and equipment records with normalized identifier checks (trimmed, case-insensitive uniqueness).
2. Student eligibility can be toggled between permitted and restricted without canceling or blocking the return of existing active loans.
3. Selecting a student or equipment item asynchronously loads its complete active and returned borrowing history without freezing the UI.
4. The borrowing search view asynchronously filters by partial student name, student number, or equipment name, filters by status (Active, Returned, All), and sorts deterministically by checkout or expected return date.

### 5. Architectural and Design Decisions
- **Why are Views and ViewModels kept free of SQL, DbContext, and migrations?**  
  Keeping all persistence in `EquipmentBorrowing.Infrastructure` and business validation in `EquipmentBorrowing.Application` preserves testability, prevents bypassing business rules (`BR-01`–`BR-19`), and keeps UI code focused strictly on presentation and state feedback.

- **What DbContext and Dependency Injection lifetime is used, and why?**  
  Short-lived per-operation `DbContext` instances (created via `IDbContextFactory` / scoped units of work registered in `App.axaml.cs`) are used instead of a single application-wide `DbContext`. In a long-running desktop app, per-operation contexts prevent stale tracked entities across views, avoid concurrency conflicts during asynchronous history/search loading, and guarantee fresh database reads at transaction boundaries.

- **How are transaction boundaries and database integrity enforced?**  
  Multi-item checkout (`UC-06`) and single borrow/return operations (`UC-03`, `UC-05`) execute inside explicit EF Core transactions (`BeginTransactionAsync`) that revalidate current database state before committing all changes together. PostgreSQL primary keys, restricting foreign keys, normalized unique indexes, and a filtered unique constraint on active borrowings backstop application validation at the database level.

- **How are connection failures and unknown commit outcomes handled?**  
  Persistence exceptions are caught in the service layer and translated into safe, credential-free error messages. If a connection loss interrupts commit confirmation, the system reports an unknown commit outcome without falsely claiming rollback or auto-retrying, prompting the custodian to reconnect and refresh state before retrying.

---

## Laboratory Activity 5 — ASP.NET Core Web API and HTTP Desktop Client

### 1. Setup, Configuration, and Execution

#### Prerequisites
- .NET 10 SDK (`net10.0`)
- PostgreSQL (15+ or 16+) running locally
- EF Core CLI tools (`dotnet tool install --global dotnet-ef`)
- `psql` CLI and `curl` (for database seeding and independent API verification)

#### Secret-Free Environment Configuration
Database credentials are isolated exclusively in the Web API host (`EquipmentBorrowing.Api`) and never configured in the desktop client:

| Environment Variable | Consumer Project | Required | Default | Purpose |
| :--- | :--- | :--- | :--- | :--- |
| `EQUIPMENT_BORROWING_CONNECTION` | `EquipmentBorrowing.Api` | **Yes** | None | PostgreSQL connection string (`Host=localhost;Port=5432;Database=equipment_borrowing_lab5_test;Username=YOUR_PG_USER;Password=YOUR_PG_PASSWORD`). |
| `EQUIPMENT_BORROWING_API_URL` | `EquipmentBorrowing.Desktop` | No | `http://localhost:5000` | Base HTTP URL used by `EquipmentBorrowingApiClient`. |

#### Database Migrations & Repeatable Seed Dataset
1. Apply EF Core migrations to create or update the PostgreSQL schema:
   ```bash
   dotnet ef database update --project src/EquipmentBorrowing.Infrastructure --startup-project src/EquipmentBorrowing.Api
   ```
   *(On startup, `EquipmentBorrowing.Api` also invokes `PostgresDatabaseInitializer` to ensure migrations are applied.)*

2. Optional repeatable verification dataset (`T01`–`T08`):
   ```powershell
   psql -h localhost -U postgres -d equipment_borrowing_lab5_test -f scripts/seed-lab5-dataset.sql
   ```

#### Running the Two-Process System
1. **Terminal 1 — Start the ASP.NET Core Web API (`http://localhost:5000`):**
   ```powershell
   $env:EQUIPMENT_BORROWING_CONNECTION = "Host=localhost;Port=5432;Database=equipment_borrowing_lab5_test;Username=YOUR_PG_USER;Password=YOUR_PG_PASSWORD"
   dotnet run --project src/EquipmentBorrowing.Api --urls "http://localhost:5000"
   ```
   - OpenAPI 3 specification (`Development` environment): `http://localhost:5000/openapi/v1.json`

2. **Terminal 2 — Start the Avalonia Desktop Client (HTTP-only, no DB connection string):**
   ```powershell
   Remove-Item Env:EQUIPMENT_BORROWING_CONNECTION -ErrorAction SilentlyContinue
   $env:EQUIPMENT_BORROWING_API_URL = "http://localhost:5000"
   dotnet run --project src/EquipmentBorrowing.Desktop
   ```

### 2. Updated Architecture

```text
Avalonia View (Equipment, Borrowings & Borrower Master-Detail, Students, Equipment Management)
     │
     │ Data Binding / Async Commands
     ▼
ViewModel (CommunityToolkit.Mvvm — Async UI State, Loading & Error Diagnostics)
     │
     │ Calls Typed HTTP Client
     ▼
EquipmentBorrowingApiClient (HttpClient — Zero Infrastructure, EF Core, or Npgsql References)
     │
     │ Async HTTP / JSON (REST API-01 to API-16)
     ▼
ASP.NET Core Web API (StudentsController, EquipmentController, BorrowingsController, OpenAPI)
     │
     │ Invokes Use-Case Service & Uniform Error Envelope ({ "code", "message" })
     ▼
Application Service (Borrow, Multi-Checkout, Return, Student, Equipment, History/Search)
     │
     ├──────────► Domain Models & Business Rules (BR-01 to BR-19)
     │
     ▼
Repository Interface (IEquipmentRepository, IStudentRepository, IBorrowingRepository)
     ▲
     │ Implements
Infrastructure (EF Core + Npgsql Repositories, IDbContextFactory, Migrations)
     │
     ▼
PostgreSQL Database (Keys, Foreign Keys, Unique & Single-Active-Item Indexes)
```

### 3. REST API Contract (`API-01` – `API-16`)

All endpoints return JSON payloads and map domain/validation/persistence failures to uniform `{ "code", "message" }` error responses (`400 Bad Request`, `404 Not Found`, `405 Method Not Allowed`, `409 Conflict`, `500 Internal Server Error`):

| Endpoint ID | Method | Route | Use Case | Description | Success | Error Codes |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `API-01` | `GET` | `/api/v1/equipment` | `UC-01`, `UC-02` | List equipment catalog (`?available=true` optional) | `200 OK` | `400`, `500` |
| `API-02` | `GET` | `/api/v1/students` | `UC-12`–`UC-14` | List registered students (`?search=` optional) | `200 OK` | `500` |
| `API-03` | `GET` | `/api/v1/students/{id}` | `UC-13` | Retrieve a single student record by ID | `200 OK` | `404`, `500` |
| `API-04` | `POST` | `/api/v1/students` | `UC-12` | Register a new student (`isEligible = true`) | `201 Created` | `400`, `409`, `500` |
| `API-05` | `PUT` | `/api/v1/students/{id}` | `UC-13` | Update student number, full name, and contact info | `200 OK` | `400`, `404`, `409`, `500` |
| `API-06` | `PATCH` | `/api/v1/students/{id}/eligibility` | `UC-14` | Permit or restrict student borrowing privileges | `200 OK` | `400`, `404`, `500` |
| `API-07` | `GET` | `/api/v1/equipment/{id}` | `UC-16` | Retrieve a single equipment record by ID | `200 OK` | `404`, `500` |
| `API-08` | `POST` | `/api/v1/equipment` | `UC-15` | Register new equipment (`isAvailable = true`) | `201 Created` | `400`, `409`, `500` |
| `API-09` | `PUT` | `/api/v1/equipment/{id}` | `UC-16` | Update equipment metadata (rejects direct availability edits) | `200 OK` | `400`, `404`, `409`, `500` |
| `API-10` | `POST` | `/api/v1/borrowings` | `UC-03` | Issue a single available equipment item | `201 Created` | `400`, `404`, `409`, `500` |
| `API-11` | `POST` | `/api/v1/checkout-requests` | `UC-06` | Atomically issue 2–3 distinct items in one DB transaction | `201 Created` | `400`, `404`, `409`, `500` |
| `API-12` | `POST` | `/api/v1/borrowings/{id}/return` | `UC-05` | Return an active borrowing and restore item availability | `200 OK` | `400`, `404`, `409`, `500` |
| `API-13` | `GET` | `/api/v1/borrowings/{id}` | `UC-04` | Retrieve a single borrowing record by ID | `200 OK` | `404`, `500` |
| `API-14` | `GET` | `/api/v1/borrowings` | `UC-04`, `UC-09` | Search (`search`), filter (`status`), and sort (`sort`, `direction`) borrowings | `200 OK` | `400`, `500` |
| `API-15` | `GET` | `/api/v1/students/{id}/borrowings` | `UC-07` | Retrieve active and returned borrowing history for a student | `200 OK` | `404`, `500` |
| `API-16` | `GET` | `/api/v1/equipment/{id}/borrowings` | `UC-08` | Retrieve active and returned borrowing history for an equipment item | `200 OK` | `404`, `500` |

### 4. Key Lab 5 Workflows (HTTP Client Synchronization & Diagnostics)
1. **Desktop HTTP Client & Master-Detail Borrower View (`T07`):**  
   `EquipmentBorrowing.Desktop` communicates exclusively via `EquipmentBorrowingApiClient` over `HttpClient` with `EQUIPMENT_BORROWING_CONNECTION` unset. In **Borrowings & Search**, a 3-column master-detail layout pairs a static **Borrowers** filter panel (with permanent **Show All** and **Refresh** buttons) alongside **Borrowing Records** cards displaying both `EquipmentName (EquipmentIdentifier)` and `Borrowed by: StudentName [StudentNumber]` with status badges, reflecting external API updates immediately upon refresh or tab navigation.
2. **Atomic Multi-Item Checkout & Pre-Commit Fault Verification (`API-11` / `T05`):**  
   `POST /api/v1/checkout-requests` executes inside a single PostgreSQL transaction. When validation fails (e.g., exceeding the 3-item active borrowing limit) or an in-transaction fault is triggered prior to commit, the API rolls back all changes with zero partial rows and returns a structured error envelope (`409 Conflict` or `500 Internal Server Error`).
3. **Failure Differentiation & Recovery (`T08`):**  
   `EquipmentBorrowingApiClient` separates transport-level connection failures from server-side database errors:
   - **Unreachable API:** Surfaces `API unreachable (no HTTP response received from http://localhost:5000). Start the API service and retry.`
   - **Reachable API + Failed PostgreSQL (`HTTP 500`):** Surfaces `Server error (HTTP 500): Database connection or operation failed. Verify PostgreSQL availability and try again.` without leaking credentials or stack traces.
   - **Mid-Commit Disconnect (`BR-18`):** Surfaces an unknown-outcome warning (`Connection to the API was lost during commit; outcome is unknown...`) without blindly auto-retrying mutations.

### 5. Architectural and Design Decisions
- **Why were `EquipmentBorrowing.Infrastructure`, EF Core, and Npgsql removed completely from `EquipmentBorrowing.Desktop`?**  
  Enforcing a compile-time boundary guarantees that the desktop client cannot bypass the Web API or hold database credentials, ensuring every client—desktop, CLI (`curl`), or future web/mobile frontend—passes through the same REST validation, transaction, and error-handling pipeline.

- **Why does `EquipmentBorrowing.Api` use Controllers with a uniform `{ "code", "message" }` error envelope?**  
  Controller actions (`StudentsController`, `EquipmentController`, `BorrowingsController`) provide explicit HTTP route attributes, status code contracts (`200`, `201` + `Location`, `400`, `404`, `405`, `409`, `500`), OpenAPI metadata generation (`/openapi/v1.json`), and centralized exception translation so the desktop client never parses raw stack traces or SQL states.

- **How does `EquipmentBorrowingApiClient` distinguish an unreachable API from an `HTTP 500` database failure?**  
  Socket/connection-refused exceptions caught before an HTTP response arrives are classified as `IsUnreachable = true`, whereas a received `HttpStatusCode.InternalServerError` (`500`) parses the API's JSON error payload and surfaces a database/server diagnostic message, allowing the custodian to tell immediately whether to restart the API process or PostgreSQL.

- **How is `IDbContextFactory<EquipmentBorrowingDbContext>` used in the Web API host?**  
  Registering `IDbContextFactory<EquipmentBorrowingDbContext>` in `EquipmentBorrowing.Api` gives every HTTP request and repository operation a short-lived, isolated `DbContext`, preventing cross-request entity tracking collisions and guaranteeing fresh PostgreSQL reads inside atomic checkout and return transactions.

### 6. Verification Evidence & Submission Artifacts (`T01` – `T08`)
- **`scripts/seed-lab5-dataset.sql`:** Repeatable PostgreSQL seed script establishing baseline students, equipment, and active/returned borrowings.
- **`docs/lab5-t01-t06-evidence.txt`:** Complete HTTP request/response transcript (`T01`–`T06`), OpenAPI path verification, `T05.4` pre-commit fault rollback proof, and `psql` before/after database snapshots.
- **`docs/lab5-submission-record.md`:** Implementation baseline record, `API-01`–`API-16` traceability matrix, and consolidated `T01`–`T08` verification record on branch `lab5` (tag `lab5-submitted`).