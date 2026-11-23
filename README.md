# API Tienda

## Description

A RESTful Web API developed with ASP.NET Core 10 and Entity Framework Core, designed to manage products and user authentication using a layered architecture.

## Overview

API Tienda is a backend project focused on building a maintainable and structured Web API. It follows a three-layer architecture composed of Api, Core, and Infrastructure, separating HTTP request handling, core application abstractions, and infrastructure concerns.

The application provides product management operations, user registration and authentication, JWT-based authorization, and refresh token handling.

## Technologies

| Technology | Purpose |
|---|---|
| C# 14 / .NET 10 | Application development platform. |
| ASP.NET Core Web API | HTTP request handling and RESTful endpoints. |
| Entity Framework Core | Object-relational mapping and database access. |
| SQL Server | Relational database. |
| JWT Bearer Authentication | Access token authentication and validation. |
| AutoMapper | Object-to-object mapping between entities and DTOs. |
| Asp.Versioning.Mvc.ApiExplorer | API versioning and version exploration. |
| AspNetCoreRateLimit | Request rate limiting. |
| Microsoft.AspNetCore.OpenApi | OpenAPI document generation. |
| Scalar.AspNetCore | Interactive API documentation. |
| Serilog.AspNetCore | Structured application logging. |
| CsvHelper | CSV file reading and processing. |
| Microsoft.EntityFrameworkCore.Tools | Entity Framework Core development and migration tooling. |

## Features

- Product management with CRUD operations.
- Product pagination with configurable page number and page size.
- User registration and login.
- JWT-based authentication and role-based authorization.
- Refresh token generation, validation, and revocation.
- Refresh token storage through HTTP-only cookies.
- DTO mapping with AutoMapper, configured with a maximum mapping depth to mitigate uncontrolled recursion.
- API versioning with query string and HTTP header support.
- Centralized exception handling using custom ASP.NET Core middleware.
- Consistent error responses using ProblemDetails.
- Repository and Unit of Work patterns for data access.
- Entity configurations using Fluent API.
- Automatic database migrations during application startup.
- Structured logging with Serilog.
- CORS configuration.
- Rate limiting.
- Centralized service registration and middleware configuration through extension methods.

## Authentication and Authorization

The API implements a custom user authentication system using JWT access tokens and refresh tokens.

Passwords are hashed and verified using ASP.NET Core's `IPasswordHasher` abstraction. User management is implemented independently, without using ASP.NET Core Identity.

The authentication flow includes:

- **Registration:** Creates a new user account.
- **Login:** Validates user credentials and issues an access token and refresh token.
- **Refresh Token:** Validates the refresh token to obtain a new access token.
- **Logout:** Revokes the refresh token when provided and removes the refresh token cookie.

Refresh tokens are stored in HTTP-only cookies to prevent direct access through client-side JavaScript.

Authorization is role-based. Product creation, update, and deletion operations require an authenticated administrator.

## API Endpoints

### Products

| Method | Endpoint | Description | Authorization |
|---|---|---|---|
| GET | `/api/Products` | Retrieves a paginated list of products. | Public |
| GET | `/api/Products/{id}` | Retrieves a product by its ID. | Public |
| POST | `/api/Products` | Creates a new product. | Administrator |
| PUT | `/api/Products/{id}` | Updates an existing product. | Administrator |
| DELETE | `/api/Products/{id}` | Deletes a product. | Administrator |

The product list endpoint supports the following query parameters:

| Parameter | Description | Default |
|---|---|---|
| `PageNumber` | Page number to retrieve. | `1` |
| `PageSize` | Number of records per page. | `10` |

### Users

| Method | Endpoint | Description | Authorization |
|---|---|---|---|
| POST | `/api/Users/register` | Registers a new user. | Public |
| POST | `/api/Users/login` | Authenticates a user and issues tokens. | Public |
| POST | `/api/Users/refresh-token` | Refreshes the access token using the refresh token cookie. | Refresh token cookie |
| POST | `/api/Users/logout` | Revokes the refresh token when available and removes the cookie. | Refresh token cookie for revocation |

## Data Access

Entity Framework Core is used as the Object-Relational Mapper (ORM), with SQL Server as the database provider.

The data access layer follows the Repository and Unit of Work patterns to separate persistence operations from the rest of the application.

Entity configurations are defined using `IEntityTypeConfiguration<T>` and Fluent API, keeping database mapping rules separate from entity definitions.

The data access layer includes:

- Repository pattern for data operations.
- Unit of Work for coordinating persistence operations.
- Entity configurations using Fluent API.
- Database migrations.
- Initial data seeding.

## Error Handling

The application implements centralized exception handling through a custom ASP.NET Core middleware.

The middleware catches unhandled exceptions and generates consistent error responses using the ProblemDetails standard.

The exception handling process includes:

- Checking whether the HTTP response has already started before attempting to write an error response. If it has, the original exception is rethrown.
- Attempting to persist exception information, while handling potential database failures separately.
- Returning a generic HTTP 500 response using `Results.Problem()`, preventing internal exception details from being exposed to API consumers.

The generated ProblemDetails response includes a status code of `500 Internal Server Error`, a generic title, and a description indicating that an unexpected error occurred.

Additional HTTP error responses are handled through ASP.NET Core's `UseStatusCodePages` middleware.

## API Versioning and Documentation

The API supports version selection through query string parameters or HTTP headers.

Supported versioning options:

- **Query string:** `?v=1.0`
- **HTTP header:** `X-Version: 1.0`

If no version is specified, the API uses version `1.0` by default.

The interactive API documentation is provided through Scalar, using a single OpenAPI specification.

Once the application is running, the documentation is available at:

`https://localhost:7147/scalar/`

## Application Configuration

Application configuration is organized through extension methods to keep `Program.cs` clean and maintainable.

Two main extension classes are used to centralize service registration and middleware configuration.

**ApplicationServiceExtensions**

This class groups the registration of application services and framework components through the following extension methods:

- `AddApplicationCors()`
- `AddApplicationServices()`
- `AddApplicationAutoMapper()`
- `AddApplicationRateLimiting()`
- `AddApplicationApiVersioning()`
- `AddApplicationOptions()`
- `AddApplicationAuthentication()`
- `AddApplicationControllers()`

**ApplicationMiddlewareExtensions**

This class centralizes the application's middleware pipeline through `UseApplicationMiddleware()`, which includes:

- Custom exception handling using `ExceptionMiddleware`.
- HTTP error status handling using `UseStatusCodePages()`.

This organization keeps application startup configuration separated into reusable methods, improving readability and maintainability.

## Project Structure

The solution is organized into three projects:

```text
ApiTienda.slnx
│
├── Api/
│   ├── Configuration/
│   ├── Controllers/
│   ├── Dtos/
│   ├── Extensions/
│   ├── Helpers/
│   ├── Mapping/
│   ├── Middlewares/
│   ├── Services/
│   └── Validations/
│
├── Core/
│   ├── Authorization/
│   ├── Entities/
│   ├── Interfaces/
│   └── Results/
│
└── Infrastructure/
    ├── Data/
    │   ├── Configuration/
    │   ├── Csv/
    │   └── Migrations/
    ├── Extensions/
    ├── Repositories/
    ├── Security/
    └── UnitOfWork/
```

**Api**

Contains the HTTP layer, including controllers, DTOs, application services, validations, middleware, and configuration extensions.

**Core**

Contains the core application abstractions, domain entities, authorization definitions, and shared result types.

**Infrastructure**

Contains data persistence, repository implementations, database configurations, migrations, and security-related infrastructure.

## Getting Started

### Prerequisites

Make sure the following tools are installed:

- .NET 10 SDK
- SQL Server
- Git

### Clone the Repository

```bash
git clone https://github.com/JAdrianMtz/api-tienda-jj.git
```

Navigate to the solution directory:

```bash
cd api-tienda-jj
```

### Configuration

Configure the database connection string and JWT settings in your local application configuration.

Keep credentials, signing keys, and other sensitive configuration values out of source control.

Make sure the SQL Server instance is running and the connection string is correctly configured before starting the application.

### Database Migrations

During application startup, the API creates a dependency injection scope and applies any pending Entity Framework Core migrations automatically using `Database.MigrateAsync()`.

Make sure the database configuration is valid before running the application.

### Run the Application

The `Api` project is the startup project. Run the following command from the solution directory:

```bash
dotnet run --project Api/Api.csproj
```

Once the application is running, open Scalar to explore and test the available endpoints:

`https://localhost:7147/scalar/`

## Author

**Jorge Adrian Martínez González**

GitHub: [JAdrianMtz](https://github.com/JAdrianMtz)