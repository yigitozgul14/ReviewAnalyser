# ReviewAnalyser

A .NET backend that classifies app store reviews into problem categories (bugs, performance, login, pricing, usability, support, data sync, AI quality, missing features, ads) and reports them per app and per version. Classification runs locally: a Qwen3 embedding model served by Foundry Local, keyword rules and one logistic regression per category.

## Status

The first version is complete: reviews can be imported, are classified in the background and can be read as reports. English reviews only.

| Folder | Contents |
|---|---|
| `src/` | The application: `Domain`, `Application`, `Infrastructure` and `Api` projects |
| `tests/` | Unit tests for `Domain` and `Infrastructure`, and integration tests for the API |
| `docs/TASARIM.md` | Design decisions: AI pipeline, measurements, architecture, patterns (in Turkish) |
| `validation/olcum/` | Python scripts used to choose, train and measure the classifier |
| `validation/veri/model.json` | The trained classifier (weights, rules, threshold) |
| `validation/ReviewAnalysis.ParityCheck/` | .NET inference that matches the Python decisions on 140/140 test reviews |
| `validation/ReviewAnalysis.ClusteringTrial/` | An abandoned unsupervised clustering trial |

Results on reviews from 47 apps never seen in training: F1 0.72 (keyword rules alone: 0.61).

## Build and test

Requires the .NET 10 SDK and Docker (the integration tests start their own PostgreSQL container).

```
dotnet build ReviewAnalysis.sln
dotnet test ReviewAnalysis.sln
```

## Run

```
docker compose up -d --build
```

Open `http://localhost:8080` in a browser, paste an App Store link and press Analyze. The page is served by the API itself; everything it does is also available through the endpoints below. PostgreSQL listens on port 5433. Migrations are applied when the API starts. To run the API outside Docker, start only the database with `docker compose up -d db` and use `dotnet run --project src/ReviewAnalysis.Api`.

### Look at any app

Send the App Store link (or only the id) of your own app or anyone else's:

```
curl -X POST http://localhost:8080/api/imports/app-store -H "Content-Type: application/json" -d '{"app":"https://apps.apple.com/us/app/id577767592","country":"us"}'
```

In PowerShell:

```powershell
Invoke-RestMethod -Method Post http://localhost:8080/api/imports/app-store -ContentType "application/json" -Body '{"app":"https://apps.apple.com/us/app/id577767592","country":"us"}'
```

The answer contains an `appId`; open `http://localhost:8080/api/apps/<appId>/report` for the report. No key is needed: the reviews come from Apple's public feed, which offers the newest 500 per country. `country` is `us` if it is left out.

### Import the dataset

Save the dataset's CSV file as `data/reviews.csv` (the folder is ignored by git) and call the import endpoint. Reviews that are already stored are skipped, so every import can be repeated.

```
curl -X POST http://localhost:8080/api/imports
```

### Classification

Imported reviews are classified in the background by a model that Foundry Local serves on Windows (an NVIDIA graphics card is needed):

```
foundry server start --port 5273
foundry model load qwen3-embedding-0.6b
```

While Foundry is not available, reviews stay pending; the worker checks again every minute. If Foundry uses another port, set `FOUNDRY_BASE_URL` for Compose or `Foundry__BaseUrl` for `dotnet run`.

### Reports

| Endpoint | Returns |
|---|---|
| `GET /api/status` | Pending, classified and failed counts, model version, whether Foundry can answer |
| `GET /api/apps` | All apps with their ids |
| `GET /api/apps/{id}/report?version=&from=&to=&maxRating=` | Count, percentage and three example reviews per category; `from` and `to` are dates (`2026-12-01`) |
| `GET /api/apps/{id}/versions/compare?from=&to=&maxRating=` | Which problems grew or shrank between two app versions |
| `GET /api/apps/{id}/reviews?category=&version=&maxRating=&page=&pageSize=` | The reviews themselves, newest first |

The report and the comparison count reviews with one to three stars, because the model was trained and measured only on those; in happy reviews it can mistake praise for complaints. `maxRating=5` includes all reviews.

Categories marked `lowConfidence` were recognised poorly in the validation, so treat their numbers as a hint.

### Migrations

To add a migration after changing the model:

```
dotnet tool restore
dotnet ef migrations add <Name> -p src/ReviewAnalysis.Infrastructure -s src/ReviewAnalysis.Api -o Persistence/Migrations
```

## Data

The classifier was trained and measured on reviews from the MIT-licensed Hugging Face dataset `ForgeCrawl/ios-saas-ai-app-reviews-20k-dec-2026`. Review texts and anything derived from them are not committed; only the trained model is.
