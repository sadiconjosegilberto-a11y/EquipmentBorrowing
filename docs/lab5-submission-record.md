# ITSD 81 — Laboratory Activity 5 | Web API Architecture, Traceability & Verification Evidence

## Campus Equipment Borrowing System
**ITSD 81 Desktop Application Development | Laboratory Activity 5 Submission Package**

### Submission Metadata

| Field | Details |
| :--- | :--- |
| **Student 1 (Full Name & ID)** | SADICON, JOSE GILBERTO F. (`2024300607`) |
| **Student 2 (Full Name & ID)** | ARPON, MARC RANDOLPH H. (`024300008`) |
| **GitHub Repository & Branch** | `https://github.com/sadiconjosegilberto-a11y/EquipmentBorrowing/tree/lab5` |
| **Lab 4 Baseline Commit** | `6400aad` |
| **Submission Tag** | `lab5-submitted` |
| **Target Runtime & Stack** | .NET 10 (`net10.0`), ASP.NET Core Web API (Controllers + OpenAPI), EF Core + Npgsql (PostgreSQL), Avalonia UI 11.0.10 (CommunityToolkit.Mvvm) |
| **API Controllers** | `StudentsController`, `EquipmentController`, `BorrowingsController` |
| **Desktop HTTP Client** | `EquipmentBorrowingApiClient` (zero `Infrastructure`, EF Core, or `Npgsql` references) |
| **Desktop ViewModels** | `MainWindowViewModel`, `EquipmentViewModel`, `BorrowingsViewModel`, `StudentsViewModel`, `EquipmentManagementViewModel` |
| **Application Services** | `BorrowEquipmentService`, `ReturnEquipmentService`, `BorrowingQueryService`, `StudentManagementService`, `EquipmentManagementService` |

---

## 1. Updated Multi-Tier Web API & Desktop Architecture

Figure 1 illustrates the Laboratory Activity 5 client-server separation. All PostgreSQL access, EF Core migrations (`PostgresDatabaseInitializer`), and domain business rules (`BR-01`–`BR-19`) are encapsulated behind **`EquipmentBorrowing.Api`**. **`EquipmentBorrowing.Desktop`** contains zero database packages or connection strings and communicates exclusively via asynchronous HTTP (`HttpClient`).

```text
┌──────────────────────────────────────────────────────────────────────────────┐
│                 EquipmentBorrowing.Desktop (Avalonia MVVM)                   │
│  Views: EquipmentView, BorrowingsView (3-Col Master-Detail), StudentsView,   │
│         EquipmentManagementView                                              │
│  ViewModels: CommunityToolkit.Mvvm (Async Commands, Loading & Error States)  │
│  HTTP Client: EquipmentBorrowingApiClient (HttpClient, JSON, Error Mapping)  │
└──────────────────────────────────────┬───────────────────────────────────────┘
                                       │  HTTP / JSON (http://localhost:5000)
                                       │  REST Endpoints API-01 through API-16
                                       ▼
┌──────────────────────────────────────────────────────────────────────────────┐
│              EquipmentBorrowing.Api (ASP.NET Core Web API)                   │
│  Controllers: StudentsController, EquipmentController, BorrowingsController  │
│  OpenAPI Spec: /openapi/v1.json | Error Envelope: { "code", "message" }      │
└──────────────────────────────────────┬───────────────────────────────────────┘
                                       │
                                       ▼
┌──────────────────────────────────────────────────────────────────────────────┐
│            EquipmentBorrowing.Application & EquipmentBorrowing.Domain        │
│  Services: Borrow, Multi-Checkout, Return, Student, Equipment, Query         │
│  Entities & Invariants: Student, Equipment, Borrowing (BR-01 through BR-19)  │
└──────────────────────────────────────┬───────────────────────────────────────┘
                                       │
                                       ▼
┌──────────────────────────────────────────────────────────────────────────────┐
│          EquipmentBorrowing.Infrastructure & PostgreSQL Database             │
│  IDbContextFactory<EquipmentBorrowingDbContext> + Npgsql Repositories        │
│  PostgreSQL (equipment_borrowing_lab5_test): PKs, FKs, Unique & Active Index │
└──────────────────────────────────────────────────────────────────────────────┘
```

*Figure 1: Laboratory Activity 5 Multi-Tier HTTP Client–Web API–PostgreSQL Architecture*

---

## 2. REST API Endpoint Catalog (`API-01` – `API-16`)

All 16 required endpoints are exposed under `/api/v1` with OpenAPI 3 metadata at `/openapi/v1.json` and standardized `{ "code", "message" }` error envelopes (`400`, `404`, `405`, `409`, `500`).

| Endpoint ID | HTTP Method & Route | Use Case | Controller Action | Success Status | Error Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `API-01` | `GET /api/v1/equipment` | `UC-01`, `UC-02` | `EquipmentController.GetEquipment` (`?available=true` optional) | `200 OK` | `400`, `500` |
| `API-02` | `GET /api/v1/students` | `UC-12`–`UC-14` | `StudentsController.GetStudents` (`?search=` optional) | `200 OK` | `500` |
| `API-03` | `GET /api/v1/students/{id}` | `UC-13` | `StudentsController.GetStudentById` | `200 OK` | `404`, `500` |
| `API-04` | `POST /api/v1/students` | `UC-12` | `StudentsController.CreateStudent` | `201 Created` + `Location` | `400`, `409`, `500` |
| `API-05` | `PUT /api/v1/students/{id}` | `UC-13` | `StudentsController.UpdateStudent` | `200 OK` | `400`, `404`, `409`, `500` |
| `API-06` | `PATCH /api/v1/students/{id}/eligibility` | `UC-14` | `StudentsController.UpdateEligibility` | `200 OK` | `400`, `404`, `500` |
| `API-07` | `GET /api/v1/equipment/{id}` | `UC-16` | `EquipmentController.GetEquipmentById` | `200 OK` | `404`, `500` |
| `API-08` | `POST /api/v1/equipment` | `UC-15` | `EquipmentController.CreateEquipment` | `201 Created` + `Location` | `400`, `409`, `500` |
| `API-09` | `PUT /api/v1/equipment/{id}` | `UC-16` | `EquipmentController.UpdateEquipment` | `200 OK` | `400`, `404`, `409`, `500` |
| `API-10` | `POST /api/v1/borrowings` | `UC-03` | `BorrowingsController.CreateBorrowing` | `201 Created` + `Location` | `400`, `404`, `409`, `500` |
| `API-11` | `POST /api/v1/checkout-requests` | `UC-06` | `BorrowingsController.CreateCheckoutRequest` | `201 Created` | `400`, `404`, `409`, `500` |
| `API-12` | `POST /api/v1/borrowings/{id}/return` | `UC-05` | `BorrowingsController.ReturnBorrowing` | `200 OK` | `400`, `404`, `409`, `500` |
| `API-13` | `GET /api/v1/borrowings/{id}` | `UC-04` | `BorrowingsController.GetBorrowingById` | `200 OK` | `404`, `500` |
| `API-14` | `GET /api/v1/borrowings` | `UC-04`, `UC-09` | `BorrowingsController.GetBorrowings` | `200 OK` | `400`, `500` |
| `API-15` | `GET /api/v1/students/{id}/borrowings` | `UC-07` | `StudentsController.GetStudentBorrowings` | `200 OK` | `404`, `500` |
| `API-16` | `GET /api/v1/equipment/{id}/borrowings` | `UC-08` | `EquipmentController.GetEquipmentBorrowings` | `200 OK` | `404`, `500` |

---

## 3. End-to-End Traceability Matrix (Use Case -> API -> Desktop -> Test)

| Use Case | Endpoint ID | API Controller -> Application Service | Desktop ViewModel -> `EquipmentBorrowingApiClient` | Verification |
| :--- | :--- | :--- | :--- | :--- |
| `UC-01` View Equipment Catalog | `API-01` | `EquipmentController.GetEquipment` -> `BorrowingQueryService.GetEquipmentCatalogAsync` | `EquipmentViewModel.LoadAsync` -> `GetEquipmentAsync(false)` | `T01`, `T07` |
| `UC-02` Find Available Equipment | `API-01` | `EquipmentController.GetEquipment(true)` -> `BorrowingQueryService.GetAvailableEquipmentAsync` | `EquipmentViewModel.LoadAsync` -> `GetEquipmentAsync(true)` | `T01`, `T07` |
| `UC-03` Borrow Equipment | `API-10` | `BorrowingsController.CreateBorrowing` -> `BorrowEquipmentService.ExecuteAsync` | `EquipmentViewModel.BorrowAsync` -> `CreateBorrowingAsync` | `T02`, `T04`, `T05`, `T07` |
| `UC-04` View Active Borrowings | `API-13`, `API-14` | `BorrowingsController.GetBorrowings` -> `BorrowingQueryService.SearchBorrowingsAsync` | `BorrowingsViewModel.LoadAsync` -> `GetBorrowingsAsync` | `T01`, `T04`, `T07` |
| `UC-05` Return Equipment | `API-12` | `BorrowingsController.ReturnBorrowing` -> `ReturnEquipmentService.ExecuteAsync` | `BorrowingsViewModel.ReturnAsync` -> `ReturnBorrowingAsync` | `T02`, `T04`, `T07` |
| `UC-06` Multi-Item Checkout | `API-11` | `BorrowingsController.CreateCheckoutRequest` -> `BorrowEquipmentService.CheckoutMultipleAsync` | `EquipmentViewModel.CheckoutMultipleAsync` -> `CreateCheckoutAsync` | `T05`, `T07` |
| `UC-07` Student Borrowing History | `API-15` | `StudentsController.GetStudentBorrowings` -> `BorrowingQueryService.GetStudentHistoryAsync` | `StudentsViewModel.LoadHistoryAsync` -> `GetStudentBorrowingsAsync` | `T01`, `T06`, `T07` |
| `UC-08` Equipment Borrowing History | `API-16` | `EquipmentController.GetEquipmentBorrowings` -> `BorrowingQueryService.GetEquipmentHistoryAsync` | `EquipmentManagementViewModel.LoadHistoryAsync` -> `GetEquipmentBorrowingsAsync` | `T01`, `T06`, `T07` |
| `UC-09` Search, Filter & Sort Borrowings | `API-14` | `BorrowingsController.GetBorrowings` -> `BorrowingQueryService.SearchBorrowingsAsync` | `BorrowingsViewModel.LoadAsync` / `ApplyStudentFilter` -> `GetBorrowingsAsync` | `T01`, `T06`, `T07` |
| `UC-12` Register Student | `API-04` | `StudentsController.CreateStudent` -> `StudentManagementService.RegisterAsync` | `StudentsViewModel.RegisterStudentAsync` -> `CreateStudentAsync` | `T02`, `T07` |
| `UC-13` Update Student Info | `API-03`, `API-05` | `StudentsController.UpdateStudent` -> `StudentManagementService.UpdateAsync` | `StudentsViewModel.UpdateStudentAsync` -> `UpdateStudentAsync` | `T02`, `T07` |
| `UC-14` Change Student Eligibility | `API-06` | `StudentsController.UpdateEligibility` -> `StudentManagementService.ChangeEligibilityAsync` | `StudentsViewModel.Permit/RestrictStudentAsync` -> `UpdateStudentEligibilityAsync` | `T02`, `T07` |
| `UC-15` Register Equipment | `API-08` | `EquipmentController.CreateEquipment` -> `EquipmentManagementService.RegisterAsync` | `EquipmentManagementViewModel.RegisterEquipmentAsync` -> `CreateEquipmentAsync` | `T03`, `T07` |
| `UC-16` Update Equipment Info | `API-07`, `API-09` | `EquipmentController.UpdateEquipment` -> `EquipmentManagementService.UpdateAsync` | `EquipmentManagementViewModel.UpdateEquipmentAsync` -> `UpdateEquipmentAsync` | `T03`, `T07` |
| Architecture & Fault Handling | All | Uniform `{ "code", "message" }` error mapping, atomic transactions, `X-Test-Fault` rollback | `ApiClientException` (`IsUnreachable`, `HTTP 500`, `IsUnknownOutcome`) | `T05`, `T07`, `T08` |

---

## 4. Verification & Integration Evidence (`T01` – `T08`)

### 4.1 Automated HTTP & PostgreSQL Transcript Evidence (`T01` – `T06`)
All independent API tests (`T01`–`T06`) were executed against the disposable PostgreSQL database `equipment_borrowing_lab5_test` (seeded via `scripts/seed-lab5-dataset.sql`) with before/after `psql` table readbacks captured verbatim in **`docs/lab5-t01-t06-evidence.txt`**.

### 4.2 Consolidated Verification Matrix (`T01` – `T08`)

| Test ID | Setup & Action Performed | Expected Result | Observed Result & Evidence | Status |
| :--- | :--- | :--- | :--- | :--- |
| **`T01`** | Execute `GET` requests across `API-01`–`API-03`, `API-07`, `API-13`–`API-16`, empty history (`[]`), missing ID/route (`404`), unsupported `DELETE` (`405`), and `GET /openapi/v1.json`; compare before/after `psql` snapshots. | Read endpoints return `200 OK`; unknown IDs/routes return `404`; `DELETE` returns `405`; OpenAPI returns `200 OK`; DB row counts remain unchanged. | Confirmed `200 OK` across all read endpoints, `404`/`405` JSON error envelopes, 11 OpenAPI path templates covering `API-01`–`API-16`, and identical `psql` counts (`4 Students, 7 Equipment, 4 Borrowings`). See `docs/lab5-t01-t06-evidence.txt` (`T01`). | **PASS** |
| **`T02`** | Create student (`POST /api/v1/students`), read (`GET`), update (`PUT`), test blank name (`400`) and duplicate student number (`409`), restrict/permit eligibility (`PATCH`), verify restricted checkout fails (`409`) while active history remains intact. | Valid creation returns `201 Created` + `Location`; invalid/duplicate writes return `400`/`409`; eligibility toggle persists and enforces `BR-08`. | Confirmed `201 Created` (`Location: http://localhost:5000/api/v1/students/5`), `400`/`409` rejections, `PATCH` restrict/permit persistence, `409` checkout block while restricted, and `psql` readback. See `docs/lab5-t01-t06-evidence.txt` (`T02`). | **PASS** |
| **`T03`** | Create equipment (`POST /api/v1/equipment`), read (`GET`), update metadata (`PUT`), test blank name (`400`), duplicate code (`409`), and direct `isAvailable` modification (`400`). | New equipment defaults to `isAvailable: true` (`201 Created` + `Location`); metadata updates succeed (`200`); direct availability edits are rejected (`400`). | Confirmed `201 Created` (`EQ-901`, `isAvailable: true`), `PUT` metadata update (`200 OK`), `400`/`409` validation rejections, and `400` rejection when attempting to overwrite `isAvailable`. See `docs/lab5-t01-t06-evidence.txt` (`T03`). | **PASS** |
| **`T04`** | Issue single item (`POST /api/v1/borrowings`), test restricted student (`409`), unavailable item (`409`), missing student (`404`), past/today due date (`400`), return item (`POST /api/v1/borrowings/{id}/return`), and repeat return (`409`). | Valid issue returns `201 Created` and sets `IsAvailable = f`; invalid requests return `400`/`404`/`409`; return sets `Status = Returned` and restores `IsAvailable = t`; duplicate return fails (`409`). | Confirmed `201 Created` (`Borrowing #5`), all 5 invalid cases rejected without DB changes, `200 OK` return restoring `EQ-002` to `IsAvailable = t`, and `409` on repeat return. See `docs/lab5-t01-t06-evidence.txt` (`T04`). | **PASS** |
| **`T05`** | Execute 2-item atomic checkout (`POST /api/v1/checkout-requests`), test exact 3-item boundary (`201`) and 4th-item over-limit rejection (`409`), test invalid multi-item payloads (`400`/`404`/`409`), and trigger pre-commit fault (`X-Test-Fault: before-commit`). | 2-item and 3-item checkouts succeed atomically (`201`); 4th item fails (`409`); pre-commit fault returns `500 DATABASE_ERROR` and rolls back with zero partial rows. | Confirmed atomic 2-item checkout (`201`), 3rd active item (`201`), 4th item rejected (`409`), and `T05.4` pre-commit fault returning `500 DATABASE_ERROR` with `psql` confirming 0 partial rows added (`Borrowings` stayed at 8). See `docs/lab5-t01-t06-evidence.txt` (`T05`). | **PASS** |
| **`T06`** | Query student/equipment histories (`API-15`, `API-16`) including `404` on unknown IDs; query `GET /api/v1/borrowings` (`API-14`) with case-insensitive search (`aDa`, `st-300`, `proj`), status filter, sort, combined filters, empty match (`[]`), and invalid status (`400`). | Histories return isolated student/equipment records (`200`) or `404`; search/filter/sort combinations return deterministic results (`200`) or `400` on invalid enum values. | Confirmed isolated histories, `404` for ID `99999`, deterministic filtering/sorting across all query combinations, `[]` on non-matching search, and `400` on `status=InvalidStatus`. See `docs/lab5-t01-t06-evidence.txt` (`T06`). | **PASS** |
| **`T07`** | Confirm `EquipmentBorrowing.Desktop` has zero `Infrastructure`/`EF Core`/`Npgsql` references; launch API (`http://localhost:5000`) in Terminal 1 and Desktop with `EQUIPMENT_BORROWING_CONNECTION` unset in Terminal 2; exercise borrower filtering, checkouts, returns, and external sync. | Desktop launches and executes all workflows exclusively over HTTP without DB credentials, updating UI state when data changes on the API. | Verified zero DB references via `Select-String`; captured API startup/seeding (**Figure T07-1**) and Avalonia **Borrowings & Search** master-detail borrower filtering running over `HttpClient` (**Figure T07-2**). | **PASS** |
| **`T08`** | Stop `EquipmentBorrowing.Api` (`Ctrl+C`) and click **Refresh** in Avalonia; restart API on port `5000` and stop PostgreSQL service (`services.msc`) then click **Refresh**; restart PostgreSQL and click **Refresh**. | Desktop clearly distinguishes unreachable API (`API unreachable...`) from reachable API + failed DB (`Server error (HTTP 500)...`), and recovers cleanly upon refresh after restart. | Captured unreachable API banner (**Figure T08-1**), `HTTP 500` database failure banner while API remained reachable (**Figure T08-2**), and clean `200 OK` reload recovery (**Figure T08-3**). | **PASS** |

---

### 4.3 Runtime & UI Verification Figures (`T07` & `T08`)

* **Figure T07-1 (API & Seed Startup):** Terminal 1 executing `scripts/seed-lab5-dataset.sql` (`COMMIT`) and starting `EquipmentBorrowing.Api` listening on `http://localhost:5000`.
* **Figure T07-2 (`T07` Desktop Connected via HTTP):** Avalonia Desktop (`EquipmentBorrowing.Desktop`) running with `EQUIPMENT_BORROWING_CONNECTION` unset, displaying **Borrowings & Search** with static **Borrowers** filter controls (**Show All** / **Refresh**) and paired student-equipment borrowing cards.
* **Figure T08-1 (`T08` Unreachable API):** Avalonia Desktop displaying `API unreachable (no HTTP response received from http://localhost:5000). Start the API service and retry.` after stopping `EquipmentBorrowing.Api`.
* **Figure T08-2 (`T08` Reachable API + `HTTP 500` Database Error):** Avalonia Desktop displaying `Server error (HTTP 500): Database connection or operation failed. Verify PostgreSQL availability and try again.` while `EquipmentBorrowing.Api` is running and PostgreSQL is stopped.
* **Figure T08-3 (`T08` Clean Recovery):** Avalonia Desktop with the error banner cleared and borrowing records reloaded after restarting PostgreSQL and clicking **Refresh**.

---

## 5. Architecture, HTTP Boundary & Transaction Source Inspection

| Architectural Concern | Exact Codebase Implementation & Design Justification |
| :--- | :--- |
| **Strict HTTP Client Boundary (`EquipmentBorrowing.Desktop`)** | `EquipmentBorrowing.Desktop.csproj` references only `EquipmentBorrowing.Domain`, Avalonia 11.0.10, `CommunityToolkit.Mvvm`, and `Microsoft.Extensions.DependencyInjection`. All `Infrastructure`, `EF Core`, and `Npgsql` packages were removed so the UI process cannot hold DB credentials or bypass the Web API. |
| **Typed HTTP Client & Error Differentiation (`EquipmentBorrowingApiClient`)** | `EquipmentBorrowingApiClient` wraps `HttpClient` (`BaseAddress` from `EQUIPMENT_BORROWING_API_URL`, default `http://localhost:5000`). Socket/connection-refused failures before an HTTP response set `IsUnreachable = true`, received `HTTP 500` responses parse the API's JSON error envelope into `Server error (HTTP 500): ...`, and mid-commit disconnects flag `IsUnknownOutcome = true` (`BR-18`) without blind retries. |
| **Controller Contract & Uniform Error Envelope (`EquipmentBorrowing.Api`)** | `StudentsController`, `EquipmentController`, and `BorrowingsController` expose `API-01`–`API-16` with explicit HTTP status codes (`200`, `201` + `Location`, `400`, `404`, `405`, `409`, `500`), OpenAPI metadata (`/openapi/v1.json`), and centralized exception mapping returning `{ "code", "message" }` without leaking stack traces or connection strings. |
| **Per-Request `DbContext` & Atomic Transactions** | `EquipmentBorrowing.Api` registers `IDbContextFactory<EquipmentBorrowingDbContext>` so each HTTP request executes against an isolated short-lived context. Single-item borrow (`API-10`), atomic multi-item checkout (`API-11`), and return (`API-12`) execute inside explicit PostgreSQL transactions that revalidate invariants (`BR-01`–`BR-19`) and roll back completely on any validation or pre-commit fault (`T05.4`). |