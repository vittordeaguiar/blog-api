# Blog API

[Versão em português](./README.md)

![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-7-DC382D?logo=redis&logoColor=white)
![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)

REST API for a blog, built with .NET 9 and Clean Architecture, plus a React front end that consumes it. It is a portfolio project.

What you can do:

- Register a user, log in and get a JWT.
- Create, edit, list with pagination and delete posts. Only the author or an admin can change a post.
- Organize posts into categories, which only an admin can create or delete.

![API documentation in the Scalar interface](https://github.com/user-attachments/assets/d000ecc9-3d66-4a2a-8b9d-d88e74000acf)

## Running the project

### 1. Generate the JWT key

The key that signs the tokens is not in the repository. Generate your own in a `.env` file, which Git ignores:

```bash
git clone https://github.com/vittordeaguiar/blog-api.git
cd blog-api
echo "JWT_SECRET_KEY=$(openssl rand -base64 32)" > .env
```

On Windows, run these commands in Git Bash, which ships with `openssl`.

### 2a. Everything in Docker

```bash
docker compose up -d
```

This starts the API, PostgreSQL and Redis, and the migrations run on startup. The API is at `http://localhost:8080` and the interactive documentation at `http://localhost:8080/scalar/v1`.

### 2b. API with the .NET 9 SDK

Docker runs only the database and Redis, and the key goes to User Secrets, stored outside the project folder:

```bash
docker compose up -d postgres redis
dotnet user-secrets set "JwtSettings:SecretKey" "$(openssl rand -base64 32)" --project src/BlogAPI.API
dotnet run --project src/BlogAPI.API
```

To run without Redis, set the environment variable `RedisSettings__Enabled=false` before `dotnet run`.

### 3. Front end (optional)

With the API running and Node.js 20.19+ or 22.12+:

```bash
cd web
npm install
npm run dev
```

It opens at `http://localhost:5173`, with login, post list, post detail and a Markdown editor. Users are registered through the API.

## Tests

```bash
dotnet test
```

There are more than 80 unit tests with xUnit, Moq and FluentAssertions. They cover the domain entities, the post, category and auth services, the slug generator, password hashing and error handling. They need no database, no Redis and no JWT key.

## Architecture

```mermaid
flowchart TD
    API[API<br/>controllers, rate limiting, error handling] --> Application
    API --> Infrastructure
    Infrastructure[Infrastructure<br/>EF Core, Redis, JWT, BCrypt] --> Application
    Application[Application<br/>services, DTOs, mappings] --> Domain
    Infrastructure --> Domain
    Domain[Domain<br/>entities, validators, interfaces]
```

Dependencies always point to the domain. The `Application` services only know interfaces, such as `IPostRepository` and `ICacheService`, and `Infrastructure` implements them. That is why the tests can replace the database with mocks, and the cache can be turned off without changing the services.

```
src/
├── BlogAPI.API/             # controllers, Program.cs, rate limiting
├── BlogAPI.Application/     # services, DTOs, AutoMapper profiles
├── BlogAPI.Domain/          # entities, validators, interfaces
└── BlogAPI.Infrastructure/  # EF Core, migrations, Redis, JWT, BCrypt
tests/BlogAPI.UnitTests/
web/                         # React 19, TypeScript, Vite, Tailwind
```

### Decisions

- **Validation in the domain:** entities validate themselves when created and changed, using FluentValidation. An invalid entity does not reach the database, wherever it comes from.
- **Cache-aside:** `GetOrSetAsync` looks in Redis and, on a miss, reads from the database and stores the result. Creating, editing or deleting a post clears the post cache, and the same goes for categories. Post lists last 5 minutes, a single post 10 and categories 60.
- **Rate limiting by IP:** with Redis on, requests are kept in a Sorted Set with a 60-second sliding window, so several instances share the same count. Without Redis, the count stays in memory. The limit is 100 requests per minute, or 1000 in development, and above it the API answers 429.
- **Optional Redis:** if Redis goes down, the API keeps answering from the database. Responses get slower, because each operation waits for the Redis timeout.
- **Errors:** a global handler answers with Problem Details. A wrong password returns 401, invalid data returns 400, and only the unexpected returns 500, without exposing the internal detail.
- **JWT:** the token carries the user's id and role and lasts 8 hours, so the API keeps no session.

## Endpoints

| Method | Route | Access |
| --- | --- | --- |
| POST | `/v1/auth/register` | public |
| POST | `/v1/auth/login` | public |
| GET | `/api/v1/posts?page=1&pageSize=10` | public |
| GET | `/api/v1/posts/{slug}` | public |
| POST | `/api/v1/posts` | authenticated |
| PUT | `/api/v1/posts/{id}` | post author or admin |
| DELETE | `/api/v1/posts/{id}` | post author or admin |
| GET | `/v1/categories` | public |
| POST | `/v1/categories` | admin |
| DELETE | `/v1/categories/{id}` | admin |

Example, from registration to the first post:

```bash
curl -X POST http://localhost:8080/v1/auth/register \
  -H "Content-Type: application/json" \
  -d '{"name": "Ana Souza", "email": "ana@example.com", "password": "TestPassword123"}'

curl -X POST http://localhost:8080/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email": "ana@example.com", "password": "TestPassword123"}'

# replace <token> with the value returned by the login
curl -X POST http://localhost:8080/api/v1/posts \
  -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" \
  -d '{"title": "My first post", "content": "Post content goes here."}'
```

### First admin

Sign-up always creates an `Author`, even if the request asks for another role. To get an admin, register the user and change the role directly in the database, with the containers running:

```bash
docker compose exec postgres psql -U postgres -d blogapi_dev \
  -c "UPDATE \"Users\" SET \"Role\" = 'Admin' WHERE \"Email\" = 'ana@example.com';"
```

Then log in again, because the role goes inside the token.

## Configuration

| Environment variable | What it is for |
| --- | --- |
| `JwtSettings__SecretKey` | Key that signs the tokens. Required, at least 32 characters. |
| `ConnectionStrings__DefaultConnection` | PostgreSQL connection. |
| `RedisSettings__Enabled` | `true` turns Redis on, `false` turns it off. |
| `RedisSettings__ConnectionString` | Redis address. |
| `RedisSettings__Password` | Redis password. |

Without the JWT key, the API does not start and the error says what to configure. In Docker Compose, this variable gets `JWT_SECRET_KEY` from `.env`. The PostgreSQL and Redis passwords that appear in the repository are only for the local containers.

## Front end

![Front end home page in the dark theme](https://github.com/user-attachments/assets/cfc30f6f-5797-4a8e-b4f8-00e94753c89c)

![Post editor with categories and Markdown](https://github.com/user-attachments/assets/aa1802d5-cf94-41b5-b773-69117a0dcec8)

## Contact

[github.com/vittordeaguiar](https://github.com/vittordeaguiar)

Built for study and as a portfolio project. Feel free to use the code as a reference.
