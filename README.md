# Movie Reviews API

[![CI](https://github.com/salahstouhi/MovieReviews/actions/workflows/ci.yml/badge.svg)](https://github.com/salahstouhi/MovieReviews/actions/workflows/ci.yml)

A small ASP.NET Core web API where users register, log in, and write one review per movie. It ships with a plain HTML front end and an automated test suite.

Built with C# and .NET 10, Entity Framework Core (SQLite), ASP.NET Core Identity, JWT bearer authentication, and xUnit.

## Features

- Browse 40 seeded movies and see each movie's reviews.
- A fresh development database also gets demo reviews (0-3 per movie, generated with a fixed random seed, so they are the same every time). They belong to no user, so they are read-only. Turn this off with `"Seed": { "DemoReviews": false }` in `appsettings.Development.json`.
- Register and log in. The API returns a JWT that is used for all write operations.
- Write a review (rating 1-5, comment up to 1000 characters). **One review per user per movie.**
- Edit or delete your own reviews. Other users get `403 Forbidden`.
- See all of your own reviews at `GET /reviews/mine`.
- A single-page front end served from `wwwroot/index.html`.

## Project layout

```
MovieReviews/
  MovieReviews.slnx
  MovieReviews.Api/        the web API
    Endpoints/             HTTP only: routes, reading the token, mapping results to status codes
    Services/              ReviewService (business rules), TokenService (JWT creation)
    Data/                  DbContext, migrations, seed data (movies.json)
    DTOs/                  request/response shapes and their validation rules
    Models/                Movie, Review, User
    wwwroot/               the front end
  MovieReviews.Tests/      xUnit tests
```

### Design notes

- **Endpoints stay thin.** They read the request and turn a result into an HTTP response. The rules live in `ReviewService`, behind an `IReviewService` interface that is injected through ASP.NET Core's dependency injection container.
- **The service returns a `ReviewResult`** (`Success`, `NotFound`, `Forbidden` or `Conflict`, plus the review when there is one). It knows nothing about HTTP, so it can be tested on its own.
- **The one-review-per-movie rule is enforced twice**: the service checks first and returns `Conflict`, and a unique index on `(UserId, MovieId)` in the database is the safety net. If two requests race, the service catches the database error and still returns `Conflict` instead of a 500.
- **Validation** uses data annotations on the DTOs (rating range, comment length, email format).

## Getting started

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

### 1. Set the JWT signing key

The app refuses to start without a signing key. It is not stored in the repository. Set one with user secrets (use any random string of 32 or more characters):

```powershell
dotnet user-secrets set "Jwt:Key" "replace-this-with-your-own-long-random-secret" --project MovieReviews.Api
```

### 2. Run the app

```powershell
dotnet run --project MovieReviews.Api --launch-profile https
```

The database (`MovieReviews.db`, SQLite) is created and migrated automatically on startup, and the movies are seeded the first time.

Open `https://localhost:7298` for the front end. The HTTP address is `http://localhost:5216`. In the Development environment the OpenAPI document is served at `/openapi/v1.json`.

## API

| Method | Route | Auth | Description |
|---|---|---|---|
| POST | `/users/register` | no | Create an account, returns a JWT |
| POST | `/users/login` | no | Log in with email and password, returns a JWT |
| GET | `/movies` | no | List movies |
| GET | `/movies/top` | no | Top-rated movies by average rating. Optional `limit` (1-50, default 10) and `minReviews` (default 1) |
| GET | `/movies/{id}` | no | A movie with its reviews |
| GET | `/reviews` | no | All reviews, optionally `?movieId=5` |
| GET | `/reviews/{id}` | no | One review |
| GET | `/reviews/mine` | yes | The logged-in user's reviews |
| POST | `/reviews` | yes | Add a review (one per movie per user) |
| PUT | `/reviews/{id}` | yes, owner | Change rating and comment |
| DELETE | `/reviews/{id}` | yes, owner | Delete a review |

Send the token as `Authorization: Bearer <token>`.

Status codes used: `200`/`201`/`204` on success, `400` for invalid input, `401` when not logged in, `403` when editing someone else's review, `404` when something does not exist, `409` when you have already reviewed that movie.

## Tests

```powershell
dotnet test
```

There are 50 tests in two layers:

- **Integration tests** (`ApiTests`) start the real API in memory with `WebApplicationFactory`, using a temporary SQLite file and a test JWT key. They go through real HTTP requests and cover registration and login, validation (rating range, comment length, email format), authorization, ownership rules, filtering, the duplicate-review rule and the top-rated ranking (averages, review counts, tie-breaks, `limit` and `minReviews`).
- **Unit tests** (`ReviewServiceTests`) call `ReviewService` directly against an in-memory SQLite database and check the returned outcome for create, update and delete. This includes the race condition: an interceptor inserts a competing review just before the save, and the test checks that the service returns `Conflict`.

Tests never touch your development database or your user secrets.

## Known limitations

- Email addresses are checked for format only. There is no confirmation email, so the app cannot prove an address is real.
- Tokens expire after one hour and there is no refresh flow.
- The database is SQLite, which is convenient for development. A production deployment would use a server database.
