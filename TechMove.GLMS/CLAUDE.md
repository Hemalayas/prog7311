# CLAUDE.md — TechMove.GLMS

Auto-loaded by Claude Code on every session. Keep this up to date after major changes.

---

## What This Project Is

**TechMove.GLMS** — a .NET 8 ASP.NET Core MVC web application.
GLMS likely stands for a Garage/General/Group Lease Management System (update this when confirmed).

---

## Solution Structure

```
TechMove.GLMS/
├── TechMove.GLMS.sln
├── TechMove.GLMS/               ← Main MVC app (net8.0)
│   ├── Controllers/
│   ├── Models/
│   ├── Services/
│   ├── Views/
│   ├── wwwroot/
│   ├── Program.cs
│   └── appsettings.json
└── TechMove.GLMS.Tests/         ← xUnit test project (net8.0); references main project
    ├── CurrencyCalculationTests.cs
    ├── FileValidationTests.cs
    └── WorkflowValidationTests.cs
```

---

## Tech Stack

- .NET 8 / ASP.NET Core MVC
- Entity Framework Core 8.0.0 (SQL Server provider)
- xUnit 2.9.3 for testing

---

## NuGet Packages

### TechMove.GLMS (main)
- `Microsoft.EntityFrameworkCore` 8.0.0
- `Microsoft.EntityFrameworkCore.SqlServer` 8.0.0
- `Microsoft.EntityFrameworkCore.Tools` 8.0.0

### TechMove.GLMS.Tests
- `xunit` 2.9.3
- `Microsoft.NET.Test.Sdk` 18.4.0
- `xunit.runner.visualstudio` 3.1.5
- `coverlet.collector` 6.0.0

---

## Development Commands

```bash
dotnet run --project TechMove.GLMS          # Run the app
dotnet test                                  # Run all tests
dotnet ef migrations add <Name>             # Add EF migration (run from TechMove.GLMS/)
dotnet ef database update                   # Apply migrations
dotnet build                                # Build solution
```

---

## What Has Been Done

- Solution scaffolded with `dotnet new sln`
- Main MVC project created targeting `net8.0`
- Test project created targeting `net8.0`; project reference → main project added
- Both projects added to the solution
- All NuGet packages installed and verified
- `dotnet build` passes with 0 errors, 0 warnings
- `dotnet test` passes — 13/13 tests green (12 new + 1 placeholder)
- 3 testable service classes extracted from controllers: `CurrencyCalculationService`, `FileValidationService`, `WorkflowValidationService`
- 3 xUnit test files covering all 12 specified test cases

## Domain Models (`Models/`)

Three entity classes created with data annotations:

### `Client.cs`
- `Id` (int, PK), `Name` (string, required, max 200), `ContactDetails` (string?, max 500), `Region` (string?, max 100)
- Navigation: `ICollection<Contract> Contracts`

### `Contract.cs`
- `Id` (int, PK), `ClientId` (int, FK → Client), `StartDate` / `EndDate` (DateTime)
- `Status` enum: `Draft | Active | Expired | OnHold` (default: Draft)
- `ServiceLevel` (string?, max 200), `SignedAgreementPath` (string?, nullable)
- Navigation: `Client Client`, `ICollection<ServiceRequest> ServiceRequests`

### `ServiceRequest.cs`
- `Id` (int, PK), `ContractId` (int, FK → Contract), `Description` (string, required, max 1000)
- `ServiceLevel` (string, max 200) — set by `ServiceRequestFactory` based on type
- `Cost` (decimal 18,2 — USD), `CostZAR` (decimal 18,2 — calculated)
- `Status` enum: `Pending | Approved | Rejected` (default: Pending)
- Implements `IServiceRequest`
- Navigation: `Contract Contract`

---

## Data Layer (`Data/`)

### `ApplicationDbContext.cs`
- Inherits `DbContext`
- DbSets: `Clients`, `Contracts`, `ServiceRequests`
- Fluent API in `OnModelCreating`:
  - `Client → Contracts`: one-to-many, cascade delete
  - `Contract → ServiceRequests`: one-to-many, cascade delete
  - `Contract.Status` database default: `ContractStatus.Draft`
  - Required string fields configured with `HasMaxLength(200)`
  - Decimal columns typed `decimal(18,2)`
- Registered in `Program.cs` via `AddDbContext<ApplicationDbContext>`
- Connection string key: `DefaultConnection` (LocalDB → `TechMoveGLMS`)

---

## Repository Pattern (`Interfaces/` + `Repositories/`)

### `IContractRepository` (`Interfaces/IContractRepository.cs`)
- `GetAllAsync()` — returns all contracts with Client included
- `GetByIdAsync(int id)` — returns single contract with Client + ServiceRequests, or null
- `SearchAsync(DateTime? startDate, DateTime? endDate, string? status)` — LINQ filter by date range and status enum
- `AddAsync` / `UpdateAsync` / `DeleteAsync` — full CRUD with SaveChangesAsync

### `ContractRepository` (`Repositories/ContractRepository.cs`)
- Implements `IContractRepository`
- Injects `ApplicationDbContext`; controllers must NEVER access DbContext directly

### DI Registration (`Program.cs`)
- `builder.Services.AddScoped<IContractRepository, ContractRepository>()`

---

## Observer Pattern (`Interfaces/` + `Services/`)

### `IContractObserver` (`Interfaces/IContractObserver.cs`)
- `void Update(Contract contract, string oldStatus)` — called before the status changes

### Concrete observers (`Services/`)
- `EmailNotificationObserver` — logs "Email sent to {client} - contract status changed to {status}" via `Console.WriteLine`
- `AuditLogObserver` — appends timestamped entries to `public List<string> AuditTrail`; registered as singleton so the trail persists
- `DashboardObserver` — maintains `public static int ActiveContractCount`; increments on `Active`, decrements when leaving `Active`

### Contract model changes
- `Attach(IContractObserver)` / `Detach(IContractObserver)` — manage the private `_observers` list
- `SetStatus(ContractStatus)` — fires `Notify(oldStatus)` **before** applying the new status
- EF Core still owns `Status` via its public setter; `SetStatus` is the application-code path

### ContractRepository changes
- Constructor now accepts `IEnumerable<IContractObserver> observers`
- `AttachObservers(contract)` called after every load (`GetAllAsync`, `GetByIdAsync`)

### DI Registration (`Program.cs`)
- All three observers registered as singletons
- `AuditLogObserver` additionally registered as itself so it can be injected directly for audit trail access
- `IEnumerable<IContractObserver>` resolved automatically by ASP.NET Core from the three singleton registrations

---

## Factory Pattern (`Interfaces/` + `Services/`)

### `IServiceRequest` (`Interfaces/IServiceRequest.cs`)
- Defines: `Id`, `ContractId`, `Description`, `ServiceLevel`, `Cost`, `CostZAR`, `Status`
- Implemented by `ServiceRequest`

### `ServiceRequestFactory` (`Services/ServiceRequestFactory.cs`)
- Static class with `Create(string type, int contractId, string description, decimal cost) → ServiceRequest`
- Type → ServiceLevel mapping:
  - `"Freight"` → `"Standard Freight Handling — door-to-door land/air/sea transport"`
  - `"Customs"` → `"Customs Clearance Processing — import/export documentation and duties"`
  - `"Warehouse"` → `"Warehouse Storage & Handling — receiving, storage, and dispatch"`
- Throws `ArgumentException` for any unknown type
- Always sets `Status = Pending`

---

## Controllers & Views (`Controllers/` + `Views/`)

### `ClientsController.cs`
- Full CRUD: `Index`, `Details`, `Create` (GET/POST), `Edit` (GET/POST), `Delete` (GET/POST)
- Injects `IClientRepository` only — no direct DbContext access
- Sets `TempData["Success"]` on successful create / edit / delete for flash banner in layout

### `IClientRepository` (`Interfaces/IClientRepository.cs`) + `ClientRepository` (`Repositories/ClientRepository.cs`)
- `GetAllAsync()` — returns all clients ordered by name
- `GetByIdAsync(int id)` — includes `Contracts` navigation
- `AddAsync` / `UpdateAsync` / `DeleteAsync` — full CRUD

### Views (`Views/Clients/`)
- `Index.cshtml` — responsive table, action buttons per row
- `Details.cshtml` — shows client info + contract count + links
- `Create.cshtml` / `Edit.cshtml` — Bootstrap forms with validation
- `Delete.cshtml` — confirmation with cascade warning

### `ContractsController.cs`
- Full CRUD: `Index`, `Details`, `Create` (GET/POST), `Edit` (GET/POST), `Delete` (GET/POST)
- `Search` (GET) — filters by date range and status via `ContractSearchViewModel`
- Injects `IContractRepository`, `IWebHostEnvironment`, and `FileValidationService`
- Sets `TempData["Success"]` on create / edit / delete for flash banner
- **PDF upload** on Create and Edit POST:
  - Accepts `IFormFile? SignedAgreement` as a separate action parameter
  - Validation delegated to `FileValidationService.IsValidFile(file.FileName, file.Length)`
  - Saves to `wwwroot/uploads/contracts/<Guid>.pdf`
  - Stores relative URL in `Contract.SignedAgreementPath`
  - Edit preserves existing path via hidden field when no new file is uploaded

### Views (`Views/Contracts/`)
- `Create.cshtml` — `enctype="multipart/form-data"`, file input for PDF
- `Edit.cshtml` — same as Create; shows "current file / Download" hint + hidden `SignedAgreementPath`
- `Details.cshtml` — shows **Download PDF** button or "No file uploaded"
- `Index.cshtml`, `Delete.cshtml`, `Search.cshtml` — standard list/delete/search views
- All tables wrapped in `<div class="table-responsive">` for mobile

### `wwwroot/uploads/contracts/`
- Directory created on disk; also created at runtime by `Directory.CreateDirectory` (safe on any deployment)

### `ServiceRequestsController.cs`
- `Index` (GET) — lists all service requests with contract + client via `GetAllAsync()`
- `IServiceRequestRepository.GetAllAsync()` added to interface and implemented

### Views (`Views/ServiceRequests/`)
- `Index.cshtml` — responsive table with status badges, links back to parent contracts
- `Create.cshtml` — existing ZAR conversion form

### Navigation (`Views/Shared/_Layout.cshtml`)
- Nav links: **Clients**, **Contracts**, **Service Requests** added
- TempData flash banner: `TempData["Success"]` (green) and `TempData["Error"]` (red) rendered as dismissible Bootstrap alerts above page content

### Badge Color Standard (all views)
- `Active` → `bg-success` (green)
- `Expired` → `bg-danger` (red)
- `Draft` → `bg-warning text-dark` (yellow)
- `OnHold` → `bg-secondary` (grey)

---

## Testable Service Classes (`Services/`)

Three pure service classes with no DB or HTTP dependencies — used by controllers and tested directly in xUnit.

### `CurrencyCalculationService.cs`
- `ConvertUsdToZar(decimal? usdAmount, decimal rate) → decimal`
- Throws `ArgumentNullException` if `usdAmount` is null
- Throws `ArgumentException` if `rate` is negative
- Returns 0 when rate is 0

### `FileValidationService.cs`
- `IsValidFile(string? fileName, long fileSizeBytes = 0) → bool`
- Throws `ArgumentNullException` if `fileName` is null
- Returns `false` for empty/whitespace names, non-PDF extensions, or files > 10 MB
- `MaxFileSizeBytes = 10 * 1024 * 1024` (public const)
- Used by `ContractsController` passing `file.FileName` and `file.Length`

### `WorkflowValidationService.cs`
- `CanCreateServiceRequest(ContractStatus status) → bool`
- Returns `false` for `Expired` and `OnHold`; `true` for `Active` and `Draft`
- Used by `ServiceRequestsController` in both the `[Remote]` AJAX action and the POST action

All three registered in `Program.cs` as `AddScoped`.

---

## Currency Integration (`Services/CurrencyService.cs`)

- `CurrencyService` — typed `HttpClient` wrapper registered via `AddHttpClient<CurrencyService>()`
- Calls `https://open.er-api.com/v6/latest/USD` (free, no API key required)
- Returns `decimal` ZAR rate; falls back to `18.5m` on any exception
- Injected into `ServiceRequestsController`
- `GetZarRate` (GET) action returns `{ rate }` as JSON for the Create page JavaScript
- Create POST reads `vm.CostZAR` (submitted via hidden input) and stamps it on the `ServiceRequest`
- `CreateServiceRequestViewModel` has `CostZAR` property
- Create view shows a read-only ZAR field + exchange rate hint; JS fetches rate on load, recalculates on Cost `input` event

---

## Database Migrations

### Status: InitialCreate migration generated and applied

**Commands used:**
```bash
dotnet ef migrations add InitialCreate   # or Add-Migration InitialCreate in PMC
dotnet ef database update                # or Update-Database in PMC
```

**Migration file:** `Migrations/[timestamp]_InitialCreate.cs`

### Tables Created

| Table | Key Columns |
|---|---|
| `Clients` | `Id` (PK identity), `Name` (nvarchar 200, required), `ContactDetails` (nvarchar 500, nullable), `Region` (nvarchar 100, nullable) |
| `Contracts` | `Id` (PK), `ClientId` (FK → Clients, cascade delete), `StartDate`, `EndDate`, `Status` (int, default 0=Draft), `ServiceLevel` (nvarchar 200), `SignedAgreementPath` (nvarchar max) |
| `ServiceRequests` | `Id` (PK), `ContractId` (FK → Contracts, cascade delete), `Description` (nvarchar 200), `ServiceLevel` (nvarchar 200), `Cost` / `CostZAR` (decimal 18,2), `Status` (int, 0=Pending) |

**Auto-created indexes:** `IX_Contracts_ClientId`, `IX_ServiceRequests_ContractId`

**Cascade chain:** deleting a Client cascades → deletes its Contracts → deletes their ServiceRequests.

**Enum storage (int):**
- `ContractStatus`: Draft=0, Active=1, Expired=2, OnHold=3
- `ServiceRequestStatus`: Pending=0, Approved=1, Rejected=2

---

## Seed Data (`Program.cs`)

Test seed runs at startup via `db.Database.Migrate()` + `if (!db.Clients.Any())` guard.

**Seeded records:**
- 2 Clients: `Acme Logistics Ltd` (Gauteng), `BlueSky Technologies` (Western Cape)
- 3 Contracts: Contract1=Active (Acme, Premium SLA), Contract2=Expired (Acme, Standard SLA), Contract3=Draft (BlueSky, Enterprise SLA)
- 3 ServiceRequests: Approved (on Contract1), Pending (on Contract1), Rejected (on Contract3)

All 3 `ContractStatus` values and all 3 `ServiceRequestStatus` values covered.

---

## Git Workflow

- Always `git pull` before `git push`
- Commit messages: imperative, concise
