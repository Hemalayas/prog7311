# Technical Reflection Report — TechMove GLMS Part 3

**Student Number:** ST10197860  
**Module:** PROG7311  
**Date:** 2026-06-08

---

## Section 1 — DevOps and Automated Testing

Modern software delivery relies heavily on the principle of continuous integration and continuous delivery (CI/CD), a practice in which every code change is automatically built, tested, and validated before it reaches production. Within this pipeline, automated integration testing occupies a uniquely critical role: it validates not individual units of logic in isolation, but the behaviour of the entire system as a connected whole.

Unit tests, such as the thirteen tests already present in TechMove.GLMS.Tests, are invaluable for verifying the correctness of discrete components — the `CurrencyCalculationService`, `FileValidationService`, and `WorkflowValidationService` are each exercised independently, with no external dependencies. However, they cannot detect failures that arise from the interaction between layers: a misconfigured HTTP pipeline, a broken JWT validation chain, or a controller that returns the wrong status code under certain conditions. These are precisely the failures that reach users when integration testing is absent.

The integration test suite added in `TechMove.GLMS.Tests/IntegrationTests/ApiIntegrationTests.cs` targets the live TechMove GLMS API running at `http://localhost:5001` and validates behaviour that spans the full request pipeline. `GetContracts_ReturnsHttpOK()` confirms that the API is reachable and that the EF Core–to–SQL Server pipeline returns a successful response. `Login_WithValidCredentials_ReturnsToken()` verifies that the JWT authentication endpoint issues a token correctly, while `Login_WithInvalidCredentials_Returns401()` confirms that the API rejects bad credentials with the appropriate status code. `CreateContract_WithoutAuth_Returns401()` validates that the `[Authorize]` attribute on POST endpoints is properly enforced by the JWT bearer middleware — a security guarantee that no unit test could provide.

In a CI/CD pipeline these tests execute automatically on every pull request, ensuring that regressions — such as a broken authentication configuration or a missing route — are caught before a merge. The cost of a failed integration test in a pipeline is a blocked PR; the cost of the same failure reaching production is user-facing downtime or a security incident. Automated integration testing is therefore not optional in a professional delivery context: it is a safety net that makes frequent, confident deployment possible.

---

## Section 2 — Containerisation with Docker

One of the most persistent challenges in software delivery is environment inconsistency — the phenomenon colloquially known as the "works on my machine" problem. A developer's local machine may have a different operating system patch level, a different version of the .NET runtime, a different SQL Server collation, or environment variables that happen to satisfy a hidden dependency. When that same software is deployed to a test server or a production host, any of these differences can cause subtle or catastrophic failures.

Docker addresses this problem by packaging an application together with its entire runtime environment — the operating system libraries, the .NET runtime, the compiled binaries, and the configuration — into a portable image. That image is identical regardless of whether it runs on a developer's laptop, a CI agent, or a cloud virtual machine. The guarantee is not "it should work the same"; it is structural: the image itself is the artefact that moves through the pipeline, so there is no surface area for environmental drift to introduce inconsistency.

For the TechMove GLMS system, Docker Compose orchestrates three containers that together constitute the complete application stack.

**sql-server-db** runs the official Microsoft SQL Server 2022 image. A named volume (`sqldata`) persists the database across container restarts, and a `healthcheck` probes the server using `sqlcmd` on a ten-second interval. This healthcheck is central to the reliability of the system: it allows the Compose dependency graph to enforce that the API container does not attempt to run EF Core migrations until the SQL Server process is genuinely ready to accept connections, not merely started.

**glms-backend-api** is built from `Dockerfile.api` using a multi-stage build — the SDK image compiles and publishes the application, then only the slim ASP.NET runtime image is used for the final layer, keeping the production image lean. The container is configured via environment variables (`ConnectionStrings__DefaultConnection`, `Jwt__Key`) that follow ASP.NET Core's configuration provider conventions, allowing the same image to be deployed against different databases or with different secrets without rebuilding. The `depends_on: condition: service_healthy` clause ensures that EF Core's `MigrateAsync()` call in `Program.cs` only executes once SQL Server is ready, eliminating a common race-condition failure in containerised .NET applications.

**glms-frontend-web** is built from `Dockerfile.web` and is configured with `ApiBaseUrl=http://glms-backend-api:5001`. This URL is significant: it does not use an IP address or `localhost`. Docker's internal DNS resolves the service name `glms-backend-api` to the correct container's IP address on the shared `glms-network` bridge network. This means containers communicate using stable, human-readable names rather than ephemeral addresses, and the frontend configuration does not need to change across environments — the same `ApiBaseUrl` value works whether the stack is running on a developer machine or a production server.

The result is a fully reproducible, self-contained deployment: a single `docker-compose up --build` command provisions the database, migrates the schema, starts the API, and starts the web frontend, in the correct order, on any machine with Docker installed.

---

*Word count: approximately 680 words.*
