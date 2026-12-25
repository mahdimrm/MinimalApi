# MinimalApi

A Todo API that shows how to separate commands and queries in **ASP.NET Core 8** while keeping a single SQL Server database.

The easiest way to see the split is to create an item and read it back. The write handler creates a domain entity. The list query asks EF Core for just three columns, so the response omits internal state such as creation time and deletion flags.

## Run the tests

With the .NET 8 SDK installed, run this from the repository root.

```sh
dotnet test -c Release
```

The [HTTP tests](Tests/MinimalApi.Tests/TodoApiTests.cs) start the API in process with a fresh SQLite database for each case. They exercise routing, MediatR, validation, and EF Core across multiple requests. No database server or credentials are required. SQLite tests do not cover SQL Server migrations or provider-specific behavior.

## Follow one request

```mermaid
flowchart LR
    HTTP[Carter endpoints] --> M[MediatR]
    M --> V[Validate command]
    V --> W[Command handler]
    W --> C[ICud]
    M --> R[GetTodo query]
    R --> Q[IQuery projection]
    C --> DB[(SQL Server)]
    Q --> DB
```

1. [Carter routes](Src/04.API/MinimalTestApi/EndPoints/Todo/TodoEndPoints.cs) bind the HTTP request and pass it to MediatR.
2. The [validation pipeline](Src/02.Application/ApplicationService/Behaviours/ValidationBehavior.cs) runs the validators registered for the request. Invalid input stops here, before any write.
3. [CreateTodo](Src/02.Application/ApplicationService/Todo/Commands/CreateTodo/CreateTodoItemCommandHandler.cs) records a creation event on the item and persists it. The event stays in memory. There is no dispatcher or durable event delivery.
4. [GetTodo](Src/02.Application/ApplicationService/Todo/Queries/GetTodo/GetTodo.cs) projects each item to `id`, `title`, and `description`. Both paths use the same [DbContext](Src/03.Infrastructure/Persistence/ApplicationDbContext.cs).

### Why use CQRS for a Todo list?

This example keeps the business rules small so you can compare the two paths. Separate handlers let the list response evolve independently from the write model. A shared database keeps reads current after a successful write without a second store to synchronize.

The cost is extra interfaces and more files to navigate. For a small CRUD service with identical read and write models, I would start with a single endpoint module and a DbContext. The split becomes useful when writes need their own rules or several clients need different views of the same data.

## Run against SQL Server

Use a development SQL Server instance and an empty database you can migrate. Set `ConnectionStrings__TodoDb` in your environment. The following Bash example reads the connection string without saving its contents in shell history.

```bash
read -rsp 'SQL Server connection string: ' ConnectionStrings__TodoDb
export ConnectionStrings__TodoDb
echo
dotnet tool restore
dotnet ef database update --project Src/03.Infrastructure/Persistence --startup-project Src/04.API/MinimalTestApi
dotnet run --project Src/04.API/MinimalTestApi --launch-profile http
```

Open [Swagger UI](http://localhost:5186/swagger) or run these two requests in a second terminal.

```sh
curl -i http://localhost:5186/Todo/Create \
  -H 'Content-Type: application/json' \
  -d '{"title":"Review the API","description":"Check the list projection"}'

curl -i http://localhost:5186/Todo/Get
```

## HTTP contract

| Method | Route | JSON body | Result on success |
| --- | --- | --- | --- |
| GET | `/Todo/Get` | None | List in `data.todos` |
| POST | `/Todo/Create` | `title`, `description` | Created item in `data` |
| POST | `/Todo/Update` | `id`, `title`, `description` | Updated item in `data` |
| POST | `/Todo/Delete` | `id` | Deleted item in `data` |

Use the returned `data.id` GUID for updates and deletes. The [HTTP request file](Src/04.API/MinimalTestApi/MinimalTestApi.http) includes all four calls.

Both text fields are required. Titles allow up to 200 characters and descriptions up to 500. Invalid fields return HTTP 400 with an `errors` object. Updating or deleting an unknown ID returns HTTP 404. Successful requests return HTTP 200.

This is a local learning project. The routes have no authentication and the list returns every item in one response.
