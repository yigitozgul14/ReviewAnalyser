# ReviewAnalyser

A .NET backend that classifies app store reviews into problem categories (bugs, performance, login, pricing, usability, support, data sync, AI quality, missing features, ads) and reports them per app and per version. Classification runs locally: a Qwen3 embedding model served by Foundry Local, keyword rules and one logistic regression per category.

## Status

The validation phase is complete. The application is being built step by step; so far reviews can be imported into the database, and the classifier is implemented and tested against Python. Running it on imported reviews and the reports come next.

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

The API listens on `http://localhost:8080` and PostgreSQL on port 5433. Migrations are applied when the API starts. To run the API outside Docker, start only the database with `docker compose up -d db` and use `dotnet run --project src/ReviewAnalysis.Api`.

To import reviews, save the dataset's CSV file as `data/reviews.csv` (the folder is ignored by git) and call the import endpoint. Reviews that are already stored are skipped, so it can be called again.

```
curl -X POST http://localhost:8080/api/imports
```

To add a migration after changing the model:

```
dotnet tool restore
dotnet ef migrations add <Name> -p src/ReviewAnalysis.Infrastructure -s src/ReviewAnalysis.Api -o Persistence/Migrations
```

## Data

Reviews come from the MIT-licensed Hugging Face dataset `ForgeCrawl/ios-saas-ai-app-reviews-20k-dec-2026`. Review texts and anything derived from them are not committed; only the trained model is.
